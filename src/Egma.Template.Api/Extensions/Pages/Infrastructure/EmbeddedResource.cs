using System;

namespace Egma.Template.Api.Extensions.Pages.Infrastructure
{
    internal class EmbeddedResource
    {
        public string Content { get; internal set; }
        public string ContentType { get; }
        public string FileName { get; }

        private EmbeddedResource(string fileName, string content, string contentType)
        {
            Content = content ?? throw new ArgumentNullException(nameof(content));
            ContentType = contentType ?? throw new ArgumentNullException(nameof(contentType));
            FileName = fileName ?? throw new ArgumentNullException(nameof(fileName));
        }

        public static EmbeddedResource Create(string fileName, string content, string contentType)
            => new(fileName, content, contentType);
    }
}