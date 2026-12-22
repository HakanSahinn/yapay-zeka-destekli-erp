using ERP.Entities;
using Microsoft.EntityFrameworkCore;
namespace ERP.DataAccess;

/// <summary>Satın alma ve mal kabul tablolarının eşlemesi.</summary>
public sealed partial class ErpDbContext
{
    public DbSet<PurchaseOrder> PurchaseOrders => Set<PurchaseOrder>();
    public DbSet<PurchaseOrderItem> PurchaseOrderItems => Set<PurchaseOrderItem>();
    public DbSet<GoodsReceipt> GoodsReceipts => Set<GoodsReceipt>();
    public DbSet<GoodsReceiptItem> GoodsReceiptItems => Set<GoodsReceiptItem>();
    private void ConfigureProcurement(ModelBuilder m)
    {
        ConfigureBase(m.Entity<PurchaseOrder>(), "PurchaseOrders");
        ConfigureBase(m.Entity<PurchaseOrderItem>(), "PurchaseOrderItems");
        ConfigureBase(m.Entity<GoodsReceipt>(), "GoodsReceipts");
        ConfigureBase(m.Entity<GoodsReceiptItem>(), "GoodsReceiptItems");
        var o = m.Entity<PurchaseOrder>();
        o.Property(x => x.Number).HasMaxLength(50);
        o.Property(x => x.IdempotencyKey).HasMaxLength(100);
        o.HasIndex(x => new { x.TenantId, x.Number }).IsUnique();
        o.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
        o.HasIndex(x => new { x.TenantId, x.Status, x.ExpectedAt });
        o.HasAlternateKey(x => new { x.TenantId, x.Id, x.AccountId });
        o.HasOne(x => x.Account).WithMany().HasForeignKey(x => new { x.TenantId, x.AccountId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        o.ToTable(t => t.HasCheckConstraint("CK_PurchaseOrder_Status", "[Status] IN (1,2,3)"));
        var l = m.Entity<PurchaseOrderItem>();
        l.Property(x => x.Quantity).HasPrecision(18, 4);
        l.Property(x => x.UnitPrice).HasPrecision(18, 4);
        l.Property(x => x.TaxRate).HasPrecision(5, 2);
        l.HasIndex(x => new { x.TenantId, x.PurchaseOrderId, x.ProductId }).IsUnique();
        l.HasAlternateKey(x => new { x.TenantId, x.Id, x.ProductId });
        l.HasOne(x => x.PurchaseOrder).WithMany(x => x.Items).HasForeignKey(x => new { x.TenantId, x.PurchaseOrderId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        l.HasOne(x => x.Product).WithMany().HasForeignKey(x => new { x.TenantId, x.ProductId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        l.ToTable(t => t.HasCheckConstraint("CK_PurchaseOrderItem_Values",
            "[Quantity]>0 AND [UnitPrice]>=0 AND [TaxRate] BETWEEN 0 AND 100"));
        var r = m.Entity<GoodsReceipt>();
        r.Property(x => x.Number).HasMaxLength(50);
        r.Property(x => x.IdempotencyKey).HasMaxLength(100);
        r.HasIndex(x => new { x.TenantId, x.Number }).IsUnique();
        r.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
        r.HasAlternateKey(x => new { x.TenantId, x.Id, x.AccountId });
        r.HasOne(x => x.PurchaseOrder).WithMany().HasForeignKey(x => new { x.TenantId, x.PurchaseOrderId, x.AccountId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id, x.AccountId }).OnDelete(DeleteBehavior.Restrict);
        r.ToTable(t => t.HasCheckConstraint("CK_GoodsReceipt_Status", "[Status] IN (2,3)"));
        var ri = m.Entity<GoodsReceiptItem>();
        ri.Property(x => x.Quantity).HasPrecision(18, 4);
        ri.HasAlternateKey(x => new { x.TenantId, x.Id, x.ProductId });
        ri.HasIndex(x => new { x.TenantId, x.GoodsReceiptId, x.PurchaseOrderItemId }).IsUnique();
        ri.HasOne(x => x.GoodsReceipt).WithMany(x => x.Items).HasForeignKey(x => new { x.TenantId, x.GoodsReceiptId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        ri.HasOne(x => x.PurchaseOrderItem).WithMany().HasForeignKey(x => new { x.TenantId, x.PurchaseOrderItemId, x.ProductId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id, x.ProductId }).OnDelete(DeleteBehavior.Restrict);
        ri.ToTable(t => t.HasCheckConstraint("CK_GoodsReceiptItem_Quantity", "[Quantity]>0"));
        var s = m.Entity<StockMovement>();
        s.HasIndex(x => new { x.TenantId, x.InvoiceItemId }).IsUnique().HasFilter("[ReversalOfId] IS NULL AND [InvoiceItemId] IS NOT NULL");
        s.HasIndex(x => new { x.TenantId, x.GoodsReceiptItemId }).IsUnique()
            .HasFilter("[ReversalOfId] IS NULL AND [GoodsReceiptItemId] IS NOT NULL");
        s.HasOne(x => x.GoodsReceiptItem).WithMany().HasForeignKey(x => new { x.TenantId, x.GoodsReceiptItemId, x.ProductId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id, x.ProductId }).OnDelete(DeleteBehavior.Restrict);
        s.ToTable(t => t.HasCheckConstraint("CK_StockMovement_Source",
            "([InvoiceItemId] IS NOT NULL AND [GoodsReceiptItemId] IS NULL) OR ([InvoiceItemId] IS NULL AND [GoodsReceiptItemId] IS NOT NULL)"));
        var i = m.Entity<Invoice>();

        i.HasIndex(x => new { x.TenantId, x.GoodsReceiptId });
        i.HasOne(x => x.GoodsReceipt).WithMany().HasForeignKey(x => new { x.TenantId, x.GoodsReceiptId, x.AccountId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id, x.AccountId }).OnDelete(DeleteBehavior.Restrict);
        i.ToTable(t => t.HasCheckConstraint("CK_Invoice_ReceiptType", "[GoodsReceiptId] IS NULL OR [Type]=2"));
    }
}
