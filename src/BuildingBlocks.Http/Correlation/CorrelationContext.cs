namespace BuildingBlocks.Http.Correlation;

/// <summary>
/// Armazena o correlation id do fluxo assíncrono atual.
/// Use em um middleware de entrada (ou consumer de mensageria) para que as chamadas HTTP de saída o propaguem.
/// </summary>
/// <example>
/// <code>
/// app.Use(async (context, next) =>
/// {
///     var id = context.Request.Headers["X-Correlation-Id"].FirstOrDefault() ?? Guid.NewGuid().ToString("N");
///     using (CorrelationContext.BeginScope(id))
///     {
///         await next(context);
///     }
/// });
/// </code>
/// </example>
public static class CorrelationContext
{
    private static readonly AsyncLocal<string?> Current = new();

    /// <summary>Correlation id do fluxo atual, se houver.</summary>
    public static string? CorrelationId => Current.Value;

    /// <summary>Define o correlation id até que o escopo retornado seja descartado.</summary>
    public static IDisposable BeginScope(string correlationId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(correlationId);

        var previous = Current.Value;
        Current.Value = correlationId;
        return new Scope(previous);
    }

    private sealed class Scope(string? previous) : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            Current.Value = previous;
            _disposed = true;
        }
    }
}
