using Egma.Technical.Extensions;

namespace Egma.Technical.Tests.Extensions;

public class EnumsExtensionsTests
{
    [Fact]
    public void ConvertEnumFromTO_UsesNamesAndSupportsNullableValues()
    {
        Source? missing = null;
        Source? value = Source.One;

        Assert.Null(missing.ConvertEnumFromTO<Source, Target>());
        Assert.Equal(Target.One, value.ConvertEnumFromTO<Source, Target>());
        Assert.Equal(Target.One, Source.One.ConvertEnumFromTO<Source, Target>());
        Assert.Throws<ArgumentException>(() => Source.OnlySource.ConvertEnumFromTO<Source, Target>());
    }

    private enum Source { One, OnlySource }
    private enum Target { One }
}
