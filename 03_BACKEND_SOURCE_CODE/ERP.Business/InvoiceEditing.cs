using ERP.Entities;
using Microsoft.EntityFrameworkCore;
namespace ERP.Business;

public sealed record InvoiceEdit(InvoiceWrite Value, byte[] RowVersion);

/// <summary>Taslak faturanın düzenlenmesi. Onaylı ve iptal faturalar değiştirilemez.</summary>
public sealed partial class InvoiceService
{
    public async Task<InvoiceView> Update(Guid id, InvoiceWrite r, byte[] version, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead, ct);
        var i = await Load(id, ct);
        if (i.GoodsReceiptId != null)
            throw new BusinessException(409, "Mal kabul faturası satırları değiştirilemez; iptal edip yeniden oluşturun.");
        if (i.Status != InvoiceStatus.Draft)
            throw new BusinessException(409, "Yalnızca taslak fatura düzenlenebilir.");
        if (!i.RowVersion.SequenceEqual(version))
            throw new BusinessException(409, "Fatura başka bir işlem tarafından değiştirildi.");

        if (i.IdempotencyKey != r.IdempotencyKey)
            throw new BusinessException(409, "Oluşturma idempotency anahtarı değiştirilemez.");
        await DocumentRules.CheckAccount(db, r.AccountId, r.Type, ct);
        if (i.AccountId != r.AccountId)
            throw new BusinessException(409, "Taslağın cari hesabı değiştirilemez. Yeni taslak oluşturun.");
        await DocumentRules.CheckItems(db, r.Items, ct);
        var lines = r.Items.Select((x, index) =>
        {
            var net = Money(x.Quantity * x.UnitPrice);
            var tax = Money(net * x.TaxRate / 100);
            return new InvoiceItem
            {
                TenantId = tenant.TenantId,
                InvoiceId = id,
                ProductId = x.ProductId,
                LineNumber = index + 1,
                Quantity = x.Quantity,
                UnitPrice = x.UnitPrice,
                TaxRate = x.TaxRate,
                NetAmount = net,
                TaxAmount = tax,
                TotalAmount = net + tax
            };
        }).ToList();
        var total = lines.Sum(x => x.TotalAmount);
        if (total > 9999999999999999.99m)
            throw new BusinessException(400, "Fatura toplamı kapasiteyi aşıyor.");
        i.Number = r.Number;
        i.AccountId = r.AccountId;
        i.Type = r.Type;
        i.InvoiceDate = r.InvoiceDate;
        // Vade fatura gününden önce kalamaz; tarih ileri alındıysa vade de o güne taşınır.
        var terms = await db.InvoiceTerms.SingleOrDefaultAsync(x => x.InvoiceId == id, ct);
        if (terms != null && terms.DueDate < BusinessCalendar.Day(r.InvoiceDate))
            terms.DueDate = BusinessCalendar.Day(r.InvoiceDate);
        i.NetTotal = lines.Sum(x => x.NetAmount);
        i.TaxTotal = lines.Sum(x => x.TaxAmount);
        i.GrandTotal = total;

        i.UpdatedAt = DateTimeOffset.UtcNow;
        db.RemoveDraftItems(i);
        await db.SaveChangesAsync(ct);
        i.Items.Clear();
        foreach (var line in lines)
            i.Items.Add(line);
        db.InvoiceItems.AddRange(lines);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return View(i);
    }
}
