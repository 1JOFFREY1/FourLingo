using System.ClientModel;
using System.Text;
using FourLingo.Application.Abstractions;
using FourLingo.Application.Admin;
using FourLingo.Application.Ai;
using FourLingo.Application.Auth;
using FourLingo.Application.Content;
using FourLingo.Application.Placement;
using FourLingo.Application.Progress;
using FourLingo.Application.Recommendations;
using FourLingo.Application.Srs;
using FourLingo.Application.Users;
using FourLingo.Domain.Users;
using FourLingo.Infrastructure.Admin;
using FourLingo.Infrastructure.Ai;
using FourLingo.Infrastructure.Content;
using FourLingo.Infrastructure.Conversations;
using FourLingo.Infrastructure.Email;
using FourLingo.Infrastructure.Identity;
using FourLingo.Infrastructure.Persistence;
using FourLingo.Infrastructure.Placement;
using FourLingo.Infrastructure.Progress;
using FourLingo.Infrastructure.Recommendations;
using FourLingo.Infrastructure.Srs;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;
using OpenAI;

namespace FourLingo.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        var connectionString = configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException(
                "Connection string 'Default' is not configured.");

        services.AddDbContext<AppDbContext>(options =>
            options.UseSqlite(connectionString, sqlite => sqlite.CommandTimeout(30)));

        var jwtOptions = configuration
            .GetSection(JwtOptions.SectionName)
            .Get<JwtOptions>() ?? new JwtOptions();

        if (string.IsNullOrWhiteSpace(jwtOptions.SigningKey))
        {
            throw new InvalidOperationException(
                environment.IsDevelopment()
                    ? "Jwt:SigningKey is not configured for development."
                    : "Jwt:SigningKey is not configured.");
        }

        if (Encoding.UTF8.GetByteCount(jwtOptions.SigningKey) < 32)
        {
            throw new InvalidOperationException(
                "Jwt:SigningKey must be at least 32 bytes long.");
        }

        services.AddSingleton(jwtOptions);
        services.AddSingleton(TimeProvider.System);

        var contentOptions = configuration
            .GetSection(ContentOptions.SectionName)
            .Get<ContentOptions>() ?? new ContentOptions();

        services.AddSingleton(contentOptions);

        var aiOptions = configuration
            .GetSection(AiOptions.SectionName)
            .Get<AiOptions>() ?? new AiOptions();

        services.AddSingleton(aiOptions);

        services.AddDataProtection();

        services
            .AddIdentityCore<AppUser>(options =>
            {
                options.User.RequireUniqueEmail = true;

                options.Password.RequiredLength = 8;
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;

                options.SignIn.RequireConfirmedEmail = true;

                options.Lockout.AllowedForNewUsers = true;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<AppDbContext>()
            .AddDefaultTokenProviders();

        var signingKey = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(jwtOptions.SigningKey));

        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwtOptions.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwtOptions.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = signingKey,
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = "sub",
                    RoleClaimType = "role"
                };
            });

        services.AddAuthorization(options =>
        {
            options.AddPolicy(
                AuthorizationPolicies.Student,
                policy => policy.RequireRole(Roles.Student));

            options.AddPolicy(
                AuthorizationPolicies.Admin,
                policy => policy.RequireRole(Roles.Admin));

            options.AddPolicy(
                AuthorizationPolicies.StudentOrAdmin,
                policy => policy.RequireRole(Roles.Student, Roles.Admin));
        });

        services.AddScoped<IIdentityService, IdentityService>();
        services.AddScoped<IUserProfileService, UserProfileService>();
        services.AddScoped<IAdminContentService, AdminContentService>();
        services.AddScoped<IAdminUserService, AdminUserService>();
        services.AddScoped<IAdminStatsService, AdminStatsService>();
        services.AddScoped<IContentCatalogService, ContentCatalogService>();
        services.AddScoped<IStreakService, StreakService>();
        services.AddScoped<IProgressAccrualService, ProgressAccrualService>();
        services.AddScoped<IProgressQueryService, ProgressQueryService>();
        services.AddScoped<IContentAttemptService, ContentAttemptService>();
        services.AddScoped<IPlacementService, PlacementService>();
        services.AddScoped<ISrsService, SrsService>();
        services.AddScoped<IRecommendationsService, RecommendationsService>();
        AddConversationProvider(services, aiOptions);
        services.AddScoped<IConversationSessionService, ConversationSessionService>();
        services.AddScoped<IEmailSender, LogEmailSender>();
        services.AddSingleton<IEmailLinkBuilder, EmailLinkBuilder>();
        services.AddScoped<IJwtTokenService, JwtTokenService>();
        services.AddScoped<IRefreshTokenService, RefreshTokenService>();
        services.AddScoped<IRefreshTokenStore, RefreshTokenStore>();

        return services;
    }

    private static void AddConversationProvider(
        IServiceCollection services,
        AiOptions aiOptions)
    {
        if (aiOptions.Provider.Equals("Mock", StringComparison.OrdinalIgnoreCase))
        {
            services.AddScoped<IConversationService, MockConversationService>();
            return;
        }

        if (!aiOptions.Provider.Equals("OpenRouter", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"Unknown Ai:Provider '{aiOptions.Provider}'. Use 'Mock' or 'OpenRouter'.");
        }

        var openRouter = aiOptions.OpenRouter;
        if (string.IsNullOrWhiteSpace(openRouter.ApiKey))
        {
            throw new InvalidOperationException(
                "Ai:OpenRouter:ApiKey is not configured. Set it with user-secrets or an environment variable.");
        }

        if (string.IsNullOrWhiteSpace(openRouter.BaseUrl) || string.IsNullOrWhiteSpace(openRouter.Model))
        {
            throw new InvalidOperationException(
                "Ai:OpenRouter:BaseUrl and Ai:OpenRouter:Model must not be empty.");
        }

        // OpenRouter is OpenAI-compatible, so one client covers its free models
        // and any other compatible endpoint after a configuration change.
        services.AddSingleton(openRouter);
        services.AddSingleton<OpenAiRequestBudget>();
        services.AddSingleton<IChatClient>(_ =>
            new OpenAIClient(
                new ApiKeyCredential(openRouter.ApiKey),
                new OpenAIClientOptions { Endpoint = new Uri(openRouter.BaseUrl) })
            .GetChatClient(openRouter.Model)
            .AsIChatClient());

        services.AddScoped<IConversationService, OpenAiCompatibleConversationService>();
    }
}
