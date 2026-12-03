using System.ComponentModel.DataAnnotations;
using Egma.Technical.Configurations;
using Microsoft.Extensions.Configuration;

namespace Egma.Technical.Tests.Configurations;

public class RabbitMqOptionsTests
{
    [Fact]
    public void ConfigurationBinding_PreservesDefaultsForUnspecifiedValues()
    {
        var options = Bind(new Dictionary<string, string?>
        {
            ["Messaging:RabbitMq:Host"] = "rabbit.example"
        });

        Assert.Equal("rabbit.example", options.Host);
        Assert.Equal((ushort)5672, options.Port);
        Assert.Equal("/", options.VirtualHost);
        Assert.Equal("guest", options.Username);
        Assert.Equal("guest", options.Password);
        Assert.Empty(Validate(options));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(ushort.MaxValue)]
    public void ConfigurationBinding_AcceptsValidPortBoundaries(int port)
    {
        var options = Bind(new Dictionary<string, string?>
        {
            ["Messaging:RabbitMq:Host"] = "broker",
            ["Messaging:RabbitMq:Port"] = port.ToString(),
            ["Messaging:RabbitMq:VirtualHost"] = "/app",
            ["Messaging:RabbitMq:Username"] = "user",
            ["Messaging:RabbitMq:Password"] = "password"
        });

        Assert.Equal((ushort)port, options.Port);
        Assert.Equal("/app", options.VirtualHost);
        Assert.Equal("user", options.Username);
        Assert.Equal("password", options.Password);
        Assert.Empty(Validate(options));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void Validation_RejectsMissingRequiredValuesAndZeroPort(string value)
    {
        var options = new RabbitMqOptions
        {
            Host = value,
            Port = 0,
            VirtualHost = value,
            Username = value,
            Password = value
        };

        var invalidMembers = Validate(options).SelectMany(result => result.MemberNames);

        Assert.Equal(new[] { "Host", "Port", "VirtualHost", "Username", "Password" }.Order(),
            invalidMembers.Order());
    }

    private static RabbitMqOptions Bind(Dictionary<string, string?> values)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        return configuration.GetSection(RabbitMqOptions.SectionName).Get<RabbitMqOptions>()!;
    }

    private static List<ValidationResult> Validate(RabbitMqOptions options)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(options, new ValidationContext(options), results, validateAllProperties: true);
        return results;
    }
}
