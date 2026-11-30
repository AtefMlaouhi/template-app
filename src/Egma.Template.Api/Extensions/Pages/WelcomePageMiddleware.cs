
namespace Egma.Template.Api.Extensions.Pages;

using Infrastructure;

public class WelcomePageMiddleware(RequestDelegate next, WelcomePageOptions options)
{
    private readonly RequestDelegate _next = next;
    private readonly WelcomePageOptions _options = options;
    private readonly EmbeddedResource _welcomePage = HtmlWelcomePageBuilder.CreateHtml(options);

    public async Task Invoke(HttpContext context)
    {
        if (!IsWelcomePageRequest(context))
        {
            await _next(context);
            return;
        }

        context.Response.OnStarting(() =>
        {
            context.Response.StatusCode = 200;
            context.Response.ContentType = "text/html";
            return Task.CompletedTask;
        });
        await context.Response.WriteAsync(_welcomePage.Content, cancellationToken: context.RequestAborted);
    }

    private bool IsWelcomePageRequest(HttpContext context)
       => context.Request.Path.Equals(_options.Path ?? @"/");
}
