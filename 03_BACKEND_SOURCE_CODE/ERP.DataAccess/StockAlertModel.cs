using ERP.Entities;
using Microsoft.EntityFrameworkCore;

namespace ERP.DataAccess;

/// <summary>Stok alarmı tablosunun eşlemesi.</summary>
public sealed partial class ErpDbContext
{
    public DbSet<StockAlert> StockAlerts => Set<StockAlert>();

    private void ConfigureStockAlerts(ModelBuilder model)
    {
        var alert = model.Entity<StockAlert>();
        ConfigureBase(alert, "StockAlerts");
        alert.Property(x => x.StockAtAlert).HasPrecision(18, 4);
        alert.Property(x => x.CriticalStock).HasPrecision(18, 4);
        alert.HasIndex(x => new { x.TenantId, x.ProductId }).IsUnique().HasFilter("[ResolvedAt] IS NULL");
        alert.HasIndex(x => new { x.TenantId, x.CreatedAt });
        alert.HasOne(x => x.Product).WithMany().HasForeignKey(x => new { x.TenantId, x.ProductId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
    }
}
