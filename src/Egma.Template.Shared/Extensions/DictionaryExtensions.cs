namespace Egma.Template.Shared.Extensions;

public static class DictionaryExtensions
{
    public static void AddIfNonEmpty(this Dictionary<string, string> source, string key, string? value)
    {
        if (string.IsNullOrEmpty(key) || string.IsNullOrEmpty(value))
        {
            return;
        }
        source[key] = value;
    }
}
