using System.Net.Http.Headers;
using Egma.Technical.Abstractions.ExternalServices;
using Egma.Technical.Exceptions;

namespace Egma.Technical.ExternalServices;

internal sealed class ExternalServiceAuthorizationHandler(
    IAuthTokenRepository authTokenRepository,
    IConfigurationSection configuration,
    string serviceName) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var token = await authTokenRepository.GetAccessTokenAsync(configuration, cancellationToken);
        if (token.IsError)
            throw new ExternalServiceException(new ExternalServiceErrorDetails
            {
                Service = serviceName,
                Origin = nameof(AuthTokenRepository),
                StatusCode = StatusCodes.Status502BadGateway,
                Code = token.FirstError.Code,
                Details = "The OAuth2 access token could not be acquired."
            });

        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Value);
        return await base.SendAsync(request, cancellationToken);
    }
}
