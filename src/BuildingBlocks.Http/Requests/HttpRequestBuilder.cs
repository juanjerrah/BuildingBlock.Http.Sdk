using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using BuildingBlocks.Http.Results;
using BuildingBlocks.Http.Serialization;
using Polly.CircuitBreaker;
using Polly.Timeout;

namespace BuildingBlocks.Http.Requests;

/// <summary>
/// Builder fluente para montar e executar uma requisição HTTP retornando <see cref="HttpResult"/>.
/// </summary>
/// <remarks>
/// Caminhos são sempre relativos ao <see cref="HttpClient.BaseAddress"/> (a barra inicial é ignorada),
/// exceto URLs absolutas <c>http(s)://</c>. Falhas esperadas (status não-2xx, timeout, rede, circuito aberto)
/// viram <see cref="HttpError"/>; apenas o cancelamento solicitado pelo chamador é propagado como exceção.
/// </remarks>
public sealed class HttpRequestBuilder
{
    private readonly HttpClient _client;
    private readonly IHttpSerializer _serializer;
    private readonly string _path;
    private readonly List<KeyValuePair<string, string>> _query = [];
    private readonly List<KeyValuePair<string, string>> _headers = [];
    private Func<HttpContent>? _contentFactory;
    private AuthenticationHeaderValue? _authorization;
    private TimeSpan? _timeout;

    internal HttpRequestBuilder(HttpClient client, IHttpSerializer serializer, string path)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(serializer);
        ArgumentNullException.ThrowIfNull(path);

        _client = client;
        _serializer = serializer;
        _path = path;
    }

    #region Configuração

    /// <summary>Adiciona um parâmetro de query string. Valores <c>null</c> são ignorados.</summary>
    public HttpRequestBuilder WithQuery(string name, object? value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        if (QueryStringFormatter.Format(value) is { } formatted)
        {
            _query.Add(new(name, formatted));
        }

        return this;
    }

    /// <summary>Adiciona vários parâmetros de query string. Valores <c>null</c> são ignorados.</summary>
    public HttpRequestBuilder WithQuery<TValue>(IEnumerable<KeyValuePair<string, TValue>> parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);

        foreach (var (name, value) in parameters)
        {
            WithQuery(name, value);
        }

        return this;
    }

    /// <summary>Adiciona um parâmetro repetido para cada valor (ex.: <c>?id=1&amp;id=2</c>).</summary>
    public HttpRequestBuilder WithQueryValues<TValue>(string name, IEnumerable<TValue> values)
    {
        ArgumentNullException.ThrowIfNull(values);

        foreach (var value in values)
        {
            WithQuery(name, value);
        }

        return this;
    }

    /// <summary>Adiciona um header à requisição. Valores <c>null</c> são ignorados.</summary>
    public HttpRequestBuilder WithHeader(string name, string? value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        if (value is not null)
        {
            _headers.Add(new(name, value));
        }

        return this;
    }

    /// <summary>Define o header <c>Authorization: Bearer {token}</c> apenas para esta requisição.</summary>
    public HttpRequestBuilder WithBearerToken(string token) => WithAuthorization("Bearer", token);

    /// <summary>Define o header <c>Authorization</c> apenas para esta requisição.</summary>
    public HttpRequestBuilder WithAuthorization(string scheme, string parameter)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(scheme);
        ArgumentException.ThrowIfNullOrWhiteSpace(parameter);

        _authorization = new AuthenticationHeaderValue(scheme, parameter);
        return this;
    }

    /// <summary>Define o corpo serializado pelo <see cref="IHttpSerializer"/> configurado (JSON por padrão).</summary>
    public HttpRequestBuilder WithBody<T>(T body)
    {
        _contentFactory = () => _serializer.CreateContent(body);
        return this;
    }

    /// <summary>Define o corpo como <c>application/x-www-form-urlencoded</c>.</summary>
    public HttpRequestBuilder WithFormUrlEncoded(IEnumerable<KeyValuePair<string, string>> fields)
    {
        ArgumentNullException.ThrowIfNull(fields);

        var snapshot = fields.ToArray();
        _contentFactory = () => new FormUrlEncodedContent(snapshot);
        return this;
    }

    /// <summary>
    /// Define um conteúdo customizado (multipart, stream, texto etc.). A fábrica é chamada a cada envio,
    /// pois o conteúdo é descartado junto com a requisição.
    /// </summary>
    public HttpRequestBuilder WithContent(Func<HttpContent> contentFactory)
    {
        ArgumentNullException.ThrowIfNull(contentFactory);

        _contentFactory = contentFactory;
        return this;
    }

    /// <summary>Define um timeout apenas para esta requisição (incluindo leitura do corpo).</summary>
    public HttpRequestBuilder WithTimeout(TimeSpan timeout)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(timeout, TimeSpan.Zero);

        _timeout = timeout;
        return this;
    }

    #endregion

    #region Execução

    /// <summary>Envia um GET e desserializa a resposta.</summary>
    public Task<HttpResult<T>> GetAsync<T>(CancellationToken cancellationToken = default) => SendAsync<T>(HttpMethod.Get, cancellationToken);

    /// <summary>Envia um GET ignorando o corpo da resposta.</summary>
    public Task<HttpResult> GetAsync(CancellationToken cancellationToken = default) => SendAsync(HttpMethod.Get, cancellationToken);

    /// <summary>Envia um POST e desserializa a resposta.</summary>
    public Task<HttpResult<T>> PostAsync<T>(CancellationToken cancellationToken = default) => SendAsync<T>(HttpMethod.Post, cancellationToken);

    /// <summary>Envia um POST ignorando o corpo da resposta.</summary>
    public Task<HttpResult> PostAsync(CancellationToken cancellationToken = default) => SendAsync(HttpMethod.Post, cancellationToken);

    /// <summary>Envia um PUT e desserializa a resposta.</summary>
    public Task<HttpResult<T>> PutAsync<T>(CancellationToken cancellationToken = default) => SendAsync<T>(HttpMethod.Put, cancellationToken);

    /// <summary>Envia um PUT ignorando o corpo da resposta.</summary>
    public Task<HttpResult> PutAsync(CancellationToken cancellationToken = default) => SendAsync(HttpMethod.Put, cancellationToken);

    /// <summary>Envia um PATCH e desserializa a resposta.</summary>
    public Task<HttpResult<T>> PatchAsync<T>(CancellationToken cancellationToken = default) => SendAsync<T>(HttpMethod.Patch, cancellationToken);

    /// <summary>Envia um PATCH ignorando o corpo da resposta.</summary>
    public Task<HttpResult> PatchAsync(CancellationToken cancellationToken = default) => SendAsync(HttpMethod.Patch, cancellationToken);

    /// <summary>Envia um DELETE e desserializa a resposta.</summary>
    public Task<HttpResult<T>> DeleteAsync<T>(CancellationToken cancellationToken = default) => SendAsync<T>(HttpMethod.Delete, cancellationToken);

    /// <summary>Envia um DELETE ignorando o corpo da resposta.</summary>
    public Task<HttpResult> DeleteAsync(CancellationToken cancellationToken = default) => SendAsync(HttpMethod.Delete, cancellationToken);

    /// <summary>Envia a requisição com o método informado e desserializa a resposta.</summary>
    public Task<HttpResult<T>> SendAsync<T>(HttpMethod method, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(method);

        return ExecuteAsync(
            method,
            async (response, token) =>
            {
                var headers = HttpResponseReader.ReadHeaders(response);
                if (!response.IsSuccessStatusCode)
                {
                    return HttpResult<T>.Failure(await HttpResponseReader.ReadErrorAsync(response, token).ConfigureAwait(false), headers);
                }

                try
                {
                    var value = await HttpResponseReader.ReadValueAsync<T>(response, _serializer, token).ConfigureAwait(false);
                    return HttpResult<T>.Success(response.StatusCode, headers, value);
                }
                catch (Exception ex) when (ex is JsonException or NotSupportedException)
                {
                    var error = new HttpError
                    {
                        Kind = HttpErrorKind.Deserialization,
                        Message = $"Não foi possível desserializar a resposta para '{typeof(T).Name}'.",
                        StatusCode = response.StatusCode,
                        Exception = ex,
                    };
                    return HttpResult<T>.Failure(error, headers);
                }
            },
            error => HttpResult<T>.Failure(error),
            cancellationToken);
    }

    /// <summary>Envia a requisição com o método informado ignorando o corpo da resposta.</summary>
    public Task<HttpResult> SendAsync(HttpMethod method, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(method);

        return ExecuteAsync(
            method,
            async (response, token) =>
            {
                var headers = HttpResponseReader.ReadHeaders(response);
                return response.IsSuccessStatusCode
                    ? HttpResult.Success(response.StatusCode, headers)
                    : HttpResult.Failure(await HttpResponseReader.ReadErrorAsync(response, token).ConfigureAwait(false), headers);
            },
            error => HttpResult.Failure(error),
            cancellationToken);
    }

    /// <summary>
    /// Ponto de escape: envia a requisição e devolve o <see cref="HttpResponseMessage"/> sem tratamento
    /// (útil para streaming/download). O chamador é responsável por descartar a resposta.
    /// </summary>
    public async Task<HttpResponseMessage> SendRawAsync(
        HttpMethod method,
        HttpCompletionOption completionOption = HttpCompletionOption.ResponseHeadersRead,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(method);

        using var request = CreateRequestMessage(method);
        return await _client.SendAsync(request, completionOption, cancellationToken).ConfigureAwait(false);
    }

    #endregion

    #region Internals

    private async Task<TResult> ExecuteAsync<TResult>(
        HttpMethod method,
        Func<HttpResponseMessage, CancellationToken, Task<TResult>> onResponse,
        Func<HttpError, TResult> onError,
        CancellationToken cancellationToken)
    {
        using var timeoutCts = _timeout is null ? null : CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        if (timeoutCts is not null)
        {
            timeoutCts.CancelAfter(_timeout!.Value);
        }

        var token = timeoutCts?.Token ?? cancellationToken;

        try
        {
            using var request = CreateRequestMessage(method);
            using var response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
            return await onResponse(response, token).ConfigureAwait(false);
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            // Cancelamento que não partiu do chamador = timeout (WithTimeout ou HttpClient.Timeout).
            return onError(CreateError(HttpErrorKind.Timeout, "A requisição excedeu o tempo limite.", ex));
        }
        catch (TimeoutRejectedException ex)
        {
            return onError(CreateError(HttpErrorKind.Timeout, "A requisição excedeu o tempo limite do pipeline de resiliência.", ex));
        }
        catch (BrokenCircuitException ex)
        {
            return onError(CreateError(HttpErrorKind.CircuitBreakerOpen, "Circuit breaker aberto: o serviço remoto está temporariamente indisponível.", ex));
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException)
        {
            return onError(CreateError(HttpErrorKind.ConnectionFailure, $"Falha de comunicação com o serviço remoto: {ex.Message}", ex));
        }
    }

    private static HttpError CreateError(HttpErrorKind kind, string message, Exception exception) =>
        new() { Kind = kind, Message = message, Exception = exception };

    internal HttpRequestMessage CreateRequestMessage(HttpMethod method)
    {
        var request = new HttpRequestMessage(method, BuildUri());

        foreach (var (name, value) in _headers)
        {
            if (!request.Headers.TryAddWithoutValidation(name, value))
            {
                throw new InvalidOperationException(
                    $"O header '{name}' é um header de conteúdo; defina-o no HttpContent via WithContent().");
            }
        }

        if (_authorization is not null)
        {
            request.Headers.Authorization = _authorization;
        }

        if (_contentFactory is not null)
        {
            request.Content = _contentFactory();
        }

        return request;
    }

    internal Uri BuildUri()
    {
        var isAbsolute = Uri.TryCreate(_path, UriKind.Absolute, out var absolute)
            && (absolute.Scheme == Uri.UriSchemeHttp || absolute.Scheme == Uri.UriSchemeHttps);

        var path = isAbsolute ? _path : _path.TrimStart('/');

        if (_query.Count > 0)
        {
            var builder = new StringBuilder(path);
            var separator = path.Contains('?', StringComparison.Ordinal) ? '&' : '?';

            foreach (var (name, value) in _query)
            {
                builder.Append(separator)
                    .Append(Uri.EscapeDataString(name))
                    .Append('=')
                    .Append(Uri.EscapeDataString(value));
                separator = '&';
            }

            path = builder.ToString();
        }

        return new Uri(path, isAbsolute ? UriKind.Absolute : UriKind.Relative);
    }

    #endregion
}
