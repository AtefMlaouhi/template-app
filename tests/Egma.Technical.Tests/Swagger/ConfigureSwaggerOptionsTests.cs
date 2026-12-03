using Egma.Technical.Swagger;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace Egma.Technical.Tests.Swagger;

public class ConfigureSwaggerOptionsTests
{
    [Fact]
    public void Configure_UsesShortDisplayNameForSchemaIds()
    {
        var options = new SwaggerGenOptions();

        new ConfigureSwaggerOptions().Configure(options);

        Assert.Equal("int", options.SchemaGeneratorOptions.SchemaIdSelector(typeof(int)));
    }
}
