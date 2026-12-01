using System.Net.Http.Json;
using System.Text.Json;

namespace BuildingBlocks.Http.Serialization;

/// <summary>Implementação padrão de <see cref="IHttpSerializer"/> baseada em <c>System.Text.Json</c>.</summary>
public sealed class SystemTextJsonHttpSerializer : IHttpSerializer
{
    internal static readonly SystemTextJsonHttpSerializer Default = new();

    /// <summary>Cria o serializer com <see cref="JsonSerializerDefaults.Web"/>.</summary>
    public SystemTextJsonHttpSerializer()
        : this(new JsonSerializerOptions(JsonSerializerDefaults.Web))
    {
    }

    /// <summary>Cria o serializer com as opções informadas.</summary>
    public SystemTextJsonHttpSerializer(JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        Options = options;
    }

    /// <summary>Opções de serialização em uso.</summary>
    public JsonSerializerOptions Options { get; }

    /// <inheritdoc />
    public string MediaType => "application/json";

    /// <inheritdoc />
    public HttpContent CreateContent<T>(T value) => JsonContent.Create(value, options: Options);

    /// <inheritdoc />
    public Task<T?> DeserializeAsync<T>(HttpContent content, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        return content.ReadFromJsonAsync<T>(Options, cancellationToken);
    }
}
