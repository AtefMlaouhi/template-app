using Egma.Technical.Extensions;

namespace Egma.Technical.Tests.Extensions;

public class DictionaryExtensionsTests
{
    [Fact]
    public void AddIfNonEmpty_SkipsEmptyValuesAndOverwritesExistingValues()
    {
        var dictionary = new Dictionary<string, string> { ["key"] = "old" };
        dictionary.AddIfNonEmpty("", "value");
        dictionary.AddIfNonEmpty("missing", null);
        dictionary.AddIfNonEmpty("missing", "");
        dictionary.AddIfNonEmpty("key", "new");

        Assert.Single(dictionary);
        Assert.Equal("new", dictionary["key"]);
    }
}
