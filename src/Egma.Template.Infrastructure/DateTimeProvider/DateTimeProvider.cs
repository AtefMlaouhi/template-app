

namespace Egma.Template.Infrastructure.DateTimeProvider;

using Egma.Technical.Domain.Core.Interfaces;

public class DateTimeProvider : IDateTimeProvider
{
    public DateTime Now => DateTime.Now;
    public DateTime UtcNow => DateTime.UtcNow;
}
