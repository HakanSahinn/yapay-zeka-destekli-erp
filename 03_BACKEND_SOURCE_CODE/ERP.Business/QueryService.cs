using System.Linq.Expressions;
using ERP.DataAccess;
using ERP.Entities;
using Microsoft.EntityFrameworkCore;
namespace ERP.Business;

public record PageQuery(int Page = 1, int PageSize = 25, string? Search = null, string? Sort = null, bool Desc = false)
{
    public void Validate(params string[] sorts)
    {
        if (Page < 1 || PageSize is < 1 or > 100 || (long)(Page - 1) * PageSize > int.MaxValue || Search?.Length > 200
            || (Sort != null && !sorts.Contains(Sort)))
            throw new BusinessException(400, "Sayfa/sayfa boyutu, arama veya sıralama geçersiz.");
    }
}
public sealed record ProductQuery(int Page = 1, int PageSize = 25, string? Search = null, string? Sort = null, bool Desc = false,
    bool? CriticalOnly = null, bool Archived = false, bool Outlook = false) : PageQuery(Page, PageSize, Search, Sort, Desc);
public sealed record AccountQuery(int Page = 1, int PageSize = 25, string? Search = null, string? Sort = null, bool Desc = false,
    bool Archived = false, AccountType? Type = null, bool IncludeUntyped = false) : PageQuery(Page, PageSize, Search, Sort, Desc);
public sealed record InvoiceQuery(int Page = 1, int PageSize = 25, string? Search = null, string? Sort = null, bool Desc = false,
    Guid? AccountId = null, InvoiceType? Type = null, InvoiceStatus? Status = null, DateTimeOffset? From = null, DateTimeOffset? To = null)
    : PageQuery(Page, PageSize, Search, Sort, Desc);
public sealed record StatementQuery(int Page = 1, int PageSize = 25, DateTimeOffset? From = null, DateTimeOffset? To = null, bool Desc = false)
{
    public void Validate() { new PageQuery { Page = Page, PageSize = PageSize }.Validate(); QueryService.Dates(From, To); }
}
public sealed record PageResult<T>(List<T> Items, int Page, int PageSize, int TotalCount);
public sealed record InvoiceSummary(Guid Id, string Number, Guid AccountId, string AccountName, InvoiceType Type, InvoiceStatus Status,
    DateTimeOffset InvoiceDate, decimal GrandTotal, byte[] RowVersion);
public sealed record MovementView(Guid Id, Guid InvoiceId, string InvoiceNumber, DateTimeOffset OccurredAt, decimal Delta,
    Guid? ReversalOfId);
public sealed record StatementView(Guid EntityId, DateTimeOffset? From, DateTimeOffset? To, decimal Opening, decimal Change,
    decimal Closing, PageResult<MovementView> Movements);
public sealed record OverviewView(int ProductCount, int AccountCount, int CriticalProductCount, int DraftInvoiceCount,
    int PostedInvoiceCount, int CancelledInvoiceCount, decimal PostedSalesTotal, decimal PostedPurchasesTotal, decimal Receivables,
    decimal Payables);

/// <summary>Salt okunur listeler ve özetler. Firma süzgeci ErpDbContext tarafından uygulanır.</summary>
public sealed partial class QueryService(ErpDbContext db)
{
    public static void Dates(DateTimeOffset? from, DateTimeOffset? to)
    {
        if (from.HasValue && to.HasValue && from >= to)
            throw new BusinessException(400, "Başlangıç bitişten önce olmalıdır; bitiş tarihi hariçtir.");
    }

    private static IOrderedQueryable<T> Order<T, K>(IQueryable<T> q, Expression<Func<T, K>> key, bool desc) where T : BaseEntity =>
     (desc ? q.OrderByDescending(key) : q.OrderBy(key)).ThenBy(x => x.Id);
    private static async Task<PageResult<T>> Page<T>(IQueryable<T> q, int page, int size, int total, CancellationToken ct) =>
        new(await q.Skip((page - 1) * size).Take(size).ToListAsync(ct), page, size, total);
    public async Task<PageResult<ProductView>> Products(ProductQuery r, CancellationToken ct)
    {
        r.Validate("code", "name", "stock", "criticalStock", "coverage");
        var q = (r.Archived ? db.TenantRows<Product>().Where(x => x.IsDeleted) : db.Products).AsNoTracking();
        if (!string.IsNullOrWhiteSpace(r.Search))
            q = q.Where(x => EF.Functions.Collate(x.Code, SearchRules.Collation).Contains(r.Search)
                || EF.Functions.Collate(x.Name, SearchRules.Collation).Contains(r.Search));
        if (r.CriticalOnly.HasValue)
            q = q.Where(r.CriticalOnly.Value ? ProductRules.IsCritical : ProductRules.IsNotCritical);
        await using var tx = r.Outlook ? await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct) : null;
        var total = await q.CountAsync(ct);
        var sorted = r.Sort switch
        {
            "coverage" => OrderByCoverage(q, r.Desc),
            "name" => Order(q, x => x.Name, r.Desc),
            "stock" => Order(q, x => x.CurrentStock, r.Desc),
            "criticalStock" => Order(q, x => x.CriticalStock, r.Desc),
            _ => Order(q, x => x.Code, r.Desc)
        };
        var page = await Page(sorted.Select(x => new ProductView(x.Id, x.Code, x.Name, x.Unit, x.CriticalStock, x.CurrentStock, x.RowVersion)),
            r.Page, r.PageSize, total, ct);
        if (tx is null)
            return page;
        page = page with { Items = await WithOutlook(page.Items, ct) };
        await tx.CommitAsync(ct);
        return page;
    }

    public async Task<PageResult<AccountView>> Accounts(AccountQuery r, CancellationToken ct)
    {
        r.Validate("code", "name", "balance");
        if (r.Type.HasValue && !Enum.IsDefined(r.Type.Value))
            throw new BusinessException(400, "Cari türü geçersiz.");
        var q = (r.Archived ? db.TenantRows<Account>().Where(x => x.IsDeleted) : db.Accounts).AsNoTracking();
        if (!string.IsNullOrWhiteSpace(r.Search))
            q = q.Where(x => EF.Functions.Collate(x.Code, SearchRules.Collation).Contains(r.Search)
                || EF.Functions.Collate(x.Name, SearchRules.Collation).Contains(r.Search) || x.TaxNumber == r.Search);
        // Hem müşteri hem tedarikçi olan cari iki süzgeçte de görünür.
        if (r.Type.HasValue)
            q = q.Where(x => x.Type == r.Type || x.Type == AccountType.Both || (r.IncludeUntyped && x.Type == null));
        var total = await q.CountAsync(ct);
        var sorted = r.Sort switch
        {
            "name" => Order(q, x => x.Name, r.Desc),
            "balance" => Order(q, x => x.CurrentBalance, r.Desc),
            _ =>
            Order(q, x => x.Code, r.Desc)
        };
        return await Page(sorted.Select(x =>
            new AccountView(x.Id, x.Code, x.Name, x.CurrentBalance, x.RowVersion, x.Type, x.TaxNumber, x.Phone, x.Email, x.Address)),
            r.Page, r.PageSize, total, ct);
    }

    public async Task<PageResult<InvoiceSummary>> Invoices(InvoiceQuery r, CancellationToken ct)
    {
        r.Validate("number", "date", "total", "status");
        Dates(r.From, r.To);
        if (r.AccountId == Guid.Empty || (r.Type.HasValue && !Enum.IsDefined(r.Type.Value))
            || (r.Status.HasValue && !Enum.IsDefined(r.Status.Value)))
            throw new BusinessException(400, "Fatura filtresi geçersiz.");
        var q = db.Invoices.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(r.Search))
            q = q.Where(x => EF.Functions.Collate(x.Number, SearchRules.Collation).Contains(r.Search)
                || EF.Functions.Collate(x.Account.Name, SearchRules.Collation).Contains(r.Search));
        if (r.AccountId.HasValue)
            q = q.Where(x => x.AccountId == r.AccountId);
        if (r.Type.HasValue)
            q = q.Where(x => x.Type == r.Type);
        if (r.Status.HasValue)
            q = q.Where(x => x.Status == r.Status);
        if (r.From.HasValue)
            q = q.Where(x => x.InvoiceDate >= r.From);
        if (r.To.HasValue)
            q = q.Where(x => x.InvoiceDate < r.To);
        var total = await q.CountAsync(ct);
        var sorted = r.Sort switch
        {
            "number" => Order(q, x => x.Number, r.Desc),
            "total" => Order(q, x => x.GrandTotal, r.Desc),
            "status" => Order(q, x => x.Status, r.Desc),
            _ => Order(q, x => x.InvoiceDate, r.Desc)
        };
        return await Page(sorted.Select(x =>
            new InvoiceSummary(x.Id, x.Number, x.AccountId, x.Account.Name, x.Type, x.Status, x.InvoiceDate, x.GrandTotal, x.RowVersion)),
            r.Page, r.PageSize, total, ct);
    }

    public async Task<StatementView> Stock(Guid id, StatementQuery r, CancellationToken ct)
    {
        r.Validate();
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        if (!await db.Products.AnyAsync(x => x.Id == id, ct))
            throw new BusinessException(404, "Ürün bulunamadı.");
        var q = db.StockMovements.AsNoTracking().Where(x => x.ProductId == id);
        if (await q.AnyAsync(x => x.GoodsReceiptItemId != null, ct))
            throw new BusinessException(409, "Mal kabul hareketi için /api/v2/products/{id}/movements kullanın.");
        var opening = r.From.HasValue ? await q.Where(x => x.OccurredAt < r.From).SumAsync(x => (decimal?)x.Quantity, ct) ?? 0 : 0;
        if (r.From.HasValue)
            q = q.Where(x => x.OccurredAt >= r.From);
        if (r.To.HasValue)
            q = q.Where(x => x.OccurredAt < r.To);
        var change = await q.SumAsync(x => (decimal?)x.Quantity, ct) ?? 0;
        var total = await q.CountAsync(ct);
        var page = await Page((r.Desc ? q.OrderByDescending(x => x.OccurredAt).ThenByDescending(x => x.Id)
            : q.OrderBy(x => x.OccurredAt).ThenBy(x => x.Id))
            .Select(x => new MovementView(x.Id, x.InvoiceItem!.InvoiceId, x.InvoiceItem!.Invoice.Number, x.OccurredAt, x.Quantity,
            x.ReversalOfId)), r.Page, r.PageSize, total, ct);
        await tx.CommitAsync(ct);
        return new(id, r.From, r.To, opening, change, opening + change, page);
    }

    public async Task<StatementView> Account(Guid id, StatementQuery r, CancellationToken ct)
    {
        r.Validate();
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        if (!await db.Accounts.AnyAsync(x => x.Id == id, ct))
            throw new BusinessException(404, "Cari bulunamadı.");
        var q = db.AccountMovements.AsNoTracking().Where(x => x.AccountId == id);
        if (await q.AnyAsync(x => x.CashTransactionId != null, ct))
            throw new BusinessException(409, "Tahsilat/ödeme hareketi içeren cari için /api/v2/accounts/{id}/statement kullanın.");
        var opening = r.From.HasValue ? await q.Where(x => x.OccurredAt < r.From).SumAsync(x => (decimal?)x.Amount, ct) ?? 0 : 0;
        if (r.From.HasValue)
            q = q.Where(x => x.OccurredAt >= r.From);
        if (r.To.HasValue)
            q = q.Where(x => x.OccurredAt < r.To);
        var change = await q.SumAsync(x => (decimal?)x.Amount, ct) ?? 0;
        var total = await q.CountAsync(ct);
        var page = await Page((r.Desc ? q.OrderByDescending(x => x.OccurredAt).ThenByDescending(x => x.Id)
            : q.OrderBy(x => x.OccurredAt).ThenBy(x => x.Id))
            .Select(x => new MovementView(x.Id, x.InvoiceId!.Value, x.Invoice!.Number, x.OccurredAt, x.Amount, x.ReversalOfId)), r.Page,
            r.PageSize, total, ct);
        await tx.CommitAsync(ct);
        return new(id, r.From, r.To, opening, change, opening + change, page);
    }

    public async Task<OverviewView> Overview(CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var result = new OverviewView(
        await db.Products.CountAsync(ct), await db.Accounts.CountAsync(ct), await db.Products.CountAsync(ProductRules.IsCritical, ct),
        await db.Invoices.CountAsync(x => x.Status == InvoiceStatus.Draft, ct),
            await db.Invoices.CountAsync(x => x.Status == InvoiceStatus.Posted, ct),
            await db.Invoices.CountAsync(x => x.Status == InvoiceStatus.Cancelled, ct),
        await db.Invoices.Where(x => x.Status == InvoiceStatus.Posted && x.Type == InvoiceType.Sale)
            .SumAsync(x => (decimal?)x.GrandTotal, ct) ?? 0,
        await db.Invoices.Where(x => x.Status == InvoiceStatus.Posted && x.Type == InvoiceType.Purchase)
            .SumAsync(x => (decimal?)x.GrandTotal, ct) ?? 0,
        await db.Accounts.Where(x => x.CurrentBalance > 0).SumAsync(x => (decimal?)x.CurrentBalance, ct) ?? 0,
        -(await db.Accounts.Where(x => x.CurrentBalance < 0).SumAsync(x => (decimal?)x.CurrentBalance, ct) ?? 0));
        await tx.CommitAsync(ct);
        return result;
    }
}
