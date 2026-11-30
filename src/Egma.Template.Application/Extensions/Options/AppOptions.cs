using System.ComponentModel.DataAnnotations;

namespace Egma.Template.Application.Extensions.Options;

[ExcludeFromCodeCoverage]
public sealed class AppOptions
{
    public const string ConfigurationSectionKey = "Options";

    [Required]
    public required string AppSchema { get; init; }
    [Required]
    public required string MassTransitSchema { get; init; }
}
