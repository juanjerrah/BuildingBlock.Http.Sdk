using BuildingBlocks.Http.Serialization;

namespace BuildingBlocks.Http.Requests;

/// <summary>Extensões para usar o builder fluente com qualquer <see cref="HttpClient"/> (ex.: clients nomeados).</summary>
public static class HttpClientRequestExtensions
{
    /// <summary>Inicia uma requisição fluente para o caminho informado.</summary>
    /// <example>
    /// <code>
    /// var client = httpClientFactory.CreateClient("Catalog");
    /// var result = await client.Request("products").WithQuery("page", 1).GetAsync&lt;List&lt;ProductDto&gt;&gt;(ct);
    /// </code>
    /// </example>
    public static HttpRequestBuilder Request(this HttpClient client, string path, IHttpSerializer? serializer = null) =>
        new(client, serializer ?? SystemTextJsonHttpSerializer.Default, path);
}
