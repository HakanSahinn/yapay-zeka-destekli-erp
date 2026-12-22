using ERP.Business;
using ERP.DataAccess;
using ERP.Entities;
using ERP.WebAPI;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using System.Diagnostics;
using System.Net.Http.Json;
using Microsoft.Data.SqlClient;
using OpenTelemetry.Trace;
using OpenTelemetry.Metrics;
internal static class Phase14Checks
{
    public static async Task Run(string connection)
    {
        int n = 0;
        void Check(bool b, string s)
        {
            if (!b)
                throw new Exception("FAIL Phase14 " + s);
            n++;
            Console.WriteLine("PASS Phase14: " + s);
        }
        var t = new Tenant(Guid.NewGuid());
        ErpDbContext Open() => new(new DbContextOptionsBuilder<ErpDbContext>().UseSqlServer(connection).Options, t);
        int exportedTraces = 0, exportedMetrics = 0;
        bool leaked = false;
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        var ai = builder.Build();
        ai.MapGet("/health/ready", () => new { status = "ready" });
        ai.MapPost("/v1/traces",
            async (Microsoft.AspNetCore.Http.HttpContext c) =>
            {
                using var m = new MemoryStream();
                await c.Request.Body.CopyToAsync(m);
                if (m.Length > 0)
                    Interlocked.Increment(ref exportedTraces);
                if (System.Text.Encoding.UTF8.GetString(m.ToArray()).Contains("SECRET-SHOULD-NOT-EXPORT"))
                    leaked = true;
                return Microsoft.AspNetCore.Http.Results.Bytes([], "application/x-protobuf");
            });
        ai.MapPost("/v1/metrics",
            () =>
            {
                Interlocked.Increment(ref exportedMetrics);
                return Microsoft.AspNetCore.Http.Results.Bytes([],
            "application/x-protobuf");
            });
        await ai.StartAsync();
        string Address(WebApplication x) =>
            x.Services.GetRequiredService<Microsoft.AspNetCore.Hosting.Server.IServer>().Features.Get<Microsoft.AspNetCore.Hosting.Server.Features.IServerAddressesFeature>()!.Addresses.Single();
        var app = ErpApplication.Build(new[] { "--Jwt:Authority", "https://ops.example", "--Jwt:Audience", "ops", "--ConnectionStrings:ERP",
            connection, "--Ai:BaseUrl", Address(ai) + "/" }, b => b.WebHost.UseUrls("http://127.0.0.1:0"));
        await app.StartAsync();
        try
        {
            using var http = new HttpClient { BaseAddress = new(Address(app)) };
            using var ready = await http.GetAsync("/health/ready");
            var body = await ready.Content.ReadFromJsonAsync<ReadinessView>();
            Check(ready.IsSuccessStatusCode && body is { Database: true, Ai: true, Status: "ready" },
                "readiness verifies real SQL and AI probe");
            Check(ready.Headers.GetValues("X-Trace-Id").Single().Length == 32, "HTTP response includes W3C trace ID");
            var instrumented = ErpApplication.Build(new[] { "--Jwt:Authority", "https://ops.example", "--Jwt:Audience", "ops",
                "--ConnectionStrings:ERP", connection, "--Ai:BaseUrl", Address(ai) + "/", "--Telemetry:Enabled", "true",
                "--Telemetry:Endpoint", Address(ai) + "/" }, b => b.WebHost.UseUrls("http://127.0.0.1:0"));
            await instrumented.StartAsync();
            try
            {
                using var client = new HttpClient { BaseAddress = new(Address(instrumented)) };
                using var result = await client.GetAsync("/health/ready?secret=SECRET-SHOULD-NOT-EXPORT");
                Check(result.IsSuccessStatusCode, "opt-in instrumented app remains usable");
                Check(instrumented.Services.GetRequiredService<TracerProvider>().ForceFlush(5000), "OTLP traces flush to local collector");
                Check(instrumented.Services.GetRequiredService<MeterProvider>().ForceFlush(5000) && exportedTraces > 0
                    && exportedMetrics > 0, "OTLP trace and metric payloads actually received");
                Check(!leaked, "exported traces exclude request query secrets");
            }
            finally { await instrumented.StopAsync(); await instrumented.DisposeAsync(); }
            await ai.StopAsync();
            using var unavailable = await http.GetAsync("/health/ready");
            Check((int)unavailable.StatusCode == 503, "AI outage makes readiness 503");
            Check((await http.GetAsync("/health/live")).IsSuccessStatusCode, "dependency outage does not kill process liveness");
            using var a = new Activity("SELECT private token").Start();
            a.SetTag("db.statement", "secret");
            a.SetTag("url.full", "https://example/?token=secret");
            a.SetTag("http.request.method", "GET");
            new SafeTelemetryProcessor().OnEnd(a);
            Check(!a.TagObjects.Any(x => x.Key is "db.statement" or "url.full") && a.GetTagItem("http.request.method")?.ToString() == "GET",
                "telemetry strips SQL text and full URL");
            try
            {
                var bad = ErpApplication.Build(new[] { "--Jwt:Authority", "https://ops.example", "--Jwt:Audience", "ops",
                    "--ConnectionStrings:ERP", connection, "--Telemetry:Enabled", "true", "--Telemetry:Endpoint",
                    "http://outside.example:4318" });
                await bad.DisposeAsync();
                throw new Exception("Accepted insecure export");
            }
            catch (InvalidOperationException) { Check(true, "insecure non-loopback telemetry export rejected"); }
        }
        finally { await app.StopAsync(); await app.DisposeAsync(); await ai.DisposeAsync(); }
        Guid product, account;
        OrderView order;
        await using (var db = Open())
        {
            var m = new MasterService(db);
            product = (await m.Create(new ProductWrite("RACE-P", "Race product", "EA", 0), default)).Id;
            account = (await m.Create(new AccountWrite("RACE-A", "Race account"), default)).Id;
            var s = new ProcurementService(db, t);
            order = await s.CreateOrder(new("RACE-O", "RACE-O", account, DateTimeOffset.UtcNow, new() { new(product, 1, 100, 0) }),
                default);
            order = await s.ChangeOrder(order.Id, order.RowVersion, false, default);
        }
        async Task<bool> AttemptReceipt(int k)
        {
            await using var db = Open();
            try
            {
                await new ProcurementService(db, t)
                    .Receive(new("RACE-R" + k, "RACE-R" + k, order.Id, DateTimeOffset.UtcNow, new() { new(order.Items[0].Id, 1) }),
                    default);
                return true;
            }
            catch (BusinessException e) when (e.Status == 409) { return false; }
            catch (DbUpdateConcurrencyException) { return false; }
        }
        var outcomes = await Task.WhenAll(Enumerable.Range(0, 8).Select(AttemptReceipt));
        Check(outcomes.Count(x => x) == 1, "eight competing receipts yield exactly one success");
        await using (var db = Open())
        {
            Check((await db.Products.SingleAsync()).CurrentStock == 1 && await db.GoodsReceipts.CountAsync() == 1,
                "receipt concurrency never over-delivers");
        }
        InvoiceView invoice;
        CashTransactionView cash;
        await using (var db = Open())
        {
            var s = new InvoiceService(db, t);
            invoice = await s.Create(new("RACE-I", "RACE-I", account, InvoiceType.Purchase, DateTimeOffset.UtcNow,
                new() { new(product, 1, 100, 0) }), default);
            invoice = await s.Post(invoice.Id, invoice.RowVersion, default);
            var c = new CashTransactionService(db, t);
            cash = await c.Create(new("RACE-C", "RACE-C", account, CashTransactionType.Payment, DateTimeOffset.UtcNow, 100, null), default);
            cash = await c.Post(cash.Id, cash.RowVersion, default);
        }
        async Task<bool> AttemptAllocation(int k)
        {
            await using var db = Open();
            try
            {
                await new FinancialControlService(db, t).Allocate(new("RACE-A" + k, invoice.Id, cash.Id, 100), default);
                return true;
            }
            catch (BusinessException e) when (e.Status == 409) { return false; }
        }
        var allocations = await Task.WhenAll(Enumerable.Range(0, 8).Select(AttemptAllocation));
        Check(allocations.Count(x => x) == 1, "eight competing allocations cannot exceed invoice/payment totals");
        await using (var db = Open())
        {
            Check((await db.Accounts.SingleAsync()).CurrentBalance == 0 && await db.PaymentAllocations.SumAsync(x => x.Amount) == 100,
                "allocation concurrency preserves account balance");
        }
        await using (var db = Open())
        {
            Check((await new ProcurementService(db, t).Receipts(new(PurchaseOrderId: order.Id), default)).TotalCount == 1,
                "receipt listing filters by order");
            var invoiceLine = await db.InvoiceItems.SingleAsync();
            var receiptLine = await db.GoodsReceiptItems.SingleAsync();
            var original = await db.StockMovements.FirstAsync();
            async Task Invalid(Guid? invoiceId, Guid? receiptId, string constraint, bool unique = false)
            {
                Guid? reversal = unique ? null : original.Id;
                try
                {
                    await db.Database.ExecuteSqlInterpolatedAsync($"INSERT StockMovements (Id,TenantId,InvoiceItemId,GoodsReceiptItemId,ProductId,ReversalOfId,Quantity,OccurredAt,CreatedAt,IsDeleted) VALUES ({Guid.NewGuid()},{t.TenantId},{invoiceId},{receiptId},{product},{reversal},1,SYSUTCDATETIME(),SYSUTCDATETIME(),0)");
                }
                catch (SqlException e) when ((unique ? e.Number is 2601 or 2627 : e.Number == 547) && e.Message.Contains(constraint))
                {
                    Check(true, "SQL " + constraint);
                    return;
                }
                throw new Exception("Expected named SQL constraint " + constraint);
            }
            await Invalid(null, null, "CK_StockMovement_Source");
            await Invalid(invoiceLine.Id, receiptLine.Id, "CK_StockMovement_Source");
            await Invalid(null, receiptLine.Id, "IX_StockMovements_TenantId_GoodsReceiptItemId", true);
            var s = new ProcurementService(db, t);
            var second = await s.CreateOrder(new("PARTIAL", "PARTIAL", account, DateTimeOffset.UtcNow, new() { new(product, 3, 1, 0) }),
                default);
            second = await s.ChangeOrder(second.Id, second.RowVersion, false, default);
            await s.Receive(new("PARTIAL-1", "PARTIAL-1", second.Id, DateTimeOffset.UtcNow, new() { new(second.Items[0].Id, 1) }), default);
            await s.Receive(new("PARTIAL-2", "PARTIAL-2", second.Id, DateTimeOffset.UtcNow, new() { new(second.Items[0].Id, 1) }), default);
            Check((await s.GetOrder(second.Id, default)).Items[0].RemainingQuantity == 1 && await db.GoodsReceipts.CountAsync() == 3,
                "multiple partial receipts share no null-source unique key");
        }
        await using (var locker = Open())
        {
            await using var tx = await locker.Database.BeginTransactionAsync();
            await locker.Database.ExecuteSqlInterpolatedAsync($"SELECT Id FROM Products WITH (XLOCK, ROWLOCK) WHERE Id={product}");
            SqlException? timeout = null;
            await using (var blocked = Open())
            {
                try
                {
                    await blocked.Database.ExecuteSqlInterpolatedAsync($"SET LOCK_TIMEOUT 50; SELECT Id FROM Products WITH (UPDLOCK, ROWLOCK) WHERE Id={product}");
                }
                catch (SqlException e) when (e.Number == 1222) { timeout = e; }
            }
            if (timeout == null)
                throw new Exception("Expected real SQL lock timeout");
            using var services = new ServiceCollection().AddLogging().AddProblemDetails().BuildServiceProvider();
            using var activity = new Activity("review-error").SetIdFormat(ActivityIdFormat.W3C).Start();
            foreach (var error in new Exception[] { timeout, new DbUpdateException("write conflict", timeout) })
            {
                var context = new Microsoft.AspNetCore.Http.DefaultHttpContext { RequestServices = services };
                context.Response.Body = new MemoryStream();
                var middleware = new ErrorMiddleware(_ => Task.FromException(error),
                    Microsoft.Extensions.Logging.Abstractions.NullLogger<ErrorMiddleware>.Instance);
                await middleware.InvokeAsync(context);
                context.Response.Body.Position = 0;
                using var problem = await System.Text.Json.JsonDocument.ParseAsync(context.Response.Body);
                Check(context.Response.StatusCode == 409, "real SQL lock timeout maps to retryable 409 (" + error.GetType().Name + ")");
                if (error == timeout)
                    Check(problem.RootElement.GetProperty("traceId").GetString() == activity.TraceId.ToString(),
                        "problem trace ID matches W3C response/log correlation");
            }
            await tx.RollbackAsync();
        }
        Console.WriteLine($"SUCCESS: {n} Phase14 operations/concurrency checks");
    }

    private sealed record Tenant(Guid TenantId) : ICurrentTenant { public Guid? UserId => Guid.NewGuid(); }
}
