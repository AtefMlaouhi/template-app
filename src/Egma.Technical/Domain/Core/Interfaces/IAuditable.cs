namespace Egma.Technical.Domain.Core.Interfaces;

public interface IAuditable
{
    public string? CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedOn { get; set; }
    public string? UpdatedBy { get; set; }
}