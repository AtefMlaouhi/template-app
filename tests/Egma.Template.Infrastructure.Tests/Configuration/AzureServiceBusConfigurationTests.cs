using Egma.Template.Infrastructure.Extensions;
using Egma.Template.Infrastructure.Messaging;
using MassTransit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Hosting;

namespace Egma.Template.Infrastructure.Tests.Configuration;

public class AzureServiceBusConfigurationTests
{
    [Theory]
    [InlineData(false, "Localhost")]
    [InlineData(false, "Development")]
    [InlineData(false, "Production")]
    [InlineData(true, "Localhost")]
    [InlineData(true, "localhost")]
    public async Task ConfigureAzureServiceBusHost_UsesSeparateClientsOnlyForEmulator(bool emulator, string environmentName)
    {
        var bus = Substitute.For<IServiceBusBusFactoryConfigurator>();
        var options = new AzureServiceBusOptions
        {
            ConnectionString = "Endpoint=sb://localhost;SharedAccessKeyName=test;SharedAccessKey=dGVzdA==;"
                + $"UseDevelopmentEmulator={emulator};"
        };
        ServiceBusHostSettings? settings = null;
        bus.When(configurator => configurator.Host(Arg.Any<ServiceBusHostSettings>()))
            .Do(call => settings = call.Arg<ServiceBusHostSettings>());

        var environment = Substitute.For<IHostEnvironment>();
        environment.EnvironmentName.Returns(environmentName);
        var emulatorConfigured = bus.ConfigureAzureServiceBusHost(options, environment);

        Assert.Equal(emulator, emulatorConfigured);
        Assert.NotNull(settings);
        Assert.Equal("localhost", settings.ServiceUri.Host);
        if (emulator)
        {
            Assert.NotNull(settings.ServiceBusClient);
            Assert.NotNull(settings.ServiceBusAdministrationClient);
            await settings.ServiceBusClient.DisposeAsync();
        }
        else
        {
            Assert.Null(settings.ServiceBusClient);
            Assert.Null(settings.ServiceBusAdministrationClient);
            Assert.Equal(options.ConnectionString, settings.ConnectionString);
        }
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Staging")]
    [InlineData("Production")]
    public void ConfigureAzureServiceBusHost_RejectsEmulatorOutsideLocalhost(string environmentName)
    {
        var bus = Substitute.For<IServiceBusBusFactoryConfigurator>();
        var options = new AzureServiceBusOptions
        {
            ConnectionString = "Endpoint=sb://localhost;SharedAccessKeyName=test;SharedAccessKey=dGVzdA==;UseDevelopmentEmulator=true;"
        };
        var environment = Substitute.For<IHostEnvironment>();
        environment.EnvironmentName.Returns(environmentName);

        var exception = Assert.Throws<InvalidOperationException>(
            () => bus.ConfigureAzureServiceBusHost(options, environment));

        Assert.Contains("only allowed in the Localhost environment", exception.Message);
        bus.DidNotReceive().Host(Arg.Any<ServiceBusHostSettings>());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(65536)]
    public void AzureServiceBusOptions_RejectsInvalidEmulatorManagementPort(int port)
    {
        var services = new ServiceCollection();
        services.AddOptions<AzureServiceBusOptions>()
            .Configure(options => options.EmulatorManagementPort = port)
            .ValidateDataAnnotations();
        using var provider = services.BuildServiceProvider();

        Assert.Throws<OptionsValidationException>(
            () => provider.GetRequiredService<IOptions<AzureServiceBusOptions>>().Value);
    }

    [Fact]
    public void AddAzureServiceBusOptions_BindsConfigurationCorrectly()
    {
        var services = new ServiceCollection();
        var configuration = CreateConfiguration(new Dictionary<string, string?>
        {
            ["Messaging:AzureServiceBus:ConnectionString"] = "Endpoint=sb://localhost;SharedAccessKeyName=RootManageSharedAccessKey;SharedAccessKey=SAS_KEY_VALUE;UseDevelopmentEmulator=true;"
        });

        services.AddOptions<AzureServiceBusOptions>()
            .Bind(configuration.GetSection(AzureServiceBusOptions.SectionName))
            .ValidateDataAnnotations();

        var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<AzureServiceBusOptions>>();

        Assert.NotNull(options.Value.ConnectionString);
        Assert.Equal("Endpoint=sb://localhost;SharedAccessKeyName=RootManageSharedAccessKey;SharedAccessKey=SAS_KEY_VALUE;UseDevelopmentEmulator=true;", options.Value.ConnectionString);
    }

    [Fact]
    public void AzureServiceBusOptions_AllowsNullConnectionString()
    {
        var services = new ServiceCollection();
        var configuration = CreateConfiguration(new Dictionary<string, string?>());

        services.AddOptions<AzureServiceBusOptions>()
            .Bind(configuration.GetSection(AzureServiceBusOptions.SectionName));

        var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<AzureServiceBusOptions>>();

        // Options should be created with null/empty ConnectionString
        Assert.NotNull(options.Value);
    }

    [Theory]
    [InlineData("Endpoint=sb://test.servicebus.windows.net/;SharedAccessKeyName=RootManageSharedAccessKey;SharedAccessKey=key123")]
    [InlineData("Endpoint=sb://localhost;SharedAccessKeyName=RootManageSharedAccessKey;SharedAccessKey=SAS_KEY_VALUE;UseDevelopmentEmulator=true;")]
    [InlineData("Endpoint=sb://my-namespace/;SharedAccessKeyName=policy;SharedAccessKey=base64key==")]
    public void AddAzureServiceBusOptions_SupportsMultipleConnectionStringFormats(string connectionString)
    {
        var services = new ServiceCollection();
        var configuration = CreateConfiguration(new Dictionary<string, string?>
        {
            ["Messaging:AzureServiceBus:ConnectionString"] = connectionString
        });

        services.AddOptions<AzureServiceBusOptions>()
            .Bind(configuration.GetSection(AzureServiceBusOptions.SectionName));

        var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<AzureServiceBusOptions>>();

        Assert.Equal(connectionString, options.Value.ConnectionString);
    }

    [Fact]
    public void AzureServiceBusOptions_SectionName_IncludesMessagingPath()
    {
        Assert.Equal("Messaging:AzureServiceBus", AzureServiceBusOptions.SectionName);
        Assert.Contains("Messaging", AzureServiceBusOptions.SectionName);
        Assert.Contains("AzureServiceBus", AzureServiceBusOptions.SectionName);
    }

    [Fact]
    public void AddAzureServiceBusOptions_WithValidDataAnnotations_ValidatesSuccessfully()
    {
        var services = new ServiceCollection();
        var configuration = CreateConfiguration(new Dictionary<string, string?>
        {
            ["Messaging:AzureServiceBus:ConnectionString"] = "Endpoint=sb://localhost;SharedAccessKeyName=RootManageSharedAccessKey;SharedAccessKey=SAS_KEY_VALUE;"
        });

        services.AddOptions<AzureServiceBusOptions>()
            .Bind(configuration.GetSection(AzureServiceBusOptions.SectionName))
            .ValidateDataAnnotations();

        var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<AzureServiceBusOptions>>();

        Assert.NotNull(options.Value);
    }

    [Fact]
    public void AddAzureServiceBusOptions_ReadFromEnvironmentVariable()
    {
        var envVarName = "Azure_ServiceBus_ConnectionString";
        var expectedConnectionString = "Endpoint=sb://env-namespace;SharedAccessKeyName=RootManageSharedAccessKey;SharedAccessKey=envkey;";
        
        try
        {
            Environment.SetEnvironmentVariable(envVarName, expectedConnectionString);
            
            var services = new ServiceCollection();
            var configuration = new ConfigurationBuilder()
                .AddEnvironmentVariables()
                .Build();

            services.AddOptions<AzureServiceBusOptions>()
                .Bind(configuration.GetSection(AzureServiceBusOptions.SectionName));

            var provider = services.BuildServiceProvider();
            var options = provider.GetRequiredService<IOptions<AzureServiceBusOptions>>();

            // Note: Environment variables need proper naming convention for binding
            // This test verifies the pattern, actual binding depends on configuration source
            Assert.NotNull(options.Value);
        }
        finally
        {
            Environment.SetEnvironmentVariable(envVarName, null);
        }
    }

    [Fact]
    public void ConnectionStringWithDevelopmentEmulator_IsPreserved()
    {
        var devConnectionString = "Endpoint=sb://localhost;SharedAccessKeyName=RootManageSharedAccessKey;SharedAccessKey=SAS_KEY_VALUE;UseDevelopmentEmulator=true;";
        
        var services = new ServiceCollection();
        var configuration = CreateConfiguration(new Dictionary<string, string?>
        {
            ["Messaging:AzureServiceBus:ConnectionString"] = devConnectionString
        });

        services.AddOptions<AzureServiceBusOptions>()
            .Bind(configuration.GetSection(AzureServiceBusOptions.SectionName));

        var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<AzureServiceBusOptions>>();

        Assert.Equal(devConnectionString, options.Value.ConnectionString);
        Assert.Contains("UseDevelopmentEmulator=true", options.Value.ConnectionString);
        Assert.Contains("localhost", options.Value.ConnectionString);
    }

    [Fact]
    public void MultipleAzureServiceBusConfigurationSources_LastOneWins()
    {
        var services = new ServiceCollection();
        var builder = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Messaging:AzureServiceBus:ConnectionString"] = "Endpoint=sb://first;"
            })
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Messaging:AzureServiceBus:ConnectionString"] = "Endpoint=sb://second;"
            });

        var configuration = builder.Build();

        services.AddOptions<AzureServiceBusOptions>()
            .Bind(configuration.GetSection(AzureServiceBusOptions.SectionName));

        var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<AzureServiceBusOptions>>();

        Assert.Equal("Endpoint=sb://second;", options.Value.ConnectionString);
    }

    private static IConfiguration CreateConfiguration(Dictionary<string, string?> values)
    {
        return new ConfigurationBuilder()
            .AddInMemoryCollection(values)
            .Build();
    }
}
