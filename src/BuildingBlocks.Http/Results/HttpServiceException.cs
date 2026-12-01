using System.Net;

namespace BuildingBlocks.Http.Results;

/// <summary>Exceção lançada por <see cref="HttpResult.EnsureSuccess"/> quando a chamada HTTP falhou.</summary>
public sealed class HttpServiceException : Exception
{
    /// <summary>Cria a exceção a partir de um <see cref="HttpError"/>.</summary>
    public HttpServiceException(HttpError error)
        : base(error?.Message, error?.Exception)
    {
        ArgumentNullException.ThrowIfNull(error);
        Error = error;
    }

    /// <summary>Detalhes da falha.</summary>
    public HttpError Error { get; }

    /// <summary>Atalho para <see cref="HttpError.StatusCode"/>.</summary>
    public HttpStatusCode? StatusCode => Error.StatusCode;

    /// <summary>Atalho para <see cref="HttpError.Kind"/>.</summary>
    public HttpErrorKind Kind => Error.Kind;
}
