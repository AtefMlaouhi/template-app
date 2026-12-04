using System.ComponentModel.DataAnnotations;
using Egma.Technical.Abstractions.Behaviors;
using Egma.Technical.Abstractions.Messaging.Commands;
using Egma.Technical.Extensions;
using ErrorOr;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using MediatR;

namespace Egma.Technical.Tests.Extensions;

public class ApplicationServiceCollectionExtensionsTests
{
    [Fact]
    public void AddValidatedOptions_BindsAndValidatesOptions()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["TestOptions:Value"] = "configured"
            })
            .Build();
        services.AddSingleton<IConfiguration>(configuration);

        using var provider = services
            .AddValidatedOptions<SampleOptions>("TestOptions")
            .BuildServiceProvider();

        Assert.Equal("configured", provider.GetRequiredService<IOptions<SampleOptions>>().Value.Value);
    }

    [Fact]
    public void AddMediatRForAssembly_RegistersMarkerHandlersAndTechnicalBehaviors()
    {
        var services = new ServiceCollection();
        services.AddMediatRForAssembly<SampleRequestHandler>();

        Assert.Contains(services, descriptor =>
            descriptor.ServiceType == typeof(IPipelineBehavior<,>)
            && descriptor.ImplementationType == typeof(LoggingBehavior<,>));
        Assert.Contains(services, descriptor =>
            descriptor.ServiceType == typeof(IPipelineBehavior<,>)
            && descriptor.ImplementationType == typeof(ValidationBehavior<,>));
        Assert.Contains(services, descriptor =>
            descriptor.ServiceType == typeof(IPipelineBehavior<,>)
            && descriptor.ImplementationType == typeof(TransactionBehavior<,>));

        using var provider = services.BuildServiceProvider();
        Assert.IsType<SampleRequestHandler>(
            provider.GetRequiredService<IRequestHandler<SampleRequest, ErrorOr<string>>>());
    }

    [Fact]
    public void AddCommandTransactions_ResolvesPostCommitResponseAsCommandContext()
    {
        using var provider = new ServiceCollection()
            .AddCommandTransactions()
            .BuildServiceProvider();
        using var scope = provider.CreateScope();

        Assert.Same(
            scope.ServiceProvider.GetRequiredService<CommandExecutionContext>(),
            scope.ServiceProvider.GetRequiredService<IPostCommitResponse>());
    }

    public sealed class SampleOptions
    {
        [Required]
        public string Value { get; set; } = string.Empty;
    }

    public sealed record SampleRequest : IRequest<ErrorOr<string>>;

    public sealed class SampleRequestHandler : IRequestHandler<SampleRequest, ErrorOr<string>>
    {
        public Task<ErrorOr<string>> Handle(SampleRequest request, CancellationToken cancellationToken)
            => Task.FromResult<ErrorOr<string>>("handled");
    }
}
