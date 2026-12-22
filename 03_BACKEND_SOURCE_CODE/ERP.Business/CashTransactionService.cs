using ERP.DataAccess;
using ERP.Entities;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace ERP.Business;

public sealed record CashTransactionWrite(string Number, string IdempotencyKey, Guid AccountId,
    CashTransactionType Type, DateTimeOffset TransactionDate, decimal Amount, string? Description);
public sealed record CashTransactionEdit(CashTransactionWrite Value, byte[] RowVersion);
public sealed record CashTransactionView(Guid Id, string Number, string IdempotencyKey, Guid AccountId,
    CashTransactionType Type, InvoiceStatus Status, DateTimeOffset TransactionDate, decimal Amount,
    string? Description, byte[] RowVersion)
{
    public decimal? AvailableAmount { get; init; }
}
public sealed record CashTransactionQuery(int Page = 1, int PageSize = 25, string? Search = null,
    string? Sort = null, bool Desc = false, Guid? AccountId = null, CashTransactionType? Type = null,
    InvoiceStatus? Status = null, DateTimeOffset? From = null, DateTimeOffset? To = null, bool AvailableOnly = false)
    : PageQuery(Page, PageSize, Search, Sort, Desc);

public sealed class CashTransactionValidator : AbstractValidator<CashTransactionWrite>
{
    public CashTransactionValidator()
    {
        RuleFor(x => x.Number).NotEmpty().MaximumLength(50);
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(100);
        RuleFor(x => x.AccountId).NotEmpty();
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.TransactionDate).PlausibleDate();
        RuleFor(x => x.Amount).GreaterThan(0).LessThanOrEqualTo(9999999999999999.99m).PrecisionScale(18, 2, true);
        RuleFor(x => x.Description).MaximumLength(500);
    }
}

/// <summary>Tahsilat ve ödemeler. Onay cari hareketi yazar; iptal, ilk kaydı silmeden ters hareket ekler.</summary>
public sealed class CashTransactionService(ErpDbContext db, ICurrentTenant tenant)
{
    public static CashTransactionView View(CashTransaction x) => new(x.Id, x.Number, x.IdempotencyKey,
        x.AccountId, x.Type, x.Status, x.TransactionDate, x.Amount, x.Description, x.RowVersion);
    private static bool Same(CashTransaction x, CashTransactionWrite r) => x.Number == r.Number &&
        x.AccountId == r.AccountId && x.Type == r.Type && x.TransactionDate == r.TransactionDate &&
        x.Amount == r.Amount && x.Description == r.Description;
    private async Task<CashTransaction> Load(Guid id, CancellationToken ct) =>
        await db.CashTransactions.SingleOrDefaultAsync(x => x.Id == id, ct)
        ?? throw new BusinessException(404, "Tahsilat/ödeme belgesi bulunamadı.");
    public async Task<CashTransactionView> Get(Guid id, CancellationToken ct) => View(await Load(id, ct));

    private static void Assign(CashTransaction x, CashTransactionWrite r)
    {
        x.Number = r.Number;
        x.IdempotencyKey = r.IdempotencyKey;
        x.AccountId = r.AccountId;
        x.Type = r.Type;
        x.TransactionDate = r.TransactionDate;
        x.Amount = r.Amount;
        x.Description = r.Description;
    }

    public async Task<CashTransactionView> Create(CashTransactionWrite r, CancellationToken ct)
    {
        await new CashTransactionValidator().ValidateAndThrowAsync(r, ct);
        var old = await db.CashTransactions.SingleOrDefaultAsync(x => x.IdempotencyKey == r.IdempotencyKey, ct);
        if (old != null)
        {
            if (!Same(old, r))
                throw new BusinessException(409, "Aynı idempotency anahtarı farklı içerikle kullanılamaz.");
            return View(old);
        }
        await using var masterRead = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead, ct);
        if (!await db.Accounts.AnyAsync(x => x.Id == r.AccountId, ct))
            throw new BusinessException(404, "Cari bulunamadı.");
        var entity = new CashTransaction { TenantId = tenant.TenantId };
        Assign(entity, r);
        db.CashTransactions.Add(entity);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 })
        {
            db.ChangeTracker.Clear();
            old = await db.CashTransactions.SingleOrDefaultAsync(x => x.IdempotencyKey == r.IdempotencyKey, ct);
            if (old != null && Same(old, r))
                return View(old);
            throw new BusinessException(409, "Belge numarası veya idempotency anahtarı kullanımda.");
        }
        await masterRead.CommitAsync(ct);
        return View(entity);
    }

    public async Task<CashTransactionView> Update(Guid id, CashTransactionWrite r, byte[] version, CancellationToken ct)
    {
        await new CashTransactionValidator().ValidateAndThrowAsync(r, ct);
        await new VersionValidator().ValidateAndThrowAsync(new(version), ct);
        var entity = await Load(id, ct);
        if (entity.Status != InvoiceStatus.Draft)
            throw new BusinessException(409, "Yalnızca taslak düzenlenebilir.");
        if (!entity.RowVersion.SequenceEqual(version))
            throw new BusinessException(409, "Belge başka bir işlem tarafından değiştirildi.");
        if (entity.AccountId != r.AccountId)
            throw new BusinessException(409, "Belgenin cari hesabı değiştirilemez. Yeni taslak oluşturun.");
        if (entity.IdempotencyKey != r.IdempotencyKey)
            throw new BusinessException(409, "Idempotency anahtarı değiştirilemez.");
        if (!await db.Accounts.AnyAsync(x => x.Id == r.AccountId, ct))
            throw new BusinessException(404, "Cari bulunamadı.");
        Assign(entity, r);
        await db.SaveChangesAsync(ct);
        return View(entity);
    }

    public Task<CashTransactionView> Post(Guid id, byte[] version, CancellationToken ct) => Change(id, version, false, ct);
    public Task<CashTransactionView> Cancel(Guid id, byte[] version, CancellationToken ct) => Change(id, version, true, ct);
    private async Task<CashTransactionView> Change(Guid id, byte[] version, bool cancel, CancellationToken ct)
    {
        await new VersionValidator().ValidateAndThrowAsync(new(version), ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await FinanceGuard.Acquire(db, tenant, ct);
        var entity = await Load(id, ct);

        if ((cancel && entity.Status == InvoiceStatus.Cancelled) || (!cancel && entity.Status == InvoiceStatus.Posted))
            return View(entity);
        if (!entity.RowVersion.SequenceEqual(version))
            throw new BusinessException(409, "Belge başka bir işlem tarafından değiştirildi.");
        if (!cancel && entity.Status != InvoiceStatus.Draft)
            throw new BusinessException(409, "Yalnızca taslak onaylanabilir.");
        if (cancel && entity.Status == InvoiceStatus.Draft)
        {
            entity.Status = InvoiceStatus.Cancelled;
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return View(entity);
        }
        await FinanceGuard.Date(db, entity.TransactionDate, ct);
        if (!cancel)
            FinanceGuard.NotInFuture(entity.TransactionDate);
        if (cancel && await db.PaymentAllocations.AnyAsync(x => x.CashTransactionId == id && !x.IsReversed, ct))
            throw new BusinessException(409, "Önce ödeme eşlemelerini çözün.");
        if (!cancel || entity.Status == InvoiceStatus.Posted)
        {
            var account = await db.Accounts.SingleOrDefaultAsync(x => x.Id == entity.AccountId, ct)
                ?? throw new BusinessException(409, "Cari kullanılamıyor.");
            var prior = cancel ? await db.AccountMovements.SingleAsync(x => x.CashTransactionId == id && x.ReversalOfId == null, ct) : null;
            decimal delta = cancel ? -prior!.Amount : entity.Amount * (entity.Type == CashTransactionType.Collection ? -1 : 1);
            account.ApplyBalanceDelta(delta);
            db.AccountMovements.Add(new AccountMovement
            {
                TenantId = tenant.TenantId,
                AccountId = entity.AccountId,
                CashTransactionId = id,
                Amount = delta,
                OccurredAt = DateTimeOffset.UtcNow,
                ReversalOfId = prior?.Id
            });
        }
        entity.Status = cancel ? InvoiceStatus.Cancelled : InvoiceStatus.Posted;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return View(entity);
    }

    public async Task<PageResult<CashTransactionView>> List(CashTransactionQuery r, CancellationToken ct)
    {
        r.Validate("number", "date", "amount", "status");
        QueryService.Dates(r.From, r.To);
        if (r.AccountId == Guid.Empty || (r.Type.HasValue && !Enum.IsDefined(r.Type.Value)) ||
            (r.Status.HasValue && !Enum.IsDefined(r.Status.Value)))
            throw new BusinessException(400, "Belge filtresi geçersiz.");
        var q = db.CashTransactions.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(r.Search))
            q = q.Where(x => EF.Functions.Collate(x.Number, SearchRules.Collation).Contains(r.Search) ||
            EF.Functions.Collate(x.Account.Name, SearchRules.Collation).Contains(r.Search));
        if (r.AccountId.HasValue)
            q = q.Where(x => x.AccountId == r.AccountId);
        if (r.Type.HasValue)
            q = q.Where(x => x.Type == r.Type);
        if (r.Status.HasValue)
            q = q.Where(x => x.Status == r.Status);
        if (r.From.HasValue)
            q = q.Where(x => x.TransactionDate >= r.From);
        if (r.To.HasValue)
            q = q.Where(x => x.TransactionDate < r.To);
        if (r.AvailableOnly)
        {
            var closed = await db.FinancialControls.Select(x => (DateOnly?)x.ClosedThrough).SingleOrDefaultAsync(ct);
            if (closed.HasValue)
            {
                var start = BusinessCalendar.StartOf(closed.Value.AddDays(1));
                q = q.Where(x => x.TransactionDate >= start);
            }
            q = q.Where(x => x.Status == InvoiceStatus.Posted && x.Amount >
                (db.PaymentAllocations.Where(a => a.CashTransactionId == x.Id && !a.IsReversed).Sum(a => (decimal?)a.Amount) ?? 0));
        }
        var total = await q.CountAsync(ct);
        IOrderedQueryable<CashTransaction> sorted = r.Sort switch
        {
            "number" => r.Desc ? q.OrderByDescending(x => x.Number) : q.OrderBy(x => x.Number),
            "amount" => r.Desc ? q.OrderByDescending(x => x.Amount) : q.OrderBy(x => x.Amount),
            "status" => r.Desc ? q.OrderByDescending(x => x.Status) : q.OrderBy(x => x.Status),
            _ => r.Desc ? q.OrderByDescending(x => x.TransactionDate) : q.OrderBy(x => x.TransactionDate)
        };
        var page = sorted.ThenBy(x => x.Id).Skip((r.Page - 1) * r.PageSize).Take(r.PageSize);
        var entities = await page.Select(x => new
        {
            Document = x,
            Remaining = x.Amount - (db.PaymentAllocations.Where(a => a.CashTransactionId == x.Id && !a.IsReversed)
                .Sum(a => (decimal?)a.Amount) ?? 0)
        }).ToListAsync(ct);
        return new(entities.Select(x => View(x.Document) with
        {
            AvailableAmount = x.Document.Status == InvoiceStatus.Posted ? x.Remaining : null
        }).ToList(), r.Page, r.PageSize, total);
    }
}
