using System.Net;
using BuildingBlocks.Http.Requests;
using BuildingBlocks.Http.Results;

namespace BuildingBlocks.Http.Tests;

public sealed class HttpRequestBuilderTests
{
    private sealed record ProductDto(Guid Id, string Name, decimal Price);

    private enum Status { Active }

    private static HttpClient CreateClient(StubHttpMessageHandler handler) =>
        new(handler) { BaseAddress = new Uri("https://catalog.local/api/") };

    [Fact]
    public async Task Get_monta_url_relativa_com_query_formatada_em_cultura_invariante()
    {
        var handler = StubHttpMessageHandler.Returning(HttpStatusCode.OK, "[]");
        using var client = CreateClient(handler);

        await client.Request("/products")
            .WithQuery("q", "café & leite")
            .WithQuery("price", 10.5m)
            .WithQuery("active", true)
            .WithQuery("status", Status.Active)
            .WithQuery("since", new DateOnly(2026, 1, 31))
            .WithQuery("ignored", null)
            .WithQueryValues("id", [1, 2])
            .GetAsync<List<ProductDto>>(TestContext.Current.CancellationToken);

        Assert.Equal(
            "https://catalog.local/api/products?q=caf%C3%A9%20%26%20leite&price=10.5&active=true&status=Active&since=2026-01-31&id=1&id=2",
            handler.Requests.Single().Uri.AbsoluteUri);
    }

    [Fact]
    public async Task Get_desserializa_resposta_de_sucesso()
    {
        var id = Guid.NewGuid();
        var handler = StubHttpMessageHandler.Returning(HttpStatusCode.OK, $$"""{"id":"{{id}}","name":"Café","price":12.9}""");
        using var client = CreateClient(handler);

        var result = await client.Request($"products/{id}").GetAsync<ProductDto>(TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(HttpStatusCode.OK, result.StatusCode);
        Assert.Equal(new ProductDto(id, "Café", 12.9m), result.Value);
        Assert.Equal("application/json", result.Headers["content-type"].Single().Split(';')[0]);
    }

    [Fact]
    public async Task Post_serializa_corpo_em_json_camelCase_e_envia_headers()
    {
        var handler = StubHttpMessageHandler.Returning(HttpStatusCode.Created, """{"id":"00000000-0000-0000-0000-000000000001","name":"x","price":1}""");
        using var client = CreateClient(handler);

        var result = await client.Request("products")
            .WithBody(new { Name = "Coffee", Price = 12.9m })
            .WithHeader("X-Tenant", "acme")
            .WithBearerToken("token-123")
            .PostAsync<ProductDto>(TestContext.Current.CancellationToken);

        var request = handler.Requests.Single();
        Assert.True(result.IsSuccess);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("""{"name":"Coffee","price":12.9}""", request.Body);
        Assert.Equal("application/json", request.ContentType);
        Assert.Equal("acme", request.Headers["X-Tenant"]);
        Assert.Equal("Bearer token-123", request.Headers["Authorization"]);
    }

    [Fact]
    public async Task Resposta_204_retorna_sucesso_com_valor_default()
    {
        using var client = CreateClient(StubHttpMessageHandler.Returning(HttpStatusCode.NoContent));

        var result = await client.Request("products/1").PutAsync<ProductDto>(TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Null(result.Value);
    }

    [Fact]
    public async Task Erro_com_problem_details_e_mapeado_para_HttpError()
    {
        const string problem = """
            {"type":"https://tools.ietf.org/html/rfc9110#section-15.5.1","title":"Dados inválidos","status":400,
             "detail":"O nome é obrigatório.","errors":{"Name":["O nome é obrigatório."]},"traceId":"abc"}
            """;
        using var client = CreateClient(StubHttpMessageHandler.Returning(HttpStatusCode.BadRequest, problem, "application/problem+json"));

        var result = await client.Request("products").WithBody(new { }).PostAsync<ProductDto>(TestContext.Current.CancellationToken);

        Assert.True(result.IsFailure);
        Assert.Equal(HttpErrorKind.UnsuccessfulStatusCode, result.Error.Kind);
        Assert.Equal(HttpStatusCode.BadRequest, result.Error.StatusCode);
        Assert.Equal("O nome é obrigatório.", result.Error.Message);
        Assert.Equal("Dados inválidos", result.Error.ProblemDetails!.Title);
        Assert.Equal(["O nome é obrigatório."], result.Error.ProblemDetails.GetValidationErrors()["name"]);
        Assert.Equal("abc", result.Error.ProblemDetails.Extensions["traceId"].GetString());
    }

    [Fact]
    public async Task Erro_sem_problem_details_preserva_conteudo_e_permite_contrato_proprio()
    {
        using var client = CreateClient(StubHttpMessageHandler.Returning(HttpStatusCode.Conflict, """{"code":"DUPLICATED","reason":"já existe"}"""));

        var result = await client.Request("products").PostAsync(TestContext.Current.CancellationToken);

        Assert.True(result.IsFailure);
        Assert.Null(result.Error.ProblemDetails);
        Assert.Contains("409", result.Error.Message, StringComparison.Ordinal);
        Assert.Equal("DUPLICATED", result.Error.ReadContentAs<CustomError>()!.Code);

        var exception = Assert.Throws<HttpServiceException>(result.EnsureSuccess);
        Assert.Equal(HttpStatusCode.Conflict, exception.StatusCode);
    }

    private sealed record CustomError(string Code, string Reason);

    [Fact]
    public async Task Json_invalido_em_resposta_de_sucesso_vira_erro_de_desserializacao()
    {
        using var client = CreateClient(StubHttpMessageHandler.Returning(HttpStatusCode.OK, "{ invalido"));

        var result = await client.Request("products/1").GetAsync<ProductDto>(TestContext.Current.CancellationToken);

        Assert.Equal(HttpErrorKind.Deserialization, result.Error!.Kind);
        Assert.Equal(HttpStatusCode.OK, result.StatusCode);
    }

    [Fact]
    public async Task Falha_de_rede_vira_ConnectionFailure()
    {
        var handler = new StubHttpMessageHandler((_, _) => throw new HttpRequestException("Connection refused"));
        using var client = CreateClient(handler);

        var result = await client.Request("products").GetAsync<ProductDto>(TestContext.Current.CancellationToken);

        Assert.Equal(HttpErrorKind.ConnectionFailure, result.Error!.Kind);
        Assert.Null(result.StatusCode);
    }

    [Fact]
    public async Task WithTimeout_expirado_vira_erro_de_Timeout()
    {
        var handler = new StubHttpMessageHandler(async (_, ct) =>
        {
            await Task.Delay(TimeSpan.FromSeconds(5), ct);
            return StubHttpMessageHandler.Response(HttpStatusCode.OK);
        });
        using var client = CreateClient(handler);

        var result = await client.Request("slow").WithTimeout(TimeSpan.FromMilliseconds(50)).GetAsync(TestContext.Current.CancellationToken);

        Assert.Equal(HttpErrorKind.Timeout, result.Error!.Kind);
    }

    [Fact]
    public async Task Cancelamento_do_chamador_e_propagado_como_excecao()
    {
        var handler = new StubHttpMessageHandler(async (_, ct) =>
        {
            await Task.Delay(TimeSpan.FromSeconds(5), ct);
            return StubHttpMessageHandler.Response(HttpStatusCode.OK);
        });
        using var client = CreateClient(handler);
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.Request("slow").GetAsync(cts.Token));
    }

    [Fact]
    public async Task Url_absoluta_e_respeitada_e_builder_pode_ser_reutilizado()
    {
        var handler = StubHttpMessageHandler.Returning(HttpStatusCode.OK, "\"ok\"");
        using var client = CreateClient(handler);
        var request = client.Request("https://other.local/health?x=1").WithQuery("y", 2).WithBody("ping");

        var first = await request.PostAsync<string>(TestContext.Current.CancellationToken);
        var second = await request.PostAsync<string>(TestContext.Current.CancellationToken);

        Assert.True(first.IsSuccess && second.IsSuccess);
        Assert.Equal("\"ok\"", first.Value);
        Assert.All(handler.Requests, r => Assert.Equal("https://other.local/health?x=1&y=2", r.Uri.AbsoluteUri));
        Assert.All(handler.Requests, r => Assert.Equal("\"ping\"", r.Body));
    }

    [Fact]
    public async Task Map_e_Match_operam_sobre_o_resultado()
    {
        using var client = CreateClient(StubHttpMessageHandler.Returning(HttpStatusCode.OK, """{"id":"00000000-0000-0000-0000-000000000001","name":"Café","price":1}"""));

        var result = await client.Request("products/1").GetAsync<ProductDto>(TestContext.Current.CancellationToken);
        var name = result.Map(p => p!.Name).Match(n => n, e => e.Message);

        Assert.Equal("Café", name);
    }
}
