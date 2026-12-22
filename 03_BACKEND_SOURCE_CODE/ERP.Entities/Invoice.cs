namespace ERP.Entities;

public enum InvoiceType { Sale = 1, Purchase = 2 }
public enum InvoiceStatus { Draft = 1, Posted = 2, Cancelled = 3 }

/// <summary>Satış veya alış faturası. GoodsReceiptId doluysa stok, mal kabulde işlenmiştir.</summary>
public sealed class Invoice : BaseEntity
{
    public string Number { get; set; } = string.Empty;
    public string IdempotencyKey { get; set; } = string.Empty;
    public Guid? GoodsReceiptId { get; set; }
    public GoodsReceipt? GoodsReceipt { get; set; }
    public Guid AccountId { get; set; }
    public Account Account { get; set; } = null!;
    public InvoiceType Type { get; set; }
    public InvoiceStatus Status { get; set; } = InvoiceStatus.Draft;
    public DateTimeOffset InvoiceDate { get; set; }
    public decimal NetTotal { get; set; }
    public decimal TaxTotal { get; set; }
    public decimal GrandTotal { get; set; }
    public ICollection<InvoiceItem> Items { get; set; } = new List<InvoiceItem>();
}
