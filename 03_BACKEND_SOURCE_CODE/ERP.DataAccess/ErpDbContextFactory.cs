using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ERP.DataAccess;

/// <summary>Yalnızca migration araçları için; uygulama çalışırken kullanılmaz.</summary>
public sealed class ErpDbContextFactory : IDesignTimeDbContextFactory<ErpDbContext>
{
    public ErpDbContext CreateDbContext(string[] args)
    {
        var connection = Environment.GetEnvironmentVariable("ERP_CONNECTION_STRING")
            ?? "Server=(localdb)\\MSSQLLocalDB;Database=AI_Powered_ERP;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True";
        var options = new DbContextOptionsBuilder<ErpDbContext>().UseSqlServer(connection).Options;
        return new ErpDbContext(options, new DesignTenant());
    }

    private sealed class DesignTenant : ICurrentTenant
    {
        public Guid TenantId => Guid.Parse("11111111-1111-1111-1111-111111111111");
        public Guid? UserId => null;
    }
}
