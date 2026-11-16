using FluentValidation;
using FourLingo.Api.Errors;
using Microsoft.AspNetCore.Mvc.Filters;

namespace FourLingo.Api.Filters;

public sealed class ValidationFilter<T>(IValidator<T> validator) : IAsyncActionFilter
    where T : class
{
    public async Task OnActionExecutionAsync(
        ActionExecutingContext context,
        ActionExecutionDelegate next)
    {
        var model = context.ActionArguments.Values.OfType<T>().FirstOrDefault();

        if (model is null)
        {
            await next();
            return;
        }

        var result = await validator.ValidateAsync(
            model,
            context.HttpContext.RequestAborted);

        if (!result.IsValid)
        {
            var errors = result.Errors
                .GroupBy(failure => failure.PropertyName)
                .ToDictionary(
                    group => group.Key,
                    group => group.Select(failure => failure.ErrorMessage).ToArray());

            context.Result = ApiProblemDetailsFactory.Validation(
                context.HttpContext,
                errors);

            return;
        }

        await next();
    }
}
