using System.Text.Json;
using FourLingo.Domain.Content;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FourLingo.Infrastructure.Persistence;

public static partial class ContentSeeder
{
    private static readonly string[] TranslationAnswers = ["hello", "good morning"];
    private static readonly string[] FillBlankAnswers = ["morning"];
    private static readonly string[] AudioAnswers = ["пока", "до свидания"];

    public static readonly Guid DemoCourseId = Guid.Parse("a1000000-0000-4000-8000-000000000001");

    public static readonly Guid DemoModuleId = Guid.Parse("a1000000-0000-4000-8000-000000000002");

    public static readonly Guid DemoLessonId = Guid.Parse("a1000000-0000-4000-8000-000000000003");

    public static async Task SeedAsync(
        AppDbContext dbContext,
        ILogger? logger = null,
        CancellationToken cancellationToken = default)
    {
        if (await dbContext.Courses.AnyAsync(course => course.Id == DemoCourseId, cancellationToken))
        {
            return;
        }

        var greetingsTag = new TopicTag
        {
            Id = Guid.Parse("a1000000-0000-4000-8000-000000000004"),
            Code = "greetings",
            Name = "Приветствия"
        };

        var module = new Module
        {
            Id = DemoModuleId,
            CourseId = DemoCourseId,
            Title = "Приветствие",
            Description = "Первые фразы при знакомстве",
            Order = 1,
            Lessons =
            [
                new Lesson
                {
                    Id = DemoLessonId,
                    ModuleId = DemoModuleId,
                    Title = "Hello!",
                    Order = 1,
                    Theory = "Используйте Hello для приветствия. Good morning говорят утром; Goodbye — при прощании.",
                    Exercises =
                    [
                        new Exercise
                        {
                            Id = Guid.Parse("a1000000-0000-4000-8000-000000000010"),
                            Order = 1,
                            Type = ExerciseType.Choice,
                            Prompt = "Как поздороваться утром?",
                            Options =
                            [
                                new ExerciseOption { Id = Guid.Parse("a1000000-0000-4000-8000-000000000020"), Order = 1, Text = "Good morning", IsCorrect = true },
                                new ExerciseOption { Id = Guid.Parse("a1000000-0000-4000-8000-000000000021"), Order = 2, Text = "Good night", IsCorrect = false }
                            ]
                        },
                        new Exercise
                        {
                            Id = Guid.Parse("a1000000-0000-4000-8000-000000000011"),
                            Order = 2,
                            Type = ExerciseType.Translation,
                            Prompt = "Переведите: Здравствуйте",
                            AnswerKeyJson = JsonSerializer.Serialize(TranslationAnswers)
                        },
                        new Exercise
                        {
                            Id = Guid.Parse("a1000000-0000-4000-8000-000000000012"),
                            Order = 3,
                            Type = ExerciseType.Matching,
                            Prompt = "Сопоставьте фразы и перевод",
                            AnswerKeyJson = JsonSerializer.Serialize(new Dictionary<string, string>
                            {
                                ["hello"] = "привет",
                                ["goodbye"] = "пока"
                            })
                        },
                        new Exercise
                        {
                            Id = Guid.Parse("a1000000-0000-4000-8000-000000000013"),
                            Order = 4,
                            Type = ExerciseType.FillBlank,
                            Prompt = "Заполните пропуск: Good ___! (утро)",
                            AnswerKeyJson = JsonSerializer.Serialize(FillBlankAnswers)
                        },
                        new Exercise
                        {
                            Id = Guid.Parse("a1000000-0000-4000-8000-000000000014"),
                            Order = 5,
                            Type = ExerciseType.AudioStub,
                            Prompt = "Представьте, что услышали 'Goodbye'. Что это значит?",
                            AnswerKeyJson = JsonSerializer.Serialize(AudioAnswers)
                        }
                    ]
                }
            ]
        };

        foreach (var exercise in module.Lessons.Single().Exercises)
        {
            exercise.Tags.Add(new ExerciseTag { ExerciseId = exercise.Id, TopicTagId = greetingsTag.Id });
        }

        dbContext.TopicTags.Add(greetingsTag);
        dbContext.Modules.Add(module);
        dbContext.Courses.Add(new Course
        {
            Id = DemoCourseId,
            Title = "Английский A1",
            Description = "Базовый курс английского языка для начинающих.",
            Level = 1,
            IsPublished = true,
            Modules = [module]
        });

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            // Two instances can pass the AnyAsync guard together; the fixed
            // demo GUIDs then make the loser fail on a UNIQUE constraint. That
            // means the other instance seeded first, which is the desired end
            // state, so startup continues instead of crashing.
            if (logger is not null)
            {
                LogSeedSkipped(logger);
            }
        }
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Content seed skipped: another instance seeded the demo course first.")]
    private static partial void LogSeedSkipped(ILogger logger);

    // Same predicate as ProgressAccrualService, StreakService and SrsService.
    // Lifting it into Persistence would touch those three files, so the shared
    // helper is left to the dedup follow-up slice.
    private static bool IsUniqueViolation(DbUpdateException exception) =>
        exception.InnerException is SqliteException sqlite &&
        sqlite.SqliteErrorCode == 19 &&
        (sqlite.SqliteExtendedErrorCode == 2067 ||
         sqlite.Message.Contains("UNIQUE constraint failed", StringComparison.OrdinalIgnoreCase));
}
