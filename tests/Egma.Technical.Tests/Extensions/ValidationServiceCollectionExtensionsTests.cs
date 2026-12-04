using Egma.Technical.Extensions;
using FluentValidation;

namespace Egma.Technical.Tests.Extensions;

public class ValidationServiceCollectionExtensionsTests
{
    [Fact]
    public void AddValidatorsFromAssemblyMarker_RegistersValidatorsFromMarkerAssembly()
    {
        using var services = new ServiceCollection()
            .AddValidatorsFromAssemblyMarker<SampleValidator>()
            .BuildServiceProvider();

        Assert.IsType<SampleValidator>(services.GetRequiredService<IValidator<SampleModel>>());
    }

    [Fact]
    public void AddValidatorsFromAssemblyMarker_RejectsNullServices()
    {
        Assert.Throws<ArgumentNullException>(
            "services",
            () => AssemblyValidationServiceCollectionExtensions.AddValidatorsFromAssemblyMarker<SampleValidator>(null!));
    }

    public sealed class SampleModel
    {
    }

    public sealed class SampleValidator : AbstractValidator<SampleModel>
    {
    }
}
