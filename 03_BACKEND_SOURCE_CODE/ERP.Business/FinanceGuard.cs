using ERP.DataAccess;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
namespace ERP.Business;

/// <summary>Mali işlemlerin ortak kuralları: firma başına tek işlem kilidi, kapalı dönem ve ileri tarih denetimi.</summary>
public static class FinanceGuard
{
    public static async Task Acquire(ErpDbContext db, ICurrentTenant tenant, CancellationToken ct)
    {
        var tx = db.Database.CurrentTransaction ?? throw new InvalidOperationException("Financial lock requires a transaction.");
        await using var c = db.Database.GetDbConnection().CreateCommand();
        c.Transaction = tx.GetDbTransaction();
        c.CommandTimeout = 10;
        c.CommandText = "DECLARE @r int; EXEC @r=sys.sp_getapplock @Resource=@key,@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=5000; SELECT @r;";
        var p = c.CreateParameter();
        p.ParameterName = "@key";
        p.Value = "ERP-FINANCE-" + tenant.TenantId.ToString("D");
        c.Parameters.Add(p);
        if (Convert.ToInt32(await c.ExecuteScalarAsync(ct)) < 0)
            throw new BusinessException(409, "Firma üzerinde başka bir mali işlem var; tekrar deneyin.");
    }

    /// <summary>Belge günü kapalı dönemdeyse onay ve iptali reddeder.</summary>
    public static async Task Date(ErpDbContext db, DateTimeOffset documentDate, CancellationToken ct)
    {
        var closed = await db.FinancialControls.AsNoTracking().Select(x => (DateOnly?)x.ClosedThrough).SingleOrDefaultAsync(ct);
        if (closed.HasValue && (BusinessCalendar.Day(documentDate) <= closed.Value || BusinessCalendar.Today() <= closed.Value))
            throw new BusinessException(409, "Mali dönem kapalı; belge onayı veya iptali yapılamaz.");
    }

    /// <summary>Stok veya bakiye değiştiren belge bugünden ileri tarihli olamaz; taslak olarak bekleyebilir.</summary>
    public static void NotInFuture(DateTimeOffset documentDate)
    {
        if (BusinessCalendar.Day(documentDate) > BusinessCalendar.Today())
            throw new BusinessException(409, "Belge ileri tarihli; tarihi gelmeden işlenemez.");
    }
}
