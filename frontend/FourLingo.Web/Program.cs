using FourLingo.Web;
using FourLingo.Web.Auth;
using FourLingo.Web.Services;
using FourLingo.Web.Services.Auth;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

var apiBaseUrl = builder.Configuration["ApiBaseUrl"] ?? builder.HostEnvironment.BaseAddress;
var apiBaseUri = new Uri(apiBaseUrl);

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
builder.Services.AddScoped<AuthStateProvider>();
builder.Services.AddScoped<AuthenticationStateProvider>(services =>
    services.GetRequiredService<AuthStateProvider>());

var host = builder.Build();

using (var startupTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(5)))
{
    await host.Services.GetRequiredService<AuthStateProvider>().InitializeAsync(startupTimeout.Token);
}

await host.RunAsync();
