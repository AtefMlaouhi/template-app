namespace Egma.Technical.Domain.Core.Interfaces;

public interface IDateTimeProvider
{
    public DateTime Now { get; }
    public DateTime UtcNow { get; }
}
