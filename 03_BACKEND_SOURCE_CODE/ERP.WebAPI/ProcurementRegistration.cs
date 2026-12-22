using ERP.Business;
namespace ERP.WebAPI;

/// <summary>Satın alma ve mal kabul uç noktaları.</summary>
public static class ProcurementRegistration
{
    public static void MapProcurement(this WebApplication app)
    {
        var r = app.MapGroup("/api").RequireAuthorization("Read");
        var w = app.MapGroup("/api").RequireAuthorization("Write");
        r.MapGet("/purchase-orders", ([AsParameters] OrderQuery q, ProcurementService s, CancellationToken ct) => s.Orders(q, ct));
        r.MapGet("/purchase-orders/{id:guid}", (Guid id, ProcurementService s, CancellationToken ct) => s.GetOrder(id, ct));
        r.MapGet("/goods-receipts/{id:guid}", (Guid id, ProcurementService s, CancellationToken ct) => s.GetReceipt(id, ct));
        r.MapGet("/goods-receipts", ([AsParameters] ReceiptQuery q, ProcurementService s, CancellationToken ct) => s.Receipts(q, ct));
        r.MapGet("/v2/products/{id:guid}/movements", (Guid id, [AsParameters] StatementQuery q, QueryService s, CancellationToken ct) =>
            s.StockV2(id, q, ct));
        w.MapPost("/purchase-orders", (PurchaseOrderWrite q, ProcurementService s, CancellationToken ct) => s.CreateOrder(q, ct));
        w.MapPut("/purchase-orders/{id:guid}", (Guid id, PurchaseOrderEdit q, ProcurementService s, CancellationToken ct) =>
            s.UpdateDraft(id, q, ct));
        w.MapPost("/purchase-orders/{id:guid}/post", (Guid id, VersionWrite q, ProcurementService s, CancellationToken ct) =>
            s.ChangeOrder(id, q.RowVersion, false, ct));
        w.MapPost("/purchase-orders/{id:guid}/cancel", (Guid id, VersionWrite q, ProcurementService s, CancellationToken ct) =>
            s.ChangeOrder(id, q.RowVersion, true, ct));
        w.MapPost("/goods-receipts", (ReceiptWrite q, ProcurementService s, CancellationToken ct) => s.Receive(q, ct));
        w.MapPost("/goods-receipts/{id:guid}/cancel", (Guid id, VersionWrite q, ProcurementService s, CancellationToken ct) =>
            s.CancelReceipt(id, q.RowVersion, ct));
        w.MapPost("/goods-receipts/{id:guid}/invoice", (Guid id, ReceiptInvoiceWrite q, ProcurementService s, CancellationToken ct) =>
            s.CreateInvoice(id, q, ct));
        w.MapPost("/mrp/from-orders", (OrderMrpRequest q, OrderPlanningService s, CancellationToken ct) => s.Suggest(q, ct));
    }
}
