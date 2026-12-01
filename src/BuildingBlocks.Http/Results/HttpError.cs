using System.Net;
using System.Text.Json;

namespace BuildingBlocks.Http.Results;

/// <summary>Detalhes de uma falha em uma chamada HTTP.</summary>
public sealed record HttpError
{
    private static readonly JsonSerializerOptions DefaultJsonOptions = new(JsonSerializerDefaults.Web);

    /// <summary>Categoria da falha.</summary>
    public required HttpErrorKind Kind { get; init; }

    /// <summary>Mensagem descritiva (usa <c>detail</c>/<c>title</c> do Problem Details quando disponível).</summary>
    public required string Message { get; init; }

    /// <summary>Status HTTP retornado; <c>null</c> quando não houve resposta (timeout, falha de rede, circuito aberto).</summary>
    public HttpStatusCode? StatusCode { get; init; }

    /// <summary>Corpo bruto da resposta de erro, se houver.</summary>
    public string? Content { get; init; }

    /// <summary>Problem Details retornado pelo serviço, quando a resposta seguir a RFC 9457.</summary>
    public ProblemDetailsResponse? ProblemDetails { get; init; }

    /// <summary>Exceção original, quando a falha foi causada por uma exceção.</summary>
    public Exception? Exception { get; init; }

    /// <summary>
    /// Desserializa o corpo do erro para um contrato próprio do serviço remoto.
    /// Retorna <c>default</c> quando não há conteúdo ou ele não é compatível.
    /// </summary>
    public T? ReadContentAs<T>(JsonSerializerOptions? options = null)
    {
        if (string.IsNullOrWhiteSpace(Content))
        {
            return default;
        }

        try
        {
            return JsonSerializer.Deserialize<T>(Content, options ?? DefaultJsonOptions);
        }
        catch (JsonException)
        {
            return default;
        }
    }
}
