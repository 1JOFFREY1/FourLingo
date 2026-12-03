using System.Net;
using Bunit;
using FourLingo.Web.Pages;
using FourLingo.Web.Services;
using FourLingo.Web.Services.Personalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FourLingo.Web.Tests;

public sealed class ChatTests : BunitContext
{
    private static readonly IReadOnlyDictionary<string, string[]> NoErrors = new Dictionary<string, string[]>();

    private readonly FakeApiClient _api = new();

    public ChatTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton<IApiClient>(_api);
    }

    private static ConversationCreatedResponse CreatedConversation(
        Guid? id = null,
        string scenario = "cafe",
        string title = "В кафе",
        int remaining = 50,
        string greeting = "Good afternoon! What can I get you?")
    {
        var conversationId = id ?? Guid.NewGuid();
        return new ConversationCreatedResponse(
            conversationId,
            scenario,
            title,
            DateTimeOffset.UtcNow,
            50,
            remaining,
            [
                new ConversationMessageDto(
                    Guid.NewGuid(),
                    1,
                    "assistant",
                    greeting,
                    DateTimeOffset.UtcNow)
            ]);
    }

    [Fact]
    public void Chat_HasAuthorizeAttribute()
    {
        Assert.NotNull(Attribute.GetCustomAttribute(typeof(Chat), typeof(AuthorizeAttribute)));
    }

    [Fact]
    public void Chat_SelectScenario_CreatesSessionAndShowsGreeting()
    {
        var conversationId = Guid.NewGuid();
        _api.PostJsonHandler = (url, body) =>
        {
            Assert.Equal("api/v1/conversations", url);
            var req = Assert.IsType<CreateConversationRequest>(body);
            Assert.Equal("cafe", req.Scenario);
            return Task.FromResult<object?>(CreatedConversation(conversationId, "cafe", "В кафе", 50));
        };

        var page = Render<Chat>();

        page.FindAll("button").First(b => b.TextContent.Contains("В кафе")).Click();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Good afternoon! What can I get you?", page.Markup);
            Assert.Contains("Осталось 50 из 50", page.Markup);
        });

        var nav = Services.GetRequiredService<NavigationManager>();
        Assert.EndsWith($"/chat/{conversationId}", nav.Uri, StringComparison.Ordinal);
    }

    [Fact]
    public void Chat_SendMessage_AppendsMessagesInSequenceAndUpdatesQuota()
    {
        var conversationId = Guid.NewGuid();
        _api.PostJsonHandler = (url, body) =>
        {
            if (url == "api/v1/conversations")
            {
                return Task.FromResult<object?>(CreatedConversation(conversationId));
            }

            Assert.Equal($"api/v1/conversations/{conversationId}/messages", url);
            var msgReq = Assert.IsType<SendConversationMessageRequest>(body);
            Assert.Equal("A coffee, please.", msgReq.Text);

            return Task.FromResult<object?>(new MessageExchangeResponse(
                new ConversationMessageDto(Guid.NewGuid(), 2, "user", "A coffee, please.", DateTimeOffset.UtcNow),
                new ConversationMessageDto(Guid.NewGuid(), 3, "assistant", "Sure! Would you like milk or sugar?", DateTimeOffset.UtcNow),
                MessagesRemainingToday: 49,
                LimitReached: false));
        };

        var page = Render<Chat>();
        page.FindAll("button").First(b => b.TextContent.Contains("В кафе")).Click();
        page.WaitForAssertion(() => Assert.NotNull(page.Find("#chat-message-input")));

        page.Find("#chat-message-input").Input("  A coffee, please.  ");
        page.Find("form").Submit();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("A coffee, please.", page.Markup);
            Assert.Contains("Sure! Would you like milk or sugar?", page.Markup);
            Assert.Contains("Осталось 49 из 50", page.Markup);

            var sequences = page.FindAll("[data-sequence]")
                .Select(el => el.GetAttribute("data-sequence"))
                .ToArray();
            Assert.Equal(3, sequences.Length); Assert.Equal("1", sequences[0]); Assert.Equal("2", sequences[1]); Assert.Equal("3", sequences[2]);
        });
    }

    [Fact]
    public void Chat_EmptyInput_DoesNotCallApiAndShowsValidationError()
    {
        var conversationId = Guid.NewGuid();
        _api.PostJsonHandler = (url, _) =>
            url == "api/v1/conversations"
                ? Task.FromResult<object?>(CreatedConversation(conversationId))
                : throw new InvalidOperationException("Неожиданный вызов API при пустом вводе");

        var page = Render<Chat>();
        page.FindAll("button").First(b => b.TextContent.Contains("В кафе")).Click();
        page.WaitForAssertion(() => Assert.NotNull(page.Find("#chat-message-input")));

        page.Find("#chat-message-input").Input("    ");
        page.Find("#chat-message-input").KeyDown(new KeyboardEventArgs { Key = "Enter", ShiftKey = false });

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Введите текст сообщения перед отправкой.", page.Markup);
            Assert.Single(_api.PostedUrls);
        });
    }

    [Fact]
    public void Chat_ShiftEnter_DoesNotSubmitMessage()
    {
        var conversationId = Guid.NewGuid();
        _api.PostJsonHandler = (url, _) =>
            url == "api/v1/conversations"
                ? Task.FromResult<object?>(CreatedConversation(conversationId))
                : throw new InvalidOperationException("Shift+Enter не должен отправлять сообщение");

        var page = Render<Chat>();
        page.FindAll("button").First(b => b.TextContent.Contains("В кафе")).Click();
        page.WaitForAssertion(() => Assert.NotNull(page.Find("#chat-message-input")));

        page.Find("#chat-message-input").Input("Hello");
        page.Find("#chat-message-input").KeyDown(new KeyboardEventArgs { Key = "Enter", ShiftKey = true });

        Assert.Single(_api.PostedUrls);
    }

    [Fact]
    public void Chat_WhenLimitReachedInResponse_DisablesInputAndShowsBanner()
    {
        var conversationId = Guid.NewGuid();
        _api.PostJsonHandler = (url, _) =>
        {
            if (url == "api/v1/conversations")
            {
                return Task.FromResult<object?>(CreatedConversation(conversationId, remaining: 1));
            }

            return Task.FromResult<object?>(new MessageExchangeResponse(
                new ConversationMessageDto(Guid.NewGuid(), 2, "user", "Last message", DateTimeOffset.UtcNow),
                new ConversationMessageDto(Guid.NewGuid(), 3, "assistant", "See you tomorrow!", DateTimeOffset.UtcNow),
                MessagesRemainingToday: 0,
                LimitReached: true));
        };

        var page = Render<Chat>();
        page.FindAll("button").First(b => b.TextContent.Contains("В кафе")).Click();
        page.WaitForAssertion(() => Assert.NotNull(page.Find("#chat-message-input")));

        page.Find("#chat-message-input").Input("Last message");
        page.Find("form").Submit();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Осталось 0 из 50", page.Markup);
            Assert.Contains("Дневной лимит сообщений исчерпан", page.Markup);
            Assert.True(page.Find("#chat-message-input").HasAttribute("disabled"));
        });
    }

    [Fact]
    public void Chat_On429_UsesApiExceptionExtensionsRateLimitMessageAndDisablesInput()
    {
        var conversationId = Guid.NewGuid();
        var rateLimitException = new ApiException(
            "Дневной лимит сообщений исчерпан: 50 из 50",
            HttpStatusCode.TooManyRequests,
            NoErrors,
            code: "conversation_limit_reached",
            retryAfter: TimeSpan.FromSeconds(120));

        _api.PostJsonHandler = (url, _) =>
            url == "api/v1/conversations"
                ? Task.FromResult<object?>(CreatedConversation(conversationId, remaining: 1))
                : Task.FromException<object?>(rateLimitException);

        var page = Render<Chat>();
        page.FindAll("button").First(b => b.TextContent.Contains("В кафе")).Click();
        page.WaitForAssertion(() => Assert.NotNull(page.Find("#chat-message-input")));

        page.Find("#chat-message-input").Input("One more");
        page.Find("form").Submit();

        page.WaitForAssertion(() =>
        {
            Assert.Contains(rateLimitException.ToRateLimitMessage(), page.Markup);
            Assert.True(page.Find("#chat-message-input").HasAttribute("disabled"));
        });
    }

    [Fact]
    public void Chat_On503_ShowsUnavailableErrorAndAllowsRetry()
    {
        var conversationId = Guid.NewGuid();
        var attempts = 0;

        _api.PostJsonHandler = (url, _) =>
        {
            if (url == "api/v1/conversations")
            {
                return Task.FromResult<object?>(CreatedConversation(conversationId));
            }

            attempts++;
            return attempts == 1
                ? Task.FromException<object?>(new ApiException(
                    "ИИ недоступен",
                    HttpStatusCode.ServiceUnavailable,
                    NoErrors,
                    code: "ai_unavailable"))
                : Task.FromResult<object?>(new MessageExchangeResponse(
                    new ConversationMessageDto(Guid.NewGuid(), 2, "user", "Hi", DateTimeOffset.UtcNow),
                    new ConversationMessageDto(Guid.NewGuid(), 3, "assistant", "Hello!", DateTimeOffset.UtcNow),
                    49,
                    false));
        };

        var page = Render<Chat>();
        page.FindAll("button").First(b => b.TextContent.Contains("В кафе")).Click();
        page.WaitForAssertion(() => Assert.NotNull(page.Find("#chat-message-input")));

        page.Find("#chat-message-input").Input("Hi");
        page.Find("form").Submit();

        page.WaitForAssertion(() => Assert.Contains("ИИ-собеседник временно недоступен", page.Markup));

        page.Find("form").Submit();
        page.WaitForAssertion(() => Assert.Contains("Hello!", page.Markup));
    }

    [Fact]
    public void Chat_RestoresHistoryFromRouteOrStorage_AndHandles404()
    {
        var missingId = Guid.NewGuid();
        _api.GetJsonAsyncHandler = url =>
        {
            Assert.Equal($"api/v1/conversations/{missingId}", url);
            return Task.FromException<object?>(new ApiException(
                "Не найдено",
                HttpStatusCode.NotFound,
                NoErrors,
                code: "conversation_not_found"));
        };

        var page = Render<Chat>(p => p.Add(c => c.RouteConversationId, missingId));

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Предыдущая сессия не найдена", page.Markup);
            Assert.NotNull(page.FindAll("button").FirstOrDefault(b => b.TextContent.Contains("Начать новый диалог")));
        });

        page.FindAll("button").First(b => b.TextContent.Contains("Начать новый диалог")).Click();
        page.WaitForAssertion(() => Assert.Contains("Выберите сценарий диалога", page.Markup));
    }

    [Fact]
    public void Chat_RestoresExistingConversationHistory()
    {
        var existingId = Guid.NewGuid();
        _api.GetJsonAsyncHandler = _ => Task.FromResult<object?>(new ConversationHistoryResponse(
            existingId,
            "airport",
            "В аэропорту",
            DateTimeOffset.UtcNow,
            50,
            48,
            [
                new ConversationMessageDto(Guid.NewGuid(), 1, "assistant", "Hello! May I see your passport, please?", DateTimeOffset.UtcNow),
                new ConversationMessageDto(Guid.NewGuid(), 2, "user", "Here it is.", DateTimeOffset.UtcNow),
                new ConversationMessageDto(Guid.NewGuid(), 3, "assistant", "Thank you. Where are you flying today?", DateTimeOffset.UtcNow)
            ]));

        var page = Render<Chat>(p => p.Add(c => c.RouteConversationId, existingId));

        page.WaitForAssertion(() =>
        {
            Assert.Contains("В аэропорту", page.Markup);
            Assert.Contains("Here it is.", page.Markup);
            Assert.Contains("Thank you. Where are you flying today?", page.Markup);
            Assert.Contains("Осталось 48 из 50", page.Markup);
        });
    }
}


