using FluentValidation;
using FourLingo.Application.Auth;
using Microsoft.Extensions.DependencyInjection;

namespace FourLingo.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);
        services.AddScoped<IAuthService, AuthService>();
        return services;
    }
}
