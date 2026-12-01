namespace BuildingBlocks.Http.Configuration;

/// <summary>
/// Configurações do pipeline de resiliência padrão (Polly via <c>Microsoft.Extensions.Http.Resilience</c>).
/// Valores nulos mantêm os padrões do framework:
/// retry 3x exponencial com jitter, timeout por tentativa de 10s, timeout total de 30s e circuit breaker com 10% de falhas.
/// </summary>
public sealed class ResilienceSettings
{
    /// <summary>Habilita o pipeline de resiliência padrão. Padrão: <c>true</c>.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Permite retry em métodos não idempotentes (POST, PATCH, PUT, DELETE, CONNECT).
    /// Padrão: <c>false</c>, evitando efeitos duplicados (ex.: criar o mesmo pedido duas vezes).
    /// </summary>
    public bool RetryUnsafeMethods { get; set; }

    /// <summary>Número máximo de novas tentativas.</summary>
    public int? MaxRetryAttempts { get; set; }

    /// <summary>Atraso base entre tentativas (cresce exponencialmente).</summary>
    public TimeSpan? RetryDelay { get; set; }

    /// <summary>Timeout de cada tentativa individual.</summary>
    public TimeSpan? AttemptTimeout { get; set; }

    /// <summary>Timeout total da operação, somando todas as tentativas.</summary>
    public TimeSpan? TotalRequestTimeout { get; set; }

    /// <summary>Proporção de falhas (0 a 1) que abre o circuito.</summary>
    public double? CircuitBreakerFailureRatio { get; set; }

    /// <summary>Quantidade mínima de requisições na janela de amostragem antes de avaliar o circuito.</summary>
    public int? CircuitBreakerMinimumThroughput { get; set; }

    /// <summary>Janela de amostragem do circuit breaker (deve ser ao menos o dobro de <see cref="AttemptTimeout"/>).</summary>
    public TimeSpan? CircuitBreakerSamplingDuration { get; set; }

    /// <summary>Tempo que o circuito permanece aberto antes de testar novamente.</summary>
    public TimeSpan? CircuitBreakerBreakDuration { get; set; }
}
