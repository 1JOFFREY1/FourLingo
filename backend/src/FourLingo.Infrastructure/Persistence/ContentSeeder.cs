using System.Text.Json;
using FourLingo.Domain.Content;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FourLingo.Infrastructure.Persistence;

public static partial class ContentSeeder
{
    private static readonly string[] TranslationAnswers = ["hello", "good morning"];
    private static readonly string[] FillBlankAnswers = ["morning"];
    private static readonly string[] AudioAnswers = ["пока", "до свидания"];
    private static readonly string[] NameTranslationAnswers = ["my name is anna", "i am anna", "i'm anna"];
    private static readonly string[] NameFillBlankAnswers = ["name"];
    private static readonly string[] FromTranslationAnswers = ["i am from russia", "i'm from russia"];
    private static readonly string[] FromFillBlankAnswers = ["from"];
    private static readonly string[] BelarusAudioAnswers = ["я из беларуси", "я из белоруссии"];
    private static readonly string[] FineTranslationAnswers = ["i am fine", "i'm fine", "i am ok"];
    private static readonly string[] AreFillBlankAnswers = ["are"];
    private static readonly string[] ThanksTranslationAnswers = ["thank you", "thanks"];
    private static readonly string[] YouFillBlankAnswers = ["you"];
    private static readonly string[] WelcomeAudioAnswers = ["пожалуйста", "не за что"];

    public static readonly Guid DemoCourseId = Guid.Parse("a1000000-0000-4000-8000-000000000001");

    public static readonly Guid DemoModuleId = Guid.Parse("a1000000-0000-4000-8000-000000000002");

    public static readonly Guid DemoLessonId = Guid.Parse("a1000000-0000-4000-8000-000000000003");

    public static readonly Guid IntroductionsModuleId = Guid.Parse("a1000000-0000-4000-8000-000000000005");

    public static readonly Guid DailyModuleId = Guid.Parse("a1000000-0000-4000-8000-000000000006");

    private static readonly Guid IntroductionsTagId = Guid.Parse("a1000000-0000-4000-8000-000000000007");

    private static readonly Guid DailyTagId = Guid.Parse("a1000000-0000-4000-8000-000000000008");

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

        var introductionsTag = new TopicTag
        {
            Id = IntroductionsTagId,
            Code = "introductions",
            Name = "Знакомство"
        };

        var dailyTag = new TopicTag
        {
            Id = DailyTagId,
            Code = "daily",
            Name = "Повседневные фразы"
        };

        var greetingsModule = new Module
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

        var introductionsModule = new Module
        {
            Id = IntroductionsModuleId,
            CourseId = DemoCourseId,
            Title = "Знакомство",
            Description = "Как представиться и спросить имя",
            Order = 2,
            Lessons =
            [
                new Lesson
                {
                    Id = Guid.Parse("a1000000-0000-4000-8000-000000000030"),
                    ModuleId = IntroductionsModuleId,
                    Title = "What's your name?",
                    Order = 1,
                    Theory = "Спросите имя: What's your name? Ответьте: My name is Anna или I'm Anna.",
                    Exercises =
                    [
                        new Exercise
                        {
                            Id = Guid.Parse("a1000000-0000-4000-8000-000000000040"),
                            Order = 1,
                            Type = ExerciseType.Choice,
                            Prompt = "Как спросить имя собеседника?",
                            Options =
                            [
                                new ExerciseOption { Id = Guid.Parse("a1000000-0000-4000-8000-000000000060"), Order = 1, Text = "What's your name?", IsCorrect = true },
                                new ExerciseOption { Id = Guid.Parse("a1000000-0000-4000-8000-000000000061"), Order = 2, Text = "How old are you?", IsCorrect = false }
                            ]
                        },
                        new Exercise
                        {
                            Id = Guid.Parse("a1000000-0000-4000-8000-000000000041"),
                            Order = 2,
                            Type = ExerciseType.Translation,
                            Prompt = "Переведите: Меня зовут Анна",
                            AnswerKeyJson = JsonSerializer.Serialize(NameTranslationAnswers)
                        },
                        new Exercise
                        {
                            Id = Guid.Parse("a1000000-0000-4000-8000-000000000042"),
                            Order = 3,
                            Type = ExerciseType.FillBlank,
                            Prompt = "Заполните пропуск: My ___ is Anna.",
                            AnswerKeyJson = JsonSerializer.Serialize(NameFillBlankAnswers)
                        },
                        new Exercise
                        {
                            Id = Guid.Parse("a1000000-0000-4000-8000-000000000043"),
                            Order = 4,
                            Type = ExerciseType.Matching,
                            Prompt = "Сопоставьте вопрос и перевод",
                            AnswerKeyJson = JsonSerializer.Serialize(new Dictionary<string, string>
                            {
                                ["my name is"] = "меня зовут",
                                ["what is your name"] = "как тебя зовут"
                            })
                        }
                    ]
                },
                new Lesson
                {
                    Id = Guid.Parse("a1000000-0000-4000-8000-000000000031"),
                    ModuleId = IntroductionsModuleId,
                    Title = "Where are you from?",
                    Order = 2,
                    Theory = "Where are you from? — Откуда вы? Ответ: I am from Russia.",
                    Exercises =
                    [
                        new Exercise
                        {
                            Id = Guid.Parse("a1000000-0000-4000-8000-000000000044"),
                            Order = 1,
                            Type = ExerciseType.Choice,
                            Prompt = "Как спросить, откуда человек?",
                            Options =
                            [
                                new ExerciseOption { Id = Guid.Parse("a1000000-0000-4000-8000-000000000062"), Order = 1, Text = "Where are you from?", IsCorrect = true },
                                new ExerciseOption { Id = Guid.Parse("a1000000-0000-4000-8000-000000000063"), Order = 2, Text = "How are you?", IsCorrect = false }
                            ]
                        },
                        new Exercise
                        {
                            Id = Guid.Parse("a1000000-0000-4000-8000-000000000045"),
                            Order = 2,
                            Type = ExerciseType.Translation,
                            Prompt = "Переведите: Я из России",
                            AnswerKeyJson = JsonSerializer.Serialize(FromTranslationAnswers)
                        },
                        new Exercise
                        {
                            Id = Guid.Parse("a1000000-0000-4000-8000-000000000046"),
                            Order = 3,
                            Type = ExerciseType.FillBlank,
                            Prompt = "Заполните пропуск: I am ___ Russia.",
                            AnswerKeyJson = JsonSerializer.Serialize(FromFillBlankAnswers)
                        },
                        new Exercise
                        {
                            Id = Guid.Parse("a1000000-0000-4000-8000-000000000047"),
                            Order = 4,
                            Type = ExerciseType.AudioStub,
                            Prompt = "Что значит фраза 'I am from Belarus'?",
                            AnswerKeyJson = JsonSerializer.Serialize(BelarusAudioAnswers)
                        }
                    ]
                }
            ]
        };

        var dailyModule = new Module
        {
            Id = DailyModuleId,
            CourseId = DemoCourseId,
            Title = "Повседневные фразы",
            Description = "Как поддерживать короткий разговор",
            Order = 3,
            Lessons =
            [
                new Lesson
                {
                    Id = Guid.Parse("a1000000-0000-4000-8000-000000000032"),
                    ModuleId = DailyModuleId,
                    Title = "How are you?",
                    Order = 1,
                    Theory = "How are you? — Как дела? Ответ: I'm fine, thanks.",
                    Exercises =
                    [
                        new Exercise
                        {
                            Id = Guid.Parse("a1000000-0000-4000-8000-000000000048"),
                            Order = 1,
                            Type = ExerciseType.Choice,
                            Prompt = "Что ответить на 'How are you?'",
                            Options =
                            [
                                new ExerciseOption { Id = Guid.Parse("a1000000-0000-4000-8000-000000000064"), Order = 1, Text = "I'm fine, thanks", IsCorrect = true },
                                new ExerciseOption { Id = Guid.Parse("a1000000-0000-4000-8000-000000000065"), Order = 2, Text = "My name is Anna", IsCorrect = false }
                            ]
                        },
                        new Exercise
                        {
                            Id = Guid.Parse("a1000000-0000-4000-8000-000000000049"),
                            Order = 2,
                            Type = ExerciseType.Matching,
                            Prompt = "Сопоставьте фразы и перевод",
                            AnswerKeyJson = JsonSerializer.Serialize(new Dictionary<string, string>
                            {
                                ["how are you"] = "как дела",
                                ["i am fine"] = "у меня всё хорошо"
                            })
                        },
                        new Exercise
                        {
                            Id = Guid.Parse("a1000000-0000-4000-8000-000000000050"),
                            Order = 3,
                            Type = ExerciseType.Translation,
                            Prompt = "Переведите: У меня всё хорошо",
                            AnswerKeyJson = JsonSerializer.Serialize(FineTranslationAnswers)
                        },
                        new Exercise
                        {
                            Id = Guid.Parse("a1000000-0000-4000-8000-000000000051"),
                            Order = 4,
                            Type = ExerciseType.FillBlank,
                            Prompt = "Заполните пропуск: How ___ you?",
                            AnswerKeyJson = JsonSerializer.Serialize(AreFillBlankAnswers)
                        }
                    ]
                },
                new Lesson
                {
                    Id = Guid.Parse("a1000000-0000-4000-8000-000000000033"),
                    ModuleId = DailyModuleId,
                    Title = "Please and thank you",
                    Order = 2,
                    Theory = "Please — пожалуйста (просьба), thank you — спасибо, you're welcome — не за что.",
                    Exercises =
                    [
                        new Exercise
                        {
                            Id = Guid.Parse("a1000000-0000-4000-8000-000000000052"),
                            Order = 1,
                            Type = ExerciseType.Choice,
                            Prompt = "Как вежливо попросить?",
                            Options =
                            [
                                new ExerciseOption { Id = Guid.Parse("a1000000-0000-4000-8000-000000000066"), Order = 1, Text = "Please", IsCorrect = true },
                                new ExerciseOption { Id = Guid.Parse("a1000000-0000-4000-8000-000000000067"), Order = 2, Text = "Sorry", IsCorrect = false }
                            ]
                        },
                        new Exercise
                        {
                            Id = Guid.Parse("a1000000-0000-4000-8000-000000000053"),
                            Order = 2,
                            Type = ExerciseType.Translation,
                            Prompt = "Переведите: Спасибо",
                            AnswerKeyJson = JsonSerializer.Serialize(ThanksTranslationAnswers)
                        },
                        new Exercise
                        {
                            Id = Guid.Parse("a1000000-0000-4000-8000-000000000054"),
                            Order = 3,
                            Type = ExerciseType.FillBlank,
                            Prompt = "Заполните пропуск: Thank ___!",
                            AnswerKeyJson = JsonSerializer.Serialize(YouFillBlankAnswers)
                        },
                        new Exercise
                        {
                            Id = Guid.Parse("a1000000-0000-4000-8000-000000000055"),
                            Order = 4,
                            Type = ExerciseType.AudioStub,
                            Prompt = "Что значит 'You're welcome'?",
                            AnswerKeyJson = JsonSerializer.Serialize(WelcomeAudioAnswers)
                        }
                    ]
                }
            ]
        };

        TagExercises(greetingsModule.Lessons.Single().Exercises, greetingsTag.Id);
        TagExercises(introductionsModule.Lessons.SelectMany(lesson => lesson.Exercises), introductionsTag.Id);
        TagExercises(dailyModule.Lessons.SelectMany(lesson => lesson.Exercises), dailyTag.Id);

        dbContext.TopicTags.AddRange(greetingsTag, introductionsTag, dailyTag);
        dbContext.Modules.AddRange(greetingsModule, introductionsModule, dailyModule);
        dbContext.Courses.Add(new Course
        {
            Id = DemoCourseId,
            Title = "Английский A1",
            Description = "Базовый курс английского языка для начинающих.",
            Level = 1,
            IsPublished = true,
            Modules = [greetingsModule, introductionsModule, dailyModule]
        });

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
            when (SqliteUniqueViolation.IsUniqueViolation(exception))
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

    private static void TagExercises(IEnumerable<Exercise> exercises, Guid tagId)
    {
        foreach (var exercise in exercises)
        {
            exercise.Tags.Add(new ExerciseTag { ExerciseId = exercise.Id, TopicTagId = tagId });
        }
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Content seed skipped: another instance seeded the demo course first.")]
    private static partial void LogSeedSkipped(ILogger logger);
}
