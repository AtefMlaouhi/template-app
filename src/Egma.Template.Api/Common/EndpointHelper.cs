namespace Egma.Template.Api.Common;

public static class EndpointHelper
{
    public static IResult Problem(IReadOnlyCollection<Error> errors)
    {
        ArgumentNullException.ThrowIfNull(errors);
        if (errors.Count == 0)
        {
            return Results.Problem(
              detail: "Something went wrong",
              statusCode: StatusCodes.Status500InternalServerError);
        }

        return Problem(errors.First());
    }

    private static IResult Problem(Error error) =>
        Results.Problem(
          detail: error.Description,
          statusCode: GetStatusCode(error.Type));

    internal static int GetStatusCode(ErrorType errorType) =>
        errorType switch
        {
            ErrorType.Conflict => StatusCodes.Status409Conflict,
            ErrorType.NotFound => StatusCodes.Status404NotFound,
            ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
            ErrorType.Forbidden => StatusCodes.Status403Forbidden,
            ErrorType.Failure => StatusCodes.Status502BadGateway,
            ErrorType.Validation => StatusCodes.Status400BadRequest,
            _ => StatusCodes.Status500InternalServerError
        };
}