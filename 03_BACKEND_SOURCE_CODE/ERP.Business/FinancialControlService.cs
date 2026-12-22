using ERP.DataAccess;
using ERP.Entities;
using Microsoft.EntityFrameworkCore;
namespace ERP.Business;

public sealed record AllocationWrite(string IdempotencyKey, Guid InvoiceId, Guid CashTransactionId, decimal Amount);
public sealed record AllocationView(Guid Id, string IdempotencyKey, Guid InvoiceId, Guid CashTransactionId, Guid AccountId, decimal Amount,
    bool IsReversed, DateTimeOffset? ReversedAt, byte[] RowVersion);
public sealed record DueDateWrite(DateOnly DueDate, byte[] InvoiceRowVersion);
public sealed record OpenInvoiceQuery(int Page = 1, int PageSize = 25, string? Search = null, string? Sort = null,
    bool Desc = false, bool IncludeSettled = false, InvoiceType? Type = null, bool OverdueOnly = false)
    : PageQuery(Page, PageSize, Search, Sort, Desc);
public sealed record OpenInvoiceView(Guid Id, string Number, Guid AccountId, InvoiceType Type, DateOnly DueDate, decimal Total,
    decimal Allocated, decimal Outstanding, int DaysOverdue, byte[] RowVersion);
public sealed record PeriodWrite(DateOnly ClosedThrough, string Reason);
public sealed record PeriodView(DateOnly? ClosedThrough);
public sealed record AuditView(Guid Id, string EntityType, Guid EntityId, string Action, string ChangesJson, string? Reason,
    string? TraceId, DateTimeOffset CreatedAt, Guid? CreatedBy);
public sealed record AuditQuery(int Page = 1, int PageSize = 25, string? EntityType = null, Guid? EntityId = null,
    DateTimeOffset? From = null, DateTimeOffset? To = null);

/// <summary>Ödeme eşleme, vade, açık fatura, dönem kapanışı ve işlem geçmişi.</summary>
public sealed class FinancialControlService(ErpDbContext db, ICurrentTenant tenant)
{
    static AllocationView View(PaymentAllocation x) =>
        new(x.Id, x.IdempotencyKey, x.InvoiceId, x.CashTransactionId, x.AccountId, x.Amount, x.IsReversed, x.ReversedAt, x.RowVersion);
    public async Task<AllocationView> Allocate(AllocationWrite r, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(r.IdempotencyKey) || r.IdempotencyKey.Length > 100 || r.Amount <= 0 || r.Amount > 9999999999999999.99m
            || decimal.Round(r.Amount, 2) != r.Amount)
            throw new BusinessException(400, "Eşleme anahtarı/tutarı geçersiz.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await FinanceGuard.Acquire(db, tenant, ct);
        var old = await db.PaymentAllocations.SingleOrDefaultAsync(x => x.IdempotencyKey == r.IdempotencyKey, ct);
        if (old != null)
        {
            if (old.InvoiceId != r.InvoiceId || old.CashTransactionId != r.CashTransactionId || old.Amount != r.Amount)
                throw new BusinessException(409, "Anahtar farklı içerikle kullanıldı.");
            return View(old);
        }
        var i = await db.Invoices.SingleOrDefaultAsync(x => x.Id == r.InvoiceId, ct)
            ?? throw new BusinessException(404, "Fatura bulunamadı.");
        var c = await db.CashTransactions.SingleOrDefaultAsync(x => x.Id == r.CashTransactionId, ct)
            ?? throw new BusinessException(404, "Ödeme belgesi bulunamadı.");
        if (i.Status != InvoiceStatus.Posted || c.Status != InvoiceStatus.Posted || i.AccountId != c.AccountId
            || (i.Type == InvoiceType.Sale) != (c.Type == CashTransactionType.Collection))
            throw new BusinessException(409, "Yalnızca aynı carinin onaylı satış/tahsilat veya alış/ödeme belgeleri eşlenebilir.");
        // Önceki dönemden devreden faturayı değiştirmeden açık dönemin ödemesiyle eşleştirir.
        await FinanceGuard.Date(db, c.TransactionDate, ct);
        var usedI = await db.PaymentAllocations.Where(x => x.InvoiceId == i.Id && !x.IsReversed).SumAsync(x => (decimal?)x.Amount, ct) ?? 0;
        var usedC = await db.PaymentAllocations.Where(x => x.CashTransactionId == c.Id && !x.IsReversed)
            .SumAsync(x => (decimal?)x.Amount, ct) ?? 0;
        if (usedI + r.Amount > i.GrandTotal || usedC + r.Amount > c.Amount)
            throw new BusinessException(409, "Fatura veya ödeme açık tutarı aşıldı.");
        var value = new PaymentAllocation
        {
            IdempotencyKey = r.IdempotencyKey,
            InvoiceId = i.Id,
            CashTransactionId = c.Id,
            AccountId = i.AccountId,
            Amount = r.Amount
        };
        db.PaymentAllocations.Add(value);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return View(value);
    }

    public async Task<AllocationView> Reverse(Guid id, byte[] version, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await FinanceGuard.Acquire(db, tenant, ct);
        var a = await db.PaymentAllocations.Include(x => x.Invoice).Include(x => x.CashTransaction)
            .SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw new BusinessException(404, "Eşleme bulunamadı.");
        if (a.IsReversed)
            return View(a);
        if (version is not { Length: 8 } || !a.RowVersion.SequenceEqual(version))
            throw new BusinessException(409, "Eşleme değişti.");
        await FinanceGuard.Date(db, a.CreatedAt, ct);
        await FinanceGuard.Date(db, a.CashTransaction.TransactionDate, ct);
        a.IsReversed = true;
        a.ReversedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return View(a);
    }

    public async Task<PageResult<AllocationView>> Allocations(Guid id, PageQuery q, CancellationToken ct)
    {
        q.Validate();
        if (!await db.Invoices.AnyAsync(x => x.Id == id, ct))
            throw new BusinessException(404, "Fatura bulunamadı.");
        var rows = db.PaymentAllocations.AsNoTracking().Where(x => x.InvoiceId == id);
        if (!string.IsNullOrWhiteSpace(q.Search))
            rows = rows.Where(x => x.IdempotencyKey.Contains(q.Search));
        var count = await rows.CountAsync(ct);
        var items = await (q.Desc ? rows.OrderByDescending(x => x.CreatedAt) : rows.OrderBy(x => x.CreatedAt)).ThenBy(x => x.Id)
            .Skip((q.Page - 1) * q.PageSize).Take(q.PageSize).ToListAsync(ct);
        return new(items.Select(View).ToList(), q.Page, q.PageSize, count);
    }

    public async Task<OpenInvoiceView> SetDue(Guid id, DueDateWrite r, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await FinanceGuard.Acquire(db, tenant, ct);
        var i = await db.Invoices.SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw new BusinessException(404, "Fatura bulunamadı.");
        if (r.InvoiceRowVersion is not { Length: 8 } || !i.RowVersion.SequenceEqual(r.InvoiceRowVersion))
            throw new BusinessException(409, "Fatura değişti.");
        if (i.Status == InvoiceStatus.Cancelled || r.DueDate < BusinessCalendar.Day(i.InvoiceDate))
            throw new BusinessException(400, "Vade fatura tarihinden önce olamaz; iptal belge değiştirilemez.");
        await FinanceGuard.Date(db, i.InvoiceDate, ct);
        var terms = await db.InvoiceTerms.SingleOrDefaultAsync(x => x.InvoiceId == id, ct);
        if (terms == null)
            db.InvoiceTerms.Add(new InvoiceTerm { InvoiceId = id, DueDate = r.DueDate });
        else
            terms.DueDate = r.DueDate;
        i.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        var used = await db.PaymentAllocations.Where(x => x.InvoiceId == id && !x.IsReversed).SumAsync(x => (decimal?)x.Amount, ct) ?? 0;
        return OpenView(i, r.DueDate, used);
    }

    static OpenInvoiceView OpenView(Invoice i, DateOnly due, decimal allocated) =>
        new(i.Id, i.Number, i.AccountId, i.Type, due, i.GrandTotal, allocated, i.GrandTotal - allocated,
        allocated >= i.GrandTotal ? 0 : Math.Max(0, BusinessCalendar.Today().DayNumber - due.DayNumber), i.RowVersion);
    public async Task<PageResult<OpenInvoiceView>> OpenInvoices(OpenInvoiceQuery q, CancellationToken ct)
    {
        q.Validate("number");
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var rows = db.Invoices.AsNoTracking().Where(x => x.Status == InvoiceStatus.Posted);
        if (q.Type is { } type)
        {
            if (!Enum.IsDefined(type))
                throw new BusinessException(400, "Fatura türü geçersiz.");
            rows = rows.Where(x => x.Type == type);
        }
        if (!q.IncludeSettled || q.OverdueOnly)
            rows = rows.Where(x => x.GrandTotal > (db.PaymentAllocations.Where(a => a.InvoiceId == x.Id && !a.IsReversed)
                .Sum(a => (decimal?)a.Amount) ?? 0));
        if (q.OverdueOnly)
        {
            var today = BusinessCalendar.Today();
            var start = BusinessCalendar.StartOf(today);
            rows = rows.Where(x => db.InvoiceTerms.Any(t => t.InvoiceId == x.Id && t.DueDate < today)
                || (x.InvoiceDate < start && !db.InvoiceTerms.Any(t => t.InvoiceId == x.Id)));
        }
        if (!string.IsNullOrWhiteSpace(q.Search))
            rows = rows.Where(x => EF.Functions.Collate(x.Number, SearchRules.Collation).Contains(q.Search));
        var total = await rows.CountAsync(ct);
        var invoices = await (q.Desc ? rows.OrderByDescending(x => x.Number) : rows.OrderBy(x => x.Number)).ThenBy(x => x.Id)
            .Skip((q.Page - 1) * q.PageSize).Take(q.PageSize).ToListAsync(ct);
        var ids = invoices.Select(x => x.Id).ToArray();
        var terms = await db.InvoiceTerms.Where(x => ids.Contains(x.InvoiceId)).ToDictionaryAsync(x => x.InvoiceId, x => x.DueDate, ct);
        var used = await db.PaymentAllocations.Where(x => ids.Contains(x.InvoiceId) && !x.IsReversed).GroupBy(x => x.InvoiceId)
            .Select(x => new { Id = x.Key, Amount = x.Sum(a => a.Amount) }).ToDictionaryAsync(x => x.Id, x => x.Amount, ct);
        var result = invoices.Select(x =>
            OpenView(x, terms.GetValueOrDefault(x.Id, BusinessCalendar.Day(x.InvoiceDate)), used.GetValueOrDefault(x.Id))).ToList();
        await tx.CommitAsync(ct);
        return new(result, q.Page, q.PageSize, total);
    }

    public async Task<PeriodView> Period(CancellationToken ct) =>
        new(await db.FinancialControls.AsNoTracking().Select(x => (DateOnly?)x.ClosedThrough).SingleOrDefaultAsync(ct));
    public async Task<PeriodView> Close(PeriodWrite r, CancellationToken ct)
    {
        if (r.ClosedThrough >= BusinessCalendar.Today() || r.ClosedThrough == default || string.IsNullOrWhiteSpace(r.Reason)
            || r.Reason.Length > 500)
            throw new BusinessException(400, "Yalnızca geçmiş günler, gerekçe yazılarak kapatılabilir.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await FinanceGuard.Acquire(db, tenant, ct);
        db.AuditReason = r.Reason;
        var row = await db.FinancialControls.SingleOrDefaultAsync(ct);
        if (row != null && row.ClosedThrough > r.ClosedThrough)
            throw new BusinessException(409, "Kapalı dönem geriye alınamaz.");
        if (row == null)
            db.FinancialControls.Add(new FinancialControl { ClosedThrough = r.ClosedThrough });
        else
            row.ClosedThrough = r.ClosedThrough;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new(r.ClosedThrough);
    }

    public async Task<PageResult<AuditView>> Audit(AuditQuery q, CancellationToken ct)
    {
        new PageQuery(q.Page, q.PageSize).Validate();
        QueryService.Dates(q.From, q.To);
        if (q.EntityType?.Length > 80)
            throw new BusinessException(400, "Varlık türü çok uzun.");
        var rows = db.AuditEvents.AsNoTracking();
        if (q.EntityType != null)
            rows = rows.Where(x => x.EntityType == q.EntityType);
        if (q.EntityId.HasValue)
            rows = rows.Where(x => x.EntityId == q.EntityId);
        if (q.From.HasValue)
            rows = rows.Where(x => x.CreatedAt >= q.From);
        if (q.To.HasValue)
            rows = rows.Where(x => x.CreatedAt < q.To);
        var count = await rows.CountAsync(ct);
        var result = await rows.OrderByDescending(x => x.CreatedAt).ThenBy(x => x.Id).Skip((q.Page - 1) * q.PageSize).Take(q.PageSize)
            .Select(x => new AuditView(x.Id, x.EntityType, x.EntityId, x.Action, x.ChangesJson, x.Reason, x.TraceId, x.CreatedAt,
            x.CreatedBy)).ToListAsync(ct);
        return new(result, q.Page, q.PageSize, count);
    }
}
