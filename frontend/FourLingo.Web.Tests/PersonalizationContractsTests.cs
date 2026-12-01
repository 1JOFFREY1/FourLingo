using System.Text.Json;
using FourLingo.Web.Services.Personalization;
using Xunit;

namespace FourLingo.Web.Tests;

public sealed class PersonalizationContractsTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    [Fact]
    public void SrsDue_DeserializesDocumentedPayload()
    {
        const string json = """
            {
              "dueCount": 7,
              "items": [
                {
                  "id": "0b6f5c1e-9a1e-4c47-9a5b-2f0e2a7c1d11",
                  "tagCode": "greetings",
                  "tagName": "Приветствия",
                  "prompt": "Как поздороваться утром?",
                  "answer": "Good morning",
                  "ease": 2.5,
                  "intervalDays": 1,
                  "repetitions": 0,
                  "nextReviewAtUtc": "2026-11-26T08:00:00Z",
                  "lastReviewedAtUtc": null
                }
              ]
            }
            """;

        var response = JsonSerializer.Deserialize<SrsDueResponse>(json, Web);

        Assert.NotNull(response);
        Assert.Equal(7, response.DueCount);

        var card = Assert.Single(response.Items);
        Assert.Equal(Guid.Parse("0b6f5c1e-9a1e-4c47-9a5b-2f0e2a7c1d11"), card.Id);
        Assert.Equal("greetings", card.TagCode);
        Assert.Equal("Приветствия", card.TagName);
        Assert.Equal("Как поздороваться утром?", card.Prompt);
        Assert.Equal("Good morning", card.Answer);
        Assert.Equal(2.5, card.Ease);
        Assert.Null(card.LastReviewedAtUtc);
    }

    [Fact]
    public void Recommendations_DeserializesDocumentedPayloadWithMessage()
    {
        const string json = """
            {
              "items": [],
              "message": "Пройдите уроки — здесь появятся рекомендации"
            }
            """;

        var response = JsonSerializer.Deserialize<RecommendationsResponse>(json, Web);

        Assert.NotNull(response);
        Assert.Empty(response.Items);
        Assert.Equal("Пройдите уроки — здесь появятся рекомендации", response.Message);
    }

    [Fact]
    public void Recommendations_DeserializesNullableSuggestedContent()
    {
        const string json = """
            {
              "items": [
                {
                  "tagCode": "polite_forms",
                  "tagName": "Вежливые формы",
                  "accuracyPercent": 50,
                  "answeredCount": 6,
                  "reason": "Точность 50% по теме «Вежливые формы» — ниже порога 60%",
                  "suggestedLessonId": "5f0c2f8e-1c1a-4a5e-9d0e-7b3a2c4d5e6f",
                  "suggestedExerciseId": null
                }
              ]
            }
            """;

        var response = JsonSerializer.Deserialize<RecommendationsResponse>(json, Web);

        Assert.NotNull(response);
        Assert.Null(response.Message);

        var item = Assert.Single(response.Items);
        Assert.Equal("polite_forms", item.TagCode);
        Assert.Equal(Guid.Parse("5f0c2f8e-1c1a-4a5e-9d0e-7b3a2c4d5e6f"), item.SuggestedLessonId);
        Assert.Null(item.SuggestedExerciseId);
    }

    [Fact]
    public void SrsReviewRequest_SerializesGradeField()
    {
        var json = JsonSerializer.Serialize(new SrsReviewRequest("good"), Web);

        Assert.Equal("""{"grade":"good"}""", json);
    }
}
