namespace BuildingBlocks.Http.Results;

/// <summary>Categoria de uma falha HTTP.</summary>
public enum HttpErrorKind
{
    /// <summary>O serviço respondeu com status fora da faixa 2xx.</summary>
    UnsuccessfulStatusCode,

    /// <summary>A requisição excedeu o tempo limite (request, tentativa ou total).</summary>
    Timeout,

    /// <summary>Falha de rede/conexão (DNS, conexão recusada, TLS etc.).</summary>
    ConnectionFailure,

    /// <summary>O circuit breaker está aberto e a requisição não foi enviada.</summary>
    CircuitBreakerOpen,

    /// <summary>A resposta foi bem-sucedida, mas o corpo não pôde ser desserializado.</summary>
    Deserialization,
}
