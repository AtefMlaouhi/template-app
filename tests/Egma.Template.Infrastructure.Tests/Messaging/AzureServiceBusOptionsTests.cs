using Egma.Template.Infrastructure.Messaging;
using Microsoft.Extensions.Configuration;

namespace Egma.Template.Infrastructure.Tests.Messaging;

public class AzureServiceBusOptionsTests
{
    [Fact]
    public void SectionName_ReturnsCorrectConfigurationPath()
    {
        Assert.Equal("Messaging:AzureServiceBus", AzureServiceBusOptions.SectionName);
    }

    [Fact]
    public void ConfigurationBinding_ReadsConnectionStringFromConfiguration()
    {
        var expectedConnectionString = "Endpoint=sb://localhost;SharedAccessKeyName=RootManageSharedAccessKey;SharedAccessKey=SAS_KEY_VALUE;UseDevelopmentEmulator=true;";
        var options = Bind(new Dictionary<string, string?>
        {
            ["Messaging:AzureServiceBus:ConnectionString"] = expectedConnectionString
        });

        Assert.NotNull(options.ConnectionString);
        Assert.Equal(expectedConnectionString, options.ConnectionString);
    }

    [Fact]
    public void ConfigurationBinding_AllowsNullConnectionString()
    {
        var options = Bind(new Dictionary<string, string?>());

        Assert.Null(options.ConnectionString);
    }

    [Fact]
    public void ConfigurationBinding_AllowsEmptyConfiguration()
    {
        var options = Bind(new Dictionary<string, string?>
        {
            ["Messaging:AzureServiceBus:ConnectionString"] = ""
        });

        Assert.NotNull(options.ConnectionString);
        Assert.Empty(options.ConnectionString);
    }

    [Theory]
    [InlineData("Endpoint=sb://namespace.servicebus.windows.net/;SharedAccessKeyName=RootManageSharedAccessKey;SharedAccessKey=key123")]
    [InlineData("Endpoint=sb://localhost;SharedAccessKeyName=RootManageSharedAccessKey;SharedAccessKey=SAS_KEY_VALUE;UseDevelopmentEmulator=true;")]
    [InlineData("Endpoint=sb://test-namespace.servicebus.windows.net/;SharedAccessKeyName=policy;SharedAccessKey=base64encodedkey==")]
    public void ConfigurationBinding_PreservesDifferentConnectionStringFormats(string connectionString)
    {
        var options = Bind(new Dictionary<string, string?>
        {
            ["Messaging:AzureServiceBus:ConnectionString"] = connectionString
        });

        Assert.Equal(connectionString, options.ConnectionString);
    }

    [Fact]
    public void ConfigurationBinding_HandlesWhitespaceInConnectionString()
    {
        var connectionString = "  Endpoint=sb://localhost;SharedAccessKeyName=RootManageSharedAccessKey;SharedAccessKey=SAS_KEY_VALUE;  ";
        var options = Bind(new Dictionary<string, string?>
        {
            ["Messaging:AzureServiceBus:ConnectionString"] = connectionString
        });

        Assert.Equal(connectionString, options.ConnectionString);
    }

    [Fact]
    public void ConfigurationBinding_AllowsPartialConfiguration()
    {
        // Scenario: Configuration section exists but no ConnectionString key
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Messaging:AzureServiceBus:SomeOtherKey"] = "value"
            })
            .Build();

        var options = configuration.GetSection(AzureServiceBusOptions.SectionName).Get<AzureServiceBusOptions>()
            ?? new AzureServiceBusOptions();

        Assert.Null(options.ConnectionString);
    }

    [Fact]
    public void ConfigurationBinding_IsOptional()
    {
        // Scenario: Messaging:AzureServiceBus section doesn't exist in configuration
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>())
            .Build();

        var options = configuration.GetSection(AzureServiceBusOptions.SectionName).Get<AzureServiceBusOptions>();

        Assert.Null(options);
    }

    [Fact]
    public void ConnectionString_SupportsMultipleFormats()
    {
        var testCases = new[]
        {
            // Development emulator format
            "Endpoint=sb://localhost;SharedAccessKeyName=RootManageSharedAccessKey;SharedAccessKey=SAS_KEY_VALUE;UseDevelopmentEmulator=true;",
            // Production format with namespace
            "Endpoint=sb://my-namespace.servicebus.windows.net/;SharedAccessKeyName=RootManageSharedAccessKey;SharedAccessKey=abcd1234==",
            // Shared access key format
            "Endpoint=sb://test.servicebus.windows.net/;SharedAccessKeyName=SendListen;SharedAccessKey=xyz789==",
            // Minimal format
            "Endpoint=sb://localhost/"
        };

        foreach (var connectionString in testCases)
        {
            var options = new AzureServiceBusOptions { ConnectionString = connectionString };
            Assert.Equal(connectionString, options.ConnectionString);
        }
    }

    private static AzureServiceBusOptions Bind(Dictionary<string, string?> values)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        return configuration.GetSection(AzureServiceBusOptions.SectionName).Get<AzureServiceBusOptions>()
            ?? new AzureServiceBusOptions();
    }
}
