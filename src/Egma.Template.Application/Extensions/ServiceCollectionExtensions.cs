using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace Egma.Template.Application.Extensions;

using Marker;
using Egma.Technical.Configurations;
using Technical.Extensions;

[ExcludeFromCodeCoverage]
public static class ServiceCollectionExtensions
{
    public static void AddApplication(this WebApplicationBuilder builder)
    {
        builder.Services.AddValidatedOptions<AppOptions>(AppOptions.ConfigurationSectionKey);
        builder.Services.AddMediatRForAssembly<IAssemblyMarkerApplication>();
        builder.Services.AddValidatorsFromAssemblyMarker<IAssemblyMarkerApplication>();
    }
}
