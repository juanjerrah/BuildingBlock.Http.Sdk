using System.Net;
using System.Text.Json;
using BuildingBlocks.Http.Results;
using BuildingBlocks.Http.Serialization;

namespace BuildingBlocks.Http.Requests;

/// <summary>Converte <see cref="HttpResponseMessage"/> em valores e erros.</summary>
internal static class HttpResponseReader
{
    private static readonly JsonSerializerOptions ProblemJsonOptions = new(JsonSerializerDefaults.Web);

    public static IReadOnlyDictionary<string, IReadOnlyList<string>> ReadHeaders(HttpResponseMessage response)
    {
        var headers = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);

        foreach (var (name, values) in response.Headers)
        {
            headers[name] = values.ToArray();
        }

        foreach (var (name, values) in response.Content.Headers)
        {
            headers[name] = values.ToArray();
        }

        return headers;
    }

    public static async Task<T?> ReadValueAsync<T>(HttpResponseMessage response, IHttpSerializer serializer, CancellationToken cancellationToken)
    {
        var content = response.Content;

        if (response.StatusCode == HttpStatusCode.NoContent || content.Headers.ContentLength == 0)
        {
            return default;
        }

        if (typeof(T) == typeof(string))
        {
            return (T)(object)await content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        }

        if (typeof(T) == typeof(byte[]))
        {
            return (T)(object)await content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
        }

        return await serializer.DeserializeAsync<T>(content, cancellationToken).ConfigureAwait(false);
    }

    public static async Task<HttpError> ReadErrorAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        string? body = null;
        try
        {
            body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException)
        {
            // O status já é suficiente para descrever a falha; o corpo é opcional.
        }

        var problem = TryParseProblemDetails(body, response.Content.Headers.ContentType?.MediaType);
        var message = problem?.Detail
            ?? problem?.Title
            ?? $"A requisição falhou com status {(int)response.StatusCode} ({response.ReasonPhrase ?? response.StatusCode.ToString()}).";

        return new HttpError
        {
            Kind = HttpErrorKind.UnsuccessfulStatusCode,
            Message = message,
            StatusCode = response.StatusCode,
            Content = string.IsNullOrEmpty(body) ? null : body,
            ProblemDetails = problem,
        };
    }

    private static ProblemDetailsResponse? TryParseProblemDetails(string? body, string? mediaType)
    {
        if (string.IsNullOrWhiteSpace(body) || mediaType is null || !mediaType.Contains("json", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        try
        {
            var problem = JsonSerializer.Deserialize<ProblemDetailsResponse>(body, ProblemJsonOptions);
            var looksLikeProblem = problem is not null
                && (problem.Title is not null || problem.Detail is not null || problem.Type is not null || problem.Status is not null);

            return looksLikeProblem ? problem : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
