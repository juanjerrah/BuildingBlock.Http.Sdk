namespace BuildingBlocks.Http.Authentication;

/// <summary>
/// Fornece o token de acesso enviado no header <c>Authorization</c>.
/// Implemente para obter tokens via client credentials, token exchange, cache distribuído etc.
/// </summary>
/// <remarks>
/// Handlers do <c>IHttpClientFactory</c> vivem em um escopo de DI próprio, separado do escopo da requisição.
/// Não dependa de serviços <c>Scoped</c> da requisição; para acessar o contexto atual use <c>IHttpContextAccessor</c>.
/// </remarks>
public interface IAccessTokenProvider
{
    /// <summary>Retorna o token de acesso ou <c>null</c> para enviar a requisição sem autenticação.</summary>
    ValueTask<string?> GetAccessTokenAsync(CancellationToken cancellationToken = default);
}
