using ERP.Entities;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics;
using System.Text.Json;
namespace ERP.DataAccess;

/// <summary>Ödeme eşleme, vade, dönem ve işlem geçmişi tablolarının eşlemesi.</summary>
public sealed partial class ErpDbContext
{
    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();
    public DbSet<PaymentAllocation> PaymentAllocations => Set<PaymentAllocation>();
    public DbSet<InvoiceTerm> InvoiceTerms => Set<InvoiceTerm>();
    public DbSet<FinancialControl> FinancialControls => Set<FinancialControl>();
    public string? AuditReason { get; set; }
    private void ConfigureFinancialControls(ModelBuilder m)
    {
        ConfigureBase(m.Entity<AuditEvent>(), "AuditEvents");
        ConfigureBase(m.Entity<PaymentAllocation>(), "PaymentAllocations");
        ConfigureBase(m.Entity<InvoiceTerm>(), "InvoiceTerms");
        ConfigureBase(m.Entity<FinancialControl>(), "FinancialControls");
        var a = m.Entity<AuditEvent>();
        a.Property(x => x.EntityType).HasMaxLength(80);
        a.Property(x => x.Action).HasMaxLength(20);
        a.Property(x => x.Reason).HasMaxLength(500);
        a.Property(x => x.TraceId).HasMaxLength(32);
        a.HasIndex(x => new { x.TenantId, x.EntityType, x.EntityId, x.CreatedAt });
        a.HasIndex(x => new { x.TenantId, x.CreatedAt });
        var p = m.Entity<PaymentAllocation>();
        p.Property(x => x.IdempotencyKey).HasMaxLength(100);
        p.Property(x => x.Amount).HasPrecision(18, 2);
        p.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
        p.HasIndex(x => new { x.TenantId, x.InvoiceId, x.IsReversed });
        p.HasIndex(x => new { x.TenantId, x.CashTransactionId, x.IsReversed });
        p.HasOne(x => x.Invoice).WithMany().HasForeignKey(x => new { x.TenantId, x.InvoiceId, x.AccountId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id, x.AccountId }).OnDelete(DeleteBehavior.Restrict);
        p.HasOne(x => x.CashTransaction).WithMany().HasForeignKey(x => new { x.TenantId, x.CashTransactionId, x.AccountId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id, x.AccountId }).OnDelete(DeleteBehavior.Restrict);
        p.ToTable(t => t.HasCheckConstraint("CK_Allocation_Values",
            "[Amount]>0 AND (([IsReversed]=0 AND [ReversedAt] IS NULL) OR ([IsReversed]=1 AND [ReversedAt] IS NOT NULL))"));
        var terms = m.Entity<InvoiceTerm>();
        terms.HasIndex(x => new { x.TenantId, x.InvoiceId }).IsUnique();
        terms.HasOne(x => x.Invoice).WithMany().HasForeignKey(x => new { x.TenantId, x.InvoiceId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        m.Entity<FinancialControl>().HasIndex(x => x.TenantId).IsUnique();
    }

    private void CaptureAudit()
    {
        if (AuditReason?.Length > 500)
            throw new InvalidOperationException("Audit reason exceeds 500 characters.");
        var entries = ChangeTracker.Entries<BaseEntity>()
            .Where(x => x.Entity is not AuditEvent && x.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .ToArray();
        foreach (var e in entries)
        {
            var changes = e.Properties.Where(p => p.Metadata.Name is not ("RowVersion" or "UpdatedAt")
                && (e.State != EntityState.Modified || p.IsModified))
             .ToDictionary(p => p.Metadata.Name, p =>
                 new
                 {
                     Old = e.State == EntityState.Added ? null : p.OriginalValue,
                     New = e.State == EntityState.Deleted ? null
                 : p.CurrentValue
                 });
            if (changes.Count == 0)
                continue;
            if (currentTenant.Username is { Length: > 0 and <= 256 } actor)
                changes["$actor"] = new { Old = (object?)null, New = (object?)actor };
            AuditEvents.Add(new AuditEvent
            {
                TenantId = TenantId,
                CreatedBy = currentTenant.UserId,
                CreatedAt = DateTimeOffset.UtcNow,
                EntityType = e.Metadata.ClrType.Name,
                EntityId = e.Entity.Id,
                Action = e.State.ToString(),
                ChangesJson = JsonSerializer.Serialize(changes),
                Reason = AuditReason,
                TraceId = Activity.Current?.TraceId.ToString()
            });
        }
    }
}
