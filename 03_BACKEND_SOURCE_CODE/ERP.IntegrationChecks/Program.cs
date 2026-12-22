using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using ERP.Business;
using ERP.DataAccess;
using ERP.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using FluentValidation;

var name = "ERP_Phase2_Test_" + Guid.NewGuid().ToString("N");
var connection = $"Server=(localdb)\\MSSQLLocalDB;Database={name};Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True";
var tenant = new Tenant(Guid.NewGuid());
ErpDbContext Open(Tenant? t = null) => new(new DbContextOptionsBuilder<ErpDbContext>().UseSqlServer(connection).Options, t ?? tenant);
int passed = 0;
void Check(bool condition, string label)
{
    if (!condition)
        throw new Exception("FAIL: " + label);
    Console.WriteLine("PASS: " + label);
    passed++;
}
async Task Reject(Func<Task> action, string label)
{
    try
    {
        await action();
    }

    catch (Exception ex) when (ex is BusinessException or DbUpdateConcurrencyException or InvalidOperationException or ValidationException) { Check(true, label); return; }
    throw new Exception("Expected rejection: " + label);
}
Console.WriteLine("Dedicated test database: " + name);
try
{
    await Phase11Checks.Upgrade(connection);
    await using (var db = Open())
    {
        await db.Database.MigrateAsync();
        Check(!db.Database.HasPendingModelChanges(), "migration matches model");
    }

    if (args.Contains("--phase15"))
    {
        await Phase7Checks.Run(connection);
        await Phase15Checks.Run(connection);
        await Phase16Checks.Run(connection);
        return;
    }

    if (args.Contains("--performance"))
    {
        await PerformanceChecks.Run(connection);
        return;
    }

    Guid productId, accountId;
    await using (var db = Open())
    {
        var s = new MasterService(db);
        productId = (await s.Create(new ProductWrite("P1", "Product", "ADET", 0), default)).Id;
        accountId = (await s.Create(new AccountWrite("A1", "Account"), default)).Id;
    }

    InvoiceWrite Request(InvoiceType type, decimal qty, string key) =>
        new(key, key, accountId, type, DateTimeOffset.UtcNow, new() { new(productId, qty, 10, 20) });
    async Task<InvoiceView> Draft(InvoiceWrite r)
    {
        await using var db = Open();
        return await new InvoiceService(db, tenant).Create(r, default);
    }

    async Task<InvoiceView> Post(InvoiceView i)
    {
        await using var db = Open();
        return await new InvoiceService(db, tenant).Post(i.Id, i.RowVersion, default);
    }

    var purchaseRequest = Request(InvoiceType.Purchase, 10, "BUY");
    var buy = await Draft(purchaseRequest);
    Check((await Draft(purchaseRequest)).Id == buy.Id, "idempotent draft retry");
    await Reject(async () => { await Draft(purchaseRequest with { Number = "DIFFERENT" }); }, "idempotency payload conflict");
    await using (var db = Open())
        Check((await db.Products.SingleAsync()).CurrentStock == 0, "draft has no stock effect");
    buy = await Post(buy);
    await Post(buy);
    await using (var db = Open())
    {
        Check((await db.Products.SingleAsync()).CurrentStock == 10, "purchase receipt and repeat posting");
        Check((await db.Accounts.SingleAsync()).CurrentBalance == -120, "purchase credit including tax");
    }

    var sale = await Post(await Draft(Request(InvoiceType.Sale, 3, "SELL")));
    await using (var db = Open())
    {
        Check((await db.Products.SingleAsync()).CurrentStock == 7, "sale stock issue");
        Check((await db.Accounts.SingleAsync()).CurrentBalance == -84, "sale debit including tax");
    }

    await using (var db = Open(new Tenant(Guid.NewGuid())))
    {
        Check(!await db.Products.AnyAsync() && !await db.Invoices.AnyAsync(), "tenant read isolation");
        db.Products.Add(new Product { TenantId = tenant.TenantId, Code = "BAD", Name = "Bad" });
        await Reject(() => db.SaveChangesAsync(), "cross tenant write rejected");
    }

    var oversell = await Draft(Request(InvoiceType.Sale, 100, "TOO_MUCH"));
    await Reject(async () => { await Post(oversell); }, "insufficient stock rolls back");
    await using (var db = Open())
        Check((await db.Invoices.SingleAsync(x => x.Id == oversell.Id)).Status == InvoiceStatus.Draft
            && await db.StockMovements.CountAsync() == 2, "failed posting leaves no partial ledger");

    var one = await Draft(Request(InvoiceType.Sale, 5, "RACE1"));
    var two = await Draft(Request(InvoiceType.Sale, 5, "RACE2"));
    await using (var a = Open())
    await using (var b = Open())
    {
        await a.Products.LoadAsync();
        await b.Products.LoadAsync();
        await a.Accounts.LoadAsync();
        await b.Accounts.LoadAsync();
        await new InvoiceService(a, tenant).Post(one.Id, one.RowVersion, default);
        await Reject(async () => { await new InvoiceService(b, tenant).Post(two.Id, two.RowVersion, default); },
            "stale concurrent stock version rejected");
    }

    await using (var db = Open())
        Check((await db.Products.SingleAsync()).CurrentStock == 2 && await db.StockMovements.CountAsync() == 3
            && (await db.Invoices.SingleAsync(x => x.Id == two.Id)).Status == InvoiceStatus.Draft,
            "concurrency failure rolls back all changes");
    await using (var db = Open())
    {
        sale = await new InvoiceService(db, tenant).Cancel(sale.Id, sale.RowVersion, default);
    }

    await using (var db = Open())
    {
        await new InvoiceService(db, tenant).Cancel(sale.Id, sale.RowVersion, default);
        Check((await db.Products.SingleAsync()).CurrentStock == 5 && await db.StockMovements.CountAsync() == 4,
            "reversal restores stock exactly once");
    }

    await using (var db = Open())
    {
        var movement = await db.StockMovements.FirstAsync();
        movement.Quantity = 123;
        await Reject(() => db.SaveChangesAsync(), "ledger mutation rejected");
    }

    await using (var db = Open())
    {
        var invoice = await db.Invoices.SingleAsync(x => x.Id == buy.Id);
        invoice.GrandTotal = 1;
        await Reject(() => db.SaveChangesAsync(), "posted financial fields immutable");
    }

    await Reject(() => new InvoiceValidator().ValidateAndThrowAsync(purchaseRequest with { Items = new() { new(productId, 0, 10, 20) } }),
        "invalid quantity rejected");
    await using (var db = Open())
    {
        var v = await new MasterService(db).Product(productId, default);
        await Reject(async () =>
        {
            await new MasterService(db)
            .Update(productId, new ProductWrite("P1", "Edited", "ADET", 0), new byte[8], default);
        }, "master stale version rejected");
    }

    await Phase6Checks.Run(connection);
    await Phase7Checks.Run(connection);
    await Phase10Checks.Run(connection);
    await Phase11Checks.Run(connection);
    await Phase12Checks.Run(connection);
    await Phase13Checks.Run(connection);
    await Phase14Checks.Run(connection);
    await Phase15Checks.Run(connection);
    await Phase16Checks.Run(connection);
    Console.WriteLine($"SUCCESS: {passed} integration checks");
}
finally
{
    SqlConnection.ClearAllPools();
    await using var db = Open();
    await db.Database.EnsureDeletedAsync();
    Console.WriteLine("Removed dedicated test database: " + name);
}

var rsa = System.Security.Cryptography.RSA.Create(2048);
var key = new Microsoft.IdentityModel.Tokens.RsaSecurityKey(rsa) { KeyId = "integration" };
var app = ErpApplication.Build(new[] { "--Jwt:Authority", "https://issuer.example", "--Jwt:Audience", "erp-test", "--ConnectionStrings:ERP",
    connection }, b =>
{
    b.WebHost.UseUrls("http://127.0.0.1:0");
    b.Services.PostConfigure<Microsoft.AspNetCore.Authentication.JwtBearer.JwtBearerOptions>(Microsoft.AspNetCore.Authentication.JwtBearer.JwtBearerDefaults.AuthenticationScheme, o =>
    {
        o.Configuration = new Microsoft.IdentityModel.Protocols.OpenIdConnect.OpenIdConnectConfiguration
        {
            Issuer = "https://issuer.example"
        };
        o.Configuration.SigningKeys.Add(key);
        o.ConfigurationManager = new Microsoft.IdentityModel.Protocols.StaticConfigurationManager<Microsoft.IdentityModel.Protocols.OpenIdConnect.OpenIdConnectConfiguration>(o.Configuration);
    });
});
await app.StartAsync();
try
{
    var url = app.Services.GetRequiredService<Microsoft.AspNetCore.Hosting.Server.IServer>().Features.Get<Microsoft.AspNetCore.Hosting.Server.Features.IServerAddressesFeature>()!.Addresses.Single();
    using var http = new HttpClient { BaseAddress = new Uri(url) };
    string Token(string role, string? tenantClaim, string audience = "erp-test", bool expired = false, bool wrongKey = false)
    {
        var claims = new List<System.Security.Claims.Claim> { new("sub", Guid.NewGuid().ToString()), new("role", role) };
        if (tenantClaim != null)
            claims.Add(new("tenant_id", tenantClaim));
        var signing = wrongKey ? new Microsoft.IdentityModel.Tokens.RsaSecurityKey(System.Security.Cryptography.RSA.Create(2048)) : key;
        var token = new System.IdentityModel.Tokens.Jwt.JwtSecurityToken("https://issuer.example", audience, claims,
            DateTime.UtcNow.AddHours(-2), expired ? DateTime.UtcNow.AddHours(-1) : DateTime.UtcNow.AddMinutes(5),
            new Microsoft.IdentityModel.Tokens.SigningCredentials(signing, Microsoft.IdentityModel.Tokens.SecurityAlgorithms.RsaSha256));
        return new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().WriteToken(token);
    }

    async Task Status(string? token, int expected, string label, bool invalidBody = false)
    {
        http.DefaultRequestHeaders.Authorization = token == null ? null
            : new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        using var response = await http.PostAsync("/api/products",
            new StringContent(invalidBody ? "{\"code\":\"\",\"name\":\"\",\"unit\":\"\",\"criticalStock\":-1}" : "{}",
            System.Text.Encoding.UTF8, "application/json"));
        Check((int)response.StatusCode == expected, label + " (" + (int)response.StatusCode + ")");
    }

    await Status(null, 401, "anonymous API rejected");
    await Status(Token("Viewer", tenant.TenantId.ToString()), 403, "viewer write rejected");
    await Status(Token("Admin", null), 403, "missing tenant rejected");
    await Status(Token("Admin", tenant.TenantId.ToString(), audience: "wrong"), 401, "wrong audience rejected");
    await Status(Token("Admin", tenant.TenantId.ToString(), expired: true), 401, "expired JWT rejected");
    await Status(Token("Admin", tenant.TenantId.ToString(), wrongKey: true), 401, "invalid signature rejected");
    await Status(Token("Operator", tenant.TenantId.ToString()), 400, "operator authenticated and DTO validated", true);
    Console.WriteLine($"SUCCESS: {passed} total SQL/HTTP checks");
}
finally { await app.StopAsync(); await app.DisposeAsync(); rsa.Dispose(); }
sealed record Tenant(Guid TenantId) : ICurrentTenant { public Guid? UserId => Guid.Parse("22222222-2222-2222-2222-222222222222"); }
