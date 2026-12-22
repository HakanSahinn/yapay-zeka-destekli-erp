using ERP.Business;
using ERP.DataAccess;
namespace ERP.WebAPI;

/// <summary>Mali kontrol uç noktaları ve rolleri.</summary>
public static class FinancialControlRegistration
{
    public static void MapFinancialControls(this WebApplication app)
    {
        var r = app.MapGroup("/api").RequireAuthorization("Read");
        var w = app.MapGroup("/api").RequireAuthorization("Write");
        var a = app.MapGroup("/api").RequireAuthorization("Admin");
        r.MapGet("/invoices/{id:guid}/allocations",
            (Guid id, [AsParameters] PageQuery q, FinancialControlService s, CancellationToken ct) => s.Allocations(id, q, ct));
        r.MapGet("/open-invoices", ([AsParameters] OpenInvoiceQuery q, FinancialControlService s, CancellationToken ct) => s.OpenInvoices(q, ct));
        r.MapGet("/financial-period", (FinancialControlService s, CancellationToken ct) => s.Period(ct));
        w.MapPost("/payment-allocations", (AllocationWrite q, FinancialControlService s, CancellationToken ct) => s.Allocate(q, ct));
        w.MapPost("/payment-allocations/{id:guid}/reverse", (Guid id, VersionWrite q, FinancialControlService s, CancellationToken ct) =>
            s.Reverse(id, q.RowVersion, ct));
        w.MapPut("/invoices/{id:guid}/due-date", (Guid id, DueDateWrite q, FinancialControlService s, CancellationToken ct) =>
            s.SetDue(id, q, ct));
        a.MapPost("/financial-period/close", (PeriodWrite q, FinancialControlService s, CancellationToken ct) => s.Close(q, ct));
        a.MapGet("/audit-events", ([AsParameters] AuditQuery q, FinancialControlService s, CancellationToken ct) => s.Audit(q, ct));
    }
}

/// <summary>X-Change-Reason başlığındaki gerekçeyi işlem geçmişine aktarır.</summary>
public sealed class AuditReasonMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, ErpDbContext db)
    {
        var reason = context.Request.Headers["X-Change-Reason"].ToString();
        if (context.Request.Headers.TryGetValue("X-Change-Reason-Encoded", out var encoded))
        {
            if (encoded.Count != 1 || reason.Length != 0)
                throw new BusinessException(400, "Tek bir işlem gerekçesi gönderin.");
            reason = Uri.UnescapeDataString(encoded.ToString());
        }
        if (reason.Length > 500)
            throw new BusinessException(400, "İşlem gerekçesi en fazla 500 karakterdir.");
        db.AuditReason = string.IsNullOrWhiteSpace(reason) ? null : reason;
        await next(context);
    }
}
