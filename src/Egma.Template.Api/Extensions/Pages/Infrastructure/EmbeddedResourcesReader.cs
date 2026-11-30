using System.Reflection;

namespace Egma.Template.Api.Extensions.Pages.Infrastructure
{
    internal class EmbeddedResourcesReader(Assembly assembly)
    {
        private readonly Assembly _assembly = assembly ?? throw new ArgumentNullException(nameof(assembly));

        public EmbeddedResourcesReader()
            : this(Assembly.GetExecutingAssembly())
        {
        }

        public IEnumerable<EmbeddedResource> EmbeddedResources
        {
            get
            {
                var embeddedResources = _assembly.GetManifestResourceNames();
                return ParseEmbeddedResources(embeddedResources);
            }
        }
        private IEnumerable<EmbeddedResource> ParseEmbeddedResources(string[] embeddedFiles)
        {
            const char SPLIT_SEPARATOR = '.';

            var resourceList = new List<EmbeddedResource>();

            foreach (var file in embeddedFiles)
            {
                var segments = file.Split(SPLIT_SEPARATOR);
                var fileName = segments[^2];
                var extension = segments[^1];

                using var contentStream = _assembly.GetManifestResourceStream(file);
                using var reader = new StreamReader(contentStream);
                string result = reader.ReadToEnd();

                resourceList.Add(EmbeddedResource.Create($"{fileName}.{extension}", result, ContentType.FromExtension(extension)));
            }

            return resourceList;
        }
    }
}