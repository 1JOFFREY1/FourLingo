using FourLingo.Application.Ai;
using FourLingo.Application.Content;
using FourLingo.Application.Progress;
using FourLingo.Domain.Conversations;
using FourLingo.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FourLingo.Infrastructure.Conversations;

/// <summary>
/// Chat application service of <c>docs/API_PERSONALIZATION.md</c> §6. It owns
/// persistence and the daily quota; the provider only generates text, so the
/// mock and a future model stay interchangeable (§6.1).
/// </summary>
public sealed class ConversationSessionService(
    AppDbContext dbContext,
    IConversationService conversationService,
    TimeProvider timeProvider) : IConversationSessionService
{
    public async Task<ConversationResult<ConversationResponse>> CreateAsync(
        Guid userId,
        string? scenarioCode,
        CancellationToken cancellationToken = default)
    {
        if (!ConversationScenarios.TryGet(scenarioCode, out var scenario))
        {
            return ConversationResult<ConversationResponse>.Failure(
                ConversationErrorCodes.ScenarioInvalid);
        }

        // §6.3: the opening line comes from the same provider as every later
        // reply, so swapping the provider does not change the session response.
        var reply = await conversationService.ReplyAsync(
            new ConversationRequest(scenario.Code, [], UserText: null),
            cancellationToken);

        var createdAt = timeProvider.GetUtcNow();
        var conversation = new Conversation
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            ScenarioCode = scenario.Code,
            CreatedAtUtc = createdAt
        };
        var opening = new ConversationMessage
        {
            Id = Guid.NewGuid(),
            ConversationId = conversation.Id,
            Sequence = 1,
            Role = ConversationRole.Assistant,
            Text = reply.Text,
            CreatedAtUtc = createdAt
        };
        conversation.Messages.Add(opening);

        // The session and its first message are one unit: a failed insert must
        // not leave a session without the documented opening line.
        await using (var transaction = await dbContext.Database.BeginTransactionAsync(
            cancellationToken))
        {
            dbContext.Conversations.Add(conversation);
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        // The opening line spends nothing, so the remaining quota is the same
        // before and after the write; it is still read through the shared method
        // #79b reuses (§6.6).
        var remaining = await GetMessagesRemainingTodayAsync(userId, cancellationToken);

        return ConversationResult<ConversationResponse>.Success(
            new ConversationResponse(
                conversation.Id,
                scenario.Code,
                scenario.Title,
                createdAt,
                ConversationQuota.MessagesPerDay,
                remaining,
                [ToDto(opening)]));
    }

    public async Task<ConversationResponse?> GetAsync(
        Guid userId,
        Guid conversationId,
        CancellationToken cancellationToken = default)
    {
        // The owner is part of the predicate, so a foreign session is
        // indistinguishable from a missing one (§6.5).
        var conversation = await dbContext.Conversations
            .AsNoTracking()
            .Include(item => item.Messages)
            .SingleOrDefaultAsync(
                item => item.Id == conversationId && item.UserId == userId,
                cancellationToken);

        if (conversation is null)
        {
            return null;
        }

        // §8 п. 8: sequence, not the timestamp, is the history order.
        var messages = conversation.Messages
            .OrderBy(message => message.Sequence)
            .Select(ToDto)
            .ToList();

        var remaining = await GetMessagesRemainingTodayAsync(userId, cancellationToken);

        return new ConversationResponse(
            conversation.Id,
            conversation.ScenarioCode,
            ResolveTitle(conversation.ScenarioCode),
            conversation.CreatedAtUtc,
            ConversationQuota.MessagesPerDay,
            remaining,
            messages);
    }

    public async Task<ConversationResult<SendMessageResponse>> SendMessageAsync(
        Guid userId,
        Guid conversationId,
        string text,
        CancellationToken cancellationToken = default)
    {
        if (!ConversationTextRules.TryNormalize(text, out var normalized))
        {
            return ConversationResult<SendMessageResponse>.Failure(
                ContentErrorCodes.ValidationError);
        }

        var conversation = await dbContext.Conversations
            .Include(item => item.Messages)
            .SingleOrDefaultAsync(
                item => item.Id == conversationId && item.UserId == userId,
                cancellationToken);

        if (conversation is null)
        {
            return ConversationResult<SendMessageResponse>.Failure(
                ConversationErrorCodes.NotFound);
        }

        // §6.6: the quota is checked before the provider and before any write,
        // so a rejected message never reaches the model and leaves no trace.
        var quota = await ReadQuotaAsync(userId, cancellationToken);
        if (quota.Remaining == 0)
        {
            return ConversationResult<SendMessageResponse>.Failure(
                ConversationErrorCodes.LimitReached,
                quota.RetryAfterSeconds,
                quota.UsedMessages);
        }

        var messages = conversation.Messages
            .OrderBy(message => message.Sequence)
            .ToList();

        // §6.1: the provider sees at most the last 20 stored messages; the new
        // user text travels separately in UserText.
        var history = messages
            .TakeLast(20)
            .Select(message => new ConversationHistoryEntry(message.Role, message.Text))
            .ToList();

        ConversationReply reply;
        try
        {
            reply = await conversationService.ReplyAsync(
                new ConversationRequest(conversation.ScenarioCode, history, normalized),
                cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            // §6.4: a failed provider must not leave the user message without a
            // reply. Nothing has been written at this point, so the transaction
            // below is simply not started.
            return ConversationResult<SendMessageResponse>.Failure(
                ConversationErrorCodes.AiUnavailable);
        }

        var previousMax = messages.Count == 0 ? 0 : messages[^1].Sequence;
        var createdAt = timeProvider.GetUtcNow();

        // §8 п. 8: sequence is a per-session counter, not a timestamp. Two
        // parallel sends read the same max, so the pair write is retried on the
        // unique (ConversationId, Sequence) violation instead of surfacing a
        // 500 (backend review C2). The provider reply is already valid and is
        // reused: only the sequence numbers are recomputed.
        const int writeAttempts = 3;
        (ConversationMessage UserMessage, ConversationMessage AssistantMessage) pair;

        for (var attempt = 1; ; attempt++)
        {
            pair = CreateMessagePair(
                conversation.Id,
                previousMax,
                normalized,
                reply.Text,
                createdAt);

            if (attempt == writeAttempts)
            {
                // Last resort: an exhausted race is a system problem, not an
                // AI failure, so the real DbUpdateException surfaces as an
                // honest 500. Masking it as ai_unavailable would misreport the
                // cause and the client would retry against the same race.
                await SaveMessagesPairAsync(
                    pair.UserMessage,
                    pair.AssistantMessage,
                    cancellationToken);
                break;
            }

            if (await TrySaveMessagesPairAsync(
                pair.UserMessage,
                pair.AssistantMessage,
                cancellationToken))
            {
                break;
            }

            previousMax = await ReadMaxSequenceAsync(conversation.Id, cancellationToken);
        }

        var userMessage = pair.UserMessage;
        var assistantMessage = pair.AssistantMessage;

        var remaining = await GetMessagesRemainingTodayAsync(userId, cancellationToken);

        return ConversationResult<SendMessageResponse>.Success(
            new SendMessageResponse(
                ToDto(userMessage),
                ToDto(assistantMessage),
                remaining,
                remaining == 0));
    }

    public async Task<int> GetMessagesRemainingTodayAsync(
        Guid userId,
        CancellationToken cancellationToken = default) =>
        (await ReadQuotaAsync(userId, cancellationToken)).Remaining;

    private async Task<QuotaSnapshot> ReadQuotaAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        var timeZoneId = await dbContext.Users
            .AsNoTracking()
            .Where(user => user.Id == userId)
            .Select(user => user.TimeZoneId)
            .SingleAsync(cancellationToken);

        var now = timeProvider.GetUtcNow();
        var today = UserDayClock.LocalDate(now, timeZoneId);
        var (startUtc, endUtc) = UserDayClock.LocalDayWindow(today, timeZoneId);

        // §6.6: user messages of the current local day across all sessions.
        // SQLite stores DateTimeOffset as text, so a range comparison is not
        // translatable; julianday() compares the parsed instants, the same
        // technique the progress day window uses.
        var used = await dbContext.Database
            .SqlQueryRaw<int>(
                """
                SELECT COUNT(*) AS "Value"
                FROM "ConversationMessages" AS message
                JOIN "Conversations" AS conversation
                    ON conversation."Id" = message."ConversationId"
                WHERE conversation."UserId" = {0}
                  AND message."Role" = {1}
                  AND julianday(message."CreatedAtUtc") >= julianday({2})
                  AND julianday(message."CreatedAtUtc") < julianday({3})
                """,
                userId,
                ConversationRoles.User,
                startUtc,
                endUtc)
            .SingleAsync(cancellationToken);

        // §6.6: Retry-After points at the next local midnight, which is the
        // start of the next local-day window.
        var (nextMidnightUtc, _) = UserDayClock.LocalDayWindow(
            today.AddDays(1),
            timeZoneId);

        return new QuotaSnapshot(
            used,
            Math.Max(0, ConversationQuota.MessagesPerDay - used),
            ConversationQuota.RetryAfterSeconds(now, nextMidnightUtc));
    }

    private static (ConversationMessage UserMessage, ConversationMessage AssistantMessage)
        CreateMessagePair(
            Guid conversationId,
            int previousMax,
            string userText,
            string assistantText,
            DateTimeOffset createdAt)
    {
        var userMessage = new ConversationMessage
        {
            Id = Guid.NewGuid(),
            ConversationId = conversationId,
            Sequence = previousMax + 1,
            Role = ConversationRole.User,
            Text = userText,
            CreatedAtUtc = createdAt
        };
        var assistantMessage = new ConversationMessage
        {
            Id = Guid.NewGuid(),
            ConversationId = conversationId,
            Sequence = previousMax + 2,
            Role = ConversationRole.Assistant,
            Text = assistantText,
            CreatedAtUtc = createdAt
        };

        return (userMessage, assistantMessage);
    }

    /// <summary>
    /// Writes the user/assistant pair as one unit. Returns <c>false</c> when the
    /// database rejects it with a UNIQUE constraint violation — the documented
    /// race on <c>(ConversationId, Sequence)</c> — and detaches both entities so
    /// the caller can rebuild the pair and retry. Other failures propagate.
    /// </summary>
    private async Task<bool> TrySaveMessagesPairAsync(
        ConversationMessage userMessage,
        ConversationMessage assistantMessage,
        CancellationToken cancellationToken)
    {
        try
        {
            await SaveMessagesPairAsync(userMessage, assistantMessage, cancellationToken);
            return true;
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            // A failed insert leaves both rows Added. Detach them before the
            // retry: the pair is rebuilt with fresh Guids and sequences, and
            // the losing rows must not stay tracked.
            dbContext.Entry(userMessage).State = EntityState.Detached;
            dbContext.Entry(assistantMessage).State = EntityState.Detached;
            return false;
        }
    }

    private async Task SaveMessagesPairAsync(
        ConversationMessage userMessage,
        ConversationMessage assistantMessage,
        CancellationToken cancellationToken)
    {
        // §6.4: the pair is one unit. If the insert fails, neither message is
        // stored; the user message never remains without its reply.
        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            cancellationToken);

        // Explicit Add: the parent session is already tracked as Unchanged, so
        // a pre-set Guid added through its collection would be treated as an
        // existing row instead of a new one.
        dbContext.ConversationMessages.AddRange(userMessage, assistantMessage);
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    /// <summary>
    /// Current max sequence of the session, read narrowly after a lost race so
    /// the retry continues from what is actually stored.
    /// </summary>
    private async Task<int> ReadMaxSequenceAsync(
        Guid conversationId,
        CancellationToken cancellationToken) =>
        await dbContext.ConversationMessages
            .AsNoTracking()
            .Where(message => message.ConversationId == conversationId)
            .MaxAsync(message => (int?)message.Sequence, cancellationToken) ?? 0;

    // Same predicate as ProgressAccrualService, StreakService and SrsService.
    // Lifting it into Persistence would touch those three files, so the shared
    // helper is left to the dedup follow-up slice.
    private static bool IsUniqueViolation(DbUpdateException exception) =>
        exception.InnerException is SqliteException sqlite &&
        sqlite.SqliteErrorCode == 19 &&
        (sqlite.SqliteExtendedErrorCode == 2067 ||
         sqlite.Message.Contains("UNIQUE constraint failed", StringComparison.OrdinalIgnoreCase));

    private static string ResolveTitle(string scenarioCode) =>
        ConversationScenarios.TryGet(scenarioCode, out var scenario)
            ? scenario.Title
            : scenarioCode;

    private static ConversationMessageDto ToDto(ConversationMessage message) =>
        new(
            message.Id,
            message.Sequence,
            ConversationRoles.ToCode(message.Role),
            message.Text,
            message.CreatedAtUtc);

    private sealed record QuotaSnapshot(
        int UsedMessages,
        int Remaining,
        int RetryAfterSeconds);
}
