namespace Egma.Template.Api.Extensions;

[ExcludeFromCodeCoverage]
internal static class HttpContextExtension
{
    internal static string? GetValueFromHeader(this HttpContext context, string key)
    {
        IHeaderDictionary headerDictionary = null!;
        if (context != null)
        {
            headerDictionary = context.Request?.Headers!;
        }
        if (headerDictionary == null)
        {
            return string.Empty;
        }
        return headerDictionary.FirstOrDefault(m => string.Equals(m.Key, key, StringComparison.InvariantCultureIgnoreCase)).Value;
    }
}