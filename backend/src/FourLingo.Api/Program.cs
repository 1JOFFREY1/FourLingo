using FourLingo.Api.Authorization;
using FourLingo.Api.Errors;
using FourLingo.Api.Filters;
using FourLingo.Api.RateLimiting;
using FourLingo.Application;
using FourLingo.Infrastructure;
using FourLingo.Infrastructure.Identity;
using FourLingo.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration, builder.Environment);
builder.Services.AddAuthRateLimiting(builder.Configuration);

builder.Services.AddControllers();
builder.Services.AddSingleton<IAuthorizationMiddlewareResultHandler, AdminAuthorizationResultHandler>();
builder.Services.AddProblemDetails(options =>
{
    options.CustomizeProblemDetails = context =>
        context.ProblemDetails.Extensions["traceId"] =
            context.HttpContext.TraceIdentifier;
});
builder.Services.Configure<ApiBehaviorOptions>(options =>
{
    options.InvalidModelStateResponseFactory = context =>
    {
        var errors = context.ModelState
            .Where(entry => entry.Value?.Errors.Count > 0)
            .ToDictionary(
                entry => entry.Key,
                entry => entry.Value!.Errors
                    .Select(error => string.IsNullOrWhiteSpace(error.ErrorMessage)
                        ? "Некорректное значение."
                        : error.ErrorMessage)
                    .ToArray());

        return ApiProblemDetailsFactory.Validation(context.HttpContext, errors);
    };
});
builder.Services.AddScoped(typeof(ValidationFilter<>));
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddHealthChecks();

var allowedOrigins = builder.Configuration
    .GetSection("Cors:AllowedOrigins")
    .Get<string[]>()?
    .Where(origin => !string.IsNullOrWhiteSpace(origin))
    .Select(origin => origin.Trim())
    .ToArray() ?? [];

// Outside Development the allow-list is the only source of origins (the
// localhost rule below is Development-only), so an empty list would leave the
// frontend without CORS headers while the API looks healthy. That is slow to
// diagnose, so the host refuses to start — the same fail-fast as Jwt:SigningKey.
if (!builder.Environment.IsDevelopment() && allowedOrigins.Length == 0)
{
    throw new InvalidOperationException(
        "Cors:AllowedOrigins must contain at least one origin outside Development. " +
        "Set Cors__AllowedOrigins__0 (and __1, __2, ... for more).");
}

builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
    {
        if (builder.Environment.IsDevelopment())
        {
            policy
                .SetIsOriginAllowed(origin =>
                    Uri.TryCreate(origin, UriKind.Absolute, out var uri) &&
                    uri.Host == "localhost")
                .AllowAnyHeader()
                .AllowAnyMethod()
                .AllowCredentials();
        }
        else
        {
            policy
                .WithOrigins(allowedOrigins)
                .AllowAnyHeader()
                .AllowAnyMethod()
                .AllowCredentials();
        }
    });
});

var app = builder.Build();

// Swagger is on in Development and can be switched on for a demo deployment
// with Swagger__Enabled=true. It stays off by default, so a real production
// instance does not expose the API explorer unless asked to.
if (app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("Swagger:Enabled"))
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.Migrate();
}

// WAL is a property of the database file, not of the migration step, so it is
// applied on every start — including deployments that migrate separately and
// keep MigrateOnStartup off. Running it after the optional migration also
// guarantees the file exists.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.ExecuteSqlRaw("PRAGMA journal_mode=WAL;");
}

// Seeding is independent of migrations: a deployment may apply migrations
// separately and still rely on startup seeding for roles and demo content.
// Both seeders are idempotent, so repeated starts are safe.
if (app.Configuration.GetValue<bool>("Database:SeedOnStartup"))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await RoleSeeder.SeedAsync(scope.ServiceProvider);
    await ContentSeeder.SeedAsync(db, app.Logger);
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseRouting();
app.UseCors("Frontend");
app.UseMiddleware<AuthRateLimitKeyMiddleware>();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health");

app.Run();

public partial class Program;
