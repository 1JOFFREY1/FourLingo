using Microsoft.AspNetCore.Components.WebAssembly.Http;

namespace FourLingo.Web.Services;

/// <summary>Refresh-токен приходит только в HttpOnly cookie, поэтому каждый запрос идёт с credentials.</summary>
public sealed class CredentialsHandler : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        request.SetBrowserRequestCredentials(BrowserRequestCredentials.Include);
        return base.SendAsync(request, cancellationToken);
    }
}
