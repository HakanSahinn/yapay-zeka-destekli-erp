namespace ERP.Entities;

/// <summary>Stok hareketi. Değiştirilmez ve silinmez; kaynağı ya fatura satırı ya mal kabul satırıdır.</summary>
public sealed class StockMovement : BaseEntity
{
    public Guid? InvoiceItemId { get; set; }
    public InvoiceItem? InvoiceItem { get; set; }
    public Guid? GoodsReceiptItemId { get; set; }
    public GoodsReceiptItem? GoodsReceiptItem { get; set; }
    public Guid ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public Guid? ReversalOfId { get; set; }
    public StockMovement? ReversalOf { get; set; }
    public decimal Quantity { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
}
