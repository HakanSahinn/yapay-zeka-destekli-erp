using Microsoft.EntityFrameworkCore;

namespace ERP.Business;

public sealed record AccountMovementV2(Guid Id, string SourceType, Guid SourceId, string SourceNumber,
    Guid? InvoiceId, Guid? CashTransactionId, DateTimeOffset OccurredAt, decimal Delta, Guid? ReversalOfId);
public sealed record AccountStatementV2(Guid EntityId, DateTimeOffset? From, DateTimeOffset? To,
    decimal Opening, decimal Change, decimal Closing, PageResult<AccountMovementV2> Movements);

/// <summary>Cari ekstresi: fatura ve tahsilat/ödeme hareketlerini açılış ve kapanış bakiyesiyle listeler.</summary>
public sealed partial class QueryService
{
    public async Task<AccountStatementV2> AccountV2(Guid id, StatementQuery r, CancellationToken ct)
    {
        r.Validate();
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        if (!await db.Accounts.AnyAsync(x => x.Id == id, ct))
            throw new BusinessException(404, "Cari bulunamadı.");
        var q = db.AccountMovements.AsNoTracking().Where(x => x.AccountId == id);
        var opening = r.From.HasValue ? await q.Where(x => x.OccurredAt < r.From).SumAsync(x => (decimal?)x.Amount, ct) ?? 0 : 0;
        if (r.From.HasValue)
            q = q.Where(x => x.OccurredAt >= r.From);
        if (r.To.HasValue)
            q = q.Where(x => x.OccurredAt < r.To);
        var change = await q.SumAsync(x => (decimal?)x.Amount, ct) ?? 0;
        var total = await q.CountAsync(ct);
        var items = await (r.Desc ? q.OrderByDescending(x => x.OccurredAt).ThenByDescending(x => x.Id)
            : q.OrderBy(x => x.OccurredAt).ThenBy(x => x.Id)).Skip((r.Page - 1) * r.PageSize).Take(r.PageSize)
            .Select(x => new AccountMovementV2(x.Id, x.InvoiceId != null ? "Invoice" : "CashTransaction",
                x.InvoiceId ?? x.CashTransactionId!.Value, x.InvoiceId != null ? x.Invoice!.Number : x.CashTransaction!.Number,
                x.InvoiceId, x.CashTransactionId, x.OccurredAt, x.Amount, x.ReversalOfId)).ToListAsync(ct);
        await tx.CommitAsync(ct);
        return new(id, r.From, r.To, opening, change, opening + change, new(items, r.Page, r.PageSize, total));
    }
}
