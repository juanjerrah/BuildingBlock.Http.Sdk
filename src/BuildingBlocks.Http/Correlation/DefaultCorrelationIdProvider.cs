using System.Diagnostics;

namespace BuildingBlocks.Http.Correlation;

/// <summary>
/// Resolve o correlation id na seguinte ordem: <see cref="CorrelationContext"/>,
/// trace id da <see cref="Activity"/> atual (OpenTelemetry/W3C) e, por fim, <c>null</c> (um novo id será gerado).
/// </summary>
public sealed class DefaultCorrelationIdProvider : ICorrelationIdProvider
{
    /// <inheritdoc />
    public string? GetCorrelationId()
    {
        if (CorrelationContext.CorrelationId is { } correlationId)
        {
            return correlationId;
        }

        var activity = Activity.Current;
        if (activity is null)
        {
            return null;
        }

        return activity.IdFormat == ActivityIdFormat.W3C
            ? activity.TraceId.ToHexString()
            : activity.RootId;
    }
}
