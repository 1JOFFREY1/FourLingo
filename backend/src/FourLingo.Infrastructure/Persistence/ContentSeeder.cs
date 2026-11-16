using System.Text.Json;
using FourLingo.Domain.Content;
using Microsoft.EntityFrameworkCore;

namespace FourLingo.Infrastructure.Persistence;

public static class ContentSeeder
{
    private static readonly string[] TranslationAnswers = ["hello", "good morning"];
    private static readonly string[] FillBlankAnswers = ["morning"];
    private static readonly string[] AudioAnswers = ["пока", "до свидания"];

    public static readonly Guid DemoCourseId = Guid.Parse("a1000000-0000-4000-8000-000000000001");

    public static readonly Guid DemoModuleId = Guid.Parse("a1000000-0000-4000-8000-000000000002");

    public static readonly Guid DemoLessonId = Guid.Parse("a1000000-0000-4000-8000-000000000003");

    public static async Task SeedAsync(AppDbContext dbContext, CancellationToken cancellationToken = default)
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

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
