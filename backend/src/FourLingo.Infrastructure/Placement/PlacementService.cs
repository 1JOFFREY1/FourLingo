using FourLingo.Application.Placement;
using FourLingo.Domain.Placement;
using FourLingo.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FourLingo.Infrastructure.Placement;

/// <summary>
/// Placement test of <c>docs/API_PERSONALIZATION.md</c> §3. The question bank
/// is static; the result mode scores it, raises the profile level only when the
/// computed level is higher, stores history, and resolves the start module.
/// </summary>
public sealed class PlacementService(AppDbContext dbContext, TimeProvider timeProvider)
    : IPlacementService
{
    public PlacementQuestionsResponse GetQuestions()
    {
        var questions = PlacementQuestionBank.All
            .Select(question => new PlacementQuestion(
                question.Id,
                question.Level,
                question.Prompt,
                question.Options
                    .Select(option => new PlacementOption(option.Id, option.Text))
                    .ToList()))
            .ToList();

        return new PlacementQuestionsResponse(
            PlacementQuestionBank.QuestionCount,
            PlacementQuestionBank.EstimatedMinutes,
            questions);
    }

    public async Task<PlacementTestResponse> SubmitAsync(
        Guid userId,
        IReadOnlyList<PlacementAnswer> answers,
        CancellationToken cancellationToken = default)
    {
        var user = await dbContext.Users
            .SingleAsync(item => item.Id == userId, cancellationToken);

        var previousLevel = user.Level;
        var calculation = PlacementCalculator.Calculate(answers, previousLevel);
        var takenAtUtc = timeProvider.GetUtcNow();

        if (calculation.LevelRaised)
        {
            user.Level = calculation.AppliedLevel;
        }

        var startModuleId = await FindStartModuleAsync(
            userId,
            calculation.AppliedLevel,
            cancellationToken);

        dbContext.PlacementTestResults.Add(new PlacementTestResult
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            TakenAtUtc = takenAtUtc,
            CorrectCount = calculation.CorrectCount,
            QuestionCount = PlacementQuestionBank.QuestionCount,
            ComputedLevel = calculation.ComputedLevel,
            AppliedLevel = calculation.AppliedLevel
        });

        await dbContext.SaveChangesAsync(cancellationToken);

        return new PlacementTestResponse(
            calculation.AppliedLevel,
            LevelCode(calculation.AppliedLevel),
            previousLevel,
            calculation.LevelRaised,
            calculation.CorrectCount,
            PlacementQuestionBank.QuestionCount,
            calculation.PerLevel,
            startModuleId,
            takenAtUtc);
    }

    /// <summary>
    /// First published module of a course at the applied level that the learner
    /// has not completed yet (§3.2). Only seeded A1 content exists in the MVP,
    /// so levels above A1 legitimately resolve to <c>null</c>.
    /// </summary>
    private async Task<Guid?> FindStartModuleAsync(
        Guid userId,
        int level,
        CancellationToken cancellationToken) =>
        await dbContext.Modules
            .AsNoTracking()
            .Where(module => module.Course.IsPublished && module.Course.Level == level)
            .Where(module => !module.Lessons.Any(lesson => lesson.Attempts.Any(attempt =>
                attempt.UserId == userId && attempt.CompletedAtUtc != null)))
            .OrderBy(module => module.CourseId)
            .ThenBy(module => module.Order)
            .ThenBy(module => module.Id)
            .Select(module => (Guid?)module.Id)
            .FirstOrDefaultAsync(cancellationToken);

    private static string LevelCode(int level) => level switch
    {
        1 => "A1",
        2 => "A2",
        3 => "B1",
        4 => "B2",
        5 => "C1",
        _ => "A1"
    };
}