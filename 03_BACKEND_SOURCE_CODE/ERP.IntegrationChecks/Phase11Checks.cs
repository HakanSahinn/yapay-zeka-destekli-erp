using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using ERP.Business;
using ERP.DataAccess;
using ERP.Entities;
using FluentValidation;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

internal static class Phase11Checks
{
    private static int passed;
    private static void Check(bool ok, string label)
    {
        if (!ok)
            throw new Exception("FAIL Phase11: " + label);
        passed++;
        Console.WriteLine("PASS Phase11: " + label);
    }

    private sealed record Tenant(Guid TenantId)
        : ICurrentTenant
    {
        public Guid? UserId => Guid.Parse("44dd55aa-1111-2222-3333-001122334455");
    }

    private static ErpDbContext Open(string connection, ICurrentTenant tenant) =>
        new(new DbContextOptionsBuilder<ErpDbContext>().UseSqlServer(connection).Options, tenant);
    private static async Task Reject<T>(Func<Task> action, string label) where T : Exception
    {
        try
        {
            await action();
        }
        catch (T) { Check(true, label); return; }
        throw new Exception("Expected " + typeof(T).Name + ": " + label);
    }

    public static async Task Upgrade(string connection)
    {
        var tenant = new Tenant(Guid.NewGuid());
        await using var db = Open(connection, tenant);
        await db.GetService<IMigrator>().MigrateAsync("20261120112758_InitialCreate");
        await using var sql = new SqlConnection(connection);
        await sql.OpenAsync();
        var account = Guid.NewGuid();
        var invoice = Guid.NewGuid();
        var movement = Guid.NewGuid();
        await using (var command = sql.CreateCommand())
        {
            command.CommandText = """
                INSERT Accounts (Id,TenantId,Code,Name,CurrentBalance,CreatedAt,IsDeleted) VALUES (@a,@t,'LEGACY','Legacy',25,SYSUTCDATETIME(),0);
                INSERT Invoices (Id,TenantId,Number,IdempotencyKey,AccountId,Type,Status,InvoiceDate,NetTotal,TaxTotal,GrandTotal,CreatedAt,IsDeleted)
                  VALUES (@i,@t,'LEGACY','LEGACY',@a,1,2,SYSUTCDATETIME(),25,0,25,SYSUTCDATETIME(),0);
                INSERT AccountMovements (Id,TenantId,InvoiceId,AccountId,Amount,OccurredAt,CreatedAt,IsDeleted)
                  VALUES (@m,@t,@i,@a,25,SYSUTCDATETIME(),SYSUTCDATETIME(),0);
                SELECT RowVersion FROM AccountMovements WHERE Id=@m;
                """;
            command.Parameters.AddWithValue("@a", account);
            command.Parameters.AddWithValue("@t", tenant.TenantId);
            command.Parameters.AddWithValue("@i", invoice);
            command.Parameters.AddWithValue("@m", movement);
            var before = (byte[])(await command.ExecuteScalarAsync())!;
            await db.Database.MigrateAsync();
            var after = await db.AccountMovements.SingleAsync(x => x.Id == movement);
            Check(after.InvoiceId == invoice && after.CashTransactionId == null && after.Amount == 25
                && after.RowVersion.SequenceEqual(before), "upgrade preserves legacy movement ID, amount, source and RowVersion");
            Check((await new QueryService(db).Account(account, new(), default)).Closing == 25,
                "legacy v1 statement remains valid after upgrade");
        }
    }

    public static async Task Run(string connection)
    {
        var tenant = new Tenant(Guid.NewGuid());
        ErpDbContext Db() => Open(connection, tenant);
        Guid account, product;
        await using (var db = Db())
        {
            account = (await new MasterService(db).Create(new AccountWrite("CASH-A", "Cash account"), default)).Id;
            product = (await new MasterService(db).Create(new ProductWrite("CASH-P", "Cash stock", "ADET", 0), default)).Id;
        }
        var date = DateTimeOffset.UtcNow;
        CashTransactionWrite Request(string key, CashTransactionType type = CashTransactionType.Collection, decimal amount = 40) =>
            new(key, key, account, type, date, amount, "Test");
        async Task<CashTransactionView> Create(CashTransactionWrite r)
        {
            await using var db = Db();
            return await new CashTransactionService(db, tenant).Create(r, default);
        }
        async Task<CashTransactionView> Post(CashTransactionView v)
        {
            await using var db = Db();
            return await new CashTransactionService(db, tenant).Post(v.Id, v.RowVersion, default);
        }
        async Task<CashTransactionView> Cancel(CashTransactionView v)
        {
            await using var db = Db();
            return await new CashTransactionService(db, tenant).Cancel(v.Id, v.RowVersion, default);
        }
        var draft = await Create(Request("COLLECT"));
        Check((await Create(Request("COLLECT"))).Id == draft.Id, "identical create retry returns existing document");
        await Reject<BusinessException>(async () => { await Create(Request("COLLECT") with { Amount = 41 }); },
            "idempotency payload conflict");
        await Reject<BusinessException>(async () => { await Create(Request("OTHER") with { Number = "COLLECT" }); },
            "duplicate number conflict");
        await Reject<ValidationException>(async () => { await Create(Request("ZERO", amount: 0)); }, "zero amount rejected");
        await Reject<ValidationException>(async () => { await Create(Request("PRECISION", amount: 1.001m)); },
            "more than two monetary decimals rejected");
        await Reject<ValidationException>(async () => { await Create(Request("TYPE", (CashTransactionType)9)); },
            "unknown transaction type rejected");
        await using (var db = Db())
        {
            Check((await db.Accounts.SingleAsync()).CurrentBalance == 0 && !await db.AccountMovements.AnyAsync(),
                "draft leaves balance and ledger unchanged");
            var service = new CashTransactionService(db, tenant);
            await Reject<BusinessException>(async () =>
            {
                await service.Update(draft.Id, Request("COLLECT") with { Amount = 45 }, new byte[8], default);
            },
                "stale draft update rejected");
            draft = await service.Update(draft.Id, Request("COLLECT") with { Amount = 45 }, draft.RowVersion, default);
        }
        Check(draft.Amount == 45, "draft updates amount with RowVersion");
        await using (var db = Db())
            await Reject<BusinessException>(async () =>
            {
                await new CashTransactionService(db, tenant)
                .Post(draft.Id, new byte[8], default);
            }, "stale post rejected");
        var posted = await Post(draft);
        await Post(draft);
        await using (var db = Db())
        {
            Check((await db.Accounts.SingleAsync()).CurrentBalance == -45 && await db.AccountMovements.CountAsync() == 1,
                "collection reduces balance exactly once; overpayment allowed");
            var movement = await db.AccountMovements.SingleAsync();
            Check(movement.InvoiceId == null && movement.CashTransactionId == posted.Id && movement.Amount == -45,
                "cash posting has exactly one typed source");
            await Reject<BusinessException>(async () => { await new QueryService(db).Account(account, new(), default); },
                "v1 refuses cash account with v2 guidance");
        }
        await using (var db = Db())
            await Reject<BusinessException>(async () =>
            {
                await new CashTransactionService(db, tenant)
                .Update(posted.Id, Request("COLLECT"), posted.RowVersion, default);
            }, "posted service edit rejected");
        await using (var db = Db())
        {
            var x = await db.CashTransactions.SingleAsync();
            x.Amount = 1;
            await Reject<InvalidOperationException>(() => db.SaveChangesAsync(), "posted entity financial fields immutable");
        }
        await using (var db = Db())
        {
            var x = await db.CashTransactions.SingleAsync();
            db.Remove(x);
            await Reject<InvalidOperationException>(() => db.SaveChangesAsync(), "posted entity cannot be deleted");
        }
        await using (var db = Db())
        {
            var x = await db.AccountMovements.SingleAsync();
            x.Amount = 1;
            await Reject<InvalidOperationException>(() => db.SaveChangesAsync(), "cash ledger immutable");
        }
        await using (var db = Db())
            await Reject<BusinessException>(async () =>
            {
                await new CashTransactionService(db, tenant)
                .Cancel(posted.Id, new byte[8], default);
            }, "stale cancel rejected");
        var cancelled = await Cancel(posted);
        await Cancel(posted);
        await using (var db = Db())
        {
            var entries = await db.AccountMovements.ToListAsync();
            Check((await db.Accounts.SingleAsync()).CurrentBalance == 0 && entries.Count == 2 && entries.Sum(x => x.Amount) == 0
                && entries.Single(x => x.ReversalOfId != null).ReversalOfId == entries.Single(x => x.ReversalOfId == null).Id,
                "posted cancellation reverses exactly once");
            await Reject<BusinessException>(async () =>
            {
                await new CashTransactionService(db, tenant)
                .Post(cancelled.Id, cancelled.RowVersion, default);
            }, "cancelled document cannot be reposted");
        }
        var cancelledDraft = await Cancel(await Create(Request("DRAFT-CANCEL")));
        await using (var db = Db())
            Check(cancelledDraft.Status == InvoiceStatus.Cancelled && await db.AccountMovements.CountAsync() == 2,
                "draft cancellation has no ledger effect");
        var payment = await Post(await Create(Request("PAY", CashTransactionType.Payment, 30)));
        await using (var db = Db())
            Check((await db.Accounts.SingleAsync()).CurrentBalance == 30, "payment increases account balance");
        await using (var other = Open(connection, new Tenant(Guid.NewGuid())))
        {
            Check(!await other.CashTransactions.AnyAsync() && !await other.AccountMovements.AnyAsync(), "tenant read isolation");
            await Reject<BusinessException>(async () =>
            {
                await new CashTransactionService(other, new Tenant(Guid.NewGuid()))
                .Get(payment.Id, default);
            }, "foreign tenant document is 404");
        }
        await using (var db = Db())
        {
            db.CashTransactions.Add(new CashTransaction
            {
                TenantId = Guid.NewGuid(),
                AccountId = account,
                Number = "BAD",
                IdempotencyKey = "BAD",
                Amount = 1,
                Type = CashTransactionType.Payment
            });
            await Reject<InvalidOperationException>(() => db.SaveChangesAsync(), "cross tenant entity write blocked");
        }
        var saleInput = new InvoiceWrite("CASH-BUY", "CASH-BUY", account, InvoiceType.Purchase, date, new() { new(product, 10, 2, 0) });
        InvoiceView invoice;
        await using (var db = Db())
        {
            invoice = await new InvoiceService(db, tenant).Create(saleInput, default);
            invoice = await new InvoiceService(db, tenant).Post(invoice.Id, invoice.RowVersion, default);
        }
        var race = await Create(Request("RACE", CashTransactionType.Collection, 7));
        var sale = saleInput with
        {
            Number = "RACE-SALE",
            IdempotencyKey = "RACE-SALE",
            Type = InvoiceType.Sale,
            Items = new() { new(product, 1, 2, 0) }
        };
        InvoiceView raceInvoice;
        await using (var db = Db())
            raceInvoice = await new InvoiceService(db, tenant).Create(sale, default);
        await using (var a = Db())
        await using (var b = Db())
        {
            await a.Accounts.LoadAsync();
            await b.Accounts.LoadAsync();
            await new InvoiceService(a, tenant).Post(raceInvoice.Id, raceInvoice.RowVersion, default);
            await Reject<DbUpdateConcurrencyException>(async () =>
            {
                await new CashTransactionService(b, tenant)
                .Post(race.Id, race.RowVersion, default);
            }, "concurrent invoice wins; stale cash posting rolls back");
        }
        await using (var db = Db())
            Check((await db.CashTransactions.SingleAsync(x => x.Id == race.Id)).Status == InvoiceStatus.Draft
                && !await db.AccountMovements.AnyAsync(x => x.CashTransactionId == race.Id),
                "failed cash posting leaves no partial state or ledger");
        await Post(race);
        var race2 = await Create(Request("RACE2", CashTransactionType.Payment, 1));
        InvoiceView raceInvoice2;
        await using (var db = Db())
            raceInvoice2 = await new InvoiceService(db, tenant)
                .Create(sale with { Number = "RACE-SALE2", IdempotencyKey = "RACE-SALE2" }, default);
        await using (var a = Db())
        await using (var b = Db())
        {
            await a.Accounts.LoadAsync();
            await b.Accounts.LoadAsync();
            await b.Products.LoadAsync();
            await new CashTransactionService(a, tenant).Post(race2.Id, race2.RowVersion, default);
            await Reject<DbUpdateConcurrencyException>(async () =>
            {
                await new InvoiceService(b, tenant)
                .Post(raceInvoice2.Id, raceInvoice2.RowVersion, default);
            }, "cash wins; stale invoice posting rolls back");
        }
        await using (var db = Db())
        {
            Check((await db.Invoices.SingleAsync(x => x.Id == raceInvoice2.Id)).Status == InvoiceStatus.Draft
                && (await db.Products.SingleAsync()).CurrentStock == 9
                && !await db.AccountMovements.AnyAsync(x => x.InvoiceId == raceInvoice2.Id),
                "failed invoice leaves stock and all ledgers unchanged");
            var all = await new QueryService(db).AccountV2(account, new(PageSize: 1), default);
            Check(all.Movements.Items.Count == 1 && all.Movements.TotalCount == 7 && all.Closing == 6 && all.Change == 6,
                "v2 totals include all invoice and cash rows independent of page");
            var emptyPeriod = await new QueryService(db).AccountV2(account, new(From: DateTimeOffset.UtcNow.AddDays(1)), default);
            Check(emptyPeriod.Opening == 6 && emptyPeriod.Change == 0 && emptyPeriod.Closing == 6 && emptyPeriod.Movements.TotalCount == 0,
                "v2 opening carries full history before period");
            var rows = await new QueryService(db).AccountV2(account, new(), default);
            Check(rows.Movements.Items.Any(x => x.SourceType == "Invoice" && x.InvoiceId == x.SourceId && x.CashTransactionId == null)
                && rows.Movements.Items.Any(x => x.SourceType == "CashTransaction" && x.CashTransactionId == x.SourceId
                && x.InvoiceId == null), "v2 exposes real typed source identity and number");
            Check(await db.StockMovements.CountAsync() == 2 && (await db.Products.SingleAsync()).CurrentStock == 9,
                "cash lifecycle creates no stock movements");
            Check((await db.Accounts.SingleAsync()).CurrentBalance == await db.AccountMovements.SumAsync(x => x.Amount),
                "account summary equals complete mixed ledger");
            var history = await db.AccountMovements.OrderBy(x => x.OccurredAt).ThenBy(x => x.Id).ToListAsync();
            var boundary = history[2].OccurredAt;
            var period = await new QueryService(db).AccountV2(account, new(From: boundary, To: boundary.AddTicks(1)), default);
            Check(period.Opening == history.Where(x => x.OccurredAt < boundary).Sum(x => x.Amount)
                && period.Change == history.Where(x => x.OccurredAt == boundary).Sum(x => x.Amount),
                "v2 lower bound inclusive and upper bound exclusive");
            var service = new CashTransactionService(db, tenant);
            var list = await service.List(new(AccountId: account, Type: CashTransactionType.Payment, Status: InvoiceStatus.Posted,
                Sort: "amount", Desc: true, PageSize: 1), default);
            Check(list.TotalCount == 2 && list.Items.Count == 1 && list.Items[0].Amount == 30,
                "cash list combines filters, amount sort and paging");
            await Reject<BusinessException>(async () => { await service.List(new(From: date, To: date), default); },
                "invalid date interval rejected");
            await Reject<BusinessException>(async () =>
            {
                await service.Create(Request("NO-ACCOUNT") with { AccountId = Guid.NewGuid() }, default);
            },
                "missing or foreign account cannot be used on create");
        }
        await SqlConstraints(connection, tenant, account, payment.Id, invoice.Id);
        await HttpChecks(connection, tenant, account);
        if (passed != 61)
            throw new Exception("Update Phase11 regression count: " + passed);
        Console.WriteLine($"SUCCESS: {passed} Phase11 payment/migration checks");
    }

    private static async Task SqlConstraints(string connection, ICurrentTenant tenant, Guid account, Guid payment, Guid invoice)
    {
        await using var db = Open(connection, tenant);
        var secondAccount = (await new MasterService(db).Create(new AccountWrite("CASH-OTHER", "Other account"), default)).Id;
        var unused = await new CashTransactionService(db, tenant)
            .Create(new("FK-SOURCE", "FK-SOURCE", account, CashTransactionType.Payment, DateTimeOffset.UtcNow, 1, null), default);
        var unusedInvoice = new Invoice
        {
            TenantId = tenant.TenantId,
            Number = "FK-SOURCE",
            IdempotencyKey = "FK-SOURCE",
            AccountId = account,
            Type = InvoiceType.Sale,
            InvoiceDate = DateTimeOffset.UtcNow
        };
        db.Invoices.Add(unusedInvoice);
        await db.SaveChangesAsync();
        var foreignTenant = new Tenant(Guid.NewGuid());
        Guid foreignSource;
        await using (var other = Open(connection, foreignTenant))
        {
            var foreignAccount = (await new MasterService(other).Create(new AccountWrite("FOREIGN", "Foreign account"), default)).Id;
            foreignSource = (await new CashTransactionService(other, foreignTenant)
                .Create(new("FOREIGN", "FOREIGN", foreignAccount, CashTransactionType.Payment, DateTimeOffset.UtcNow, 1, null),
                default)).Id;
        }
        async Task Invalid(Guid? invoiceId, Guid? cashId, Guid accountId, string constraint, string label, bool unique = false)
        {
            try
            {
                await db.Database.ExecuteSqlInterpolatedAsync($"INSERT AccountMovements (Id,TenantId,InvoiceId,CashTransactionId,AccountId,Amount,OccurredAt,CreatedAt,IsDeleted) VALUES ({Guid.NewGuid()},{tenant.TenantId},{invoiceId},{cashId},{accountId},1,SYSUTCDATETIME(),SYSUTCDATETIME(),0)");
            }
            catch (SqlException ex) when ((unique ? ex.Number is 2601 or 2627 : ex.Number == 547) && ex.Message.Contains(constraint))
            {
                Check(true, label);
                return;
            }
            throw new Exception("Expected named constraint: " + constraint);
        }
        await Invalid(null, null, account, "CK_AccountMovements_Source", "SQL XOR rejects no source");
        await Invalid(unusedInvoice.Id, unused.Id, account, "CK_AccountMovements_Source", "SQL XOR rejects two sources");
        await Invalid(null, unused.Id, secondAccount, "FK_AccountMovements_CashTransactions",
            "SQL composite FK rejects existing source with another valid account");
        await Invalid(null, foreignSource, account, "FK_AccountMovements_CashTransactions",
            "SQL composite FK rejects existing foreign tenant source");
        await Invalid(null, payment, account, "IX_AccountMovements_TenantId_CashTransactionId",
            "SQL unique rejects duplicate original cash movement", true);
        await Reject<SqlException>(() =>
            db.Database.ExecuteSqlInterpolatedAsync($"UPDATE CashTransactions SET Amount=0 WHERE Id={payment}"),
            "SQL rejects zero cash amount");
        await Reject<SqlException>(() => db.Database.ExecuteSqlInterpolatedAsync($"UPDATE CashTransactions SET Type=9 WHERE Id={payment}"),
            "SQL rejects invalid type");
        var cashGuard = (Microsoft.EntityFrameworkCore.Migrations.Operations.SqlOperation)new ERP.DataAccess.Migrations.AddCashTransactions().DownOperations.First();
        await Reject<SqlException>(() => db.Database.ExecuteSqlRawAsync(cashGuard.Sql),
            "cash migration downgrade guard refuses financial history loss");
        await db.Database.MigrateAsync();
        Check(await db.CashTransactions.AnyAsync(x => x.Id == payment) && !db.Database.HasPendingModelChanges(),
            "rejected downgrade leaves schema and cash history intact");
    }

    private static async Task HttpChecks(string connection, ICurrentTenant tenant, Guid account)
    {
        using var rsa = RSA.Create(2048);
        var key = new RsaSecurityKey(rsa) { KeyId = "cash" };
        var app = ErpApplication.Build(new[] { "--Jwt:Authority", "https://cash.example", "--Jwt:Audience", "cash",
            "--ConnectionStrings:ERP", connection }, b =>
        {
            b.WebHost.UseUrls("http://127.0.0.1:0");
            b.Services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, o =>
            {
                o.Configuration = new OpenIdConnectConfiguration { Issuer = "https://cash.example" };
                o.Configuration.SigningKeys.Add(key);
                o.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(o.Configuration);
            });
        });
        await app.StartAsync();
        try
        {
            using var http = new HttpClient
            {
                BaseAddress = new Uri(app.Services.GetRequiredService<Microsoft.AspNetCore.Hosting.Server.IServer>().Features.Get<Microsoft.AspNetCore.Hosting.Server.Features.IServerAddressesFeature>()!.Addresses.Single())
            };
            void Auth(string role, Guid? id = null) =>
                http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", new JwtSecurityTokenHandler()
                .WriteToken(new JwtSecurityToken("https://cash.example", "cash",
                new[] { new Claim("sub", Guid.NewGuid().ToString()), new Claim("tenant_id", (id ?? tenant.TenantId).ToString()),
                new Claim("role", role) }, DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow.AddMinutes(5),
                new SigningCredentials(key, SecurityAlgorithms.RsaSha256))));
            async Task Status(HttpResponseMessage response, int status, string label)
            {
                using (response)
                {
                    Check((int)response.StatusCode == status, label);
                    await response.Content.ReadAsStringAsync();
                }
            }
            await Status(await http.GetAsync("/api/cash-transactions"), 401, "anonymous cash list rejected");
            Auth("Viewer");
            await Status(await http.GetAsync("/api/cash-transactions"), 200, "Viewer can read cash list");
            var request = new CashTransactionWrite("HTTP-CASH", "HTTP-CASH", account, CashTransactionType.Payment, DateTimeOffset.UtcNow, 2,
                null);
            await Status(await http.PostAsJsonAsync("/api/cash-transactions", request), 403, "Viewer cannot create cash document");
            Auth("Operator");
            using var response = await http.PostAsJsonAsync("/api/cash-transactions", request);
            response.EnsureSuccessStatusCode();
            var created = (await response.Content.ReadFromJsonAsync<CashTransactionView>())!;
            Check(created.Status == InvoiceStatus.Draft && created.RowVersion.Length == 8, "Operator creates draft with concurrency token");
            await Status(await http.PostAsJsonAsync($"/api/cash-transactions/{created.Id}/post", new VersionWrite(new byte[8])), 409,
                "HTTP stale cash version maps to 409");
            using var post = await http.PostAsJsonAsync($"/api/cash-transactions/{created.Id}/post", new VersionWrite(created.RowVersion));
            post.EnsureSuccessStatusCode();
            var posted = (await post.Content.ReadFromJsonAsync<CashTransactionView>())!;
            Check(posted.Status == InvoiceStatus.Posted, "HTTP cash posting succeeds");
            await Status(await http.GetAsync($"/api/accounts/{account}/statement"), 409, "HTTP v1 mixed statement rejected");
            await Status(await http.GetAsync($"/api/v2/accounts/{account}/statement?pageSize=1"), 200, "HTTP v2 mixed statement succeeds");
            await Status(await http.PostAsJsonAsync("/api/cash-transactions", request with { Amount = .001m }), 400,
                "HTTP precision validation produces 400");
            await Status(await http.GetAsync("/api/cash-transactions?pageSize=101"), 400, "HTTP invalid page rejected");
            Auth("Viewer", Guid.NewGuid());
            await Status(await http.GetAsync($"/api/cash-transactions/{created.Id}"), 404, "HTTP foreign tenant cash detail hidden");
            await Status(await http.GetAsync($"/api/v2/accounts/{account}/statement"), 404, "HTTP foreign tenant v2 account hidden");
        }
        finally { await app.StopAsync(); await app.DisposeAsync(); }
    }
}
