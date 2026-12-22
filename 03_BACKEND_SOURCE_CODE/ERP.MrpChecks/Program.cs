using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using ERP.Business;
using ERP.DataAccess;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.AspNetCore.Authentication.JwtBearer;

int passed = 0;
void Check(bool ok, string name) { if (!ok) throw new Exception("FAIL: " + name); passed++; Console.WriteLine("PASS: " + name); }
async Task Reject(Func<Task> action, int status, string name)
{
    try
    {
        await action();
    }

    catch (BusinessException e) when (e.Status == status) { Check(true, name); return; }
    throw new Exception("Expected rejection: " + name);
}
var tenant = Guid.NewGuid();
var product = Guid.NewGuid();
var date = BusinessCalendar.Today();
var valid = new ForecastResponse
{
    SchemaVersion = 1,
    TenantId = tenant,
    ProductId = product,
    HorizonDays = 30,
    TrainedThrough = date.AddDays(-1),
    SelectedModel = "xgboost",
    TotalPredictedQuantity = 75m,
    DailyForecast = Enumerable.Range(0, 30).Select(i => new ForecastDay { Date = date.AddDays(i), Quantity = 2.5m }).ToList(),
    TestMetrics = new() { Xgboost = new() { Mae = 2, Rmse = 3, MapePercent = 12.5 }, SeasonalNaive = new() { Mae = 4, Rmse = 5 } }
};
var key = new string('k', 40);
var settings = new ForecastSettings(new Uri("http://127.0.0.1:8000/"), new Dictionary<Guid, string> { [tenant] = key },
    TimeSpan.FromSeconds(1));
ForecastClient Client(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) =>
    new(new HttpClient(new StubHandler(send)), settings);
ForecastClient From(ForecastResponse response) =>
    Client((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
    {
        Content = new StringContent(JsonSerializer.Serialize(response))
    }));
var verified = Client((request, _) =>
{
    Check(request.RequestUri!.AbsolutePath == $"/v1/forecast/{product}" && request.Headers.GetValues("X-Tenant-Id")
        .Single() == tenant.ToString() &&
          request.Headers.Authorization?.Parameter == key, "tenant-scoped HTTP request");
    return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(valid)) });
});
var parsed = await verified.Get(tenant, product, date, default);
Check(parsed.DailyForecast.Count == 30 && parsed.TestMetrics.Xgboost.MapePercent == 12.5 &&
    parsed.TestMetrics.SeasonalNaive.MapePercent is null, "valid forecast contract and nullable MAPE");
var invalid = new (string Name, ForecastResponse Response)[]
{
    ("wrong tenant rejected", valid with { TenantId = Guid.NewGuid() }),
    ("wrong product rejected", valid with { ProductId = Guid.NewGuid() }),
    ("wrong schema rejected", valid with { SchemaVersion = 2 }),
    ("stale history rejected", valid with { TrainedThrough = date.AddDays(-2) }),
    ("wrong horizon rejected", valid with { HorizonDays = 29 }),
    ("partial forecast rejected", valid with { DailyForecast = valid.DailyForecast.Take(29).ToList() }),
    ("unknown model rejected", valid with { SelectedModel = "unknown" }),
    ("total mismatch rejected", valid with { TotalPredictedQuantity = 76 }),
    ("negative total rejected", valid with { TotalPredictedQuantity = -75 }),
    ("negative quantities rejected",
        valid with { DailyForecast = valid.DailyForecast.Select((x, i) => i == 0 ? x with { Quantity = -1 } : x).ToList() }),
    ("out of order days rejected", valid with { DailyForecast = valid.DailyForecast.AsEnumerable().Reverse().ToList() }),
    ("invalid metrics rejected", valid with { TestMetrics = valid.TestMetrics with { Xgboost = new() { Mae = -1, Rmse = 0 } } })
};
foreach (var bad in invalid) await Reject(async () => { await From(bad.Response).Get(tenant, product, date, default); }, 502, bad.Name);
foreach (var pair in new[] { (401, 502), (404, 502), (422, 422), (429, 503), (503, 503), (500, 502) })
    await Reject(async () =>
    {
        await Client((_, _) => Task.FromResult(new HttpResponseMessage((HttpStatusCode)pair.Item1)))
        .Get(tenant, product, date, default);
    }, pair.Item2, $"upstream HTTP {pair.Item1} handled");
await Reject(async () => { await Client((_, _) => throw new HttpRequestException()).Get(tenant, product, date, default); }, 503,
    "unreachable AI does not become zero demand");
await Reject(async () =>
{
    await Client((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{}") }))
    .Get(tenant, product, date, default);
}, 502, "missing JSON fields rejected");
await Reject(async () =>
{
    await Client((_, _) =>
    Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(new string('x', 65537)) }))
    .Get(tenant, product, date, default);
}, 502, "oversized JSON rejected");
await Reject(async () =>
{
    await Client(async (_, ct) => { await Task.Delay(Timeout.Infinite, ct); return new HttpResponseMessage(); })
    .Get(tenant, product, date, default);
}, 503, "AI deadline enforced");
await Reject(async () => { await From(valid).Get(Guid.NewGuid(), product, date, default); }, 503, "unconfigured tenant rejected");
using (var cancelled = new CancellationTokenSource())
{
    cancelled.Cancel();
    try
    {
        await Client(async (_, ct) => { await Task.Delay(Timeout.Infinite, ct); return new HttpResponseMessage(); })
            .Get(tenant, product, date, cancelled.Token);
        throw new Exception("Cancellation swallowed");
    }

    catch (OperationCanceledException) { Check(true, "caller cancellation preserved"); }
}
Console.WriteLine($"SUCCESS: {passed} offline forecast checks");

var e2eJson = Environment.GetEnvironmentVariable("ERP_E2E_CONFIG");
if (e2eJson is null) return;
var config = JsonSerializer.Deserialize<E2eConfig>(e2eJson) ?? throw new Exception("Missing E2E config");
if (!System.Text.RegularExpressions.Regex.IsMatch(config.DatabaseName,
    @"\AERP_Phase3_Test_[a-f0-9]{32}\z"))
    throw new Exception("Unsafe test target");
var currentTenant = new TestTenant(config.TenantId);
ErpDbContext Open() => new(new DbContextOptionsBuilder<ErpDbContext>().UseSqlServer(config.ConnectionString).Options, currentTenant);
await using (var db = Open())
{
    if (db.Database.GetDbConnection().Database != config.DatabaseName)
        throw new Exception("Incorrect DB target");
}
using var rsa = System.Security.Cryptography.RSA.Create(2048);
var signingKey = new RsaSecurityKey(rsa) { KeyId = "e2e-only" };
var app = ErpApplication.Build(new[] { "--Jwt:Authority", "https://issuer.example", "--Jwt:Audience", "erp-test",
    "--ConnectionStrings:ERP", config.ConnectionString, "--Ai:BaseUrl", config.BaseUrl,
    $"--Ai:TenantKeys:{config.TenantId}", config.ServiceKey }, b =>
{
    b.WebHost.UseUrls("http://127.0.0.1:0");
    b.Services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, o =>
    {
        var metadata = new OpenIdConnectConfiguration { Issuer = "https://issuer.example" };
        metadata.SigningKeys.Add(signingKey);
        o.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(metadata);
    });
});
await app.StartAsync();
try
{
    var address = app.Services.GetRequiredService<Microsoft.AspNetCore.Hosting.Server.IServer>().Features
        .Get<Microsoft.AspNetCore.Hosting.Server.Features.IServerAddressesFeature>()!.Addresses.Single();
    using var http = new HttpClient { BaseAddress = new Uri(address), Timeout = TimeSpan.FromSeconds(90) };
    string Token(Guid tid, string role)
    {
        var token = new System.IdentityModel.Tokens.Jwt.JwtSecurityToken("https://issuer.example", "erp-test",
            new[] { new System.Security.Claims.Claim("sub", Guid.NewGuid().ToString()), new("tenant_id", tid.ToString()),
                new("role", role) },
            DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow.AddMinutes(10),
                new SigningCredentials(signingKey, SecurityAlgorithms.RsaSha256));
        return new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().WriteToken(token);
    }

    async Task<MrpResult?> Send(MrpRequest request, int expected, string label, Guid? tid = null, string? role = "Operator")
    {
        http.DefaultRequestHeaders.Authorization = role is null ? null : new("Bearer", Token(tid ?? config.TenantId, role));
        using var response = await http.PostAsJsonAsync("/api/mrp/suggestions", request);
        Check((int)response.StatusCode == expected, label + $" ({(int)response.StatusCode})");
        return expected == 200 ? await response.Content.ReadFromJsonAsync<MrpResult>() : null;
    }

    var plan = new MrpRequest(config.ProductIds.Select(id => new MrpInput(id, 30, 0)).ToList());
    await Send(plan, 401, "MRP requires JWT", role: null);
    await Send(plan, 403, "MRP requires planner role", role: "Viewer");
    await Send(plan, 404, "MRP tenant isolation", tid: Guid.NewGuid());
    await Send(new(new() { new(config.ProductIds[0], 0, 0) }), 400, "invalid lead time rejected");
    await Send(new(new() { plan.Items[0], plan.Items[0] }), 400, "duplicate planning product rejected");
    await Send(new(new() { new(Guid.NewGuid(), 30, 0) }), 404, "missing planning product rejected");
    var result = (await Send(plan, 200, "JWT -> .NET -> Python -> MSSQL -> recommendation"))!;
    Check(result.Suggestions.Count == 3 && result.IncomingQuantitySource == "planner_input", "complete purchase recommendation list");
    foreach (var item in result.Suggestions)
        Check(item.CurrentStock == 100 && item.SafetyStock == 50 &&
              item.SuggestedPurchaseQuantity == decimal.Ceiling(Math.Max(0, item.PredictedDemand + 50 - 100)),
              "recommendation formula " + item.Code);
    Check(result.Suggestions.All(x => x.ModelUnderperformsBaseline == (x.SelectedModelTestMae > x.BaselineTestMae) &&
        x.SelectedModelTestRmse >= x.SelectedModelTestMae && x.BaselineTestRmse >= x.BaselineTestMae),
            "holdout comparison visible to planner");
    var shortPlan = (await Send(new(new() { new(config.ProductIds[0], 7, 0) }), 200, "lead time window supported"))!;
    Check(shortPlan.Suggestions[0].PredictedDemand < result.Suggestions[0].PredictedDemand, "7-day demand uses only first 7 forecast days");
    var incoming = (await Send(new(new() { new(config.ProductIds[0], 30, 1000000) }), 200, "confirmed incoming stock supported"))!;
    Check(incoming.Suggestions[0].SuggestedPurchaseQuantity == 0, "adequate incoming stock yields zero purchase");
    var liveSettings = new ForecastSettings(new Uri(config.BaseUrl), new Dictionary<Guid, string> { [config.TenantId] = config.ServiceKey },
        TimeSpan.FromSeconds(30));
    var liveClient = new ForecastClient(new HttpClient(), liveSettings);
    var brokenClient = new ForecastClient(new HttpClient(),
        liveSettings with { TenantKeys = new Dictionary<Guid, string> { [config.TenantId] = new string('x', 40) } });
    await Reject(async () => { await brokenClient.Get(config.TenantId, config.ProductIds[0], date, default); }, 502,
        "real Python rejects wrong service key");
    await using (var db = Open())
    {
        var changing = new ChangingClient(liveClient, async () =>
        {
            await using var other = Open();
            var p = await other.Products.SingleAsync(x => x.Id == config.ProductIds[0]);
            p.Name += " changed";
            await other.SaveChangesAsync();
        });
        await Reject(async () =>
        {
            await new MrpService(db, currentTenant, changing, TimeProvider.System)
            .Suggest(new(new() { new(config.ProductIds[0], 30, 0) }), default);
        }, 409, "changed stock snapshot rejected");
    }

    await using (var db = Open())
    {
        Check(await db.StockMovements.CountAsync() == config.StockMovementCount &&
              await db.AccountMovements.CountAsync() == config.AccountMovementCount &&
              await db.Products.AllAsync(x => x.CurrentStock == 100), "MRP creates no invoice, movement or stock mutation");
    }

    Directory.CreateDirectory(config.ArtifactDirectory);
    await File.WriteAllTextAsync(Path.Combine(config.ArtifactDirectory, "Mrp_E2E_Result.json"),
        JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
    Console.WriteLine($"SUCCESS: {passed} total forecast/MRP checks");
}
finally { await app.StopAsync(); await app.DisposeAsync(); }

sealed class StubHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) => send(request, ct);
}
sealed class ChangingClient(IForecastClient inner, Func<Task> change) : IForecastClient
{
    public async Task<ForecastResponse> Get(Guid tenant, Guid product, DateOnly date, CancellationToken ct)
    {
        var result = await inner.Get(tenant, product, date, ct);
        await change();
        return result;
    }
}
sealed record TestTenant(Guid TenantId) : ICurrentTenant { public Guid? UserId => Guid.NewGuid(); }
sealed record E2eConfig(string DatabaseName, string ConnectionString, string BaseUrl, Guid TenantId, string ServiceKey,
    List<Guid> ProductIds, int StockMovementCount, int AccountMovementCount, string ArtifactDirectory);
