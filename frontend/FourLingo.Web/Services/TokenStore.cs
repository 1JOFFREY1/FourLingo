namespace FourLingo.Web.Services;

/// <summary>Access-токен живёт только в памяти: в localStorage его не кладём.</summary>
public sealed class TokenStore
{
    private string? _accessToken;

    public string? AccessToken => _accessToken;

    public event Action? Changed;

    public void Set(string? accessToken)
    {
        if (_accessToken == accessToken)
        {
            return;
        }

        _accessToken = accessToken;
        Changed?.Invoke();
    }
}
