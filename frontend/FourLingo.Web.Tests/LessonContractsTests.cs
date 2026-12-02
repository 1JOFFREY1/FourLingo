using System.Text.Json;
using System.Text.Json.Serialization;
using FourLingo.UI.Models;
using FourLingo.Web.Services.Content;
using Xunit;

namespace FourLingo.Web.Tests;

public sealed class LessonContractsTests
{
    // Те же опции, что у ApiClient: camelCase и snake_case для перечислений.
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower) }
    };

    [Fact]
    public void Lesson_DeserializesDocumentedPayloadAndSnakeCaseTypes()
    {
        const string json = """
            {
              "id": "1c2d3e4f-5a60-4718-9b2c-3d4e5f6a7b80",
              "moduleId": "9b2c3d4e-5f60-4718-9a1b-2c3d4e5f6a70",
              "courseId": "6d1f1a1e-0a8e-4a67-9f2e-5b1c0d7a2f10",
              "title": "Hello",
              "order": 1,
              "theory": "Фраза Hello используется при приветствии...",
              "exerciseCount": 4,
              "exercises": [
                {
                  "id": "3e4f5a6b-7c80-491a-9d4e-5f6a7b8c9d01",
                  "order": 1,
                  "type": "choice",
                  "prompt": "Как поздороваться утром?",
                  "tags": ["greetings"],
                  "options": [
                    { "id": "4f5a6b7c-8d90-4a1b-9e5f-6a7b8c9d0e12", "text": "Good morning" },
                    { "id": "5a6b7c8d-9e01-4b2c-8f6a-7b8c9d0e1f23", "text": "Good night" }
                  ]
                },
                {
                  "id": "6b7c8d9e-0f12-4c3d-9a7b-8c9d0e1f2a34",
                  "order": 2,
                  "type": "translation",
                  "prompt": "Переведите: Здравствуйте",
                  "tags": ["greetings", "polite_forms"],
                  "options": []
                },
                {
                  "id": "7c8d9e0f-1a23-4d4e-8b8c-9d0e1f2a3b45",
                  "order": 3,
                  "type": "matching",
                  "prompt": "Сопоставьте фразы и перевод",
                  "tags": ["greetings"],
                  "pairs": [
                    { "left": "Hello", "right": "Привет" },
                    { "left": "Goodbye", "right": "Пока" }
                  ],
                  "options": []
                },
                {
                  "id": "8d9e0f1a-2b34-4e5f-9c9d-0e1f2a3b4c56",
                  "order": 4,
                  "type": "fill_blank",
                  "prompt": "Good ___!",
                  "tags": ["greetings"],
                  "options": [{ "id": "9e0f1a2b-3c45-4f6a-8d0e-1f2a3b4c5d67", "text": "morning" }]
                }
              ]
            }
            """;

        var lesson = JsonSerializer.Deserialize<LessonDetail>(json, Web);

        Assert.NotNull(lesson);
        Assert.Equal("Фраза Hello используется при приветствии...", lesson.Theory);
        Assert.Equal(4, lesson.Exercises.Count);

        // Типы приходят в snake_case: fill_blank должен превратиться в FillBlank.
        Assert.Equal(ExerciseType.Choice, lesson.Exercises[0].Type);
        Assert.Equal(ExerciseType.Translation, lesson.Exercises[1].Type);
        Assert.Equal(ExerciseType.Matching, lesson.Exercises[2].Type);
        Assert.Equal(ExerciseType.FillBlank, lesson.Exercises[3].Type);

        var matching = lesson.Exercises[2];
        Assert.Equal("Hello", matching.Pairs![0].Left);
        Assert.Equal("Привет", matching.Pairs[0].Right);
        Assert.Equal("Goodbye", matching.Pairs[1].Left);
        Assert.Equal("Пока", matching.Pairs[1].Right);

        // Модель компонентов: варианты и пары доходят без потерь.
        var model = matching.ToUiModel();
        Assert.Equal("Сопоставьте фразы и перевод", model.Prompt);
        Assert.Equal(2, model.Pairs.Count);
        Assert.Empty(model.Options);
    }

    [Fact]
    public void StartAttempt_DeserializesDocumentedPayload()
    {
        const string json = """
            {
              "attemptId": "8d9e0f1a-2b34-4e5f-9c9d-0e1f2a3b4c56",
              "lessonId": "1c2d3e4f-5a60-4718-9b2c-3d4e5f6a7b80",
              "startedAt": "2026-11-16T09:15:00Z",
              "exerciseCount": 3
            }
            """;

        var response = JsonSerializer.Deserialize<StartAttemptResponse>(json, Web);

        Assert.NotNull(response);
        Assert.Equal(Guid.Parse("8d9e0f1a-2b34-4e5f-9c9d-0e1f2a3b4c56"), response.AttemptId);
        Assert.Equal(3, response.ExerciseCount);

        // Снимок порядка есть не во всех версиях ответа — отсутствие не ломает плеер.
        Assert.Null(response.ExerciseIds);
    }

    [Fact]
    public void SubmitAnswer_DeserializesDocumentedPayload()
    {
        const string json = """
            {
              "exerciseId": "3e4f5a6b-7c80-491a-9d4e-5f6a7b8c9d01",
              "isCorrect": true,
              "answeredCount": 1,
              "exerciseCount": 3
            }
            """;

        var response = JsonSerializer.Deserialize<SubmitAnswerResponse>(json, Web);

        Assert.NotNull(response);
        Assert.True(response.IsCorrect);
        Assert.Equal(1, response.AnsweredCount);
        Assert.Equal(3, response.ExerciseCount);
    }

    [Fact]
    public void Complete_DeserializesDocumentedPayload()
    {
        const string json = """
            {
              "attemptId": "8d9e0f1a-2b34-4e5f-9c9d-0e1f2a3b4c56",
              "lessonId": "1c2d3e4f-5a60-4718-9b2c-3d4e5f6a7b80",
              "completedAt": "2026-11-16T09:18:42Z",
              "correctCount": 2,
              "exerciseCount": 3,
              "score": 67,
              "passed": true,
              "exercises": [
                { "exerciseId": "3e4f5a6b-7c80-491a-9d4e-5f6a7b8c9d01", "isCorrect": true, "answered": true },
                { "exerciseId": "6b7c8d9e-0f12-4c3d-9a7b-8c9d0e1f2a34", "isCorrect": false, "answered": true },
                { "exerciseId": "7c8d9e0f-1a23-4d4e-8b8c-9d0e1f2a3b45", "isCorrect": false, "answered": false }
              ]
            }
            """;

        var result = JsonSerializer.Deserialize<AttemptResult>(json, Web);

        Assert.NotNull(result);
        Assert.Equal(67, result.Score);
        Assert.True(result.Passed);
        Assert.Equal(3, result.Exercises.Count);

        var skipped = result.Exercises[2];
        Assert.False(skipped.Answered);
        Assert.False(skipped.IsCorrect);
    }

    [Fact]
    public void Answer_PostsOnlyTheFieldOfItsExerciseType()
    {
        var exerciseId = Guid.Parse("3e4f5a6b-7c80-491a-9d4e-5f6a7b8c9d01");
        var optionId = Guid.Parse("4f5a6b7c-8d90-4a1b-9e5f-6a7b8c9d0e12");

        var choice = JsonSerializer.Serialize(
            new SubmitAnswerRequest(exerciseId, new AnswerPayload(optionId)),
            Web);

        Assert.Equal(
            "{\"exerciseId\":\"" + exerciseId + "\",\"answer\":{\"optionId\":\"" + optionId + "\",\"text\":null,\"pairs\":null}}",
            choice);

        var translation = JsonSerializer.Serialize(
            new SubmitAnswerRequest(exerciseId, new AnswerPayload(Text: "Здравствуйте")),
            Web);

        Assert.DoesNotContain("\"optionId\":\"", translation);

        var matching = JsonSerializer.Serialize(
            new SubmitAnswerRequest(
                exerciseId,
                new AnswerPayload(Pairs: [new AnswerPair("Hello", "Привет")])),
            Web);

        Assert.Contains("\"pairs\":[{\"left\":\"Hello\",\"right\":", matching);

        // Обратное чтение подтверждает, что сервер получит ровно те поля, которые мы отправили.
        var restored = JsonSerializer.Deserialize<SubmitAnswerRequest>(matching, Web)!;
        Assert.Null(restored.Answer.OptionId);
        Assert.Null(restored.Answer.Text);
        var pairs = restored.Answer.Pairs!;
        Assert.Equal("Hello", Assert.Single(pairs).Left);
        Assert.Equal("Привет", pairs[0].Right);
    }
}
