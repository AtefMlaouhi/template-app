using Egma.Technical.Abstractions.ExternalServices;
using Refit;

namespace Egma.Technical.Tests.ExternalServices;

[Headers("Authorization: Bearer stale-token")]
public interface ITestExternalService : IExternalService
{
    [Get("/value")]
    Task<string> GetAsync(
        [Header("x-correlation-id")] string? correlationId = null,
        CancellationToken cancellationToken = default);

    [Post("/value")]
    Task<string> PostAsync([Body] Dictionary<string, string> body, CancellationToken cancellationToken = default);
}
