using ERP.DataAccess;
using ERP.Entities;
using Microsoft.EntityFrameworkCore;
namespace ERP.Business;

/// <summary>Beklenen girişi açık satın alma siparişlerinden hesaplayarak ikmal önerisi üretir.</summary>
public sealed class OrderPlanningService(ErpDbContext db, MrpService mrp, TimeProvider clock)
{
    public async Task<MrpResult> Suggest(OrderMrpRequest r, CancellationToken ct)
    {
        if (r.Items is not { Count: > 0 and <= 10 }
            || r.Items.Any(x => x is null || x.ProductId == Guid.Empty || x.LeadTimeDays is < 1 or > 30) || r.Items.Select(x => x.ProductId)
            .Distinct().Count() != r.Items.Count)
            throw new BusinessException(400, "Planlama girdileri geçersiz.");
        async Task<(List<MrpInput> Input, Dictionary<Guid, decimal> Overdue, string Stamp)> Snapshot()
        {
            await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
            var date = BusinessCalendar.Today(clock);
            var ids = r.Items.Select(x => x.ProductId).ToArray();
            var lines = await db.PurchaseOrderItems.AsNoTracking()
                .Where(x => ids.Contains(x.ProductId) && x.PurchaseOrder.Status == InvoiceStatus.Posted)
                .Select(x => new { x.Id, x.ProductId, x.Quantity, x.PurchaseOrder.ExpectedAt, Version = x.PurchaseOrder.RowVersion })
                .ToListAsync(ct);
            var lineIds = lines.Select(x => x.Id).ToArray();
            var received = await db.GoodsReceiptItems.Where(x => lineIds.Contains(x.PurchaseOrderItemId)
                && x.GoodsReceipt.Status == InvoiceStatus.Posted).GroupBy(x => x.PurchaseOrderItemId)
                .Select(x => new { Id = x.Key, Qty = x.Sum(y => y.Quantity) }).ToDictionaryAsync(x => x.Id, x => x.Qty, ct);
            var start = BusinessCalendar.StartOf(date);
            var overdue = lines.Where(l => l.ExpectedAt < start).GroupBy(l => l.ProductId)
                .ToDictionary(g => g.Key, g => g.Sum(l => l.Quantity - received.GetValueOrDefault(l.Id)));
            var input = r.Items.Select(x =>
                new MrpInput(x.ProductId, x.LeadTimeDays,
                lines.Where(l => l.ProductId == x.ProductId && (r.IncludeOverdue || l.ExpectedAt >= start)
                    && l.ExpectedAt < BusinessCalendar.StartOf(date.AddDays(x.LeadTimeDays)))
                .Sum(l => l.Quantity - received.GetValueOrDefault(l.Id)))).ToList();
            var stamp = date + "/" + string.Join(";", lines.OrderBy(x => x.Id)
                .Select(x => x.Id + ":" + Convert.ToBase64String(x.Version) + ":" + received.GetValueOrDefault(x.Id)
                .ToString(System.Globalization.CultureInfo.InvariantCulture)));
            await tx.CommitAsync(ct);
            return (input, overdue, stamp);
        }
        var before = await Snapshot();
        var result = await mrp.Suggest(new(before.Input), ct);
        var after = await Snapshot();
        if (before.Stamp != after.Stamp)
            throw new BusinessException(409, "Açık siparişler hesaplama sırasında değişti.");
        return result with
        {
            IncomingQuantitySource = "open_purchase_orders",
            Suggestions = result.Suggestions.Select(x => x with
                { OverdueIncomingQuantity = before.Overdue.GetValueOrDefault(x.ProductId) }).ToList()
        };
    }
}
