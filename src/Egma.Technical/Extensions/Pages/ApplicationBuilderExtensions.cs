using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.FileProviders;
using System;
using System.IO;

namespace Egma.Technical.Extensions.Pages;

public static class ApplicationBuilderExtensions
{
    public static IApplicationBuilder UseWelcomePage(this IApplicationBuilder app, Action<WelcomePageOptions> settings = null)
    {
        IFileProvider embeddedProvider = new EmbeddedFileProvider(typeof(ApplicationBuilderExtensions).Assembly);
        IFileProvider physicalProvider = new PhysicalFileProvider(Directory.GetCurrentDirectory());
        IFileProvider compositeProvider = new CompositeFileProvider(physicalProvider, embeddedProvider);

        app.UseStaticFiles(new StaticFileOptions { FileProvider = compositeProvider });
        var options = new WelcomePageOptions();
        settings?.Invoke(options);
        // Add directly to the main pipeline: the middleware itself falls through via next() for non-matching paths.
        app.UseMiddleware<WelcomePageMiddleware>(options);
        return app;
    }
}
