using System;
using System.Collections.Generic;

namespace Egma.Template.Api.Extensions.Pages.Infrastructure
{
    internal class ContentType
    {
        private const string Javascript = "text/javascript";
        private const string Css = "text/css";
        private const string Html = "text/html";
        private const string Plain = "text/plain";

        private static readonly Dictionary<string, string> SupportedContent = new(StringComparer.InvariantCultureIgnoreCase)
        {
            { "js", Javascript },
            { "html", Html },
            { "css", Css }
        };

        public static string FromExtension(string fileExtension)
            => !SupportedContent.TryGetValue(fileExtension, out string? value) ? Plain
                : value;
    }
}
