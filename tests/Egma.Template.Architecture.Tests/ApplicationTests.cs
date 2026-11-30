namespace Egma.Template.Architecture.Tests;

using Application.Abstractions.Messaging.Commands;
using Application.Abstractions.Messaging.DomainEvents;
using Application.Abstractions.Messaging.Queries;

public class ApplicationTests : BaseTests
{
    [Fact]
    public void Commands_HasTheExpectedSuffix_ReturnsTrue()
    {
        var result = Types.InAssembly(ApplicationAssembly)
          .That()
          .ImplementInterface(typeof(ICommand<>))
          .And()
          .AreNotClasses()
          .Should()
          .HaveNameEndingWith("Command", StringComparison.OrdinalIgnoreCase)
          .GetResult();

        result.IsSuccessful.Should().BeTrue();
    }

    [Fact]
    public void Commands_HasTheExpectedVisibility_ReturnsTrue()
    {
        var result = Types.InAssembly(ApplicationAssembly)
          .That()
          .ImplementInterface(typeof(ICommand<>))
          .Should()
          .BePublic()
          .GetResult();

        result.IsSuccessful.Should().BeTrue();
    }

    [Fact]
    public void Commands_ShouldBeSealed_ReturnsTrue()
    {
        var result = Types.InAssembly(ApplicationAssembly)
          .That()
          .ImplementInterface(typeof(ICommand<>))
          .And()
          .AreNotClasses()
          .Should()
          .BeSealed()
          .GetResult();

        result.IsSuccessful.Should().BeTrue();
    }

    [Fact]
    public void CommandHandlers_HasTheExpectedSuffix_ReturnsTrue()
    {
        var result = Types.InAssembly(ApplicationAssembly)
          .That()
          .ImplementInterface(typeof(ICommandHandler<,>))
          .Should()
          .HaveNameEndingWith("CommandHandler", StringComparison.OrdinalIgnoreCase)
          .GetResult();

        result.IsSuccessful.Should().BeTrue();
    }

    [Fact]
    public void CommandHandlers_ShouldBeSealed_ReturnsTrue()
    {
        var result = Types.InAssembly(ApplicationAssembly)
          .That()
          .ImplementInterface(typeof(ICommandHandler<,>))
          .Should()
          .BeSealed()
          .GetResult();

        result.IsSuccessful.Should().BeTrue();
    }

    [Fact]
    public void CommandHandlers_HasTheExpectedVisibility_ReturnsTrue()
    {
        var result = Types.InAssembly(ApplicationAssembly)
          .That()
          .ImplementInterface(typeof(ICommandHandler<,>))
          .Should()
          .NotBePublic()
          .GetResult();

        result.IsSuccessful.Should().BeTrue();
    }

    [Fact]
    public void Queries_HasTheExpectedSuffix_ReturnsTrue()
    {
        var result = Types.InAssembly(ApplicationAssembly)
          .That()
          .ImplementInterface(typeof(IQuery<>))
          .Should()
          .HaveNameEndingWith("Query", StringComparison.OrdinalIgnoreCase)
          .GetResult();

        result.IsSuccessful.Should().BeTrue();
    }

    [Fact]
    public void Queries_HasTheExpectedVisibility_ReturnsTrue()
    {
        var result = Types.InAssembly(ApplicationAssembly)
          .That()
          .ImplementInterface(typeof(IQuery<>))
          .Should()
          .BePublic()
          .GetResult();

        result.IsSuccessful.Should().BeTrue();
    }

    [Fact]
    public void Queries_ShouldBeSealed_ReturnsTrue()
    {
        var result = Types.InAssembly(ApplicationAssembly)
          .That()
          .ImplementInterface(typeof(IQuery<>))
          .Should()
          .BeSealed()
          .GetResult();

        result.IsSuccessful.Should().BeTrue();
    }

    [Fact]
    public void QueryHandlers_HasTheExpectedSuffix_ReturnsTrue()
    {
        var result = Types.InAssembly(ApplicationAssembly)
          .That()
          .ImplementInterface(typeof(IQueryHandler<,>))
          .Should()
          .HaveNameEndingWith("QueryHandler", StringComparison.OrdinalIgnoreCase)
          .GetResult();

        result.IsSuccessful.Should().BeTrue();
    }

    [Fact]
    public void QueryHandlers_HasTheExpectedVisibility_ReturnsTrue()
    {
        var result = Types.InAssembly(ApplicationAssembly)
          .That()
          .ImplementInterface(typeof(IQueryHandler<,>))
          .Should()
          .NotBePublic()
          .GetResult();

        result.IsSuccessful.Should().BeTrue();
    }

    [Fact]
    public void QueryHandlers_ShouldBeSealed_ReturnsTrue()
    {
        var result = Types.InAssembly(ApplicationAssembly)
          .That()
          .ImplementInterface(typeof(IQueryHandler<,>))
          .Should()
          .BeSealed()
          .GetResult();

        result.IsSuccessful.Should().BeTrue();
    }

    [Fact]
    public void Validators_HasTheExpectedSuffix_ReturnsTrue()
    {
        var result = Types.InAssembly(ApplicationAssembly)
          .That()
          .Inherit(typeof(AbstractValidator<>))
          .Should()
          .HaveNameEndingWith("Validator", StringComparison.OrdinalIgnoreCase)
          .GetResult();

        result.IsSuccessful.Should().BeTrue();
    }

    [Fact]
    public void Validators_HasTheExpectedVisibility_ReturnsTrue()
    {
        var result = Types.InAssembly(ApplicationAssembly)
          .That()
          .Inherit(typeof(AbstractValidator<>))
          .Should()
          .BePublic()
          .GetResult();

        result.IsSuccessful.Should().BeTrue();
    }

    [Fact]
    public void Validators_ShouldBeSealed_ReturnsTrue()
    {
        var result = Types.InAssembly(ApplicationAssembly)
          .That()
          .Inherit(typeof(AbstractValidator<>))
          .Should()
          .BeSealed()
          .GetResult();

        result.IsSuccessful.Should().BeTrue();
    }

    [Fact]
    public void DomainEventHandlers_ShouldNotHaveExternalSideEffects()
    {
        // Handlers run before the commit: only rollback-safe work (repositories, outbox) is allowed.
        string[] externalSideEffects =
        [
            "System.Net",
            "System.IO",
            "MassTransit",
            "Egma.Template.Application.Abstractions.ExternalServices",
            "Egma.Template.Application.Abstractions.Repositories.IUnityOfWork"
        ];
        var handlers = Types.InAssembly(ApplicationAssembly)
          .That()
          .ImplementInterface(typeof(IDomainEventHandler<>));

        var result = handlers
          .ShouldNot()
          .HaveDependencyOnAny(externalSideEffects)
          .GetResult();

        handlers.GetTypes().Should().NotBeEmpty();
        result.IsSuccessful.Should().BeTrue(
            "domain event handlers must go through an integration event for anything leaving the process: {0}",
            string.Join(", ", result.FailingTypeNames ?? []));
    }
}
