using System.Text.Json;
using System.Text.Json.Serialization;

namespace BuildingBlocks.Http.Results;

/// <summary>Representação de um erro no formato RFC 9457 (Problem Details) retornado pelo serviço remoto.</summary>
public sealed class ProblemDetailsResponse
{
    /// <summary>URI que identifica o tipo do problema.</summary>
    [JsonPropertyName("type")]
    public string? Type { get; set; }

    /// <summary>Resumo do problema.</summary>
    [JsonPropertyName("title")]
    public string? Title { get; set; }

    /// <summary>Status HTTP informado pelo serviço.</summary>
    [JsonPropertyName("status")]
    public int? Status { get; set; }

    /// <summary>Descrição detalhada desta ocorrência.</summary>
    [JsonPropertyName("detail")]
    public string? Detail { get; set; }

    /// <summary>URI que identifica esta ocorrência.</summary>
    [JsonPropertyName("instance")]
    public string? Instance { get; set; }

    /// <summary>Membros adicionais (ex.: <c>errors</c>, <c>traceId</c>).</summary>
    [JsonExtensionData]
    #pragma warning disable CA2227 // O System.Text.Json precisa de setter para popular [JsonExtensionData].
    public IDictionary<string, JsonElement> Extensions { get; set; } = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
#pragma warning restore CA2227

    /// <summary>
    /// Retorna os erros de validação no formato do ASP.NET Core (<c>{"errors": {"Campo": ["mensagem"]}}</c>).
    /// Retorna um dicionário vazio quando não houver erros nesse formato.
    /// </summary>
    public IReadOnlyDictionary<string, string[]> GetValidationErrors()
    {
        if (!Extensions.TryGetValue("errors", out var errors) || errors.ValueKind != JsonValueKind.Object)
        {
            return new Dictionary<string, string[]>();
        }

        var result = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        foreach (var property in errors.EnumerateObject())
        {
            result[property.Name] = property.Value.ValueKind switch
            {
                JsonValueKind.Array => property.Value.EnumerateArray().Select(e => e.ToString()).ToArray(),
                _ => [property.Value.ToString()],
            };
        }

        return result;
    }
}
