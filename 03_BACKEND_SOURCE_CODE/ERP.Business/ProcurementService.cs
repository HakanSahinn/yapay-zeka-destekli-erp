using ERP.DataAccess;
using ERP.Entities;
using Microsoft.EntityFrameworkCore;
using FluentValidation;
namespace ERP.Business;

public sealed record PurchaseOrderWrite(string Number, string IdempotencyKey, Guid AccountId, DateTimeOffset ExpectedAt,
    List<LineWrite> Items);
public sealed record PurchaseOrderEdit(string Number, DateTimeOffset ExpectedAt, List<LineWrite> Items, byte[] RowVersion);
public sealed record OrderLineView(Guid Id, Guid ProductId, decimal Quantity, decimal UnitPrice, decimal TaxRate, decimal ReceivedQuantity,
    decimal RemainingQuantity);
public sealed record OrderView(Guid Id, string Number, string IdempotencyKey, Guid AccountId, DateTimeOffset ExpectedAt,
    InvoiceStatus Status, byte[] RowVersion, List<OrderLineView> Items);
public sealed record ReceiptLineWrite(Guid PurchaseOrderItemId, decimal Quantity);
public sealed record ReceiptWrite(string Number, string IdempotencyKey, Guid PurchaseOrderId, DateTimeOffset ReceivedAt,
    List<ReceiptLineWrite> Items);
public sealed record ReceiptLineView(Guid Id, Guid PurchaseOrderItemId, Guid ProductId, decimal Quantity);
public sealed record ReceiptView(Guid Id, string Number, string IdempotencyKey, Guid PurchaseOrderId, Guid AccountId,
    DateTimeOffset ReceivedAt, InvoiceStatus Status, byte[] RowVersion, List<ReceiptLineView> Items);
public sealed record ReceiptInvoiceWrite(string Number, string IdempotencyKey, DateTimeOffset InvoiceDate);
public sealed record OrderMrpInput(Guid ProductId, int LeadTimeDays);
public sealed record OrderMrpRequest(List<OrderMrpInput> Items, bool IncludeOverdue = true);
public sealed record OrderQuery(int Page = 1, int PageSize = 25, string? Search = null, string? Sort = null,
    bool Desc = false, bool OverdueOnly = false) : PageQuery(Page, PageSize, Search, Sort, Desc);
public sealed record ReceiptQuery(int Page = 1, int PageSize = 25, string? Search = null, string? Sort = null, bool Desc = false,
    Guid? PurchaseOrderId = null) : PageQuery(Page, PageSize, Search, Sort, Desc);

/// <summary>Satın alma siparişi, mal kabul ve mal kabulden alış faturası. Stok, mal kabul anında artar.</summary>
public sealed class ProcurementService(ErpDbContext db, ICurrentTenant tenant)
{
    private static void Text(string? value, int max)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > max)
            throw new BusinessException(400, "Belge numarası/anahtarı geçersiz.");
    }

    private static void Version(byte[]? value, byte[] current)
    {
        if (value is not { Length: 8 })
            throw new BusinessException(400, "RowVersion zorunludur.");
        if (!value.SequenceEqual(current))
            throw new BusinessException(409, "Belge değişti; yeniden okuyun.");
    }

    private async Task<PurchaseOrder> Order(Guid id, CancellationToken ct) => await db.PurchaseOrders.Include(x => x.Items)
        .SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw new BusinessException(404, "Sipariş bulunamadı.");
    private async Task<GoodsReceipt> Receipt(Guid id, CancellationToken ct) => await db.GoodsReceipts.Include(x => x.Items)
        .SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw new BusinessException(404, "Mal kabul bulunamadı.");
    private async Task<OrderView> View(PurchaseOrder o, CancellationToken ct)
    {
        var sums = await db.GoodsReceiptItems.Where(x => x.GoodsReceipt.PurchaseOrderId == o.Id
            && x.GoodsReceipt.Status == InvoiceStatus.Posted).GroupBy(x => x.PurchaseOrderItemId)
            .Select(x => new { Id = x.Key, Qty = x.Sum(y => y.Quantity) }).ToDictionaryAsync(x => x.Id, x => x.Qty, ct);
        return MapOrder(o, sums);
    }

    private static OrderView MapOrder(PurchaseOrder o, Dictionary<Guid, decimal> sums) =>
        new(o.Id, o.Number, o.IdempotencyKey, o.AccountId, o.ExpectedAt, o.Status, o.RowVersion, o.Items.OrderBy(x => x.ProductId)
        .Select(x => new OrderLineView(x.Id, x.ProductId, x.Quantity, x.UnitPrice, x.TaxRate, sums.GetValueOrDefault(x.Id),
        x.Quantity - sums.GetValueOrDefault(x.Id))).ToList());
    private static ReceiptView View(GoodsReceipt r) =>
        new(r.Id, r.Number, r.IdempotencyKey, r.PurchaseOrderId, r.AccountId, r.ReceivedAt, r.Status, r.RowVersion,
        r.Items.OrderBy(x => x.PurchaseOrderItemId).Select(x => new ReceiptLineView(x.Id, x.PurchaseOrderItemId, x.ProductId, x.Quantity))
        .ToList());
    public async Task<OrderView> GetOrder(Guid id, CancellationToken ct) => await View(await Order(id, ct), ct);
    public async Task<ReceiptView> GetReceipt(Guid id, CancellationToken ct) => View(await Receipt(id, ct));
    public async Task<PageResult<ReceiptView>> Receipts(ReceiptQuery q, CancellationToken ct)
    {
        q.Validate("number");
        if (q.PurchaseOrderId == Guid.Empty)
            throw new BusinessException(400, "Sipariş filtresi geçersiz.");
        var rows = db.GoodsReceipts.AsNoTracking();
        if (q.PurchaseOrderId.HasValue)
            rows = rows.Where(x => x.PurchaseOrderId == q.PurchaseOrderId);
        if (!string.IsNullOrWhiteSpace(q.Search))
            rows = rows.Where(x => EF.Functions.Collate(x.Number, SearchRules.Collation).Contains(q.Search));
        var total = await rows.CountAsync(ct);
        var list = await (q.Desc ? rows.OrderByDescending(x => x.Number) : rows.OrderBy(x => x.Number)).ThenBy(x => x.Id)
            .Include(x => x.Items).Skip((q.Page - 1) * q.PageSize).Take(q.PageSize).ToListAsync(ct);
        return new(list.Select(View).ToList(), q.Page, q.PageSize, total);
    }

    public async Task<PageResult<OrderView>> Orders(OrderQuery q, CancellationToken ct)
    {
        q.Validate("number");
        var rows = db.PurchaseOrders.AsNoTracking();
        if (q.OverdueOnly)
        {
            var start = BusinessCalendar.StartOf(BusinessCalendar.Today());
            var posted = db.GoodsReceiptItems.Where(x => x.GoodsReceipt.Status == InvoiceStatus.Posted);
            rows = rows.Where(o => o.Status == InvoiceStatus.Posted && o.ExpectedAt < start && o.Items.Any(line =>
                line.Quantity > (posted.Where(r => r.PurchaseOrderItemId == line.Id).Sum(r => (decimal?)r.Quantity) ?? 0)));
        }
        if (!string.IsNullOrWhiteSpace(q.Search))
            rows = rows.Where(x => EF.Functions.Collate(x.Number, SearchRules.Collation).Contains(q.Search));
        var total = await rows.CountAsync(ct);
        var selected = await (q.Desc ? rows.OrderByDescending(x => x.Number) : rows.OrderBy(x => x.Number)).ThenBy(x => x.Id)
            .Include(x => x.Items).Skip((q.Page - 1) * q.PageSize).Take(q.PageSize).ToListAsync(ct);
        var ids = selected.Select(x => x.Id).ToArray();
        var sums = await db.GoodsReceiptItems.Where(x => ids.Contains(x.GoodsReceipt.PurchaseOrderId)
            && x.GoodsReceipt.Status == InvoiceStatus.Posted).GroupBy(x => x.PurchaseOrderItemId)
            .Select(x => new { Id = x.Key, Qty = x.Sum(y => y.Quantity) }).ToDictionaryAsync(x => x.Id, x => x.Qty, ct);
        return new(selected.Select(o => MapOrder(o, sums)).ToList(), q.Page, q.PageSize, total);
    }

    public async Task<OrderView> CreateOrder(PurchaseOrderWrite r, CancellationToken ct)
    {
        Text(r.Number, 50);
        Text(r.IdempotencyKey, 100);
        if (r.ExpectedAt == default || r.Items is not { Count: > 0 and <= 100 } || r.Items.Any(x => x is null)
            || r.Items.Select(x => x.ProductId).Distinct().Count() != r.Items.Count)
            throw new BusinessException(400, "Sipariş satırları/tarih geçersiz; ürünler benzersiz olmalıdır.");
        await new InvoiceValidator()
            .ValidateAndThrowAsync(new InvoiceWrite(r.Number, r.IdempotencyKey, r.AccountId, InvoiceType.Purchase, r.ExpectedAt, r.Items),
            ct);
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var old = await db.PurchaseOrders.Include(x => x.Items).SingleOrDefaultAsync(x => x.IdempotencyKey == r.IdempotencyKey, ct);
        if (old != null)
        {
            if (old.Number != r.Number || old.AccountId != r.AccountId || old.ExpectedAt != r.ExpectedAt
                || !old.Items.OrderBy(x => x.ProductId).Select(x => new LineWrite(x.ProductId, x.Quantity, x.UnitPrice, x.TaxRate))
                .SequenceEqual(r.Items.OrderBy(x => x.ProductId)))
                throw new BusinessException(409, "Anahtar farklı içerikle kullanıldı.");
            return await View(old, ct);
        }
        await DocumentRules.CheckAccount(db, r.AccountId, InvoiceType.Purchase, ct);
        await DocumentRules.CheckItems(db, r.Items, ct);
        var o = new PurchaseOrder
        {
            Number = r.Number,
            IdempotencyKey = r.IdempotencyKey,
            AccountId = r.AccountId,
            ExpectedAt = r.ExpectedAt
        };
        foreach (var l in r.Items)
            o.Items.Add(new PurchaseOrderItem
            {
                PurchaseOrderId = o.Id,
                ProductId = l.ProductId,
                Quantity = l.Quantity,
                UnitPrice = l.UnitPrice,
                TaxRate = l.TaxRate
            });
        db.PurchaseOrders.Add(o);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await View(o, ct);
    }

    public async Task<OrderView> UpdateDraft(Guid id, PurchaseOrderEdit input, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var order = await Order(id, ct);
        Version(input.RowVersion, order.RowVersion);
        if (order.Status != InvoiceStatus.Draft)
            throw new BusinessException(409, "Yalnızca taslak sipariş düzenlenebilir.");
        if (input.ExpectedAt == default || input.Items is not { Count: > 0 and <= 100 } ||
            input.Items.Any(x => x is null) || input.Items.Select(x => x.ProductId).Distinct().Count() != input.Items.Count)
            throw new BusinessException(400, "Sipariş satırları ve tarih geçerli olmalıdır. Ürünler benzersiz olmalıdır.");
        await new InvoiceValidator().ValidateAndThrowAsync(new InvoiceWrite(input.Number, order.IdempotencyKey, order.AccountId,
            InvoiceType.Purchase, input.ExpectedAt, input.Items), ct);
        var next = input.Items.ToDictionary(x => x.ProductId);
        await DocumentRules.CheckAccount(db, order.AccountId, InvoiceType.Purchase, ct);
        await DocumentRules.CheckItems(db, input.Items, ct);
        db.EditDraftPurchaseOrder(order, next.Keys.ToHashSet());
        foreach (var line in order.Items)
        {
            var value = next[line.ProductId];
            line.Quantity = value.Quantity;
            line.UnitPrice = value.UnitPrice;
            line.TaxRate = value.TaxRate;
            next.Remove(line.ProductId);
        }
        foreach (var line in next.Values)
            db.PurchaseOrderItems.Add(new PurchaseOrderItem
            {
                PurchaseOrderId = id,
                ProductId = line.ProductId,
                Quantity = line.Quantity,
                UnitPrice = line.UnitPrice,
                TaxRate = line.TaxRate
            });

        order.Number = input.Number;
        order.ExpectedAt = input.ExpectedAt;
        order.UpdatedAt = DateTimeOffset.UtcNow;
        db.Entry(order).Property(x => x.UpdatedAt).IsModified = true;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return await View(order, ct);
    }

    public async Task<OrderView> ChangeOrder(Guid id, byte[] version, bool cancel, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var o = await Order(id, ct);
        var target = cancel ? InvoiceStatus.Cancelled : InvoiceStatus.Posted;
        if (o.Status == target)
            return await View(o, ct);
        Version(version, o.RowVersion);
        if (!cancel && o.Status != InvoiceStatus.Draft)
            throw new BusinessException(409, "İptal sipariş açılamaz.");
        if (cancel && await db.GoodsReceipts.AnyAsync(x => x.PurchaseOrderId == id && x.Status == InvoiceStatus.Posted, ct))
            throw new BusinessException(409, "Önce aktif mal kabulleri iptal edin.");
        if (!cancel)
        {
            await DocumentRules.CheckAccount(db, o.AccountId, InvoiceType.Purchase, ct);
            await DocumentRules.CheckItems(db, o.Items.Select(x => new LineWrite(x.ProductId, x.Quantity, x.UnitPrice, x.TaxRate)), ct);
        }
        o.Status = target;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await View(o, ct);
    }

    public async Task<ReceiptView> Receive(ReceiptWrite r, CancellationToken ct)
    {
        Text(r.Number, 50);
        Text(r.IdempotencyKey, 100);
        if (!BusinessCalendar.IsPlausibleDocumentDate(r.ReceivedAt) || r.Items is not { Count: > 0 and <= 100 }
            || r.Items.Any(x => x is null || x.Quantity <= 0 || x.Quantity > 1_000_000_000m || decimal.Round(x.Quantity, 4) != x.Quantity)
            || r.Items.Select(x => x.PurchaseOrderItemId).Distinct().Count() != r.Items.Count)
            throw new BusinessException(400, "Mal kabul satırları/tarih geçersiz.");
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        await FinanceGuard.Acquire(db, tenant, ct);
        var old = await db.GoodsReceipts.Include(x => x.Items).SingleOrDefaultAsync(x => x.IdempotencyKey == r.IdempotencyKey, ct);
        if (old != null)
        {
            if (old.Number != r.Number || old.PurchaseOrderId != r.PurchaseOrderId || old.ReceivedAt != r.ReceivedAt
                || !old.Items.OrderBy(x => x.PurchaseOrderItemId).Select(x => new ReceiptLineWrite(x.PurchaseOrderItemId, x.Quantity))
                .SequenceEqual(r.Items.OrderBy(x => x.PurchaseOrderItemId)))
                throw new BusinessException(409, "Anahtar farklı içerikle kullanıldı.");
            return View(old);
        }
        await FinanceGuard.Date(db, r.ReceivedAt, ct);
        FinanceGuard.NotInFuture(r.ReceivedAt);
        var o = await Order(r.PurchaseOrderId, ct);
        if (o.Status != InvoiceStatus.Posted)
            throw new BusinessException(409, "Yalnızca açık siparişe mal kabul yapılabilir.");
        var current = await View(o, ct);
        await DocumentRules.CheckAccount(db, o.AccountId, InvoiceType.Purchase, ct);
        var receipt = new GoodsReceipt
        {
            Number = r.Number,
            IdempotencyKey = r.IdempotencyKey,
            PurchaseOrderId = o.Id,
            AccountId = o.AccountId,
            ReceivedAt = r.ReceivedAt
        };
        var changed = new List<Product>();
        foreach (var input in r.Items.OrderBy(x => x.PurchaseOrderItemId))
        {
            var line = current.Items.SingleOrDefault(x => x.Id == input.PurchaseOrderItemId)
                ?? throw new BusinessException(400, "Satır bu siparişe ait değil.");
            if (input.Quantity > line.RemainingQuantity)
                throw new BusinessException(409, "Kalan sipariş miktarı aşılamaz.");
            var item = new GoodsReceiptItem
            {
                GoodsReceiptId = receipt.Id,
                PurchaseOrderItemId = line.Id,
                ProductId = line.ProductId,
                Quantity = input.Quantity
            };
            receipt.Items.Add(item);
            var product = await db.Products.SingleAsync(x => x.Id == line.ProductId, ct);
            ProductRules.CheckQuantity(product.Unit, input.Quantity);
            product.ApplyStockDelta(input.Quantity);
            changed.Add(product);
            db.StockMovements.Add(new StockMovement
            {
                GoodsReceiptItemId = item.Id,
                ProductId = line.ProductId,
                Quantity = input.Quantity,
                OccurredAt = DateTimeOffset.UtcNow
            });
        }

        await StockAlarm.Evaluate(db, changed, ct);
        o.UpdatedAt = DateTimeOffset.UtcNow;
        db.GoodsReceipts.Add(receipt);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return View(receipt);
    }

    public async Task<ReceiptView> CancelReceipt(Guid id, byte[] version, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        await FinanceGuard.Acquire(db, tenant, ct);
        var r = await Receipt(id, ct);
        if (r.Status == InvoiceStatus.Cancelled)
            return View(r);
        Version(version, r.RowVersion);
        await FinanceGuard.Date(db, r.ReceivedAt, ct);
        if (await db.Invoices.AnyAsync(x => x.GoodsReceiptId == id && x.Status != InvoiceStatus.Cancelled, ct))
            throw new BusinessException(409, "Önce bağlı faturayı iptal edin.");
        var prior = await db.StockMovements.Where(x => x.GoodsReceiptItemId != null && r.Items.Select(l => l.Id)
            .Contains(x.GoodsReceiptItemId.Value) && x.ReversalOfId == null).ToListAsync(ct);
        var changed = new List<Product>();
        foreach (var l in r.Items.OrderBy(x => x.ProductId))
        {
            var p = await db.Products.SingleAsync(x => x.Id == l.ProductId, ct);
            if (p.CurrentStock < l.Quantity)
                throw new BusinessException(409, "İptal stok eksiye düşürür.");
            p.ApplyStockDelta(-l.Quantity);
            changed.Add(p);
            db.StockMovements.Add(new StockMovement
            {
                GoodsReceiptItemId = l.Id,
                ProductId = l.ProductId,
                Quantity = -l.Quantity,
                OccurredAt = DateTimeOffset.UtcNow,
                ReversalOfId = prior.Single(x => x.GoodsReceiptItemId == l.Id).Id
            });
        }
        await StockAlarm.Evaluate(db, changed, ct);
        (await Order(r.PurchaseOrderId, ct)).UpdatedAt = DateTimeOffset.UtcNow;
        r.Status = InvoiceStatus.Cancelled;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return View(r);
    }

    public async Task<InvoiceView> CreateInvoice(Guid receiptId, ReceiptInvoiceWrite input, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var r = await Receipt(receiptId, ct);
        if (r.Status != InvoiceStatus.Posted)
            throw new BusinessException(409, "İptal mal kabul faturalanamaz.");
        var old = await db.Invoices.Include(x => x.Items).SingleOrDefaultAsync(x => x.IdempotencyKey == input.IdempotencyKey, ct);
        if (old != null)
        {
            if (old.GoodsReceiptId != r.Id || old.Number != input.Number || old.InvoiceDate != input.InvoiceDate)
                throw new BusinessException(409, "Anahtar farklı içerikle kullanıldı.");
            return InvoiceService.View(old);
        }
        if (await db.Invoices.AnyAsync(x => x.GoodsReceiptId == r.Id && x.Status != InvoiceStatus.Cancelled, ct))
            throw new BusinessException(409, "Mal kabul zaten faturaya bağlı.");
        var o = await Order(r.PurchaseOrderId, ct);
        var request = new InvoiceWrite(input.Number, input.IdempotencyKey, r.AccountId, InvoiceType.Purchase, input.InvoiceDate,
            r.Items.OrderBy(x => x.PurchaseOrderItemId)
            .Select(x =>
            {
                var line = o.Items.Single(y => y.Id == x.PurchaseOrderItemId);
                return new LineWrite(x.ProductId, x.Quantity,
            line.UnitPrice, line.TaxRate);
            }).ToList());
        await new InvoiceValidator().ValidateAndThrowAsync(request, ct);
        var view = await new InvoiceService(db, tenant).Create(request, ct);
        var invoice = await db.Invoices.SingleAsync(x => x.Id == view.Id, ct);
        invoice.GoodsReceiptId = r.Id;
        r.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return InvoiceService.View(invoice);
    }
}
