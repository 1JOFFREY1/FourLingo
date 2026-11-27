using FourLingo.Application.Progress;
using FourLingo.Application.Recommendations;
using FourLingo.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FourLingo.Infrastructure.Recommendations;

/// <summary>
/// Recommendations of <c>docs/API_PERSONALIZATION.md</c> §5. The weak topics
/// come from the progress read side unchanged, so the threshold is not
/// recomputed here (§5.1, §8 п. 6). Only the content links are resolved and
/// nothing is written: the response is always computed on read.
/// </summary>
public sealed class RecommendationsService(
    AppDbContext dbContext,
    IProgressQueryService progress) : IRecommendationsService
{
    private const string EmptyMessage = "Пройдите уроки — здесь появятся рекомендации";

    public async Task<RecommendationsResponse> GetAsync(
        Guid userId,
        int limit,
        CancellationToken cancellationToken = default)
    {
        var topics = await progress.GetTopicsAsync(userId, cancellationToken);

        // The Weak flag is already the shared rule; filtering it is not a
        // second calculation. Order and truncation follow §5.2.
        var weakTopics = topics.Topics
            .Where(topic => topic.Weak)
            .OrderBy(topic => topic.AccuracyPercent)
            .ThenBy(topic => topic.Code, StringComparer.Ordinal)
            .Take(limit)
            .ToList();

        if (weakTopics.Count == 0)
        {
            return new RecommendationsResponse([], EmptyMessage);
        }

        var suggestions = await ResolveSuggestionsAsync(
            userId,
            weakTopics.Select(topic => topic.Code).ToList(),
            cancellationToken);

        var items = weakTopics
            .Select(topic =>
            {
                // A missing suggestion is not a missing recommendation: the
                // weak topic stays with null links (§8 п. 7).
                suggestions.TryGetValue(topic.Code, out var suggestion);

                return new RecommendationItem(
                    topic.Code,
                    topic.Name,
                    topic.AccuracyPercent,
                    topic.AnsweredCount,
                    TopicWeaknessRules.DescribeWeakness(topic.Name, topic.AccuracyPercent),
                    suggestion?.LessonId,
                    suggestion?.ExerciseId);
            })
            .ToList();

        return new RecommendationsResponse(items, Message: null);
    }

    /// <summary>
    /// First published lesson with an exercise of each topic that the learner
    /// has not completed yet, plus the first such exercise in that lesson
    /// (§5.2). One query serves all topics; the ordered read makes the first
    /// occurrence per topic the contract's "first".
    /// </summary>
    private async Task<Dictionary<string, Suggestion>> ResolveSuggestionsAsync(
        Guid userId,
        List<string> tagCodes,
        CancellationToken cancellationToken)
    {
        var candidates = await dbContext.Exercises
            .AsNoTracking()
            .Where(exercise =>
                exercise.Lesson.Module.Course.IsPublished &&
                exercise.Tags.Any(tag => tagCodes.Contains(tag.TopicTag.Code)) &&
                !exercise.Lesson.Attempts.Any(attempt =>
                    attempt.UserId == userId && attempt.CompletedAtUtc != null))
            .OrderBy(exercise => exercise.Lesson.Module.Order)
            .ThenBy(exercise => exercise.Lesson.Order)
            .ThenBy(exercise => exercise.Order)
            .ThenBy(exercise => exercise.Id)
            .Select(exercise => new
            {
                exercise.LessonId,
                exercise.Id,
                TagCodes = exercise.Tags
                    .Where(tag => tagCodes.Contains(tag.TopicTag.Code))
                    .Select(tag => tag.TopicTag.Code)
                    .ToList()
            })
            .ToListAsync(cancellationToken);

        var suggestions = new Dictionary<string, Suggestion>(StringComparer.Ordinal);
        foreach (var candidate in candidates)
        {
            foreach (var tagCode in candidate.TagCodes)
            {
                // Ordered read: the first candidate per topic is both the first
                // lesson and the first exercise with that topic.
                suggestions.TryAdd(
                    tagCode,
                    new Suggestion(candidate.LessonId, candidate.Id));
            }
        }

        return suggestions;
    }

    private sealed record Suggestion(Guid LessonId, Guid ExerciseId);
}
