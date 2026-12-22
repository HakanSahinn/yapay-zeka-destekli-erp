namespace ERP.Entities;

public enum CashTransactionType { Collection = 1, Payment = 2 }

/// <summary>Tahsilat veya ödeme belgesi.</summary>
public sealed class CashTransaction : BaseEntity
{
    public string Number { get; set; } = "";
    public string IdempotencyKey { get; set; } = "";
    public Guid AccountId { get; set; }
    public Account Account { get; set; } = null!;
    public CashTransactionType Type { get; set; }
    public InvoiceStatus Status { get; set; } = InvoiceStatus.Draft;
    public DateTimeOffset TransactionDate { get; set; }
    public decimal Amount { get; set; }
    public string? Description { get; set; }
}
