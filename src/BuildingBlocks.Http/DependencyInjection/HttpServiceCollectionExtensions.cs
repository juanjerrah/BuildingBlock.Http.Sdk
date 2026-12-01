using BuildingBlocks.Http.Configuration;
using BuildingBlocks.Http.Correlation;
using BuildingBlocks.Http.Handlers;
using BuildingBlocks.Http.Serialization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

// Namespace de DI para que as extensões apareçam sem "using" extra no Program.cs.
#pragma warning disable IDE0130
namespace Microsoft.Extensions.DependencyInjection;
#pragma warning restore IDE0130

/// <summary>Registro do building block HTTP no container de DI.</summary>
public static class HttpServiceCollectionExtensions
{
    private const string LoggerCategory = "BuildingBlocks.Http";

    /// <summary>
    /// Registra os serviços compartilhados (serializer, correlation id, opções globais).
    /// É chamado automaticamente por <c>AddHttpService</c>; chame explicitamente apenas para customizar as opções globais.
    /// </summary>
    public static IServiceCollection AddHttpBuildingBlock(this IServiceCollection services, Action<HttpBuildingBlockOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        var optionsBuilder = services.AddOptions<HttpBuildingBlockOptions>();
        if (configure is not null)
        {
            optionsBuilder.Configure(configure);
        }

        services.TryAddSingleton<IHttpSerializer>(sp =>
            new SystemTextJsonHttpSerializer(sp.GetRequiredService<IOptions<HttpBuildingBlockOptions>>().Value.JsonSerializerOptions));
        services.TryAddSingleton<ICorrelationIdProvider, DefaultCorrelationIdProvider>();
        services.TryAddTransient<CorrelationIdHandler>();

        return services;
    }

    #region Typed clients com interface

    /// <summary>Registra um client tipado configurado a partir de uma seção do <c>appsettings</c>.</summary>
    /// <example><c>services.AddHttpService&lt;ICatalogClient, CatalogClient&gt;(configuration.GetSection("HttpClients:Catalog"));</c></example>
    public static IHttpClientBuilder AddHttpService<TClient, TImplementation>(this IServiceCollection services, IConfiguration configuration)
        where TClient : class
        where TImplementation : class, TClient
    {
        var name = ClientName<TClient>();
        return services.AddHttpClient<TClient, TImplementation>(name).ConfigureBuildingBlock(name, configuration);
    }

    /// <summary>Registra um client tipado configurado via código.</summary>
    public static IHttpClientBuilder AddHttpService<TClient, TImplementation>(this IServiceCollection services, Action<HttpClientSettings> configure)
        where TClient : class
        where TImplementation : class, TClient
    {
        var name = ClientName<TClient>();
        return services.AddHttpClient<TClient, TImplementation>(name).ConfigureBuildingBlock(name, configure);
    }

    #endregion

    #region Typed clients sem interface

    /// <summary>Registra um client tipado (classe concreta) configurado a partir de uma seção do <c>appsettings</c>.</summary>
    public static IHttpClientBuilder AddHttpService<TClient>(this IServiceCollection services, IConfiguration configuration)
        where TClient : class
    {
        var name = ClientName<TClient>();
        return services.AddHttpClient<TClient>(name).ConfigureBuildingBlock(name, configuration);
    }

    /// <summary>Registra um client tipado (classe concreta) configurado via código.</summary>
    public static IHttpClientBuilder AddHttpService<TClient>(this IServiceCollection services, Action<HttpClientSettings> configure)
        where TClient : class
    {
        var name = ClientName<TClient>();
        return services.AddHttpClient<TClient>(name).ConfigureBuildingBlock(name, configure);
    }

    #endregion

    #region Named clients

    /// <summary>
    /// Registra um client nomeado configurado a partir de uma seção do <c>appsettings</c>.
    /// Use com <c>IHttpClientFactory.CreateClient(name).Request(...)</c>.
    /// </summary>
    public static IHttpClientBuilder AddHttpService(this IServiceCollection services, string name, IConfiguration configuration)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return services.AddHttpClient(name).ConfigureBuildingBlock(name, configuration);
    }

    /// <summary>Registra um client nomeado configurado via código.</summary>
    public static IHttpClientBuilder AddHttpService(this IServiceCollection services, string name, Action<HttpClientSettings> configure)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return services.AddHttpClient(name).ConfigureBuildingBlock(name, configure);
    }

    #endregion

    #region Internals

    private static string ClientName<TClient>() => typeof(TClient).FullName ?? typeof(TClient).Name;

    private static IHttpClientBuilder ConfigureBuildingBlock(this IHttpClientBuilder builder, string name, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        builder.Services.AddOptions<HttpClientSettings>(name).Bind(configuration);

        // Snapshot usado apenas para decidir a estrutura do pipeline (quais handlers existem).
        var snapshot = configuration.Get<HttpClientSettings>() ?? new HttpClientSettings();
        return builder.ConfigureBuildingBlock(name, snapshot);
    }

    private static IHttpClientBuilder ConfigureBuildingBlock(this IHttpClientBuilder builder, string name, Action<HttpClientSettings> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);

        builder.Services.AddOptions<HttpClientSettings>(name).Configure(configure);

        var snapshot = new HttpClientSettings();
        configure(snapshot);
        return builder.ConfigureBuildingBlock(name, snapshot);
    }

    private static IHttpClientBuilder ConfigureBuildingBlock(this IHttpClientBuilder builder, string name, HttpClientSettings snapshot)
    {
        var services = builder.Services;
        services.AddHttpBuildingBlock();

        services.AddOptions<HttpClientSettings>(name)
            .Validate(s => s.BaseAddress is null || s.BaseAddress.IsAbsoluteUri, $"HttpClient '{name}': BaseAddress deve ser uma URL absoluta.")
            .Validate(s => s.Timeout is null || s.Timeout > TimeSpan.Zero, $"HttpClient '{name}': Timeout deve ser maior que zero.")
            .ValidateOnStart();

        builder.ConfigureHttpClient((sp, client) =>
        {
            var settings = sp.GetRequiredService<IOptionsMonitor<HttpClientSettings>>().Get(name);

            if (settings.BaseAddress is not null)
            {
                client.BaseAddress = EnsureTrailingSlash(settings.BaseAddress);
            }

            if (settings.Timeout is { } timeout)
            {
                client.Timeout = timeout;
            }

            foreach (var (header, value) in settings.DefaultHeaders)
            {
                client.DefaultRequestHeaders.Remove(header);
                client.DefaultRequestHeaders.TryAddWithoutValidation(header, value);
            }
        });

        if (snapshot.HandlerLifetime is { } handlerLifetime)
        {
            builder.SetHandlerLifetime(handlerLifetime);
        }

        // Ordem do pipeline (externo -> interno):
        // CorrelationId -> Resiliência -> Logging (por tentativa) -> handlers adicionados pelo consumidor -> rede.
        if (snapshot.PropagateCorrelationId)
        {
            builder.AddHttpMessageHandler<CorrelationIdHandler>();
        }

        if (snapshot.Resilience.Enabled)
        {
            builder.AddStandardResilienceHandler().Configure((options, sp) =>
                ApplyResilience(options, sp.GetRequiredService<IOptionsMonitor<HttpClientSettings>>().Get(name).Resilience));
        }

        if (snapshot.EnableLogging)
        {
            builder.AddHttpMessageHandler(sp =>
                new LoggingHandler(sp.GetRequiredService<ILoggerFactory>().CreateLogger(LoggerCategory), name));
        }

        return builder;
    }

    internal static void ApplyResilience(HttpStandardResilienceOptions options, ResilienceSettings settings)
    {
        if (!settings.RetryUnsafeMethods)
        {
            options.Retry.DisableForUnsafeHttpMethods();
        }

        if (settings.MaxRetryAttempts is { } maxRetryAttempts)
        {
            options.Retry.MaxRetryAttempts = maxRetryAttempts;
        }

        if (settings.RetryDelay is { } retryDelay)
        {
            options.Retry.Delay = retryDelay;
        }

        if (settings.AttemptTimeout is { } attemptTimeout)
        {
            options.AttemptTimeout.Timeout = attemptTimeout;

            // O framework exige SamplingDuration >= 2x AttemptTimeout; ajusta automaticamente se não foi informado.
            var minimumSampling = attemptTimeout * 2;
            if (settings.CircuitBreakerSamplingDuration is null && options.CircuitBreaker.SamplingDuration < minimumSampling)
            {
                options.CircuitBreaker.SamplingDuration = minimumSampling;
            }

            if (settings.TotalRequestTimeout is null && options.TotalRequestTimeout.Timeout < attemptTimeout)
            {
                options.TotalRequestTimeout.Timeout = attemptTimeout;
            }
        }

        if (settings.TotalRequestTimeout is { } totalRequestTimeout)
        {
            options.TotalRequestTimeout.Timeout = totalRequestTimeout;
        }

        if (settings.CircuitBreakerFailureRatio is { } failureRatio)
        {
            options.CircuitBreaker.FailureRatio = failureRatio;
        }

        if (settings.CircuitBreakerMinimumThroughput is { } minimumThroughput)
        {
            options.CircuitBreaker.MinimumThroughput = minimumThroughput;
        }

        if (settings.CircuitBreakerSamplingDuration is { } samplingDuration)
        {
            options.CircuitBreaker.SamplingDuration = samplingDuration;
        }

        if (settings.CircuitBreakerBreakDuration is { } breakDuration)
        {
            options.CircuitBreaker.BreakDuration = breakDuration;
        }
    }

    private static Uri EnsureTrailingSlash(Uri uri) =>
        uri.AbsoluteUri.EndsWith('/') ? uri : new Uri(uri.AbsoluteUri + "/");

    #endregion
}
