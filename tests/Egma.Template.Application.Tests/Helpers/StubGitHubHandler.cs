namespace Egma.Template.Application.Tests.Helpers;

internal sealed class StubGitHubHandler(
    Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var response = await send(request, cancellationToken);
        response.RequestMessage ??= request;
        return response;
    }
}
