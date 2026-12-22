using ERP.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ERP.DataAccess;

/// <summary>Veri modeli ve kayıt kuralları: firma süzgeci, denetim alanları, işlem geçmişi ve onaylı belgelerin korunması.</summary>
public sealed partial class ErpDbContext(DbContextOptions<ErpDbContext> options, ICurrentTenant currentTenant)
    : DbContext(options)
{
    private Guid TenantId => currentTenant.TenantId != Guid.Empty
        ? currentTenant.TenantId : throw new InvalidOperationException("Verified tenant is required.");

    public DbSet<Product> Products => Set<Product>();
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<InvoiceItem> InvoiceItems => Set<InvoiceItem>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();
    public DbSet<AccountMovement> AccountMovements => Set<AccountMovement>();
    public DbSet<CashTransaction> CashTransactions => Set<CashTransaction>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        ConfigureBase(model.Entity<Product>(), "Products");
        ConfigureBase(model.Entity<Account>(), "Accounts");
        ConfigureBase(model.Entity<Invoice>(), "Invoices");
        ConfigureBase(model.Entity<InvoiceItem>(), "InvoiceItems");
        ConfigureBase(model.Entity<StockMovement>(), "StockMovements");
        ConfigureBase(model.Entity<AccountMovement>(), "AccountMovements");
        ConfigureBase(model.Entity<CashTransaction>(), "CashTransactions");

        ConfigureProcurement(model);
        ConfigureFinancialControls(model);
        ConfigureStockAlerts(model);
        var cash = model.Entity<CashTransaction>();
        cash.Property(x => x.Number).HasMaxLength(50).IsRequired();
        cash.Property(x => x.IdempotencyKey).HasMaxLength(100).IsRequired();
        cash.Property(x => x.Description).HasMaxLength(500);
        cash.Property(x => x.Amount).HasPrecision(18, 2);
        cash.HasIndex(x => new { x.TenantId, x.Number }).IsUnique();
        cash.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
        cash.HasIndex(x => new { x.TenantId, x.TransactionDate });
        cash.HasAlternateKey(x => new { x.TenantId, x.Id, x.AccountId });
        cash.HasOne(x => x.Account).WithMany().HasForeignKey(x => new { x.TenantId, x.AccountId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        cash.ToTable(t =>
        {
            t.HasCheckConstraint("CK_CashTransactions_Amount", "[Amount] > 0");
            t.HasCheckConstraint("CK_CashTransactions_Type", "[Type] IN (1, 2)");
            t.HasCheckConstraint("CK_CashTransactions_Status", "[Status] IN (1, 2, 3)");
        });

        var p = model.Entity<Product>();
        p.Property(x => x.Code).HasMaxLength(50).IsRequired();
        p.Property(x => x.Name).HasMaxLength(200).IsRequired();
        p.Property(x => x.Unit).HasMaxLength(20).IsRequired();
        p.Property(x => x.CurrentStock).HasPrecision(18, 4);
        p.Property(x => x.CriticalStock).HasPrecision(18, 4);
        p.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
        p.ToTable(t => t.HasCheckConstraint("CK_Products_CriticalStock", "[CriticalStock] >= 0"));

        var a = model.Entity<Account>();
        a.Property(x => x.Code).HasMaxLength(50).IsRequired();
        a.Property(x => x.Name).HasMaxLength(200).IsRequired();
        a.Property(x => x.CurrentBalance).HasPrecision(18, 2);
        a.Property(x => x.TaxNumber).HasMaxLength(11);
        a.Property(x => x.Phone).HasMaxLength(30);
        a.Property(x => x.Email).HasMaxLength(254);
        a.Property(x => x.Address).HasMaxLength(500);
        a.ToTable(t => t.HasCheckConstraint("CK_Accounts_Type", "[Type] IS NULL OR [Type] IN (1, 2, 3)"));
        a.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();

        var i = model.Entity<Invoice>();
        i.Property(x => x.Number).HasMaxLength(50).IsRequired();
        i.Property(x => x.IdempotencyKey).HasMaxLength(100).IsRequired();
        i.Property(x => x.NetTotal).HasPrecision(18, 2);
        i.Property(x => x.TaxTotal).HasPrecision(18, 2);
        i.Property(x => x.GrandTotal).HasPrecision(18, 2);
        i.HasIndex(x => new { x.TenantId, x.Number }).IsUnique();
        i.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
        i.HasIndex(x => new { x.TenantId, x.InvoiceDate });
        i.HasOne(x => x.Account).WithMany().HasForeignKey(x => new { x.TenantId, x.AccountId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        i.ToTable(t =>
        {
            t.HasCheckConstraint("CK_Invoices_Type", "[Type] IN (1, 2)");
            t.HasCheckConstraint("CK_Invoices_Status", "[Status] IN (1, 2, 3)");
            t.HasCheckConstraint("CK_Invoices_Totals", "[NetTotal] >= 0 AND [TaxTotal] >= 0 AND [GrandTotal] = [NetTotal] + [TaxTotal]");
        });

        var line = model.Entity<InvoiceItem>();
        line.Property(x => x.Quantity).HasPrecision(18, 4);
        line.Property(x => x.UnitPrice).HasPrecision(18, 4);
        line.Property(x => x.TaxRate).HasPrecision(5, 2);
        line.Property(x => x.NetAmount).HasPrecision(18, 2);
        line.Property(x => x.TaxAmount).HasPrecision(18, 2);
        line.Property(x => x.TotalAmount).HasPrecision(18, 2);
        line.HasIndex(x => new { x.TenantId, x.InvoiceId, x.LineNumber }).IsUnique();
        line.HasAlternateKey(x => new { x.TenantId, x.Id, x.ProductId });
        line.HasOne(x => x.Invoice).WithMany(x => x.Items).HasForeignKey(x => new { x.TenantId, x.InvoiceId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        line.HasOne(x => x.Product).WithMany().HasForeignKey(x => new { x.TenantId, x.ProductId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        line.ToTable(t => t.HasCheckConstraint("CK_InvoiceItems_Values",
            "[Quantity] > 0 AND [UnitPrice] >= 0 AND [LineNumber] > 0 AND [TaxRate] BETWEEN 0 AND 100 AND [NetAmount] >= 0 AND [TaxAmount] >= 0 AND [TotalAmount] = [NetAmount] + [TaxAmount]"));

        var stock = model.Entity<StockMovement>();
        stock.Property(x => x.Quantity).HasPrecision(18, 4);
        stock.HasIndex(x => new { x.TenantId, x.ProductId, x.OccurredAt });
        stock.HasIndex(x => new { x.TenantId, x.InvoiceItemId }).IsUnique()
            .HasFilter("[ReversalOfId] IS NULL AND [InvoiceItemId] IS NOT NULL");
        stock.HasIndex(x => new { x.TenantId, x.ReversalOfId }).IsUnique().HasFilter("[ReversalOfId] IS NOT NULL");
        stock.HasOne(x => x.InvoiceItem).WithMany().HasForeignKey(x => new { x.TenantId, x.InvoiceItemId, x.ProductId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id, x.ProductId }).OnDelete(DeleteBehavior.Restrict);
        stock.HasOne(x => x.Product).WithMany().HasForeignKey(x => new { x.TenantId, x.ProductId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        stock.HasOne(x => x.ReversalOf).WithMany().HasForeignKey(x => new { x.TenantId, x.ReversalOfId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        stock.ToTable(t => t.HasCheckConstraint("CK_StockMovements_Quantity", "[Quantity] <> 0"));

        i.HasAlternateKey(x => new { x.TenantId, x.Id, x.AccountId });
        var account = model.Entity<AccountMovement>();
        account.Property(x => x.Amount).HasPrecision(18, 2);
        account.HasIndex(x => new { x.TenantId, x.AccountId, x.OccurredAt });
        account.HasIndex(x => new { x.TenantId, x.InvoiceId }).IsUnique().HasFilter("[ReversalOfId] IS NULL AND [InvoiceId] IS NOT NULL");
        account.HasIndex(x => new { x.TenantId, x.CashTransactionId }).IsUnique()
            .HasFilter("[ReversalOfId] IS NULL AND [CashTransactionId] IS NOT NULL");
        account.HasIndex(x => new { x.TenantId, x.ReversalOfId }).IsUnique().HasFilter("[ReversalOfId] IS NOT NULL");
        account.HasOne(x => x.Invoice).WithMany().HasForeignKey(x => new { x.TenantId, x.InvoiceId, x.AccountId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id, x.AccountId }).OnDelete(DeleteBehavior.Restrict);
        account.HasOne(x => x.CashTransaction).WithMany().HasForeignKey(x => new { x.TenantId, x.CashTransactionId, x.AccountId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id, x.AccountId }).OnDelete(DeleteBehavior.Restrict);
        account.ToTable(t => t.HasCheckConstraint("CK_AccountMovements_Source",
            "([InvoiceId] IS NOT NULL AND [CashTransactionId] IS NULL) OR ([InvoiceId] IS NULL AND [CashTransactionId] IS NOT NULL)"));
        account.HasOne(x => x.Account).WithMany().HasForeignKey(x => new { x.TenantId, x.AccountId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        account.HasOne(x => x.ReversalOf).WithMany().HasForeignKey(x => new { x.TenantId, x.ReversalOfId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);

    }

    private void ConfigureBase<T>(EntityTypeBuilder<T> entity, string table) where T : BaseEntity
    {
        entity.ToTable(table);
        entity.HasKey(x => x.Id);
        entity.HasAlternateKey(x => new { x.TenantId, x.Id });
        entity.Property(x => x.RowVersion).IsRowVersion();
        entity.HasQueryFilter(x => x.TenantId == TenantId && !x.IsDeleted);
    }

    public IQueryable<T> TenantRows<T>() where T : BaseEntity =>
        Set<T>().IgnoreQueryFilters().Where(x => x.TenantId == TenantId);

    private readonly HashSet<Guid> draftItemsToRemove = [];
    public void RemoveDraftItems(Invoice invoice)
    {
        var entry = Entry(invoice);
        if (Database.CurrentTransaction == null || entry.State == EntityState.Detached || invoice.TenantId != TenantId ||
            invoice.Status != InvoiceStatus.Draft || entry.Property(x => x.Status).OriginalValue != InvoiceStatus.Draft)
            throw new InvalidOperationException("Only a tracked draft inside a transaction can replace its items.");
        foreach (var item in invoice.Items.ToArray())
        {
            if (item.InvoiceId != invoice.Id || item.TenantId != TenantId)
                throw new InvalidOperationException("Draft item owner mismatch.");
            draftItemsToRemove.Add(item.Id);
            InvoiceItems.Remove(item);
        }
    }

    private readonly HashSet<Guid> editableOrderDrafts = [];
    private readonly HashSet<Guid> removableOrderLines = [];

    public void EditDraftPurchaseOrder(PurchaseOrder order, IReadOnlySet<Guid> keepProducts)
    {
        var entry = Entry(order);
        if (Database.CurrentTransaction == null || entry.State == EntityState.Detached || order.TenantId != TenantId ||
            order.Status != InvoiceStatus.Draft || entry.Property(x => x.Status).OriginalValue != InvoiceStatus.Draft)
            throw new InvalidOperationException("Only a tracked purchase draft inside a transaction can be edited.");

        editableOrderDrafts.Add(order.Id);
        foreach (var line in order.Items.Where(x => !keepProducts.Contains(x.ProductId)).ToArray())
        {
            if (line.PurchaseOrderId != order.Id || line.TenantId != TenantId)
                throw new InvalidOperationException("Draft line owner mismatch.");
            removableOrderLines.Add(line.Id);
            order.Items.Remove(line);
            PurchaseOrderItems.Remove(line);
        }
    }

    private void PrepareChanges()
    {
        var tenant = TenantId;
        var now = DateTimeOffset.UtcNow;
        foreach (var entry in ChangeTracker.Entries<BaseEntity>())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted))
                continue;
            if (entry.State == EntityState.Added && entry.Entity.TenantId == Guid.Empty)
                entry.Entity.TenantId = tenant;
            if (entry.Entity.TenantId != tenant ||
                (entry.State != EntityState.Added && entry.Property(x => x.TenantId).OriginalValue != tenant))
                throw new InvalidOperationException("Cross-tenant write is forbidden.");
            if (entry.State == EntityState.Deleted && entry.Entity is InvoiceItem draftItem && draftItemsToRemove.Contains(draftItem.Id))
                continue;
            if (entry.Entity is StockAlert && (entry.State == EntityState.Deleted || entry.Entity.IsDeleted))
                throw new InvalidOperationException("Stock alert history cannot be deleted.");
            if (entry.Entity is AuditEvent && entry.State != EntityState.Added)
                throw new InvalidOperationException("Audit events are immutable.");
            if (entry.Entity is AuditEvent or PaymentAllocation or InvoiceTerm or FinancialControl
                && (entry.State == EntityState.Deleted || entry.Entity.IsDeleted))
                throw new InvalidOperationException("Financial control history cannot be deleted.");
            if (entry.State == EntityState.Modified && entry.Entity is PaymentAllocation allocation &&
                ((bool)entry.Property(nameof(PaymentAllocation.IsReversed)).OriginalValue! || !allocation.IsReversed
                    || allocation.ReversedAt == null
                    || entry.Properties.Any(p => p.IsModified && p.Metadata.Name is not ("IsReversed" or "ReversedAt" or "UpdatedAt"))))
                throw new InvalidOperationException("Allocation can only be reversed once.");
            if (entry.State == EntityState.Modified && entry.Entity is FinancialControl control
                && control.ClosedThrough < (DateOnly)entry.Property(nameof(FinancialControl.ClosedThrough)).OriginalValue!)
                throw new InvalidOperationException("Closed periods cannot be reopened.");
            if (entry.Entity is PurchaseOrderItem purchaseLine && editableOrderDrafts.Contains(purchaseLine.PurchaseOrderId))
            {
                if (entry.State == EntityState.Deleted && removableOrderLines.Contains(purchaseLine.Id))
                    continue;
                if (entry.State == EntityState.Modified && !purchaseLine.IsDeleted &&
                    entry.Properties.All(p => !p.IsModified || p.Metadata.Name is ("Quantity" or "UnitPrice" or "TaxRate")))
                {
                    purchaseLine.UpdatedAt = now;
                    continue;
                }
            }
            if (entry.Entity is PurchaseOrder or PurchaseOrderItem or GoodsReceipt or GoodsReceiptItem)
            {
                if (entry.State == EntityState.Deleted || entry.Entity.IsDeleted)
                    throw new InvalidOperationException("Procurement history cannot be deleted.");
                if (entry.State == EntityState.Modified)
                {
                    if (entry.Entity is PurchaseOrderItem or GoodsReceiptItem)
                        throw new InvalidOperationException("Procurement lines are immutable.");
                    var previous = (InvoiceStatus)entry.Property("Status").OriginalValue!;
                    var next = (InvoiceStatus)entry.Property("Status").CurrentValue!;
                    var editableDraft = entry.Entity is PurchaseOrder draft && editableOrderDrafts.Contains(draft.Id) &&
                        previous == InvoiceStatus.Draft && next == InvoiceStatus.Draft;
                    if (entry.Properties.Any(p => p.IsModified && p.Metadata.Name is not ("Status" or "UpdatedAt") &&
                        !(editableDraft && p.Metadata.Name is ("Number" or "ExpectedAt"))) ||
                       next != previous && !(previous == InvoiceStatus.Draft && next is InvoiceStatus.Posted or InvoiceStatus.Cancelled
                           || previous == InvoiceStatus.Posted && next == InvoiceStatus.Cancelled))
                        throw new InvalidOperationException("Invalid procurement mutation.");
                }
            }
            if (entry.State == EntityState.Deleted || entry.Entity.IsDeleted)
            {
                if (entry.Entity is StockMovement or AccountMovement or InvoiceItem ||
                    entry.Entity is Invoice invoice && invoice.Status != InvoiceStatus.Draft ||
                    entry.Entity is CashTransaction cashTransaction && cashTransaction.Status != InvoiceStatus.Draft)
                    throw new InvalidOperationException("Ledger records cannot be deleted; use reversal.");
                if (entry.State == EntityState.Deleted)
                {
                    entry.State = EntityState.Modified;
                    entry.Entity.IsDeleted = true;
                }
            }
            if (entry.State == EntityState.Modified && entry.Entity is Invoice &&
                entry.Property(nameof(Invoice.Status)).OriginalValue is InvoiceStatus originalStatus
                    && originalStatus != InvoiceStatus.Draft &&
                entry.Properties.Any(p => p.IsModified && p.Metadata.Name != nameof(Invoice.Status)
                    && p.Metadata.Name != nameof(Invoice.UpdatedAt)))
                throw new InvalidOperationException("Posted invoice financial fields are immutable.");
            if (entry.State == EntityState.Modified && entry.Entity is Invoice changedInvoice &&
                entry.Property(nameof(Invoice.Status)).OriginalValue is InvoiceStatus oldStatus &&
                changedInvoice.Status != oldStatus &&
                !((oldStatus == InvoiceStatus.Draft && changedInvoice.Status is InvoiceStatus.Posted or InvoiceStatus.Cancelled) ||
                  (oldStatus == InvoiceStatus.Posted && changedInvoice.Status == InvoiceStatus.Cancelled)))
                throw new InvalidOperationException("Invalid invoice state transition.");
            if (entry.State == EntityState.Modified && entry.Entity is InvoiceItem)
                throw new InvalidOperationException("Invoice items cannot be mutated directly; use the draft replacement service.");
            if (entry.State == EntityState.Modified && entry.Entity is CashTransaction changedCash)
            {
                var oldCashStatus = (InvoiceStatus)entry.Property(nameof(CashTransaction.Status)).OriginalValue!;
                if (oldCashStatus != InvoiceStatus.Draft && entry.Properties.Any(p => p.IsModified &&
                    p.Metadata.Name != nameof(CashTransaction.Status) && p.Metadata.Name != nameof(CashTransaction.UpdatedAt)))
                    throw new InvalidOperationException("Posted cash transaction financial fields are immutable.");
                if (changedCash.Status != oldCashStatus &&
                    !((oldCashStatus == InvoiceStatus.Draft && changedCash.Status is InvoiceStatus.Posted or InvoiceStatus.Cancelled) ||
                      (oldCashStatus == InvoiceStatus.Posted && changedCash.Status == InvoiceStatus.Cancelled)))
                    throw new InvalidOperationException("Invalid cash transaction state transition.");
            }
            if (entry.Entity is StockMovement or AccountMovement && entry.State != EntityState.Added)
                throw new InvalidOperationException("Ledger records are immutable.");
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreatedAt = now;
                entry.Entity.CreatedBy = currentTenant.UserId;
            }
            else
            {
                entry.Property(x => x.CreatedAt).IsModified = false;
                entry.Property(x => x.CreatedBy).IsModified = false;
                entry.Entity.UpdatedAt = now;
            }
        }
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        PrepareChanges();
        CaptureAudit();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        PrepareChanges();
        CaptureAudit();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }
}
