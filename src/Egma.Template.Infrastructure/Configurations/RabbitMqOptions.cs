using System.ComponentModel.DataAnnotations;

namespace Egma.Template.Infrastructure.Configurations;

[ExcludeFromCodeCoverage]
public sealed class RabbitMqOptions
{
    public const string SectionName = "Messaging:RabbitMq";

    [Required]
    public string Host { get; set; } = "localhost";

    [Range(1, ushort.MaxValue)]
    public ushort Port { get; set; } = 5672;

    [Required]
    public string VirtualHost { get; set; } = "/";

    [Required]
    public string Username { get; set; } = "guest";

    [Required]
    public string Password { get; set; } = "guest";
}
