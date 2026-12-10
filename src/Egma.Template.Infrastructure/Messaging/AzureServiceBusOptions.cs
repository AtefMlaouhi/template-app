using System.ComponentModel.DataAnnotations;

namespace Egma.Template.Infrastructure.Messaging;

public sealed class AzureServiceBusOptions
{
    public const string SectionName = "Messaging:AzureServiceBus";

    public string? ConnectionString { get; set; }

    [Range(1, 65535)]
    public int EmulatorManagementPort { get; set; } = 5300;
}
