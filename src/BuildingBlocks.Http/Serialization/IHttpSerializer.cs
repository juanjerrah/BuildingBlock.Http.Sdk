namespace BuildingBlocks.Http.Serialization;

/// <summary>Abstração de serialização dos corpos de requisição e resposta.</summary>
public interface IHttpSerializer
{
    /// <summary>Media type produzido pelo serializer (ex.: <c>application/json</c>).</summary>
    string MediaType { get; }

    /// <summary>Cria o <see cref="HttpContent"/> que representa <paramref name="value"/>.</summary>
    HttpContent CreateContent<T>(T value);

    /// <summary>Lê e desserializa o conteúdo da resposta.</summary>
    Task<T?> DeserializeAsync<T>(HttpContent content, CancellationToken cancellationToken = default);
}
