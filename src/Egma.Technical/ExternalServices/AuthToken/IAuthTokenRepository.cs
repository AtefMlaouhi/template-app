using Microsoft.Extensions.Configuration;

namespace Egma.Technical.Abstractions.ExternalServices;

public interface IAuthTokenRepository
{
    Task<ErrorOr<string>> GetAccessTokenAsync(
        IConfigurationSection configuration,
        CancellationToken cancellationToken = default);
}
