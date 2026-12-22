using ERP.DataAccess;
using ERP.Entities;
using Microsoft.EntityFrameworkCore;

namespace ERP.Business;

public sealed record StockAlertQuery(int Page = 1, int PageSize = 25, string? Search = null, bool? Open = null);
public sealed record StockAlertView(Guid Id, Guid ProductId, string ProductCode, string ProductName, string Unit,
    decimal StockAtAlert, decimal CriticalStock, decimal CurrentStock, DateTimeOffset RaisedAt, DateTimeOffset? ResolvedAt);

/// <summary>Kritik stok alarmını, stoku veya eşiği değiştiren işlemle aynı transaction içinde açar ve kapatır.</summary>
public static class StockAlarm
{
    /// <summary>SaveChanges öncesinde çağrılır; ürünlerin yeni stok ve eşik değerleri nesnelere işlenmiş olmalıdır.</summary>
    public static async Task Evaluate(ErpDbContext db, IReadOnlyCollection<Product> products, CancellationToken ct)
    {
        var ids = products.Select(x => x.Id).ToArray();
        var open = await db.StockAlerts.Where(x => ids.Contains(x.ProductId) && x.ResolvedAt == null)
            .ToDictionaryAsync(x => x.ProductId, ct);
        foreach (var product in products)
        {
            var critical = !product.IsDeleted && IsCritical(product);
            var alert = open.GetValueOrDefault(product.Id);
            if (critical && alert is null)
                db.StockAlerts.Add(new StockAlert
                {
                    ProductId = product.Id,
                    StockAtAlert = product.CurrentStock,
                    CriticalStock = product.CriticalStock
                });
            else if (!critical && alert is not null)
                alert.ResolvedAt = DateTimeOffset.UtcNow;
        }
    }

    private static readonly Func<Product, bool> IsCritical = ProductRules.IsCritical.Compile();
}

/// <summary>Stok alarmlarının listelenmesi.</summary>
public sealed partial class QueryService
{
    /// <summary>Önce açık alarmlar, sonra en yeni kapananlar. Arşivlenen ürünlerin geçmişi de listede kalır.</summary>
    public async Task<PageResult<StockAlertView>> StockAlerts(StockAlertQuery request, CancellationToken ct)
    {
        new PageQuery(request.Page, request.PageSize, request.Search).Validate();
        var rows = db.TenantRows<StockAlert>().AsNoTracking();
        if (request.Open is not null)
            rows = rows.Where(x => (x.ResolvedAt == null) == request.Open);
        if (!string.IsNullOrWhiteSpace(request.Search))
            rows = rows.Where(x => EF.Functions.Collate(x.Product.Code, SearchRules.Collation).Contains(request.Search) ||
                EF.Functions.Collate(x.Product.Name, SearchRules.Collation).Contains(request.Search));

        var total = await rows.CountAsync(ct);
        var page = rows.OrderBy(x => x.ResolvedAt == null ? 0 : 1).ThenByDescending(x => x.CreatedAt).ThenBy(x => x.Id)
            .Select(x => new StockAlertView(x.Id, x.ProductId, x.Product.Code, x.Product.Name, x.Product.Unit,
                x.StockAtAlert, x.ResolvedAt == null ? x.Product.CriticalStock : x.CriticalStock, x.Product.CurrentStock, x.CreatedAt, x.ResolvedAt));
        return await Page(page, request.Page, request.PageSize, total, ct);
    }
}
