namespace Egma.Template.Api.Extensions.Options;

using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Options;
using Swashbuckle.AspNetCore.SwaggerGen;

[ExcludeFromCodeCoverage]
internal sealed class ConfigureSwaggerOptions : IConfigureOptions<SwaggerGenOptions>
{
    public void Configure(SwaggerGenOptions options)
    {
        // options.CustomSchemaIds(modelType => (modelType.FullName ?? modelType.Name).Replace('+', '.').Replace('.', '_'));
        options.CustomSchemaIds(modelType => modelType.ShortDisplayName());


    }
}
