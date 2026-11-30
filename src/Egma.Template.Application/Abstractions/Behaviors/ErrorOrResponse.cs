using System.Reflection;

namespace Egma.Template.Application.Abstractions.Behaviors;

/// <summary>Builds an error response for a pipeline whose response type is only known as <c>IErrorOr</c>.</summary>
internal static class ErrorOrResponse<TResponse>
    where TResponse : IErrorOr
{
    private static readonly Func<List<Error>, TResponse> Factory = BuildFactory();

    internal static TResponse FromErrors(List<Error> errors) => Factory(errors);

    private static Func<List<Error>, TResponse> BuildFactory()
    {
        var conversion = typeof(TResponse).GetMethod(
            "op_Implicit",
            BindingFlags.Public | BindingFlags.Static,
            [typeof(List<Error>)]);

        if (conversion is null || conversion.ReturnType != typeof(TResponse))
        {
            return _ => throw new InvalidOperationException(
                $"'{typeof(TResponse)}' cannot be built from a list of errors: use ErrorOr<T> as the response type.");
        }

        return conversion.CreateDelegate<Func<List<Error>, TResponse>>();
    }
}
