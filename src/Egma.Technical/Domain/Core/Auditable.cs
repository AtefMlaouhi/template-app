namespace Egma.Technical.Domain.Core;

using Interfaces;

public class Auditable : IAuditable
{
    public string? CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedOn { get; set; }
    public string? UpdatedBy { get; set; }
}