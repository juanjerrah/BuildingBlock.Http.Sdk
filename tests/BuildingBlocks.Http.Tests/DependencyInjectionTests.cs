using System.Net;
using BuildingBlocks.Http.Authentication;
using BuildingBlocks.Http.Configuration;
using BuildingBlocks.Http.Correlation;
using BuildingBlocks.Http.Results;
using BuildingBlocks.Http.Serialization;
using BuildingBlocks.Http.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace BuildingBlocks.Http.Tests;

public sealed class DependencyInjectionTests
{
    public sealed record OrderDto(int Id, string Status);

    public interface IOrdersClient
    {
        Task<HttpResult<OrderDto>> GetAsync(int id, CancellationToken cancellationToken);

        Task<HttpResult> CancelAsync(int id, CancellationToken cancellationToken);
    }

    public sealed class OrdersClient(HttpClient httpClient, IHttpSerializer serializer)
        : HttpServiceBase(httpClient, serializer), IOrdersClient
    {
        public Task<HttpResult<OrderDto>> GetAsync(int id, CancellationToken cancellationToken) =>
            GetAsync<OrderDto>($"orders/{id}", cancellationToken);

        public Task<HttpResult> CancelAsync(int id, CancellationToken cancellationToken) =>
            PostAsync($"orders/{id}/cancel", new { Reason = "test" }, cancellationToken);
    }

    public sealed class StaticTokenProvider : IAccessTokenProvider
    {
        public ValueTask<string?> GetAccessTokenAsync(CancellationToken cancellationToken = default) => ValueTask.FromResult<string?>("service-token");
    }

    private static IConfiguration BuildConfiguration(Dictionary<string, string?> values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values).Build();

    private static readonly Dictionary<string, string?> BaseConfiguration = new()
    {
        ["HttpClients:Orders:BaseAddress"] = "https://orders.local/api",
        ["HttpClients:Orders:DefaultHeaders:X-Api-Key"] = "secret",
        ["HttpClients:Orders:Resilience:MaxRetryAttempts"] = "2",
        ["HttpClients:Orders:Resilience:RetryDelay"] = "00:00:00.001",
    };

    private static (ServiceProvider Provider, StubHttpMessageHandler Handler) Build(
        StubHttpMessageHandler handler,
        Dictionary<string, string?>? overrides = null,
        Action<IHttpClientBuilder>? configureBuilder = null)
    {
        var values = new Dictionary<string, string?>(BaseConfiguration);
        foreach (var (key, value) in overrides ?? [])
        {
            values[key] = value;
        }

        var configuration = BuildConfiguration(values);
        var services = new ServiceCollection();
        services.AddLogging();

        var builder = services
            .AddHttpService<IOrdersClient, OrdersClient>(configuration.GetSection("HttpClients:Orders"))
            .ConfigurePrimaryHttpMessageHandler(() => handler);
        configureBuilder?.Invoke(builder);

        return (services.BuildServiceProvider(), handler);
    }

    [Fact]
    public async Task Client_tipado_usa_base_address_headers_e_correlation_id_da_configuracao()
    {
        var (provider, handler) = Build(StubHttpMessageHandler.Returning(HttpStatusCode.OK, """{"id":7,"status":"Paid"}"""));
        await using var _ = provider;
        var client = provider.GetRequiredService<IOrdersClient>();

        HttpResult<OrderDto> result;
        using (CorrelationContext.BeginScope("corr-123"))
        {
            result = await client.GetAsync(7, TestContext.Current.CancellationToken);
        }

        var request = handler.Requests.Single();
        Assert.Equal(new OrderDto(7, "Paid"), result.Value);
        Assert.Equal("https://orders.local/api/orders/7", request.Uri.AbsoluteUri);
        Assert.Equal("secret", request.Headers["X-Api-Key"]);
        Assert.Equal("corr-123", request.Headers["X-Correlation-Id"]);
    }

    [Fact]
    public async Task Correlation_id_e_gerado_quando_nao_ha_contexto()
    {
        var (provider, handler) = Build(StubHttpMessageHandler.Returning(HttpStatusCode.OK, """{"id":1,"status":"x"}"""));
        await using var _ = provider;

        await provider.GetRequiredService<IOrdersClient>().GetAsync(1, TestContext.Current.CancellationToken);

        Assert.False(string.IsNullOrWhiteSpace(handler.Requests.Single().Headers["X-Correlation-Id"]));
    }

    [Fact]
    public async Task Access_token_handler_adiciona_header_Authorization()
    {
        var (provider, handler) = Build(
            StubHttpMessageHandler.Returning(HttpStatusCode.OK, """{"id":1,"status":"x"}"""),
            configureBuilder: b => b.AddAccessTokenHandler<StaticTokenProvider>());
        await using var _ = provider;

        await provider.GetRequiredService<IOrdersClient>().GetAsync(1, TestContext.Current.CancellationToken);

        Assert.Equal("Bearer service-token", handler.Requests.Single().Headers["Authorization"]);
    }

    [Fact]
    public async Task Resiliencia_faz_retry_em_GET_com_erro_transiente()
    {
        var calls = 0;
        var handler = new StubHttpMessageHandler((_, _) => Task.FromResult(++calls < 3
            ? StubHttpMessageHandler.Response(HttpStatusCode.ServiceUnavailable)
            : StubHttpMessageHandler.Response(HttpStatusCode.OK, """{"id":1,"status":"x"}""")));
        var (provider, _) = Build(handler);
        await using var __ = provider;

        var result = await provider.GetRequiredService<IOrdersClient>().GetAsync(1, TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(3, handler.Requests.Count);
    }

    [Fact]
    public async Task Resiliencia_nao_faz_retry_em_POST_por_padrao()
    {
        var (provider, handler) = Build(StubHttpMessageHandler.Returning(HttpStatusCode.ServiceUnavailable));
        await using var _ = provider;

        var result = await provider.GetRequiredService<IOrdersClient>().CancelAsync(1, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, result.StatusCode);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task Resiliencia_pode_fazer_retry_em_POST_quando_habilitado()
    {
        var (provider, handler) = Build(
            StubHttpMessageHandler.Returning(HttpStatusCode.ServiceUnavailable),
            new() { ["HttpClients:Orders:Resilience:RetryUnsafeMethods"] = "true" });
        await using var _ = provider;

        await provider.GetRequiredService<IOrdersClient>().CancelAsync(1, TestContext.Current.CancellationToken);

        Assert.Equal(3, handler.Requests.Count);
    }

    [Fact]
    public async Task Resiliencia_desabilitada_nao_faz_retry()
    {
        var (provider, handler) = Build(
            StubHttpMessageHandler.Returning(HttpStatusCode.ServiceUnavailable),
            new() { ["HttpClients:Orders:Resilience:Enabled"] = "false" });
        await using var _ = provider;

        await provider.GetRequiredService<IOrdersClient>().GetAsync(1, TestContext.Current.CancellationToken);

        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task Timeout_do_pipeline_de_resiliencia_vira_erro_de_Timeout()
    {
        var handler = new StubHttpMessageHandler(async (_, ct) =>
        {
            await Task.Delay(TimeSpan.FromSeconds(5), ct);
            return StubHttpMessageHandler.Response(HttpStatusCode.OK);
        });
        var (provider, _) = Build(handler, new()
        {
            ["HttpClients:Orders:Resilience:AttemptTimeout"] = "00:00:00.050",
            ["HttpClients:Orders:Resilience:TotalRequestTimeout"] = "00:00:00.500",
        });
        await using var __ = provider;

        var result = await provider.GetRequiredService<IOrdersClient>().GetAsync(1, TestContext.Current.CancellationToken);

        Assert.Equal(HttpErrorKind.Timeout, result.Error!.Kind);
        Assert.Equal(3, handler.Requests.Count);
    }

    [Fact]
    public async Task Base_address_invalida_falha_na_validacao()
    {
        var services = new ServiceCollection();
        services.AddHttpService<IOrdersClient, OrdersClient>(s => s.BaseAddress = new Uri("relative/path", UriKind.Relative));
        await using var provider = services.BuildServiceProvider();

        var exception = Assert.Throws<OptionsValidationException>(() =>
            provider.GetRequiredService<IOptionsMonitor<HttpClientSettings>>().Get(typeof(IOrdersClient).FullName));
        Assert.Contains("BaseAddress", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Client_nomeado_pode_ser_configurado_via_codigo()
    {
        var handler = StubHttpMessageHandler.Returning(HttpStatusCode.OK, """{"ok":true}""");
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddHttpService("Payments", s =>
            {
                s.BaseAddress = new Uri("https://payments.local/v1/");
                s.DefaultHeaders["Accept-Language"] = "pt-BR";
            })
            .ConfigurePrimaryHttpMessageHandler(() => handler);
        await using var provider = services.BuildServiceProvider();

        var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient("Payments");
        var serializer = provider.GetRequiredService<IHttpSerializer>();
        var result = await Requests.HttpClientRequestExtensions.Request(client, "charges", serializer)
            .GetAsync<Dictionary<string, bool>>(TestContext.Current.CancellationToken);

        Assert.True(result.Value!["ok"]);
        Assert.Equal("https://payments.local/v1/charges", handler.Requests.Single().Uri.AbsoluteUri);
        Assert.Equal("pt-BR", handler.Requests.Single().Headers["Accept-Language"]);
    }
}
