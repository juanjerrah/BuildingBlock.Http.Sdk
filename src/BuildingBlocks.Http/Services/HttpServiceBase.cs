using BuildingBlocks.Http.Requests;
using BuildingBlocks.Http.Results;
using BuildingBlocks.Http.Serialization;

namespace BuildingBlocks.Http.Services;

/// <summary>
/// Classe base para clients tipados. Herde dela e registre com
/// <c>services.AddHttpService&lt;IMeuClient, MeuClient&gt;(...)</c>.
/// </summary>
/// <example>
/// <code>
/// public sealed class CatalogClient(HttpClient httpClient, IHttpSerializer serializer)
///     : HttpServiceBase(httpClient, serializer), ICatalogClient
/// {
///     public Task&lt;HttpResult&lt;ProductDto&gt;&gt; GetProductAsync(Guid id, CancellationToken ct) =>
///         GetAsync&lt;ProductDto&gt;($"products/{id}", ct);
///
///     public Task&lt;HttpResult&lt;PagedResult&lt;ProductDto&gt;&gt;&gt; SearchAsync(string term, int page, CancellationToken ct) =>
///         Request("products").WithQuery("q", term).WithQuery("page", page).GetAsync&lt;PagedResult&lt;ProductDto&gt;&gt;(ct);
/// }
/// </code>
/// </example>
public abstract class HttpServiceBase
{
    /// <summary>Cria o serviço com o serializer JSON padrão.</summary>
    protected HttpServiceBase(HttpClient httpClient)
        : this(httpClient, SystemTextJsonHttpSerializer.Default)
    {
    }

    /// <summary>Cria o serviço com o serializer informado (normalmente injetado via DI).</summary>
    protected HttpServiceBase(HttpClient httpClient, IHttpSerializer serializer)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        ArgumentNullException.ThrowIfNull(serializer);

        HttpClient = httpClient;
        Serializer = serializer;
    }

    /// <summary>Client HTTP configurado pelo <c>IHttpClientFactory</c>.</summary>
    protected HttpClient HttpClient { get; }

    /// <summary>Serializer usado nos corpos de requisição e resposta.</summary>
    protected IHttpSerializer Serializer { get; }

    /// <summary>Inicia uma requisição fluente para o caminho informado (relativo ao endereço base).</summary>
    protected HttpRequestBuilder Request(string path) => new(HttpClient, Serializer, path);

    /// <summary>GET tipado.</summary>
    protected Task<HttpResult<TResponse>> GetAsync<TResponse>(string path, CancellationToken cancellationToken = default) =>
        Request(path).GetAsync<TResponse>(cancellationToken);

    /// <summary>POST com corpo e resposta tipados.</summary>
    protected Task<HttpResult<TResponse>> PostAsync<TRequest, TResponse>(string path, TRequest body, CancellationToken cancellationToken = default) =>
        Request(path).WithBody(body).PostAsync<TResponse>(cancellationToken);

    /// <summary>POST com corpo, ignorando o corpo da resposta.</summary>
    protected Task<HttpResult> PostAsync<TRequest>(string path, TRequest body, CancellationToken cancellationToken = default) =>
        Request(path).WithBody(body).PostAsync(cancellationToken);

    /// <summary>PUT com corpo e resposta tipados.</summary>
    protected Task<HttpResult<TResponse>> PutAsync<TRequest, TResponse>(string path, TRequest body, CancellationToken cancellationToken = default) =>
        Request(path).WithBody(body).PutAsync<TResponse>(cancellationToken);

    /// <summary>PUT com corpo, ignorando o corpo da resposta.</summary>
    protected Task<HttpResult> PutAsync<TRequest>(string path, TRequest body, CancellationToken cancellationToken = default) =>
        Request(path).WithBody(body).PutAsync(cancellationToken);

    /// <summary>PATCH com corpo e resposta tipados.</summary>
    protected Task<HttpResult<TResponse>> PatchAsync<TRequest, TResponse>(string path, TRequest body, CancellationToken cancellationToken = default) =>
        Request(path).WithBody(body).PatchAsync<TResponse>(cancellationToken);

    /// <summary>PATCH com corpo, ignorando o corpo da resposta.</summary>
    protected Task<HttpResult> PatchAsync<TRequest>(string path, TRequest body, CancellationToken cancellationToken = default) =>
        Request(path).WithBody(body).PatchAsync(cancellationToken);

    /// <summary>DELETE ignorando o corpo da resposta.</summary>
    protected Task<HttpResult> DeleteAsync(string path, CancellationToken cancellationToken = default) =>
        Request(path).DeleteAsync(cancellationToken);

    /// <summary>DELETE com resposta tipada.</summary>
    protected Task<HttpResult<TResponse>> DeleteAsync<TResponse>(string path, CancellationToken cancellationToken = default) =>
        Request(path).DeleteAsync<TResponse>(cancellationToken);
}
