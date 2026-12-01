using System.Net.Http.Headers;
using BuildingBlocks.Http.Authentication;

namespace BuildingBlocks.Http.Handlers;

/// <summary>Preenche o header <c>Authorization</c> com o token do <see cref="IAccessTokenProvider"/>.</summary>
internal sealed class AccessTokenHandler(IAccessTokenProvider tokenProvider, string scheme) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        // Um Authorization explícito na requisição tem precedência sobre o provider.
        if (request.Headers.Authorization is null)
        {
            var token = await tokenProvider.GetAccessTokenAsync(cancellationToken).ConfigureAwait(false);
            if (!string.IsNullOrWhiteSpace(token))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue(scheme, token);
            }
        }

        return await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
    }
}
