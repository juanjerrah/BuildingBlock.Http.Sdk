namespace BuildingBlocks.Http.Correlation;

/// <summary>Fornece o correlation id que será propagado nas chamadas HTTP de saída.</summary>
public interface ICorrelationIdProvider
{
    /// <summary>Retorna o correlation id atual ou <c>null</c> para que um novo seja gerado.</summary>
    string? GetCorrelationId();
}
