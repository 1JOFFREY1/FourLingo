using FourLingo.Web;
using FourLingo.Web.Services;
using FourLingo.Web.Services.Auth;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// ApiBaseUrl is either absolute (separate API host) or relative to the site
// (the bundled nginx reverse proxy). A relative value keeps the deployment
// same-origin, so no CORS preflight and no cross-site cookie handling is
// involved.
var hostBaseAddress = builder.HostEnvironment.BaseAddress;
var apiBaseUrl = builder.Configuration["ApiBaseUrl"];
var apiBaseUri = string.IsNullOrWhiteSpace(apiBaseUrl)
    ? new Uri(hostBaseAddress)
    : new Uri(new Uri(hostBaseAddress), apiBaseUrl);

builder.Services.AddSingleton<TokenStore>();
builder.Services.AddTransient<CredentialsHandler>();

builder.Services.AddHttpClient<IAuthApiClient, AuthApiClient>(client =>
{
    client.BaseAddress = apiBaseUri;
}).AddHttpMessageHandler<CredentialsHandler>();

builder.Services.AddHttpClient<IApiClient, ApiClient>(client =>
{
    client.BaseAddress = apiBaseUri;
}).AddHttpMessageHandler<CredentialsHandler>();

builder.Services.AddAuthorizationCore();
builder.Services.AddSingleton<AuthStateProvider>();
builder.Services.AddSingleton<AuthenticationStateProvider>(services =>
    services.GetRequiredService<AuthStateProvider>());

var host = builder.Build();

await host.RunAsync();
