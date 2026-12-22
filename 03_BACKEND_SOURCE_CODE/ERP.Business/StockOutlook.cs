using ERP.Entities;
using Microsoft.EntityFrameworkCore;

namespace ERP.Business;

/// <summary>Stok listesinin "kaç gün yeter" bilgisi: son günlerin satış hızı ve gün sonu stokları.</summary>
public sealed partial class QueryService
{
    private const int OutlookDays = 30;

    /// <summary>Onaylı satışların dünde biten 30 günü. Bugün tamamlanmadığı için ortalamaya katılmaz.</summary>
    private IQueryable<InvoiceItem> RecentSales()
    {
        var today = BusinessCalendar.Today();
        var from = BusinessCalendar.StartOf(today.AddDays(-OutlookDays));
        var to = BusinessCalendar.StartOf(today);
        return db.InvoiceItems.Where(x => x.Invoice.Type == InvoiceType.Sale && x.Invoice.Status == InvoiceStatus.Posted
            && x.Invoice.InvoiceDate >= from && x.Invoice.InvoiceDate < to);
    }

    /// <summary>Önce bitecek ürün başta gelir; son günlerde satılmayan ürün için gün hesaplanamaz, iki yönde de sonda kalır.</summary>
    private IQueryable<Product> OrderByCoverage(IQueryable<Product> products, bool desc)
    {
        var sales = RecentSales();
        var rows = products.Select(x => new
        {
            Product = x,
            Sold = sales.Where(line => line.ProductId == x.Id).Sum(line => (decimal?)line.Quantity) ?? 0
        }).OrderBy(x => x.Sold > 0 ? 0 : 1);
        var sorted = desc ? rows.ThenByDescending(x => x.Sold > 0 ? x.Product.CurrentStock / x.Sold : 0)
            : rows.ThenBy(x => x.Sold > 0 ? x.Product.CurrentStock / x.Sold : 0);
        return sorted.ThenBy(x => x.Product.Code).ThenBy(x => x.Product.Id).Select(x => x.Product);
    }

    private async Task<List<ProductView>> WithOutlook(List<ProductView> products, CancellationToken ct)
    {
        var ids = products.Select(x => x.Id).ToArray();
        var sold = await RecentSales().Where(x => ids.Contains(x.ProductId)).GroupBy(x => x.ProductId)
            .Select(x => new { x.Key, Quantity = x.Sum(line => line.Quantity) }).ToDictionaryAsync(x => x.Key, x => x.Quantity, ct);
        var firstDay = BusinessCalendar.Today().AddDays(1 - OutlookDays);
        var after = BusinessCalendar.StartOf(firstDay.AddDays(1));
        var movements = (await db.StockMovements.AsNoTracking().Where(x => ids.Contains(x.ProductId) && x.OccurredAt >= after)
            .Select(x => new { x.ProductId, x.OccurredAt, x.Quantity }).ToListAsync(ct))
            .ToLookup(x => x.ProductId, x => (Day: BusinessCalendar.Day(x.OccurredAt), x.Quantity));
        return products.Select(product => product with
        {
            AverageDailySales = decimal.Round(sold.GetValueOrDefault(product.Id) / OutlookDays, 4),
            DailyStock = EndOfDayStock(product.CurrentStock, movements[product.Id], firstDay)
        }).ToList();
    }

    /// <summary>Bugünkü stoktan geriye doğru, o günden sonraki hareketler çıkarılarak bulunur.</summary>
    private static List<decimal> EndOfDayStock(decimal current, IEnumerable<(DateOnly Day, decimal Quantity)> movements, DateOnly firstDay)
    {
        var changes = movements.GroupBy(x => x.Day).ToDictionary(x => x.Key, x => x.Sum(m => m.Quantity));
        var result = new decimal[OutlookDays];
        for (var i = OutlookDays - 1; i >= 0; i--)
        {
            result[i] = current;
            current -= changes.GetValueOrDefault(firstDay.AddDays(i));
        }
        return [.. result];
    }
}
