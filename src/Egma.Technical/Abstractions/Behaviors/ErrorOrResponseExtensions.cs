namespace Egma.Technical.Abstractions.Behaviors;

internal static class ErrorOrResponseExtensions
{
    internal static void Switch(this IErrorOr response, Action onValue, Action<List<Error>> onError)
    {
        if (response.IsError)
            onError(response.Errors!);
        else
            onValue();
    }

    internal static async Task<TResponse> ThenAsync<TResponse>(this TResponse response, Func<Task<TResponse>> onValue)
        where TResponse : IErrorOr
        => response.IsError ? response : await onValue();

    internal static async Task<TResponse> ThenDoAsync<TResponse>(this TResponse response, Func<Task> onValue)
        where TResponse : IErrorOr
    {
        if (!response.IsError)
            await onValue();
        return response;
    }
}
