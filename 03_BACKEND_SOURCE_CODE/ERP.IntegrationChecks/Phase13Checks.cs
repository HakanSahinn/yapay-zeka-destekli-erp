using ERP.Business;
using ERP.DataAccess;
using ERP.Entities;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
internal static class Phase13Checks
{
    public static async Task Run(string connection)
    {
        var t = new Tenant(Guid.NewGuid());
        ErpDbContext Open(Tenant? who = null) =>
            new(new DbContextOptionsBuilder<ErpDbContext>().UseSqlServer(connection).Options, who ?? t);
        int n = 0;
        void Check(bool b, string s)
        {
            if (!b)
                throw new Exception("FAIL Phase13 " + s);
            n++;
            Console.WriteLine("PASS Phase13: " + s);
        }
        async Task Reject(Func<Task> f, int status, string label)
        {
            try
            {
                await f();
            }
            catch (BusinessException e) when (e.Status == status) { Check(true, label); return; }
            throw new Exception("Expected " + status + " " + label);
        }
        Guid p, a, b;
        await using (var db = Open())
        {
            var m = new MasterService(db);
            p = (await m.Create(new ProductWrite("FIN-P", "Product", "EA", 0), default)).Id;
            a = (await m.Create(new AccountWrite("FIN-A", "Account"), default)).Id;
            b = (await m.Create(new AccountWrite("FIN-B", "Other account"), default)).Id;
        }
        var now = DateTimeOffset.UtcNow;
        var yesterday = now.AddDays(-1);
        async Task<InvoiceView> Invoice(string key, DateTimeOffset date)
        {
            await using var db = Open();
            var s = new InvoiceService(db, t);
            var i = await s.Create(new(key, key, a, InvoiceType.Purchase, date, new() { new(p, 2, 50, 0) }), default);
            return await s.Post(i.Id, i.RowVersion, default);
        }
        async Task<CashTransactionView> Cash(string key, Guid account, CashTransactionType type = CashTransactionType.Payment, DateTimeOffset? date = null)
        {
            await using var db = Open();
            var s = new CashTransactionService(db, t);
            var c = await s.Create(new(key, key, account, type, date ?? now, 100, null), default);
            return await s.Post(c.Id, c.RowVersion, default);
        }
        var i = await Invoice("FIN-I", yesterday);
        var c = await Cash("FIN-C", a);
        decimal stock, balance;
        int ledger;
        await using (var db = Open())
        {
            stock = (await db.Products.SingleAsync()).CurrentStock;
            balance = (await db.Accounts.SingleAsync(x => x.Id == a)).CurrentBalance;
            ledger = await db.AccountMovements.CountAsync();
            Check(await db.AuditEvents.AnyAsync(x => x.EntityId == i.Id && x.Action == "Added"), "invoice creation audited");
            var e = await db.AuditEvents.FirstAsync(x => x.EntityId == i.Id && x.Action == "Modified");
            using var doc = JsonDocument.Parse(e.ChangesJson);
            Check(doc.RootElement.GetProperty("Status").GetProperty("Old").GetInt32() == 1 && doc.RootElement.GetProperty("Status")
                .GetProperty("New").GetInt32() == 2, "audit stores before/after status");
            Check(e.CreatedBy == t.UserId && e.TenantId == t.TenantId, "audit actor and tenant from context");
        }
        var request = new AllocationWrite("ALLOC", i.Id, c.Id, 60);
        AllocationView alloc;
        await using (var db = Open())
        {
            var s = new FinancialControlService(db, t);
            alloc = await s.Allocate(request, default);
            Check(alloc.Amount == 60 && !alloc.IsReversed, "partial allocation");
            Check((await s.Allocate(request, default)).Id == alloc.Id, "allocation create idempotency");
            await Reject(async () => { await s.Allocate(request with { Amount = 61 }, default); }, 409, "allocation key mismatch");
        }
        await using (var db = Open())
        {
            Check((await db.Products.SingleAsync()).CurrentStock == stock
                && (await db.Accounts.SingleAsync(x => x.Id == a)).CurrentBalance == balance
                && await db.AccountMovements.CountAsync() == ledger, "allocation never changes stock or account ledger");
            var open = await new FinancialControlService(db, t).OpenInvoices(new(), default);
            var overdue = await new FinancialControlService(db, t).OpenInvoices(new(OverdueOnly: true, Type: InvoiceType.Purchase), default);
            Check(overdue.Items.Single().Id == i.Id, "overdue filter includes a partially paid purchase");
            var partial = await new CashTransactionService(db, t).List(new(AvailableOnly: true, Search: "FIN-C"), default);
            Check(partial.Items.Single().AvailableAmount == 40, "partially used cash shows only its remainder");
            Check(open.Items.Single(x => x.Id == i.Id).Outstanding == 40 && open.Items.Single(x => x.Id == i.Id).DaysOverdue >= 1,
                "outstanding and overdue report");
        }
        await using (var db = Open())
            await Reject(async () =>
            {
                await new FinancialControlService(db, t)
                .Allocate(request with { IdempotencyKey = "OVER", Amount = 41 }, default);
            }, 409,
                "invoice/payment over-allocation blocked");
        await using (var db = Open())
            await Reject(async () => { await new InvoiceService(db, t).Cancel(i.Id, i.RowVersion, default); }, 409,
                "active allocation blocks invoice cancellation");
        await using (var db = Open())
            await Reject(async () => { await new CashTransactionService(db, t).Cancel(c.Id, c.RowVersion, default); }, 409,
                "active allocation blocks cash cancellation");
        var wrong = await Cash("WRONG", b);
        await using (var db = Open())
            await Reject(async () =>
            {
                await new FinancialControlService(db, t)
                .Allocate(request with { IdempotencyKey = "WRONG-A", CashTransactionId = wrong.Id, Amount = 1 }, default);
            }, 409,
                "cross-account allocation blocked");
        var collection = await Cash("COLLECTION", a, CashTransactionType.Collection);
        await using (var db = Open())
            await Reject(async () =>
            {
                await new FinancialControlService(db, t)
                .Allocate(request with { IdempotencyKey = "WRONG-T", CashTransactionId = collection.Id, Amount = 1 }, default);
            }, 409,
                "purchase cannot match collection");
        await using (var db = Open(new Tenant(Guid.NewGuid())))
        {
            Check(!await db.AuditEvents.AnyAsync() && !await db.PaymentAllocations.AnyAsync(), "audit/allocation tenant read isolation");
            await Reject(async () =>
            {
                await new FinancialControlService(db, new Tenant(Guid.NewGuid()))
                .Allocate(request with { IdempotencyKey = "FOREIGN" }, default);
            }, 404, "foreign documents unavailable");
        }
        await using (var db = Open())
        {
            var s = new FinancialControlService(db, t);
            await Reject(async () => { await s.Reverse(alloc.Id, new byte[8], default); }, 409, "stale allocation rejected");
        }
        await using (var db = Open())
        {
            db.AuditReason = "Yanlış eşleme düzeltildi";
            var s = new FinancialControlService(db, t);
            alloc = await s.Reverse(alloc.Id, alloc.RowVersion, default);
            await s.Reverse(alloc.Id, alloc.RowVersion, default);
            Check(alloc.IsReversed && await db.PaymentAllocations.CountAsync() == 1, "reversal preserves allocation, exactly once");
            Check(await db.AuditEvents.AnyAsync(x => x.EntityId == alloc.Id && x.Reason == "Yanlış eşleme düzeltildi"),
                "reversal reason audited");
        }
        await using (var db = Open())
        {
            var row = await db.AuditEvents.FirstAsync();
            row.Action = "tamper";
            try
            {
                await db.SaveChangesAsync();
                throw new Exception("Accepted audit mutation");
            }
            catch (InvalidOperationException) { Check(true, "audit append-only guard"); }
        }
        await using (var db = Open())
        {
            var row = await db.PaymentAllocations.SingleAsync();
            row.Amount = 1;
            try
            {
                await db.SaveChangesAsync();
                throw new Exception("Accepted allocation mutation");
            }
            catch (InvalidOperationException) { Check(true, "allocation financial fields immutable"); }
        }
        await using (var db = Open())
        {
            var s = new FinancialControlService(db, t);
            var due = await s.SetDue(i.Id, new(BusinessCalendar.Day(now).AddDays(10), i.RowVersion), default);
            i = await new InvoiceService(db, t).Get(i.Id, default);
            Check((await s.OpenInvoices(new(OverdueOnly: true, Search: "FIN-I"), default)).TotalCount == 0,
                "future due date excludes prior invoice from overdue list");
            Check(due.DaysOverdue == 0 && due.Outstanding == 100, "due date edit updates aging without balance effect");
            await Reject(async () =>
            {
                await s.SetDue(i.Id, new(BusinessCalendar.Day(yesterday).AddDays(-1), i.RowVersion), default);
            }, 400,
                "due before invoice rejected");
        }
        var priorPayment = await Cash("PRIOR-CASH", a, date: yesterday);
        int auditBefore;
        await using (var db = Open())
            auditBefore = await db.AuditEvents.CountAsync();
        await using (var db = Open())
        {
            await using var tx = await db.Database.BeginTransactionAsync();
            db.Accounts.Add(new Account { Code = "ROLLBACK", Name = "Rollback" });
            await db.SaveChangesAsync();
            await tx.RollbackAsync();
        }
        await using (var db = Open())
        {
            Check(!await db.Accounts.AnyAsync(x => x.Code == "ROLLBACK") && await db.AuditEvents.CountAsync() == auditBefore,
                "business and audit roll back together");
        }
        await using (var db = Open())
        {
            var s = new FinancialControlService(db, t);
            await Reject(async () => { await s.Close(new(BusinessCalendar.Day(now), "today"), default); }, 400,
                "current day cannot close");
            var period = await s.Close(new(BusinessCalendar.Day(yesterday), "Test kapanışı"), default);
            Check(period.ClosedThrough == BusinessCalendar.Day(yesterday), "past period closure");
            await Reject(async () => { await s.Close(new(BusinessCalendar.Day(yesterday).AddDays(-1), "reopen"), default); },
                409, "closed period cannot move backward");
        }
        await using (var db = Open())
            await Reject(async () => { await new InvoiceService(db, t).Cancel(i.Id, i.RowVersion, default); }, 409,
                "closed invoice cannot reverse");
        await using (var db = Open())
            await Reject(async () =>
            {
                await new FinancialControlService(db, t).Allocate(request with
                    { IdempotencyKey = "CLOSED", CashTransactionId = priorPayment.Id, Amount = 1 }, default);
            }, 409, "closed payment cannot allocate");
        await using (var db = Open())
        {
            var s = new FinancialControlService(db, t);
            var cash = new CashTransactionService(db, t);
            var available = new CashTransactionQuery(AvailableOnly: true, AccountId: a, Type: CashTransactionType.Payment);
            var paid = await s.Allocate(request with { IdempotencyKey = "CARRY", Amount = 100 }, default);
            Check((await s.OpenInvoices(new(Search: "FIN-I"), default)).TotalCount == 0 &&
                (await s.OpenInvoices(new(Search: "FIN-I", IncludeSettled: true), default)).Items.Single().Outstanding == 0,
                "settled carry-over remains accessible");
            Check((await cash.List(available, default)).TotalCount == 0, "fully used and closed payments excluded");
            await s.Reverse(paid.Id, paid.RowVersion, default);
            Check((await cash.List(available, default)).Items.Single().AvailableAmount == 100,
                "reversal restores available amount without changing prior invoice");
        }
        await using (var db = Open())
        {
            var s = new InvoiceService(db, t);
            var d = await s.Create(new("BACKDATE", "BACKDATE", a, InvoiceType.Purchase, yesterday, new() { new(p, 1, 1, 0) }), default);
            await Reject(async () => { await s.Post(d.Id, d.RowVersion, default); }, 409, "backdated posting into closed period rejected");
        }
        await using (var db = Open())
        {
            var s = new CashTransactionService(db, t);
            var drafts = await s.Create(new("CLOSED-DRAFT", "CLOSED-DRAFT", a, CashTransactionType.Payment, yesterday, 1, null), default);
            var ledgerBefore = await db.AccountMovements.CountAsync();
            var balanceBefore = (await db.Accounts.SingleAsync(x => x.Id == a)).CurrentBalance;
            var cancelled = await s.Cancel(drafts.Id, drafts.RowVersion, default);
            Check(cancelled.Status == InvoiceStatus.Cancelled && await db.AccountMovements.CountAsync() == ledgerBefore
                && (await db.Accounts.SingleAsync(x => x.Id == a)).CurrentBalance == balanceBefore,
                "closed-period cash draft cancellation has no financial effect");
        }
        var current = await Invoice("CURRENT", now);
        Check(current.Status == InvoiceStatus.Posted, "open current period remains usable");
        await using (var db = Open())
        {
            var page = await new FinancialControlService(db, t).Audit(new(PageSize: 1, EntityType: "FinancialControl"), default);
            Check(page.TotalCount == 1 && page.Items[0].Reason == "Test kapanışı", "filtered/paged audit query");
            Check((await db.Products.SingleAsync()).CurrentStock == stock + 2, "failed financial operations preserve stock");
        }
        Console.WriteLine($"SUCCESS: {n} Phase13 financial/audit checks");
    }

    private sealed record Tenant(Guid TenantId)
        : ICurrentTenant
    {
        public Guid? UserId => Guid.Parse("33333333-3333-3333-3333-333333333333");
    }
}
