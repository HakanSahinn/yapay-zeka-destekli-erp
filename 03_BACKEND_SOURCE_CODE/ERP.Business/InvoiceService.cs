using ERP.DataAccess;
using ERP.Entities;
using Microsoft.EntityFrameworkCore;
namespace ERP.Business;

/// <summary>Fatura yaşam döngüsü: taslak, onay, iptal. Onay stok ve cari hareketlerini aynı transaction içinde yazar;
/// iptal ters kayıt ekler. Mal kabule bağlı alış faturası stoku ikinci kez artırmaz.</summary>
public sealed partial class InvoiceService(ErpDbContext db, ICurrentTenant tenant)
{
    public static InvoiceView View(Invoice i) =>
        new(i.Id, i.Number, i.AccountId, i.Type, i.Status, i.InvoiceDate, i.NetTotal, i.TaxTotal, i.GrandTotal, i.RowVersion,
    i.Items.OrderBy(x => x.LineNumber)
        .Select(x => new LineView(x.ProductId, x.LineNumber, x.Quantity, x.UnitPrice, x.TaxRate, x.NetAmount, x.TaxAmount, x.TotalAmount))
        .ToList(), i.IdempotencyKey, i.GoodsReceiptId);
    public async Task<InvoiceView> Get(Guid id, CancellationToken ct) => View(await Load(id, ct));
    private Task<Invoice?> Find(Guid id, CancellationToken ct) => db.Invoices.Include(x => x.Items)
        .SingleOrDefaultAsync(x => x.Id == id, ct);
    private async Task<Invoice> Load(Guid id, CancellationToken ct) => await Find(id, ct)
        ?? throw new BusinessException(404, "Fatura bulunamadı.");
    private static decimal Money(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
    private static bool Same(Invoice i, InvoiceWrite r) => i.Number == r.Number && i.AccountId == r.AccountId && i.Type == r.Type
        && i.InvoiceDate == r.InvoiceDate &&
     i.Items.OrderBy(x => x.LineNumber).Select(x => new LineWrite(x.ProductId, x.Quantity, x.UnitPrice, x.TaxRate)).SequenceEqual(r.Items);
    public async Task<InvoiceView> Create(InvoiceWrite request, CancellationToken ct)
    {
        var old = await db.Invoices.Include(x => x.Items).SingleOrDefaultAsync(x => x.IdempotencyKey == request.IdempotencyKey, ct);
        if (old != null)
        {
            if (!Same(old, request))
                throw new BusinessException(409, "Aynı idempotency anahtarı farklı içerikle kullanılamaz.");
            return View(old);
        }
        await using var masterRead = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead, ct) : null;
        await DocumentRules.CheckAccount(db, request.AccountId, request.Type, ct);
        await DocumentRules.CheckItems(db, request.Items, ct);
        var invoice = new Invoice
        {
            TenantId = tenant.TenantId,
            Number = request.Number,
            IdempotencyKey = request.IdempotencyKey,
            AccountId = request.AccountId,
            Type = request.Type,
            InvoiceDate = request.InvoiceDate
        };
        int line = 0;
        foreach (var x in request.Items)
        {
            var net = Money(x.Quantity * x.UnitPrice);
            var tax = Money(net * x.TaxRate / 100);
            invoice.Items.Add(new InvoiceItem
            {
                TenantId = tenant.TenantId,
                InvoiceId = invoice.Id,
                ProductId = x.ProductId,
                LineNumber = ++line,
                Quantity = x.Quantity,
                UnitPrice = x.UnitPrice,
                TaxRate = x.TaxRate,
                NetAmount = net,
                TaxAmount = tax,
                TotalAmount = net + tax
            });
        }
        invoice.NetTotal = invoice.Items.Sum(x => x.NetAmount);
        invoice.TaxTotal = invoice.Items.Sum(x => x.TaxAmount);
        invoice.GrandTotal = invoice.NetTotal + invoice.TaxTotal;
        if (invoice.GrandTotal > 9999999999999999.99m)
            throw new BusinessException(400, "Fatura toplamı kapasiteyi aşıyor.");
        db.Invoices.Add(invoice);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 })
        {
            db.ChangeTracker.Clear();
            old = await db.Invoices.Include(x => x.Items).SingleOrDefaultAsync(x => x.IdempotencyKey == request.IdempotencyKey, ct);
            if (old != null && Same(old, request))
                return View(old);
            throw new BusinessException(409, "Fatura numarası veya idempotency anahtarı kullanımda.");
        }
        if (masterRead is not null)
            await masterRead.CommitAsync(ct);
        return View(invoice);
    }

    public async Task<InvoiceView> Post(Guid id, byte[] version, CancellationToken ct) => await Change(id, version, false, ct);
    public async Task<InvoiceView> Cancel(Guid id, byte[] version, CancellationToken ct) => await Change(id, version, true, ct);
    private async Task<InvoiceView> Change(Guid id, byte[] version, bool cancel, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await FinanceGuard.Acquire(db, tenant, ct);
        var i = await Load(id, ct);
        if ((cancel && i.Status == InvoiceStatus.Cancelled) || (!cancel && i.Status == InvoiceStatus.Posted))
            return View(i);
        if (!i.RowVersion.SequenceEqual(version))
            throw new BusinessException(409, "Fatura başka bir işlem tarafından değiştirildi.");
        if (!cancel && i.Status != InvoiceStatus.Draft)
            throw new BusinessException(409, "Yalnızca taslak fatura onaylanabilir.");
        if (cancel && i.Status == InvoiceStatus.Draft)
        {
            i.Status = InvoiceStatus.Cancelled;
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return View(i);
        }
        await FinanceGuard.Date(db, i.InvoiceDate, ct);
        if (!cancel)
            FinanceGuard.NotInFuture(i.InvoiceDate);
        if (cancel && await db.PaymentAllocations.AnyAsync(x => x.InvoiceId == i.Id && !x.IsReversed, ct))
            throw new BusinessException(409, "Önce ödeme eşlemelerini çözün.");
        var account = await db.Accounts.SingleOrDefaultAsync(x => x.Id == i.AccountId, ct)
            ?? throw new BusinessException(409, "Cari kullanılamıyor.");
        var ids = i.Items.Select(x => x.ProductId).Distinct().ToArray();
        var products = await db.Products.Where(x => ids.Contains(x.Id)).OrderBy(x => x.Id).ToDictionaryAsync(x => x.Id, ct);
        if (products.Count != ids.Length)
            throw new BusinessException(409, "Ürün kullanılamıyor.");
        if (!cancel)
        {
            DocumentRules.CheckType(account.Type, i.Type);
            foreach (var item in i.Items)
                ProductRules.CheckQuantity(products[item.ProductId].Unit, item.Quantity);
        }
        var previous = cancel
            ? await db.StockMovements.Where(x => x.InvoiceItemId != null && i.Items.Select(l => l.Id).Contains(x.InvoiceItemId.Value)
            && x.ReversalOfId == null).ToListAsync(ct) : [];
        if (i.GoodsReceiptId != null
            && !await db.GoodsReceipts.AnyAsync(x => x.Id == i.GoodsReceiptId && x.Status == InvoiceStatus.Posted, ct))
            throw new BusinessException(409, "Mal kabul artık aktif değil.");
        var now = DateTimeOffset.UtcNow;
        if (i.GoodsReceiptId == null)
        {
            foreach (var group in i.Items.GroupBy(x => x.ProductId))
            {
                decimal delta = group.Sum(x => x.Quantity) * (i.Type == InvoiceType.Sale ? -1 : 1) * (cancel ? -1 : 1);
                var p = products[group.Key];
                if (p.CurrentStock + delta < 0)
                    throw new BusinessException(409, "Yetersiz stok; işlem bütünüyle geri alındı.");
                p.ApplyStockDelta(delta);
            }
            await StockAlarm.Evaluate(db, products.Values, ct);
            foreach (var line in i.Items)
            {
                var original = cancel ? previous.Single(x => x.InvoiceItemId == line.Id) : null;
                db.StockMovements.Add(new StockMovement
                {
                    TenantId = tenant.TenantId,
                    InvoiceItemId = line.Id,
                    ProductId = line.ProductId,
                    Quantity = line.Quantity * (i.Type == InvoiceType.Sale ? -1 : 1) * (cancel ? -1 : 1),
                    OccurredAt = now,
                    ReversalOfId = original?.Id
                });
            }
        }
        decimal amount = i.GrandTotal * (i.Type == InvoiceType.Sale ? 1 : -1) * (cancel ? -1 : 1);
        account.ApplyBalanceDelta(amount);
        var prior = cancel ? await db.AccountMovements.SingleAsync(x => x.InvoiceId == i.Id && x.ReversalOfId == null, ct) : null;
        db.AccountMovements.Add(new AccountMovement
        {
            TenantId = tenant.TenantId,
            InvoiceId = i.Id,
            AccountId = i.AccountId,
            Amount = amount,
            OccurredAt = now,
            ReversalOfId = prior?.Id
        });
        i.Status = cancel ? InvoiceStatus.Cancelled : InvoiceStatus.Posted;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return View(i);
    }
}
