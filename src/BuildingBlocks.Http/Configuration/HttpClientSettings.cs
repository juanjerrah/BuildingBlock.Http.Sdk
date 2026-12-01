namespace BuildingBlocks.Http.Configuration;

/// <summary>
/// Configurações de um client HTTP. Pode ser preenchida via <c>appsettings.json</c>
/// (ex.: seção <c>HttpClients:Catalog</c>) ou via código.
/// </summary>
public sealed class HttpClientSettings
{
    /// <summary>
    /// Endereço base do serviço remoto (ex.: <c>https://catalog-api/api/</c>).
    /// Uma barra final é adicionada automaticamente para que caminhos relativos sejam combinados corretamente.
    /// </summary>
    public Uri? BaseAddress { get; set; }

    /// <summary>
    /// Timeout global do <see cref="HttpClient"/>. Quando a resiliência está habilitada,
    /// prefira configurar <see cref="ResilienceSettings.TotalRequestTimeout"/> e <see cref="ResilienceSettings.AttemptTimeout"/>.
    /// </summary>
    public TimeSpan? Timeout { get; set; }

    /// <summary>Tempo de vida do handler primário no pool do <c>IHttpClientFactory</c> (padrão do framework: 2 minutos).</summary>
    public TimeSpan? HandlerLifetime { get; set; }

    /// <summary>Headers enviados em todas as requisições deste client (ex.: <c>X-Api-Key</c>, <c>Accept-Language</c>).</summary>
    public IDictionary<string, string> DefaultHeaders { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Propaga o correlation id da requisição atual para o serviço remoto. Padrão: <c>true</c>.</summary>
    public bool PropagateCorrelationId { get; set; } = true;

    /// <summary>Registra em log método, URL (sem query string), status e tempo de cada tentativa. Padrão: <c>true</c>.</summary>
    public bool EnableLogging { get; set; } = true;

    /// <summary>Configurações de resiliência (retry, timeout e circuit breaker).</summary>
    public ResilienceSettings Resilience { get; set; } = new();
}
