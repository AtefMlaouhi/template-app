using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Egma.Technical.Extensions;

public static class AssemblyValidationServiceCollectionExtensions
{
    public static IServiceCollection AddValidatorsFromAssemblyMarker<TMarker>(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        return services.AddValidatorsFromAssembly(typeof(TMarker).Assembly);
    }
}
