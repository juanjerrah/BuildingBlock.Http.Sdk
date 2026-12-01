using BuildingBlocks.Http.Authentication;
using BuildingBlocks.Http.Handlers;
using Microsoft.Extensions.DependencyInjection.Extensions;

#pragma warning disable IDE0130
namespace Microsoft.Extensions.DependencyInjection;
#pragma warning restore IDE0130

/// <summary>Extensões encadeáveis sobre o <see cref="IHttpClientBuilder"/> retornado por <c>AddHttpService</c>.</summary>
public static class HttpClientBuilderExtensions
{
    /// <summary>
    /// Adiciona autenticação usando um <see cref="IAccessTokenProvider"/>.
    /// O provider é registrado como transient caso ainda não esteja no container.
    /// </summary>
    /// <example><c>services.AddHttpService&lt;ICatalogClient, CatalogClient&gt;(section).AddAccessTokenHandler&lt;CatalogTokenProvider&gt;();</c></example>
    public static IHttpClientBuilder AddAccessTokenHandler<TProvider>(this IHttpClientBuilder builder, string scheme = "Bearer")
        where TProvider : class, IAccessTokenProvider
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentException.ThrowIfNullOrWhiteSpace(scheme);

        builder.Services.TryAddTransient<TProvider>();
        return builder.AddHttpMessageHandler(sp => new AccessTokenHandler(sp.GetRequiredService<TProvider>(), scheme));
    }

    /// <summary>Adiciona autenticação usando uma função que obtém o token.</summary>
    public static IHttpClientBuilder AddAccessTokenHandler(
        this IHttpClientBuilder builder,
        Func<IServiceProvider, CancellationToken, ValueTask<string?>> tokenFactory,
        string scheme = "Bearer")
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(tokenFactory);
        ArgumentException.ThrowIfNullOrWhiteSpace(scheme);

        return builder.AddHttpMessageHandler(sp => new AccessTokenHandler(new DelegateAccessTokenProvider(sp, tokenFactory), scheme));
    }

    private sealed class DelegateAccessTokenProvider(
        IServiceProvider serviceProvider,
        Func<IServiceProvider, CancellationToken, ValueTask<string?>> tokenFactory) : IAccessTokenProvider
    {
        public ValueTask<string?> GetAccessTokenAsync(CancellationToken cancellationToken = default) =>
            tokenFactory(serviceProvider, cancellationToken);
    }
}
