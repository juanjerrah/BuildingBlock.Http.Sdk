using BuildingBlocks.Http.Configuration;
using BuildingBlocks.Http.Correlation;
using Microsoft.Extensions.Options;

namespace BuildingBlocks.Http.Handlers;

/// <summary>Adiciona o header de correlation id quando ele ainda não foi informado na requisição.</summary>
internal sealed class CorrelationIdHandler(
    ICorrelationIdProvider correlationIdProvider,
    IOptions<HttpBuildingBlockOptions> options) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var headerName = options.Value.CorrelationIdHeaderName;

        if (!request.Headers.Contains(headerName))
        {
            var correlationId = correlationIdProvider.GetCorrelationId() ?? Guid.NewGuid().ToString("N");
            request.Headers.TryAddWithoutValidation(headerName, correlationId);
        }

        return base.SendAsync(request, cancellationToken);
    }
}
