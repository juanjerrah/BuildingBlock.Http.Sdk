using System.Diagnostics.CodeAnalysis;
using System.Net;

namespace BuildingBlocks.Http.Results;

/// <summary>Resultado de uma chamada HTTP sem corpo de resposta tipado.</summary>
public class HttpResult
{
    private static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> EmptyHeaders =
        new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Cria um resultado.</summary>
    protected HttpResult(HttpStatusCode? statusCode, IReadOnlyDictionary<string, IReadOnlyList<string>>? headers, HttpError? error)
    {
        StatusCode = statusCode;
        Headers = headers ?? EmptyHeaders;
        Error = error;
    }

    /// <summary>Status HTTP retornado; <c>null</c> quando não houve resposta.</summary>
    public HttpStatusCode? StatusCode { get; }

    /// <summary>Headers da resposta (incluindo headers de conteúdo), case-insensitive.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> Headers { get; }

    /// <summary>Detalhes da falha; <c>null</c> em caso de sucesso.</summary>
    public HttpError? Error { get; }

    /// <summary>Indica se a chamada foi bem-sucedida.</summary>
    [MemberNotNullWhen(false, nameof(Error))]
    public bool IsSuccess => Error is null;

    /// <summary>Indica se a chamada falhou.</summary>
    [MemberNotNullWhen(true, nameof(Error))]
    public bool IsFailure => Error is not null;

    /// <summary>Lança <see cref="HttpServiceException"/> se a chamada falhou.</summary>
    public void EnsureSuccess()
    {
        if (Error is not null)
        {
            throw new HttpServiceException(Error);
        }
    }

    internal static HttpResult Success(HttpStatusCode statusCode, IReadOnlyDictionary<string, IReadOnlyList<string>> headers) =>
        new(statusCode, headers, null);

    internal static HttpResult Failure(HttpError error, IReadOnlyDictionary<string, IReadOnlyList<string>>? headers = null) =>
        new(error.StatusCode, headers, error);
}

/// <summary>Resultado de uma chamada HTTP com corpo de resposta do tipo <typeparamref name="T"/>.</summary>
public sealed class HttpResult<T> : HttpResult
{
    private HttpResult(HttpStatusCode? statusCode, IReadOnlyDictionary<string, IReadOnlyList<string>>? headers, T? value, HttpError? error)
        : base(statusCode, headers, error)
    {
        Value = value;
    }

    /// <summary>Valor desserializado. Pode ser <c>null</c> em sucesso quando a resposta não tem corpo (ex.: 204).</summary>
    public T? Value { get; }

    /// <summary>Retorna o valor ou lança <see cref="HttpServiceException"/> se a chamada falhou.</summary>
    public T? GetValueOrThrow()
    {
        EnsureSuccess();
        return Value;
    }

    /// <summary>Retorna o valor ou <paramref name="fallback"/> se a chamada falhou.</summary>
    public T? GetValueOrDefault(T? fallback = default) => IsSuccess ? Value : fallback;

    /// <summary>Executa <paramref name="onSuccess"/> ou <paramref name="onFailure"/> conforme o resultado.</summary>
    public TResult Match<TResult>(Func<T?, TResult> onSuccess, Func<HttpError, TResult> onFailure)
    {
        ArgumentNullException.ThrowIfNull(onSuccess);
        ArgumentNullException.ThrowIfNull(onFailure);
        return IsSuccess ? onSuccess(Value) : onFailure(Error);
    }

    /// <summary>Transforma o valor em caso de sucesso, preservando o erro em caso de falha.</summary>
    public HttpResult<TResult> Map<TResult>(Func<T?, TResult> map)
    {
        ArgumentNullException.ThrowIfNull(map);
        return IsSuccess
            ? new HttpResult<TResult>(StatusCode, Headers, map(Value), null)
            : new HttpResult<TResult>(StatusCode, Headers, default, Error);
    }

    internal static HttpResult<T> Success(HttpStatusCode statusCode, IReadOnlyDictionary<string, IReadOnlyList<string>> headers, T? value) =>
        new(statusCode, headers, value, null);

    internal static new HttpResult<T> Failure(HttpError error, IReadOnlyDictionary<string, IReadOnlyList<string>>? headers = null) =>
        new(error.StatusCode, headers, default, error);
}
