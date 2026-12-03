namespace Egma.Technical.Domain.Core.Interfaces;

public interface IDeletable
{
    public bool IsDeleted { get; }
    public DateTime? DeletedAt { get; set; }
    public string? DeletedBy { get; set; }
}