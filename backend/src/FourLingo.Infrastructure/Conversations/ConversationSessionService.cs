using FourLingo.Application.Ai;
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

    public Task<ConversationResponse?> GetAsync(
        Guid userId,
        Guid conversationId,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("Conversation history is delivered in #79b.");

    public Task<ConversationResult<SendMessageResponse>> SendMessageAsync(
        Guid userId,
        Guid conversationId,
        string text,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("Sending messages is delivered in #79b.");

    public async Task<int> GetMessagesRemainingTodayAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var timeZoneId = await dbContext.Users
            .AsNoTracking()
            .Where(user => user.Id == userId)
            .Select(user => user.TimeZoneId)
            .SingleAsync(cancellationToken);

        var today = UserDayClock.LocalDate(timeProvider.GetUtcNow(), timeZoneId);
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

        return Math.Max(0, ConversationQuota.MessagesPerDay - used);
    }

    private static ConversationMessageDto ToDto(ConversationMessage message) =>
        new(
            message.Id,
            message.Sequence,
            ConversationRoles.ToCode(message.Role),
            message.Text,
            message.CreatedAtUtc);
}
