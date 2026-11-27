using FourLingo.Application.Ai;
using FourLingo.Application.Content;
using FourLingo.Application.Progress;
using FourLingo.Domain.Conversations;
using FourLingo.Infrastructure.Persistence;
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
                quota.RetryAfterSeconds);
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

        var userMessage = new ConversationMessage
        {
            Id = Guid.NewGuid(),
            ConversationId = conversation.Id,
            Sequence = previousMax + 1,
            Role = ConversationRole.User,
            Text = normalized,
            CreatedAtUtc = createdAt
        };
        var assistantMessage = new ConversationMessage
        {
            Id = Guid.NewGuid(),
            ConversationId = conversation.Id,
            Sequence = previousMax + 2,
            Role = ConversationRole.Assistant,
            Text = reply.Text,
            CreatedAtUtc = createdAt
        };

        // §6.4: the pair is one unit. If the insert fails, neither message is
        // stored; the user message never remains without its reply.
        await using (var transaction = await dbContext.Database.BeginTransactionAsync(
            cancellationToken))
        {
            // Explicit Add: the parent session is already tracked as Unchanged,
            // so a pre-set Guid added through its collection would be treated
            // as an existing row instead of a new one.
            dbContext.ConversationMessages.AddRange(userMessage, assistantMessage);
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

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
            Math.Max(0, ConversationQuota.MessagesPerDay - used),
            ConversationQuota.RetryAfterSeconds(now, nextMidnightUtc));
    }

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

    private sealed record QuotaSnapshot(int Remaining, int RetryAfterSeconds);
}
