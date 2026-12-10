using System.Net.Http.Headers;
using Egma.Technical.ExternalServices;
using Egma.Template.Application.Abstractions.ExternalServices;
using Microsoft.Extensions.Configuration;

namespace Egma.Template.Infrastructure.ExternalServices.GitHub;

public static class GitHubServiceCollectionExtensions
{
    public static IHttpClientBuilder AddGitHubService(this IServiceCollection services, IConfigurationSection configuration)
    {
        var builder = services.AddExternalService<IGitHubApi>(configuration, useOAuth2: false)
            .ConfigureHttpClient(client =>
            {
                client.Timeout = TimeSpan.FromSeconds(3);
                client.DefaultRequestHeaders.UserAgent.ParseAdd("Egma.Template/1.0");
                client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
            });
        services.AddScoped<IGitHubService, GitHubService>();
        return builder;
    }
}
