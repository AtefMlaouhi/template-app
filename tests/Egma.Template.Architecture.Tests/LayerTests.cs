namespace Egma.Template.Architecture.Tests;

public class LayerTests : BaseTests
{
    [Fact]
    public void DomainLayer_ShouldNotHaveADependencyWithTheApplicationLayer_ReturnsTrue()
    {

        var result = Types.InAssembly(DomainAssembly)
          .Should()
          .NotHaveDependencyOn(ApplicationAssembly.GetName().Name)
          .GetResult();


        result.IsSuccessful.Should().BeTrue();
    }

    [Fact]
    public void DomainLayer_ShouldNotDependOnMediatR_ReturnsTrue()
    {
        var result = Types.InAssembly(DomainAssembly)
          .Should()
          .NotHaveDependencyOn("MediatR")
          .GetResult();

        result.IsSuccessful.Should().BeTrue();
    }

    [Fact]
    public void DomainLayer_ShouldNotHaveADependencyWithTheInfrastructureLayer_ReturnsTrue()
    {

        var result = Types.InAssembly(DomainAssembly)
          .Should()
          .NotHaveDependencyOn(InfrastructureAssembly.GetName().Name)
          .GetResult();


        result.IsSuccessful.Should().BeTrue();
    }

    [Fact]
    public void DomainLayer_ShouldNotHaveADependencyWithThePresentationLayer_ReturnsTrue()
    {

        var result = Types.InAssembly(DomainAssembly)
          .Should()
          .NotHaveDependencyOn(PresentationAssembly.GetName().Name)
          .GetResult();


        result.IsSuccessful.Should().BeTrue();
    }

    [Fact]
    public void ApplicationLayer_ShouldNotHaveADependencyWithTheInfrastructureLayer_ReturnsTrue()
    {

        var result = Types.InAssembly(ApplicationAssembly)
          .Should()
          .NotHaveDependencyOn(InfrastructureAssembly.GetName().Name)
          .GetResult();


        result.IsSuccessful.Should().BeTrue();
    }

    [Fact]
    public void ApplicationLayer_ShouldNotHaveADependencyWithThePresentationLayer_ReturnsTrue()
    {

        var result = Types.InAssembly(ApplicationAssembly)
          .Should()
          .NotHaveDependencyOn(PresentationAssembly.GetName().Name)
          .GetResult();


        result.IsSuccessful.Should().BeTrue();
    }

    [Fact]
    public void OnlyOutboxBackedClasses_PublishOnTheBus_SoEveryPublishedMessageIsArchived()
    {
        // Messages are archived by a trigger on the outbox table: publishing through any other path skips the archive.
        // The Azure relay only forwards messages it received from that outbox.
        string[] busEntryPoints = ["MassTransit.IBus", "MassTransit.IBusControl", "MassTransit.IPublishEndpoint", "MassTransit.ISendEndpointProvider"];
        string[] outboxBackedPublishers =
        [
            "Egma.Technical.Messaging.MassTransitIntegrationEventPublisher",
            "Egma.Technical.Messaging.OutboxReplayService",
            "Egma.Technical.Messaging.Notifications.NotificationPublisher",
            "Egma.Template.Infrastructure.Messaging.IAzureBus",
            "Egma.Template.Infrastructure.Messaging.Consumers.AzureServiceBusRelayConsumer"
        ];

        var publishers = Types.InAssemblies([ApplicationAssembly, InfrastructureAssembly, PresentationAssembly, TechnicalAssembly])
            .That()
            .HaveDependencyOnAny(busEntryPoints)
            .GetTypes()
            .Select(type => type.FullName)
            .ToList();

        publishers.Should().BeSubsetOf(outboxBackedPublishers);
        publishers.Should().Contain("Egma.Technical.Messaging.MassTransitIntegrationEventPublisher");
    }
}
