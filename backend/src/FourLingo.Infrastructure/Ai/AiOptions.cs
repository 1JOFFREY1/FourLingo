namespace FourLingo.Infrastructure.Ai;

/// <summary>
/// AI provider configuration of <c>docs/API_PERSONALIZATION.md</c> §6.1. The
/// default is the deterministic mock: tests and local runs never need a network
/// or a secret. A deployment opts into a real provider by setting
/// <c>Ai:Provider</c> and its credentials.
/// </summary>
public sealed class AiOptions
{
    public const string SectionName = "Ai";

    /// <summary><c>Mock</c> (default) or <c>OpenRouter</c>.</summary>
    public string Provider { get; set; } = "Mock";

    public OpenAiCompatibleOptions OpenRouter { get; set; } = new();
}

/// <summary>
/// An OpenAI-compatible provider. OpenRouter, Gemini and a local Ollama server
/// all expose the same chat-completions shape, so the endpoint stays a
/// configuration value instead of a vendor-specific SDK. The API key is never
/// stored in the repository.
/// </summary>
public sealed class OpenAiCompatibleOptions
{
    public string BaseUrl { get; set; } = "https://openrouter.ai/api/v1";

    public string Model { get; set; } = "nvidia/nemotron-3.5-lightning:free";

    public string? ApiKey { get; set; }

    /// <summary>
    /// Completion budget. Free OpenRouter models often spend part of it on
    /// reasoning tokens, so a 40-word answer still needs headroom.
    /// </summary>
    public int MaxOutputTokens { get; set; } = 800;

    /// <summary>
    /// Process-wide daily cap for the shared demo key. The free OpenRouter tier
    /// allows far fewer requests than four learners would produce in a day.
    /// </summary>
    public int DailyRequestLimit { get; set; } = 30;

    /// <summary>Provider-side timeout; the API returns <c>ai_unavailable</c> on expiry.</summary>
    public int TimeoutSeconds { get; set; } = 10;
}
