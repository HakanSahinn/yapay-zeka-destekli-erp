using System.Data;
using ERP.Entities;
using Microsoft.EntityFrameworkCore;

namespace ERP.Business;

public sealed record ArchiveWrite(bool Archived, byte[] RowVersion);

/// <summary>Kullanılmamış kartların listelerden silinmesi ve geri alınması. Kayıt veritabanında kalır.</summary>
public sealed partial class MasterService
{
    /// <summary>Kartı listelerden siler. Kayıt fiziksel olarak yok edilmez; geri alınabilir.</summary>
    public Task<ProductView> DeleteProduct(Guid id, byte[] version, CancellationToken ct) => ArchiveProduct(id, new(true, version), ct);

    /// <inheritdoc cref="DeleteProduct"/>
    public Task<AccountView> DeleteAccount(Guid id, byte[] version, CancellationToken ct) => ArchiveAccount(id, new(true, version), ct);

    public async Task<ProductView> ArchiveProduct(Guid id, ArchiveWrite request, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var card = await db.TenantRows<Product>().SingleOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new BusinessException(404, "Ürün bulunamadı.");
        CheckArchiveVersion(card, request);
        if (request.Archived && !card.IsDeleted && (card.CurrentStock != 0 || await IsUsed(id, ct)))
            throw new BusinessException(409, "Yalnızca stoku sıfır olan ve hiçbir iş belgesinde kullanılmamış ürünler silinebilir.");

        card.IsDeleted = request.Archived;
        await StockAlarm.Evaluate(db, [card], ct);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return View(card);
    }

    public async Task<AccountView> ArchiveAccount(Guid id, ArchiveWrite request, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var card = await db.TenantRows<Account>().SingleOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new BusinessException(404, "Cari hesap bulunamadı.");
        CheckArchiveVersion(card, request);
        if (request.Archived && !card.IsDeleted &&
            (card.CurrentBalance != 0 ||
             await db.TenantRows<Invoice>().AnyAsync(x => x.AccountId == id, ct) ||
             await db.TenantRows<CashTransaction>().AnyAsync(x => x.AccountId == id, ct) ||
             await db.TenantRows<AccountMovement>().AnyAsync(x => x.AccountId == id, ct) ||
             await db.TenantRows<PurchaseOrder>().AnyAsync(x => x.AccountId == id, ct) ||
             await db.TenantRows<GoodsReceipt>().AnyAsync(x => x.AccountId == id, ct)))
            throw new BusinessException(409,
                "Yalnızca bakiyesi sıfır olan ve hiçbir iş belgesinde kullanılmamış cari hesaplar silinebilir.");

        card.IsDeleted = request.Archived;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return View(card);
    }

    /// <summary>Ürün herhangi bir belge satırında veya stok hareketinde geçiyorsa geçmişi korunmalıdır.</summary>
    private async Task<bool> IsUsed(Guid productId, CancellationToken ct) =>
        await db.TenantRows<InvoiceItem>().AnyAsync(x => x.ProductId == productId, ct) ||
        await db.TenantRows<StockMovement>().AnyAsync(x => x.ProductId == productId, ct) ||
        await db.TenantRows<PurchaseOrderItem>().AnyAsync(x => x.ProductId == productId, ct) ||
        await db.TenantRows<GoodsReceiptItem>().AnyAsync(x => x.ProductId == productId, ct);

    private static void CheckArchiveVersion(BaseEntity card, ArchiveWrite request)
    {
        if (request.RowVersion is not { Length: 8 })
            throw new BusinessException(400, "Kart sürümü zorunludur.");
        if (!card.RowVersion.SequenceEqual(request.RowVersion))
            throw new BusinessException(409, "Kart değişti. Listeyi yenileyin.");
    }
}
