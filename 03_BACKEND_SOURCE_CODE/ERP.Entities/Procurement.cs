namespace ERP.Entities;

/// <summary>Tedarikçiye verilen sipariş.</summary>
public sealed class PurchaseOrder : BaseEntity
{
    public string Number { get; set; } = "";
    public string IdempotencyKey { get; set; } = "";
    public Guid AccountId { get; set; }
    public Account Account { get; set; } = null!;
    public DateTimeOffset ExpectedAt { get; set; }
    public InvoiceStatus Status { get; set; } = InvoiceStatus.Draft;
    public ICollection<PurchaseOrderItem> Items { get; set; } = new List<PurchaseOrderItem>();
}

/// <summary>Sipariş satırı.</summary>
public sealed class PurchaseOrderItem : BaseEntity
{
    public Guid PurchaseOrderId { get; set; }
    public PurchaseOrder PurchaseOrder { get; set; } = null!;
    public Guid ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal TaxRate { get; set; }
}

/// <summary>Siparişin tamamının veya bir kısmının teslim alınması.</summary>
public sealed class GoodsReceipt : BaseEntity
{
    public string Number { get; set; } = "";
    public string IdempotencyKey { get; set; } = "";
    public Guid PurchaseOrderId { get; set; }
    public PurchaseOrder PurchaseOrder { get; set; } = null!;
    public Guid AccountId { get; set; }
    public DateTimeOffset ReceivedAt { get; set; }
    public InvoiceStatus Status { get; set; } = InvoiceStatus.Posted;
    public ICollection<GoodsReceiptItem> Items { get; set; } = new List<GoodsReceiptItem>();
}

/// <summary>Teslim alınan miktar.</summary>
public sealed class GoodsReceiptItem : BaseEntity
{
    public Guid GoodsReceiptId { get; set; }
    public GoodsReceipt GoodsReceipt { get; set; } = null!;
    public Guid PurchaseOrderItemId { get; set; }
    public PurchaseOrderItem PurchaseOrderItem { get; set; } = null!;
    public Guid ProductId { get; set; }
    public decimal Quantity { get; set; }
}
