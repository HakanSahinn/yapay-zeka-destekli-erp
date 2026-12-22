using Microsoft.EntityFrameworkCore;
namespace ERP.Business;

public sealed record StockMovementV2(Guid Id, string SourceType, Guid SourceId, string SourceNumber, DateTimeOffset OccurredAt,
    decimal Delta, Guid? ReversalOfId);
public sealed record StockStatementV2(Guid EntityId, DateTimeOffset? From, DateTimeOffset? To, decimal Opening, decimal Change,
    decimal Closing, PageResult<StockMovementV2> Movements);
/// <summary>Stok ekstresi: fatura ve mal kabul hareketlerini açılış ve kapanış miktarıyla listeler.</summary>
public sealed partial class QueryService
{
    public async Task<StockStatementV2> StockV2(Guid id, StatementQuery r, CancellationToken ct)
    {
        r.Validate();
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        if (!await db.Products.AnyAsync(x => x.Id == id, ct))
            throw new BusinessException(404, "Ürün bulunamadı.");
        var q = db.StockMovements.AsNoTracking().Where(x => x.ProductId == id);
        var opening = r.From.HasValue ? await q.Where(x => x.OccurredAt < r.From).SumAsync(x => (decimal?)x.Quantity, ct) ?? 0 : 0;
        if (r.From.HasValue)
            q = q.Where(x => x.OccurredAt >= r.From);
        if (r.To.HasValue)
            q = q.Where(x => x.OccurredAt < r.To);
        var change = await q.SumAsync(x => (decimal?)x.Quantity, ct) ?? 0;
        var count = await q.CountAsync(ct);
        var items = await (r.Desc ? q.OrderByDescending(x => x.OccurredAt).ThenByDescending(x => x.Id)
            : q.OrderBy(x => x.OccurredAt).ThenBy(x => x.Id)).Skip((r.Page - 1) * r.PageSize).Take(r.PageSize)
            .Select(x => new StockMovementV2(x.Id, x.InvoiceItemId != null ? "Invoice" : "GoodsReceipt", x.InvoiceItemId != null
            ? x.InvoiceItem!.InvoiceId : x.GoodsReceiptItem!.GoodsReceiptId, x.InvoiceItemId != null ? x.InvoiceItem!.Invoice.Number
            : x.GoodsReceiptItem!.GoodsReceipt.Number, x.OccurredAt, x.Quantity, x.ReversalOfId)).ToListAsync(ct);
        await tx.CommitAsync(ct);
        return new(id, r.From, r.To, opening, change, opening + change, new(items, r.Page, r.PageSize, count));
    }
}
