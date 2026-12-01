using System.Text.Json;

namespace BuildingBlocks.Http.Configuration;

/// <summary>Opções globais do building block, compartilhadas por todos os clients.</summary>
public sealed class HttpBuildingBlockOptions
{
    /// <summary>Nome do header usado para propagar o correlation id. Padrão: <c>X-Correlation-Id</c>.</summary>
    public string CorrelationIdHeaderName { get; set; } = "X-Correlation-Id";

    /// <summary>
    /// Opções de serialização JSON usadas pelo serializer padrão
    /// (<see cref="JsonSerializerDefaults.Web"/>: camelCase e case-insensitive).
    /// </summary>
    public JsonSerializerOptions JsonSerializerOptions { get; } = new(JsonSerializerDefaults.Web);
}
