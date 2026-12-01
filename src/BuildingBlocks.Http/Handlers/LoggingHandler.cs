using System.Diagnostics;
using Microsoft.Extensions.Logging;

namespace BuildingBlocks.Http.Handlers;

/// <summary>
/// Registra cada tentativa de requisição. A query string não é logada para evitar vazamento de dados sensíveis.
/// </summary>
internal sealed partial class LoggingHandler(ILogger logger, string clientName) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var uri = request.RequestUri?.GetLeftPart(UriPartial.Path);
        var start = Stopwatch.GetTimestamp();

        try
        {
            var response = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
            var elapsed = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            var level = (int)response.StatusCode >= 400 ? LogLevel.Warning : LogLevel.Information;

            LogResponse(logger, level, clientName, request.Method, uri, (int)response.StatusCode, elapsed);
            return response;
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            LogFailure(logger, ex, clientName, request.Method, uri, Stopwatch.GetElapsedTime(start).TotalMilliseconds);
            throw;
        }
    }

    [LoggerMessage(EventId = 1001, Message = "HTTP [{ClientName}] {Method} {Uri} respondeu {StatusCode} em {ElapsedMilliseconds:0.0}ms")]
    private static partial void LogResponse(
        ILogger logger, LogLevel level, string clientName, HttpMethod method, string? uri, int statusCode, double elapsedMilliseconds);

    [LoggerMessage(EventId = 1002, Level = LogLevel.Error, Message = "HTTP [{ClientName}] {Method} {Uri} falhou após {ElapsedMilliseconds:0.0}ms")]
    private static partial void LogFailure(
        ILogger logger, Exception exception, string clientName, HttpMethod method, string? uri, double elapsedMilliseconds);
}
