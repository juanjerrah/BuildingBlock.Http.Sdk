# BuildingBlocks.Http

Pacote padrão para um microserviço chamar outro via HTTP. Cada client registrado já vem com:

- resiliência (retry, timeout e circuit breaker);
- propagação de correlation id;
- logging de cada tentativa;
- autenticação plugável;
- um request builder fluente;
- erros como valores (`HttpResult`), sem exceções.

## Sumário

1. [Instalação](#instalação)
2. [Início rápido](#início-rápido)
3. [Configuração](#configuração)
   - [appsettings.json](#appsettingsjson) · [Via código](#via-código) · [Todas as chaves](#todas-as-chaves) · [Opções globais](#opções-globais)
4. [Registro](#registro)
   - [AddHttpService com interface](#addhttpservice-com-interface) · [AddHttpService sem interface](#addhttpservice-sem-interface) · [AddHttpService nomeado](#addhttpservice-nomeado) · [AddAccessTokenHandler](#addaccesstokenhandler) · [Extensões do IHttpClientBuilder](#extensões-do-ihttpclientbuilder)
5. [HttpServiceBase](#httpservicebase)
   - [GetAsync](#getasync) · [PostAsync](#postasync) · [PutAsync e PatchAsync](#putasync-e-patchasync) · [DeleteAsync](#deleteasync) · [Request](#request)
6. [Request builder](#request-builder)
   - [WithQuery](#withquery) · [WithQueryValues](#withqueryvalues) · [WithHeader](#withheader) · [WithBearerToken e WithAuthorization](#withbearertoken-e-withauthorization) · [WithBody](#withbody) · [WithFormUrlEncoded](#withformurlencoded) · [WithContent](#withcontent) · [WithTimeout](#withtimeout) · [Métodos de envio](#métodos-de-envio) · [SendAsync](#sendasync) · [SendRawAsync](#sendrawasync) · [Clients nomeados](#clients-nomeados)
7. [HttpResult](#httpresult)
   - [IsSuccess e IsFailure](#issuccess-e-isfailure) · [Value, StatusCode e Headers](#value-statuscode-e-headers) · [EnsureSuccess e GetValueOrThrow](#ensuresuccess-e-getvalueorthrow) · [GetValueOrDefault](#getvalueordefault) · [Match](#match) · [Map](#map)
8. [HttpError](#httperror)
   - [Kind](#kind) · [ProblemDetails](#problemdetails) · [ReadContentAs](#readcontentas) · [HttpServiceException](#httpserviceexception)
9. [Correlation id](#correlation-id)
10. [Autenticação](#autenticação)
11. [Serialização](#serialização)
12. [Testes](#testes)
13. [Troubleshooting](#troubleshooting)

---

## Instalação

```bash
dotnet add package BuildingBlocks.Http
```

O pacote requer .NET 10. Ele já traz `Microsoft.Extensions.Http.Resilience` (Polly); não adicione esse pacote nem o Polly diretamente no seu projeto.

## Início rápido

**1. appsettings.json**

```json
{
  "HttpClients": {
    "Catalog": { "BaseAddress": "https://catalog-api/api" }
  }
}
```

**2. Client**

```csharp
public interface ICatalogClient
{
    Task<HttpResult<ProductDto>> GetProductAsync(Guid id, CancellationToken ct = default);
}

public sealed class CatalogClient(HttpClient http, IHttpSerializer serializer)
    : HttpServiceBase(http, serializer), ICatalogClient
{
    public Task<HttpResult<ProductDto>> GetProductAsync(Guid id, CancellationToken ct = default) =>
        GetAsync<ProductDto>($"products/{id}", ct);
}
```

**3. Registro**

```csharp
builder.Services.AddHttpService<ICatalogClient, CatalogClient>(
    builder.Configuration.GetSection("HttpClients:Catalog"));
```

**4. Uso**

```csharp
var result = await catalog.GetProductAsync(id, ct);

return result.IsSuccess ? Results.Ok(result.Value) : Results.Problem(result.Error.Message);
```

Namespaces usados:

| Namespace | Conteúdo |
|---|---|
| `BuildingBlocks.Http.Services` | `HttpServiceBase` |
| `BuildingBlocks.Http.Results` | `HttpResult`, `HttpError`, `HttpErrorKind`, `HttpServiceException` |
| `BuildingBlocks.Http.Requests` | `HttpRequestBuilder`, `client.Request(...)` |
| `BuildingBlocks.Http.Serialization` | `IHttpSerializer` |
| `BuildingBlocks.Http.Authentication` | `IAccessTokenProvider` |
| `BuildingBlocks.Http.Correlation` | `CorrelationContext`, `ICorrelationIdProvider` |
| `BuildingBlocks.Http.Configuration` | `HttpClientSettings`, `HttpBuildingBlockOptions` |

As extensões de registro (`AddHttpService`, `AddAccessTokenHandler`) ficam em `Microsoft.Extensions.DependencyInjection` e não precisam de `using`.

---

## Configuração

### appsettings.json

Exemplo com todas as chaves:

```json
{
  "HttpClients": {
    "Catalog": {
      "BaseAddress": "https://catalog-api/api",
      "Timeout": "00:01:00",
      "HandlerLifetime": "00:05:00",
      "DefaultHeaders": {
        "X-Api-Key": "chave",
        "Accept-Language": "pt-BR"
      },
      "PropagateCorrelationId": true,
      "EnableLogging": true,
      "Resilience": {
        "Enabled": true,
        "RetryUnsafeMethods": false,
        "MaxRetryAttempts": 3,
        "RetryDelay": "00:00:01",
        "AttemptTimeout": "00:00:05",
        "TotalRequestTimeout": "00:00:15",
        "CircuitBreakerFailureRatio": 0.2,
        "CircuitBreakerMinimumThroughput": 20,
        "CircuitBreakerSamplingDuration": "00:00:30",
        "CircuitBreakerBreakDuration": "00:00:10"
      }
    }
  }
}
```

Na prática, só `BaseAddress` é necessária. Todas as outras chaves têm valor padrão.

### Via código

```csharp
builder.Services.AddHttpService<ICatalogClient, CatalogClient>(s =>
{
    s.BaseAddress = new Uri("https://catalog-api/api");
    s.DefaultHeaders["X-Api-Key"] = "chave";
    s.Resilience.MaxRetryAttempts = 5;
    s.Resilience.AttemptTimeout = TimeSpan.FromSeconds(5);
});
```

### Todas as chaves

| Chave | Padrão | Descrição |
|---|---|---|
| `BaseAddress` | — | URL base, que precisa ser absoluta. A `/` final é adicionada automaticamente. |
| `Timeout` | 100s | Timeout global do `HttpClient`. |
| `HandlerLifetime` | 2min | Tempo de reciclagem da conexão; afeta a renovação de DNS. |
| `DefaultHeaders` | `{}` | Headers enviados em todas as requisições. |
| `PropagateCorrelationId` | `true` | Envia o header de correlation id. |
| `EnableLogging` | `true` | Loga cada tentativa na categoria `BuildingBlocks.Http`. |
| `Resilience:Enabled` | `true` | Liga o pipeline de resiliência. |
| `Resilience:RetryUnsafeMethods` | `false` | Permite retry em POST, PUT, PATCH e DELETE. |
| `Resilience:MaxRetryAttempts` | 3 | Número de novas tentativas. |
| `Resilience:RetryDelay` | 2s | Atraso base entre tentativas (exponencial, com jitter). |
| `Resilience:AttemptTimeout` | 10s | Timeout de cada tentativa. |
| `Resilience:TotalRequestTimeout` | 30s | Timeout da operação inteira. |
| `Resilience:CircuitBreakerFailureRatio` | 0.1 | Proporção de falhas que abre o circuito. |
| `Resilience:CircuitBreakerMinimumThroughput` | 100 | Número mínimo de requisições antes de avaliar o circuito. |
| `Resilience:CircuitBreakerSamplingDuration` | 30s | Janela de amostragem; precisa ser pelo menos 2x o `AttemptTimeout` (ajustada automaticamente se omitida). |
| `Resilience:CircuitBreakerBreakDuration` | 5s | Tempo que o circuito fica aberto. |

> O retry só acontece para 408, 429, 5xx, falhas de rede e timeout de tentativa. Erros 4xx de negócio nunca são repetidos.
>
> As chaves liga/desliga (`Enabled`, `PropagateCorrelationId`, `EnableLogging`, `HandlerLifetime`) são lidas uma única vez, quando o client é registrado.

**Desligar a resiliência**

```json
"Resilience": { "Enabled": false }
```

**Permitir retry em POST** (somente se a API for idempotente)

```json
"Resilience": { "RetryUnsafeMethods": true }
```

**Sobrescrever por ambiente** (variável de ambiente)

```bash
HttpClients__Catalog__BaseAddress=https://catalog-staging/api
```

### Opções globais

Valem para todos os clients. Chame antes ou depois dos `AddHttpService`.

```csharp
builder.Services.AddHttpBuildingBlock(o =>
{
    o.CorrelationIdHeaderName = "X-Request-Id";                             // padrão: X-Correlation-Id
    o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());  // padrão: JsonSerializerDefaults.Web
});
```

---

## Registro

Todas as sobrecargas retornam o `IHttpClientBuilder` padrão do .NET, então é possível encadear outras configurações.

### AddHttpService com interface

```csharp
// Via appsettings
services.AddHttpService<ICatalogClient, CatalogClient>(config.GetSection("HttpClients:Catalog"));

// Via código
services.AddHttpService<ICatalogClient, CatalogClient>(s => s.BaseAddress = new Uri("https://catalog-api/"));
```

### AddHttpService sem interface

```csharp
services.AddHttpService<CatalogClient>(config.GetSection("HttpClients:Catalog"));
services.AddHttpService<CatalogClient>(s => s.BaseAddress = new Uri("https://catalog-api/"));
```

### AddHttpService nomeado

Use quando não houver uma classe de client. Veja [Clients nomeados](#clients-nomeados).

```csharp
services.AddHttpService("Identity", config.GetSection("HttpClients:Identity"));
services.AddHttpService("Identity", s => s.BaseAddress = new Uri("https://identity-api/"));
```

### AddAccessTokenHandler

Preenche o header `Authorization` em todas as requisições do client.

```csharp
// Com um provider (veja Autenticação)
services.AddHttpService<IPaymentsClient, PaymentsClient>(section)
    .AddAccessTokenHandler<PaymentsTokenProvider>();

// Com uma função
services.AddHttpService<IPaymentsClient, PaymentsClient>(section)
    .AddAccessTokenHandler((sp, ct) => sp.GetRequiredService<ITokenCache>().GetAsync("payments", ct));

// Com outro scheme
    .AddAccessTokenHandler<MyProvider>(scheme: "Token");
```

### Extensões do IHttpClientBuilder

Qualquer extensão do .NET pode ser encadeada:

```csharp
services.AddHttpService<ILegacyClient, LegacyClient>(section)
    .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { /* proxy, certificado */ })
    .AddHttpMessageHandler<TenantHeaderHandler>();
```

---

## HttpServiceBase

Classe base dos clients tipados. Os caminhos são **relativos ao `BaseAddress`**: a `/` inicial é ignorada, exceto em URLs absolutas `http(s)://`.

```csharp
public sealed class CatalogClient(HttpClient http, IHttpSerializer serializer)
    : HttpServiceBase(http, serializer), ICatalogClient
{ ... }
```

### GetAsync

```csharp
GetAsync<ProductDto>($"products/{id}", ct);
```

### PostAsync

```csharp
PostAsync<CreateProduct, ProductDto>("products", request, ct);  // com resposta tipada
PostAsync("products/import", request, ct);                      // ignora o corpo da resposta
```

### PutAsync e PatchAsync

```csharp
PutAsync<UpdateProduct, ProductDto>($"products/{id}", request, ct);
PatchAsync($"products/{id}", new { Price = 10m }, ct);
```

### DeleteAsync

```csharp
DeleteAsync($"products/{id}", ct);
DeleteAsync<DeletedDto>($"products/{id}", ct);
```

### Request

Abre o [request builder](#request-builder) para chamadas que precisam de query string, headers, timeout ou outro tipo de corpo.

```csharp
Request("products").WithQuery("page", 1).GetAsync<List<ProductDto>>(ct);
```

---

## Request builder

Os métodos podem ser encadeados em qualquer ordem e terminam em um [método de envio](#métodos-de-envio).

### WithQuery

```csharp
Request("products")
    .WithQuery("q", "café")           // ?q=caf%C3%A9
    .WithQuery("page", 2)             // &page=2
    .WithQuery("minPrice", 10.5m)     // &minPrice=10.5 (cultura invariante)
    .WithQuery("since", DateOnly.Parse("2026-01-31"))  // &since=2026-01-31
    .WithQuery("status", Status.Active)               // &status=Active
    .WithQuery("category", null)      // ignorado
```

Também aceita um dicionário:

```csharp
Request("products").WithQuery(new Dictionary<string, object?> { ["page"] = 1, ["size"] = 20 })
```

### WithQueryValues

Parâmetro repetido:

```csharp
Request("products").WithQueryValues("id", [1, 2, 3])   // ?id=1&id=2&id=3
```

### WithHeader

```csharp
Request("orders").WithHeader("X-Tenant", tenantId)   // valor null é ignorado
```

### WithBearerToken e WithAuthorization

Valem apenas para esta requisição e têm prioridade sobre o `AddAccessTokenHandler`.

```csharp
Request("me").WithBearerToken(userToken)
Request("legacy").WithAuthorization("Basic", base64Credentials)
```

### WithBody

Serializa o objeto em JSON:

```csharp
Request("products").WithBody(new CreateProduct("Café", 12.9m)).PostAsync<ProductDto>(ct);
```

### WithFormUrlEncoded

```csharp
Request("connect/token")
    .WithFormUrlEncoded(new Dictionary<string, string> { ["grant_type"] = "client_credentials" })
    .PostAsync<TokenResponse>(ct);
```

### WithContent

Aceita qualquer `HttpContent` (multipart, stream, texto). Recebe uma função porque o conteúdo é recriado a cada envio.

```csharp
Request("files")
    .WithContent(() => new MultipartFormDataContent { { new StreamContent(File.OpenRead(path)), "file", "doc.pdf" } })
    .PostAsync(ct);
```

### WithTimeout

Timeout só desta chamada:

```csharp
Request("reports").WithTimeout(TimeSpan.FromSeconds(3)).GetAsync<ReportDto>(ct);
```

### Métodos de envio

Com `<T>`, a resposta é desserializada. Sem `<T>`, o corpo da resposta é ignorado.

| Com resposta | Sem resposta |
|---|---|
| `GetAsync<T>(ct)` | `GetAsync(ct)` |
| `PostAsync<T>(ct)` | `PostAsync(ct)` |
| `PutAsync<T>(ct)` | `PutAsync(ct)` |
| `PatchAsync<T>(ct)` | `PatchAsync(ct)` |
| `DeleteAsync<T>(ct)` | `DeleteAsync(ct)` |

Tipos especiais de `T`:

```csharp
GetAsync<string>("health", ct);       // corpo como texto
GetAsync<byte[]>("logo.png", ct);     // corpo como bytes
```

### SendAsync

Para outros métodos HTTP:

```csharp
Request("products/1").SendAsync(HttpMethod.Head, ct);
Request("products").SendAsync<OptionsDto>(HttpMethod.Options, ct);
```

### SendRawAsync

Devolve o `HttpResponseMessage` sem tratamento, útil para download ou streaming. **Você é responsável pelo `Dispose`.**

```csharp
using var response = await Request($"reports/{id}.pdf").SendRawAsync(HttpMethod.Get, cancellationToken: ct);
await using var stream = await response.Content.ReadAsStreamAsync(ct);
```

### Clients nomeados

O builder também é uma extensão de qualquer `HttpClient`:

```csharp
var client = httpClientFactory.CreateClient("Identity");
var result = await client.Request("connect/userinfo").GetAsync<UserInfo>(ct);
```

---

## HttpResult

Toda chamada devolve um `HttpResult` (sem corpo) ou um `HttpResult<T>` (com corpo). Falhas não lançam exceção, **exceto o cancelamento feito por quem chamou** (`OperationCanceledException`).

### IsSuccess e IsFailure

```csharp
if (result.IsFailure)
    return Results.Problem(result.Error.Message);   // Error não é nulo aqui
```

### Value, StatusCode e Headers

```csharp
result.Value                     // T? (null em 204 No Content)
result.StatusCode                // HttpStatusCode? (null se não houve resposta)
result.Headers["ETag"]           // headers da resposta, sem diferenciar maiúsculas
```

### EnsureSuccess e GetValueOrThrow

Lançam `HttpServiceException` em caso de falha:

```csharp
result.EnsureSuccess();
var product = result.GetValueOrThrow();
```

### GetValueOrDefault

```csharp
var products = result.GetValueOrDefault([]);   // retorna o fallback se falhar
```

### Match

```csharp
return result.Match(
    product => Results.Ok(product),
    error   => Results.Problem(error.Message));
```

### Map

```csharp
HttpResult<string> name = result.Map(p => p!.Name);   // o erro é preservado se falhar
```

---

## HttpError

Disponível em `result.Error` quando `IsFailure` é verdadeiro.

| Membro | Conteúdo |
|---|---|
| `Kind` | Tipo da falha (veja abaixo). |
| `Message` | Mensagem pronta para log; usa o `detail` ou `title` do Problem Details. |
| `StatusCode` | Status HTTP, ou `null` se não houve resposta. |
| `Content` | Corpo bruto da resposta de erro. |
| `ProblemDetails` | Erro no padrão RFC 9457, quando a API usa esse formato. |
| `Exception` | Exceção original (em timeout, falha de rede ou desserialização). |

### Kind

| `HttpErrorKind` | Quando ocorre | `StatusCode` |
|---|---|---|
| `UnsuccessfulStatusCode` | A API respondeu 4xx ou 5xx. | preenchido |
| `Timeout` | Estourou `WithTimeout`, `Timeout` ou um dos timeouts da resiliência. | `null` |
| `ConnectionFailure` | Erro de DNS, conexão recusada ou TLS. | `null` |
| `CircuitBreakerOpen` | O circuito está aberto; a chamada nem foi enviada. | `null` |
| `Deserialization` | Resposta 2xx com um JSON incompatível com o DTO. | preenchido |

```csharp
if (result.Error?.Kind == HttpErrorKind.Timeout) { ... }
if (result.Error?.StatusCode == HttpStatusCode.NotFound) { ... }
```

### ProblemDetails

```csharp
var problem = result.Error.ProblemDetails;
problem?.Title;                      // "Dados inválidos"
problem?.GetValidationErrors();      // { "Name": ["O nome é obrigatório."] }
problem?.Extensions["traceId"];      // campos extras
```

### ReadContentAs

Para APIs que retornam erros num formato próprio:

```csharp
var error = result.Error.ReadContentAs<PaymentsError>();   // null se o corpo não for compatível
```

### HttpServiceException

Lançada por `EnsureSuccess()` e `GetValueOrThrow()`:

```csharp
catch (HttpServiceException ex) when (ex.StatusCode == HttpStatusCode.NotFound) { ... }
// ex.Kind, ex.Error
```

---

## Correlation id

O header `X-Correlation-Id` é enviado automaticamente. O valor é resolvido nesta ordem:

1. `CorrelationContext`;
2. o trace id da `Activity` atual (OpenTelemetry);
3. um novo GUID.

**Propagar o id da requisição de entrada**

```csharp
app.Use(async (context, next) =>
{
    var id = context.Request.Headers["X-Correlation-Id"].FirstOrDefault() ?? Guid.NewGuid().ToString("N");
    using (CorrelationContext.BeginScope(id))
        await next(context);
});
```

**Em consumers de mensageria**

```csharp
using (CorrelationContext.BeginScope(message.CorrelationId))
{
    await HandleAsync(message, ct);
}
```

**Provider próprio**

```csharp
public sealed class MyCorrelationIdProvider : ICorrelationIdProvider
{
    public string? GetCorrelationId() => /* ... */;
}

builder.Services.AddSingleton<ICorrelationIdProvider, MyCorrelationIdProvider>();
```

---

## Autenticação

Implemente `IAccessTokenProvider` e registre-o com [AddAccessTokenHandler](#addaccesstokenhandler).

```csharp
public sealed class PaymentsTokenProvider(ITokenService tokens) : IAccessTokenProvider
{
    public ValueTask<string?> GetAccessTokenAsync(CancellationToken ct = default) =>
        tokens.GetClientCredentialsTokenAsync("payments.write", ct);
}
```

**Provider com cache**: registre o provider como singleton **antes** do `AddAccessTokenHandler`. Sem isso, ele é transient e o cache se perde.

```csharp
builder.Services.AddSingleton<PaymentsTokenProvider>();
```

**Repassar o token do usuário**

```csharp
public sealed class ForwardUserToken(IHttpContextAccessor accessor) : IAccessTokenProvider
{
    public ValueTask<string?> GetAccessTokenAsync(CancellationToken ct = default)
    {
        var header = accessor.HttpContext?.Request.Headers.Authorization.ToString();
        return ValueTask.FromResult(header?.StartsWith("Bearer ") == true ? header[7..] : null);
    }
}
```

> Não injete serviços `Scoped` (como `DbContext`) no provider: os handlers rodam num escopo de DI próprio. Use `IHttpContextAccessor`.

| Cenário | Como fazer |
|---|---|
| Chave de API fixa | `DefaultHeaders: { "X-Api-Key": "..." }` |
| Token de serviço | Implementar `IAccessTokenProvider` + `AddAccessTokenHandler` |
| Token do usuário | Provider com `IHttpContextAccessor` |
| Token numa única chamada | `.WithBearerToken(token)` |

---

## Serialização

O padrão é `System.Text.Json` com `JsonSerializerDefaults.Web`: camelCase e leitura sem diferenciar maiúsculas.

**Customizar o JSON**: veja [Opções globais](#opções-globais).

**Usar outro formato**

```csharp
public sealed class XmlHttpSerializer : IHttpSerializer
{
    public string MediaType => "application/xml";
    public HttpContent CreateContent<T>(T value) => /* ... */;
    public Task<T?> DeserializeAsync<T>(HttpContent content, CancellationToken ct = default) => /* ... */;
}

builder.Services.AddSingleton<IHttpSerializer, XmlHttpSerializer>();
```

---

## Testes

**Regra de negócio**: faça mock da interface (`ICatalogClient`).

**O client em si**: troque apenas a rede, usando um handler fake.

```csharp
var handler = new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
{
    Content = JsonContent.Create(new { id = 1, name = "Café" }),
});

var services = new ServiceCollection().AddLogging();
services.AddHttpService<ICatalogClient, CatalogClient>(s =>
    {
        s.BaseAddress = new Uri("https://fake/");
        s.Resilience.Enabled = false;
    })
    .ConfigurePrimaryHttpMessageHandler(() => handler);

var client = services.BuildServiceProvider().GetRequiredService<ICatalogClient>();
```

```csharp
public sealed class FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
        Task.FromResult(respond(request));
}
```

**Com WebApplicationFactory**: o nome interno de um client tipado é o nome completo da interface.

```csharp
services.AddHttpClient(typeof(ICatalogClient).FullName!)
    .ConfigurePrimaryHttpMessageHandler(() => handler);
```

---

## Troubleshooting

| Sintoma | Causa | Correção |
|---|---|---|
| A aplicação não sobe: `BaseAddress deve ser uma URL absoluta` | `BaseAddress` vazia ou relativa | Confira a seção passada para `GetSection`. |
| A URL perde o `/api` | Montagem manual da URL | Use caminhos relativos, como `products/1`. |
| `Unable to resolve service for type 'ICatalogClient'` | O `AddHttpService` não foi chamado | Use `AddHttpService<ICatalogClient, CatalogClient>(...)`. |
| `Kind = Timeout` frequente | Timeout menor que o tempo de resposta do serviço | Ajuste `AttemptTimeout` e `TotalRequestTimeout`. |
| `Kind = Deserialization` | O DTO não corresponde ao JSON | Compare com a resposta real; para enums como texto, use `JsonStringEnumConverter`. |
| POST com 503 não foi repetido | Retry em métodos não idempotentes vem desligado | Comportamento esperado. Use `RetryUnsafeMethods` apenas com idempotência. |
| A mesma chamada aparece várias vezes no log | Client registrado duas vezes | Registre cada client apenas uma vez. |
| Token é buscado a cada chamada | Provider registrado como transient | Registre-o com `AddSingleton<Provider>()` antes do `AddAccessTokenHandler`. |
| O correlation id muda entre os serviços | Falta o middleware | Adicione o middleware da seção [Correlation id](#correlation-id). |
