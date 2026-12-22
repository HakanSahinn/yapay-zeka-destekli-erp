using ERP.Business;
using ERP.DataAccess;
using ERP.Entities;
using Microsoft.EntityFrameworkCore;
using FluentValidation;
internal static class Phase12Checks
{
    public static async Task Run(string connection)
    {
        var t = new TestTenant(Guid.NewGuid());
        var other = new TestTenant(Guid.NewGuid());
        ErpDbContext Open(TestTenant? x = null) =>
            new(new DbContextOptionsBuilder<ErpDbContext>().UseSqlServer(connection).Options, x ?? t);
        int count = 0;
        void Check(bool value, string label)
        {
            if (!value)
                throw new Exception("FAIL Phase12: " + label);
            count++;
            Console.WriteLine("PASS Phase12: " + label);
        }
        async Task Fail(Func<Task> action, int status, string label)
        {
            try
            {
                await action();
            }
            catch (BusinessException e) when (e.Status == status) { Check(true, label); return; }
            throw new Exception("Expected " + status + ": " + label);
        }
        Guid p, a;
        await using (var db = Open())
        {
            var m = new MasterService(db);
            p = (await m.Create(new ProductWrite("PO-P", "Product", "EA", 0), default)).Id;
            a = (await m.Create(new AccountWrite("PO-A", "Account"), default)).Id;
        }
        var req = new PurchaseOrderWrite("PO-1", "PO-1", a, DateTimeOffset.UtcNow, new() { new(p, 10, 5, 20) });
        OrderView order;
        await using (var db = Open())
        {
            var s = new ProcurementService(db, t);
            order = await s.CreateOrder(req, default);
            Check(order.Status == InvoiceStatus.Draft && order.Items.Single().RemainingQuantity == 10,
                "draft order has all quantity outstanding");
            Check((await s.CreateOrder(req, default)).Id == order.Id, "order create idempotency");
            await Fail(async () => { await s.CreateOrder(req with { Number = "other" }, default); }, 409, "order payload mismatch");
        }
        await using (var db = Open())
        {
            Check((await db.Products.SingleAsync()).CurrentStock == 0 && (await db.Accounts.SingleAsync()).CurrentBalance == 0,
                "order has no financial/stock effect");
        }
        var receive = new ReceiptWrite("GR-1", "GR-1", order.Id, DateTimeOffset.UtcNow, new() { new(order.Items[0].Id, 4) });
        await using (var db = Open())
            await Fail(async () => { await new ProcurementService(db, t).Receive(receive, default); }, 409, "draft order cannot receive");
        await using (var db = Open())
        {
            order = await new ProcurementService(db, t).ChangeOrder(order.Id, order.RowVersion, false, default);
            Check(order.Status == InvoiceStatus.Posted, "order confirmed");
        }
        ReceiptView receipt;
        await using (var db = Open())
        {
            var s = new ProcurementService(db, t);
            receipt = await s.Receive(receive, default);
            Check(receipt.Items.Single().Quantity == 4, "partial receipt");
            Check((await s.Receive(receive, default)).Id == receipt.Id, "receipt retry exactly once");
            await Fail(async () => { await s.Receive(receive with { Number = "mismatch" }, default); }, 409,
                "receipt key payload conflict");
            order = await s.GetOrder(order.Id, default);
            Check(order.Items[0].RemainingQuantity == 6 && order.Items[0].ReceivedQuantity == 4,
                "remaining quantity derived from active receipts");
        }
        await using (var db = Open())
        {
            Check((await db.Products.SingleAsync()).CurrentStock == 4 && (await db.Accounts.SingleAsync()).CurrentBalance == 0,
                "receipt adds stock without liability");
            Check(await db.StockMovements.CountAsync() == 1, "receipt one stock movement");
        }
        await using (var db = Open())
            await Fail(async () =>
            {
                await new ProcurementService(db, t)
                .Receive(receive with { Number = "GR-over", IdempotencyKey = "GR-over", Items = new() { new(order.Items[0].Id, 7) } },
                default);
            }, 409, "over receipt rolls back");
        await using (var db = Open())
        {
            Check(await db.GoodsReceipts.CountAsync() == 1 && (await db.Products.SingleAsync()).CurrentStock == 4,
                "failed receipt no partial effects");
        }
        await using (var db = Open())
            await Fail(async () => { await new ProcurementService(db, t).ChangeOrder(order.Id, order.RowVersion, true, default); }, 409,
                "active receipt blocks order cancellation");
        var invReq = new ReceiptInvoiceWrite("GR-INV", "GR-INV", DateTimeOffset.UtcNow);
        InvoiceView invoice;
        await using (var db = Open())
        {
            var s = new ProcurementService(db, t);
            invoice = await s.CreateInvoice(receipt.Id, invReq, default);
            Check(invoice.GrandTotal == 24, "receipt invoice prices from confirmed order");
            Check((await s.CreateInvoice(receipt.Id, invReq, default)).Id == invoice.Id, "receipt invoice idempotency");
        }
        await using (var db = Open())
            await Fail(async () =>
            {
                await new ProcurementService(db, t)
                .CreateInvoice(receipt.Id, invReq with { Number = "duplicate", IdempotencyKey = "duplicate" }, default);
            }, 409,
                "one active invoice per receipt");
        await using (var db = Open())
        {
            invoice = await new InvoiceService(db, t).Post(invoice.Id, invoice.RowVersion, default);
            Check((await db.Products.SingleAsync()).CurrentStock == 4 && await db.StockMovements.CountAsync() == 1,
                "linked invoice never duplicates stock receipt");
            Check((await db.Accounts.SingleAsync()).CurrentBalance == -24, "linked invoice creates liability");
        }
        await using (var db = Open())
            await Fail(async () => { await new ProcurementService(db, t).CancelReceipt(receipt.Id, receipt.RowVersion, default); }, 409,
                "invoiced receipt cannot be reversed");
        await using (var db = Open())
        {
            invoice = await new InvoiceService(db, t).Cancel(invoice.Id, invoice.RowVersion, default);
            Check((await db.Products.SingleAsync()).CurrentStock == 4 && (await db.Accounts.SingleAsync()).CurrentBalance == 0,
                "invoice cancellation reverses liability only");
        }
        await using (var db = Open())
        {
            var s = new ProcurementService(db, t);
            receipt = await s.GetReceipt(receipt.Id, default);
            receipt = await s.CancelReceipt(receipt.Id, receipt.RowVersion, default);
            await s.CancelReceipt(receipt.Id, receipt.RowVersion, default);
            Check((await db.Products.SingleAsync()).CurrentStock == 0 && await db.StockMovements.CountAsync() == 2,
                "receipt reversal exactly once");
            order = await s.GetOrder(order.Id, default);
            Check(order.Items[0].RemainingQuantity == 10, "reversal restores outstanding quantity");
        }
        await using (var db = Open())
        {
            await Fail(async () => { await new QueryService(db).Stock(p, new(), default); }, 409, "legacy stock statement requests v2");
            var st = await new QueryService(db).StockV2(p, new(), default);
            Check(st.Change == 0 && st.Movements.TotalCount == 2 && st.Movements.Items.All(x => x.SourceType == "GoodsReceipt"),
                "v2 statement contains original and reversal");
        }
        await using (var db = Open(other))
        {
            Check(!await db.PurchaseOrders.AnyAsync() && !await db.GoodsReceipts.AnyAsync(), "tenant procurement read isolation");
            await Fail(async () => { await new ProcurementService(db, other).GetOrder(order.Id, default); }, 404,
                "foreign tenant order inaccessible");
        }
        await using (var db = Open())
            await Fail(async () => { await new ProcurementService(db, t).ChangeOrder(order.Id, new byte[8], true, default); }, 409,
                "stale order version rejected");
        await using (var db = Open())
        {
            order = await new ProcurementService(db, t).ChangeOrder(order.Id, order.RowVersion, true, default);
            Check(order.Status == InvoiceStatus.Cancelled, "order cancellation after receipt reversal");
        }
        await using (var db = Open())
            await Fail(async () =>
            {
                await new ProcurementService(db, t)
                .Receive(receive with { Number = "closed", IdempotencyKey = "closed" }, default);
            }, 409, "cancelled order cannot receive");
        await using (var db = Open())
            await Fail(async () =>
            {
                await new ProcurementService(db, t)
                .Receive(receive with { Items = new() { new(order.Items[0].Id, .00001m) } }, default);
            }, 400,
                "receipt quantity precision enforced");
        await using (var db = Open())
        {
            var l = await db.PurchaseOrderItems.SingleAsync();
            l.Quantity = 99;
            try
            {
                await db.SaveChangesAsync();
                throw new Exception("Mutation accepted");
            }
            catch (InvalidOperationException) { Check(true, "order lines immutable"); }
        }
        Console.WriteLine($"SUCCESS: {count} Phase12 procurement checks");
    }

    private sealed record TestTenant(Guid TenantId)
        : ICurrentTenant
    {
        public Guid? UserId => Guid.Parse("11111111-1111-1111-1111-111111111111");
    }
}
