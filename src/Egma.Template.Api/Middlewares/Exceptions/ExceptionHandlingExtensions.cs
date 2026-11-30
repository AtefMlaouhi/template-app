namespace Egma.Template.Api.Middlewares.Exceptions;

[ExcludeFromCodeCoverage]
internal static class ExceptionHandlingExtensions
{
    internal static IServiceCollection AddExceptionHandling(this IServiceCollection services)
    {
        services.AddProblemDetails();
        // Order matters: the first handler returning true wins, GlobalExceptionHandler is the fallback.
        services.AddExceptionHandler<ValidationExceptionHandler>();
        services.AddExceptionHandler<ExternalServiceExceptionHandler>();
        services.AddExceptionHandler<GlobalExceptionHandler>();
        return services;
    }
}
