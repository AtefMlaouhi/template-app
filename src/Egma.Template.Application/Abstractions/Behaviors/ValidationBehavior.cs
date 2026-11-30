namespace Egma.Template.Application.Abstractions.Behaviors;

public sealed class ValidationBehavior<TRequest, TResponse>(IValidator<TRequest>? validator = null) : IPipelineBehavior<TRequest, TResponse>
  where TRequest : IRequest<TResponse>
  where TResponse : IErrorOr
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        if (validator is null)
        {
            return await next(cancellationToken);
        }

        var validationResult = await validator.ValidateAsync(
          instance: request,
          cancellation: cancellationToken);
        if (validationResult.IsValid)
        {
            return await next(cancellationToken);
        }

        var errors = validationResult
          .Errors
          .ConvertAll(error =>
            Error.Validation(
              code: error.PropertyName,
              description: error.ErrorMessage));

        return ErrorOrResponse<TResponse>.FromErrors(errors);
    }
}
