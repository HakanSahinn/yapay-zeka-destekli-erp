using System.Data;
using ERP.Entities;
using Microsoft.EntityFrameworkCore;

namespace ERP.Business;

public sealed record DashboardQuery(int Page = 1, int PageSize = 6, string? Search = null, string? Sort = null, string? Status = null);

public sealed record DashboardOrderView(Guid Id, string Number, string AccountName, DateTimeOffset ExpectedAt,
    decimal Amount, int ItemCount, string Status);
public sealed record DashboardOrderCounts(int Completed, int Pending, int Critical, int Cancelled);

/// <summary>Bir ayın onaylı satış faturaları toplamı, KDV dahil.</summary>
public sealed record MonthlySale(DateOnly Month, decimal Total);
/// <summary>Vadesi geçmiş açık faturaların sayısı ve kalan tutarı.</summary>
public sealed record OverdueTotal(int Count, decimal Total);

public sealed record DashboardView(decimal MonthlyRevenue, int ActiveOrders, int CriticalStock, int OverdueOrders,
    PageResult<DashboardOrderView> Orders, DashboardOrderCounts OrderCounts, List<MonthlySale> MonthlySales,
    OverdueTotal OverdueReceivables, OverdueTotal OverduePayables);

/// <summary>Genel bakış ekranının aylık satış, sipariş ve kritik stok özetleri.</summary>
public sealed partial class QueryService
{
    private const string SqlTimeZone = "Turkey Standard Time";

    public async Task<DashboardView> Dashboard(DashboardQuery request, CancellationToken ct)
    {
        new PageQuery(request.Page, request.PageSize, request.Search, request.Sort).Validate("date", "amount");
        if (request.Status is not (null or "completed" or "pending" or "critical" or "cancelled"))
            throw new BusinessException(400, "Sipariş durumu geçersiz.");

        var today = BusinessCalendar.Today();
        var firstOfMonth = new DateOnly(today.Year, today.Month, 1);
        var startOfToday = BusinessCalendar.StartOf(today);
        var firstOfSeries = firstOfMonth.AddMonths(-11);
        var seriesStart = BusinessCalendar.StartOf(firstOfSeries);
        var nextMonth = BusinessCalendar.StartOf(firstOfMonth.AddMonths(1));

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var receipts = db.GoodsReceiptItems.Where(x => x.GoodsReceipt.Status == InvoiceStatus.Posted);
        var orders = db.PurchaseOrders.AsNoTracking().Select(order => new
        {
            order.Id,
            order.Number,
            order.ExpectedAt,
            order.Status,
            AccountName = order.Account.Name,
            AccountCode = order.Account.Code,
            ItemCount = order.Items.Count(),
            Amount = order.Items.Sum(line => Math.Round(line.Quantity * line.UnitPrice, 2)
                + Math.Round(Math.Round(line.Quantity * line.UnitPrice, 2) * line.TaxRate / 100, 2)),
            HasRemaining = order.Items.Any(line => line.Quantity >
                (receipts.Where(receipt => receipt.PurchaseOrderItemId == line.Id).Sum(receipt => (decimal?)receipt.Quantity) ?? 0))
        });
        var classified = orders.Select(x => new
        {
            x.Id,
            x.Number,
            x.AccountName,
            x.AccountCode,
            x.ExpectedAt,
            x.Amount,
            x.ItemCount,
            IsActive = x.Status == InvoiceStatus.Posted && x.HasRemaining,
            Status = x.Status == InvoiceStatus.Cancelled ? "cancelled" : x.Status == InvoiceStatus.Draft ? "pending" :
                !x.HasRemaining ? "completed" : x.ExpectedAt < startOfToday ? "critical" : "pending"
        });
        var active = await classified.CountAsync(x => x.IsActive, ct);
        var overdue = await classified.CountAsync(x => x.Status == "critical", ct);
        var orderCounts = new DashboardOrderCounts(
            await classified.CountAsync(x => x.Status == "completed", ct),
            await classified.CountAsync(x => x.Status == "pending", ct),
            overdue,
            await classified.CountAsync(x => x.Status == "cancelled", ct));
        var critical = await db.Products.CountAsync(ProductRules.IsCritical, ct);
        var totals = await db.Invoices.Where(x => x.Type == InvoiceType.Sale && x.Status == InvoiceStatus.Posted &&
                x.InvoiceDate >= seriesStart && x.InvoiceDate < nextMonth)
            .Select(x => new { Day = EF.Functions.AtTimeZone(x.InvoiceDate, SqlTimeZone), x.GrandTotal })
            .GroupBy(x => new { x.Day.Year, x.Day.Month })
            .Select(x => new { x.Key.Year, x.Key.Month, Total = x.Sum(i => i.GrandTotal) })
            .ToDictionaryAsync(x => new DateOnly(x.Year, x.Month, 1), x => x.Total, ct);
        var sales = Enumerable.Range(0, 12).Select(i => firstOfSeries.AddMonths(i))
            .Select(x => new MonthlySale(x, totals.GetValueOrDefault(x))).ToList();
        var late = await Overdue(today, startOfToday, ct);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim();
            classified = classified.Where(x => EF.Functions.Collate(x.Number, SearchRules.Collation).Contains(search) ||
                EF.Functions.Collate(x.AccountName, SearchRules.Collation).Contains(search) ||
                EF.Functions.Collate(x.AccountCode, SearchRules.Collation).Contains(search));
        }
        if (request.Status is not null)
            classified = classified.Where(x => x.Status == request.Status);

        var count = await classified.CountAsync(ct);
        var sorted = request.Sort == "amount" ? classified.OrderByDescending(x => x.Amount)
            : classified.OrderByDescending(x => x.ExpectedAt);
        var rows = await Page(sorted.ThenBy(x => x.Id).Select(x => new DashboardOrderView(x.Id, x.Number, x.AccountName,
            x.ExpectedAt, x.Amount, x.ItemCount, x.Status)),
            request.Page, request.PageSize, count, ct);
        await transaction.CommitAsync(ct);
        return new(sales[^1].Total, active, critical, overdue, rows, orderCounts, sales,
            late.GetValueOrDefault(InvoiceType.Sale, new(0, 0)), late.GetValueOrDefault(InvoiceType.Purchase, new(0, 0)));
    }

    /// <summary>Vade tanımlanmamışsa fatura günü vade sayılır; açık faturalar ekranıyla aynı kuraldır.</summary>
    private Task<Dictionary<InvoiceType, OverdueTotal>> Overdue(DateOnly today, DateTimeOffset startOfToday, CancellationToken ct)
    {
        var paid = db.PaymentAllocations.Where(x => !x.IsReversed).GroupBy(x => x.InvoiceId)
            .Select(x => new { InvoiceId = x.Key, Amount = x.Sum(a => a.Amount) });
        var open =
            from invoice in db.Invoices
            where invoice.Status == InvoiceStatus.Posted
            join allocation in paid on invoice.Id equals allocation.InvoiceId into allocations
            from allocation in allocations.DefaultIfEmpty()
            join term in db.InvoiceTerms on invoice.Id equals term.InvoiceId into terms
            from term in terms.DefaultIfEmpty()
            where term != null ? term.DueDate < today : invoice.InvoiceDate < startOfToday
            select new { invoice.Type, Remaining = invoice.GrandTotal - ((decimal?)allocation.Amount ?? 0) };
        return open.Where(x => x.Remaining > 0).GroupBy(x => x.Type)
            .Select(x => new { x.Key, Count = x.Count(), Total = x.Sum(i => i.Remaining) })
            .ToDictionaryAsync(x => x.Key, x => new OverdueTotal(x.Count, x.Total), ct);
    }
}
