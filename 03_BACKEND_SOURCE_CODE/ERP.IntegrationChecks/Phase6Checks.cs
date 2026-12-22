using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.IdentityModel.Tokens.Jwt;
using ERP.Business;
using ERP.DataAccess;
using ERP.Entities;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

internal static class Phase6Checks
{
    public static async Task<int> Run(string connection)
    {
        int passed = 0;
        void Check(bool value, string label)
        {
            if (!value)
                throw new Exception("FAIL Phase6: " + label);
            passed++;
            Console.WriteLine("PASS Phase6: " + label);
        }
        var tenant = new TestTenant(Guid.NewGuid());
        var other = new TestTenant(Guid.NewGuid());
        ErpDbContext Open(TestTenant? t = null) =>
            new(new DbContextOptionsBuilder<ErpDbContext>().UseSqlServer(connection).Options, t ?? tenant);
        Guid p1, p2, account, foreignProduct, foreignAccount;
        await using (var db = Open())
        {
            var s = new MasterService(db);
            p1 = (await s.Create(new ProductWrite("P6-A", "Same name", "ADET", 0), default)).Id;
            p2 = (await s.Create(new ProductWrite("P6-B", "Same name", "ADET", 1), default)).Id;
            account = (await s.Create(new AccountWrite("P6-C", "Customer"), default)).Id;
            await s.Create(new AccountWrite("P6-D", "Supplier"), default);
        }
        await using (var db = Open(other))
        {
            var s = new MasterService(db);
            foreignProduct = (await s.Create(new ProductWrite("P6-SECRET", "Other tenant", "ADET", 0), default)).Id;
            foreignAccount = (await s.Create(new AccountWrite("P6-SECRET", "Other tenant"), default)).Id;
        }
        using var rsa = RSA.Create(2048);
        var key = new RsaSecurityKey(rsa) { KeyId = "phase6" };
        var app = ErpApplication.Build(new[] { "--Jwt:Authority", "https://phase6.example", "--Jwt:Audience", "phase6",
            "--ConnectionStrings:ERP", connection }, builder =>
        {
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            builder.Services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, o =>
            {
                o.Configuration = new OpenIdConnectConfiguration { Issuer = "https://phase6.example" };
                o.Configuration.SigningKeys.Add(key);
                o.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(o.Configuration);
            });
        });
        await app.StartAsync();
        try
        {
            var url = app.Services.GetRequiredService<Microsoft.AspNetCore.Hosting.Server.IServer>().Features.Get<Microsoft.AspNetCore.Hosting.Server.Features.IServerAddressesFeature>()!.Addresses.Single();
            using var http = new HttpClient { BaseAddress = new Uri(url) };
            void Login(string role, Guid? tenantId = null)
            {
                var token = new JwtSecurityToken("https://phase6.example", "phase6",
                    new[] { new Claim("sub", Guid.NewGuid().ToString()), new Claim("tenant_id", (tenantId ?? tenant.TenantId).ToString()),
                    new Claim("role", role) }, DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow.AddMinutes(5),
                    new SigningCredentials(key, SecurityAlgorithms.RsaSha256));
                http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", new JwtSecurityTokenHandler()
                    .WriteToken(token));
            }
            async Task<T> Get<T>(string path)
            {
                using var res = await http.GetAsync(path);
                res.EnsureSuccessStatusCode();
                return (await res.Content.ReadFromJsonAsync<T>())!;
            }
            async Task Status(HttpResponseMessage response, int expected, string label)
            {
                using (response)
                {
                    var body = await response.Content.ReadAsStringAsync();
                    Check((int)response.StatusCode == expected,
                        label + " [" + (int)response.StatusCode + "] " + (response.IsSuccessStatusCode ? "" : body));
                }
            }
            Login("Viewer");
            var products = await Get<PageResult<ProductView>>("/api/products");
            Check(products.TotalCount == 2 && products.Items.Count == 2 && products.Page == 1 && products.PageSize == 25,
                "default products page and tenant isolation");
            var first = await Get<PageResult<ProductView>>("/api/products?pageSize=1&sort=name");
            var second = await Get<PageResult<ProductView>>("/api/products?pageSize=1&page=2&sort=name");
            Check(first.Items.Single().Id != second.Items.Single().Id && first.TotalCount == 2, "deterministic tie pagination");
            Check((await Get<PageResult<ProductView>>("/api/products?search=P6-A")).Items.Single().Id == p1, "literal product search");
            Check((await Get<PageResult<ProductView>>("/api/products?search=%25")).TotalCount == 0, "percent search is literal");
            Check((await Get<PageResult<ProductView>>("/api/products?sort=code&desc=true")).Items.First().Id == p2,
                "descending product sort");
            Check((await Get<PageResult<ProductView>>("/api/products?criticalOnly=true")).TotalCount == 1,
                "critical stock filter excludes products without a threshold");
            Check((await Get<PageResult<ProductView>>("/api/products?page=99")).Items.Count == 0, "out of range page is empty");
            Check((await Get<PageResult<AccountView>>("/api/accounts?search=Customer&sort=balance")).Items.Single().Id == account,
                "account search and balance sort");
            foreach (var query in new[] { "page=0", "pageSize=101", "page=2147483647&pageSize=100", "sort=bad", "pageSize=0", "page=oops",
                "search=" + new string('a', 201) })
                await Status(await http.GetAsync("/api/products?" + query), 400,
                    "invalid paging/query rejected: " + query[..Math.Min(query.Length, 35)]);
            await Status(await http.GetAsync("/api/invoices?type=99"), 400, "invalid invoice type");
            await Status(await http.GetAsync("/api/invoices?status=99"), 400, "invalid invoice status");
            await Status(await http.GetAsync("/api/invoices?from=2026-02-01&to=2026-01-01"), 400, "invalid invoice date range");
            await Status(await http.GetAsync($"/api/products/{foreignProduct}/movements"), 404, "foreign product statement hidden");
            await Status(await http.GetAsync($"/api/accounts/{foreignAccount}/statement"), 404, "foreign account statement hidden");
            var empty = await Get<StatementView>($"/api/products/{p1}/movements");
            Check(empty.Opening == 0 && empty.Closing == 0 && empty.Movements.TotalCount == 0, "empty statement");
            var original = new InvoiceWrite("P6-INVOICE", "P6-IDEMPOTENCY", account, InvoiceType.Purchase,
                new DateTimeOffset(2026, 1, 10, 0, 0, 0, TimeSpan.Zero), new() { new(p1, 10, 10, 20) });
            Login("Operator");
            InvoiceView draft;
            using (var res = await http.PostAsJsonAsync("/api/invoices", original))
            {
                res.EnsureSuccessStatusCode();
                draft = (await res.Content.ReadFromJsonAsync<InvoiceView>())!;
            }
            var edited = original with { Number = "P6-EDITED", Items = new() { new(p1, 3, 10, 20), new(p2, 2, 5, 0) } };
            Login("Viewer");
            await Status(await http.PutAsJsonAsync($"/api/invoices/{draft.Id}", new InvoiceEdit(edited, draft.RowVersion)), 403,
                "viewer cannot edit draft");
            Login("Operator");
            await Status(await http.PutAsJsonAsync($"/api/invoices/{draft.Id}",
                new InvoiceEdit(edited with { Items = new() }, draft.RowVersion)), 400, "empty edited lines rejected");
            await Status(await http.PutAsJsonAsync($"/api/invoices/{draft.Id}", new InvoiceEdit(edited, new byte[1])), 400,
                "invalid edit rowversion");
            await Status(await http.PutAsJsonAsync($"/api/invoices/{draft.Id}",
                new InvoiceEdit(edited with { IdempotencyKey = "CHANGED" }, draft.RowVersion)), 409, "creation key immutable");
            await Status(await http.PutAsJsonAsync($"/api/invoices/{draft.Id}",
                new InvoiceEdit(edited with { AccountId = foreignAccount }, draft.RowVersion)), 404, "foreign edit account rejected");
            await Status(await http.PutAsJsonAsync($"/api/invoices/{draft.Id}",
                new InvoiceEdit(edited with { Items = new() { new(foreignProduct, 1, 1, 0) } }, draft.RowVersion)), 404,
                "foreign edit product rejected");
            InvoiceView updated;
            using (var res = await http.PutAsJsonAsync($"/api/invoices/{draft.Id}", new InvoiceEdit(edited, draft.RowVersion)))
            {
                res.EnsureSuccessStatusCode();
                updated = (await res.Content.ReadFromJsonAsync<InvoiceView>())!;
            }
            Check(updated.IdempotencyKey == original.IdempotencyKey, "read/edit contract retains immutable creation key");
            Check(updated.Items.Count == 2 && updated.GrandTotal == 46 && updated.NetTotal == 40 && updated.TaxTotal == 6
                && !updated.RowVersion.SequenceEqual(draft.RowVersion), "replace draft lines and recalculate totals/version");
            await using (var db = Open())
                Check(await db.InvoiceItems.CountAsync() == 2 && !await db.StockMovements.AnyAsync()
                    && !await db.AccountMovements.AnyAsync() && (await db.Products.SingleAsync(x => x.Id == p1)).CurrentStock == 0,
                    "draft edit has no ledger/stock effect or orphan items");
            await Status(await http.PutAsJsonAsync($"/api/invoices/{draft.Id}", new InvoiceEdit(original, draft.RowVersion)), 409,
                "stale draft edit");
            await Status(await http.PostAsJsonAsync($"/api/invoices/{draft.Id}/post", new VersionWrite(draft.RowVersion)), 409,
                "pre-edit post version rejected");
            Login("Viewer", other.TenantId);
            await Status(await http.GetAsync($"/api/invoices/{draft.Id}"), 404, "edited invoice remains tenant isolated");
            Login("Admin");
            var list = await Get<PageResult<InvoiceSummary>>($"/api/invoices?accountId={account}&type=2&status=1&from=2026-01-10&to=2026-01-11&search=EDITED&sort=total&desc=true");
            Check(list.TotalCount == 1 && list.Items.Single().GrandTotal == 46 && list.Items.Single().AccountName == "Customer",
                "combined invoice filters/projection");
            Check((await Get<PageResult<InvoiceSummary>>("/api/invoices?to=2026-01-10")).TotalCount == 0, "exclusive invoice end date");
            foreach (var path in new[] { "/api/products?sort=stock", "/api/products?sort=criticalStock", "/api/products?criticalOnly=false",
                "/api/accounts?sort=name", "/api/accounts?sort=code&desc=true", "/api/invoices?sort=number", "/api/invoices?sort=status",
                "/api/invoices?sort=date" })
                await Status(await http.GetAsync(path), 200, "SQL sort/filter translation: " + path);
            Login("Operator", other.TenantId);
            await Status(await http.PutAsJsonAsync($"/api/invoices/{draft.Id}", new InvoiceEdit(edited, updated.RowVersion)), 404,
                "foreign invoice edit hidden");
            Login("Operator");
            await using (var db = Open())
                await new InvoiceService(db, tenant)
                    .Create(original with { Number = "P6-DUPLICATE", IdempotencyKey = "P6-DUPLICATE" }, default);
            await Status(await http.PutAsJsonAsync($"/api/invoices/{draft.Id}",
                new InvoiceEdit(edited with { Number = "P6-DUPLICATE" }, updated.RowVersion)), 409, "duplicate invoice edit number");
            var afterDuplicate = await Get<InvoiceView>($"/api/invoices/{draft.Id}");
            Check(afterDuplicate.Number == edited.Number && afterDuplicate.Items.SequenceEqual(updated.Items)
                && afterDuplicate.RowVersion.SequenceEqual(updated.RowVersion), "duplicate number rolls complete edit back");

            await using (var db = Open())
                await db.Database.ExecuteSqlRawAsync("CREATE TRIGGER Phase6RejectLine ON InvoiceItems AFTER INSERT AS BEGIN IF EXISTS(SELECT 1 FROM inserted WHERE Quantity=777) THROW 51000, 'phase6 injected failure', 1; END");
            try
            {
                bool rejected = false;
                await using (var db = Open())
                    try
                    {
                        await new InvoiceService(db, tenant)
                            .Update(updated.Id, edited with { Items = new() { new(p1, 777, 1, 0) } }, updated.RowVersion, default);
                    }
                    catch (DbUpdateException) { rejected = true; }
                Check(rejected, "injected second-save failure detected");
            }
            finally { await using var db = Open(); await db.Database.ExecuteSqlRawAsync("DROP TRIGGER Phase6RejectLine"); }
            var afterFailure = await Get<InvoiceView>($"/api/invoices/{draft.Id}");
            Check(afterFailure.RowVersion.SequenceEqual(updated.RowVersion) && afterFailure.Items.SequenceEqual(updated.Items)
                && afterFailure.GrandTotal == 46, "failed replacement rolls header and all lines back");

            await using (var a = Open())
            await using (var b = Open())
            {
                await a.Invoices.Include(x => x.Items).LoadAsync();
                await b.Invoices.Include(x => x.Items).LoadAsync();
                updated = await new InvoiceService(a, tenant)
                    .Update(updated.Id, edited with { Number = "P6-RACE" }, updated.RowVersion, default);
                bool rejected = false;
                try
                {
                    await new InvoiceService(b, tenant)
                        .Update(draft.Id, edited, draft.RowVersion.SequenceEqual(afterFailure.RowVersion) ? draft.RowVersion
                        : afterFailure.RowVersion, default);
                }
                catch (DbUpdateConcurrencyException) { rejected = true; }
                Check(rejected, "concurrent equal-total edit rejected at database rowversion");
            }
            using (var res = await http.PostAsJsonAsync($"/api/invoices/{draft.Id}/post", new VersionWrite(updated.RowVersion)))
            {
                res.EnsureSuccessStatusCode();
                updated = (await res.Content.ReadFromJsonAsync<InvoiceView>())!;
            }
            await Status(await http.PutAsJsonAsync($"/api/invoices/{draft.Id}", new InvoiceEdit(edited, updated.RowVersion)), 409,
                "posted invoice cannot be edited");
            var stock = await Get<StatementView>($"/api/products/{p1}/movements");
            var statement = await Get<StatementView>($"/api/accounts/{account}/statement");
            Check(stock.Closing == 3 && stock.Movements.Items.Single().InvoiceId == draft.Id
                && stock.Movements.Items.Single().InvoiceNumber == "P6-RACE", "stock movement link and signed receipt");
            Check(statement.Change == -46 && statement.Closing == -46, "purchase account credit");
            var overview = await Get<OverviewView>("/api/overview");
            Check(overview.ProductCount == 2 && overview.AccountCount == 2 && overview.PostedInvoiceCount == 1
                && overview.PostedPurchasesTotal == 46 && overview.PostedSalesTotal == 0 && overview.Payables == 46
                && overview.Receivables == 0 && overview.CriticalProductCount == 0, "overview totals and tenant isolation");
            using (var res = await http.PostAsJsonAsync($"/api/invoices/{draft.Id}/cancel", new VersionWrite(updated.RowVersion)))
            {
                res.EnsureSuccessStatusCode();
                updated = (await res.Content.ReadFromJsonAsync<InvoiceView>())!;
            }
            await Status(await http.PutAsJsonAsync($"/api/invoices/{draft.Id}", new InvoiceEdit(edited, updated.RowVersion)), 409,
                "cancelled invoice cannot be edited");
            var all = await Get<StatementView>($"/api/products/{p1}/movements?pageSize=1");
            Check(all.Closing == 0 && all.Change == 0 && all.Movements.TotalCount == 2 && all.Movements.Items.Count == 1,
                "statement totals cover full range rather than page");
            var page2 = await Get<StatementView>($"/api/products/{p1}/movements?pageSize=1&page=2");
            Check(page2.Movements.Items.Single().Delta == -3
                && page2.Movements.Items.Single().ReversalOfId == stock.Movements.Items.Single().Id,
                "reversal reference and statement paging");
            var at = Uri.EscapeDataString(page2.Movements.Items.Single().OccurredAt.ToString("o"));
            var before = await Get<StatementView>($"/api/products/{p1}/movements?to={at}");
            var after = await Get<StatementView>($"/api/products/{p1}/movements?from={at}");
            Check(before.Closing == 3 && before.Movements.TotalCount == 1 && after.Opening == 3 && after.Change == -3 && after.Closing == 0,
                "inclusive start/exclusive end and opening stock");
            var am = await Get<StatementView>($"/api/accounts/{account}/statement");
            var accountAt = Uri.EscapeDataString(am.Movements.Items.Last().OccurredAt.ToString("o"));
            var accountPeriod = await Get<StatementView>($"/api/accounts/{account}/statement?from={accountAt}");
            Check(accountPeriod.Opening == -46 && accountPeriod.Change == 46 && accountPeriod.Closing == 0,
                "account opening and reversal balance");
            overview = await Get<OverviewView>("/api/overview");
            Check(overview.CancelledInvoiceCount == 1 && overview.PostedPurchasesTotal == 0 && overview.Payables == 0
                && overview.CriticalProductCount == 1, "overview excludes cancelled turnover");
            await Status(await http.GetAsync($"/api/accounts/{account}/statement?from=2026-01-01&to=2026-01-01"), 400,
                "invalid statement interval");
            await Status(await http.GetAsync($"/api/products/{p1}/movements?pageSize=101"), 400, "statement page limit");
            http.DefaultRequestHeaders.Authorization = null;
            foreach (var path in new[] { "/api/products", "/api/accounts", "/api/invoices", "/api/overview",
                $"/api/products/{p1}/movements", $"/api/accounts/{account}/statement" })
                await Status(await http.GetAsync(path), 401, "anonymous new read endpoint: " + path);
        }
        finally { await app.StopAsync(); await app.DisposeAsync(); }
        Console.WriteLine($"SUCCESS: {passed} Phase6 SQL/HTTP checks");
        return passed;
    }

    private sealed record TestTenant(Guid TenantId)
        : ICurrentTenant
    {
        public Guid? UserId => Guid.Parse("66666666-6666-6666-6666-666666666666");
    }
}
