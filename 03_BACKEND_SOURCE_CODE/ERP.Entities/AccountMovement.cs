namespace ERP.Entities;

/// <summary>Cari hareket kaydı. Değiştirilmez ve silinmez; kaynağı ya fatura ya tahsilat/ödemedir.</summary>
public sealed class AccountMovement : BaseEntity
{
    public Guid? InvoiceId { get; set; }
    public Invoice? Invoice { get; set; }
    public Guid? CashTransactionId { get; set; }
    public CashTransaction? CashTransaction { get; set; }
    public Guid AccountId { get; set; }
    public Account Account { get; set; } = null!;
    public Guid? ReversalOfId { get; set; }
    public AccountMovement? ReversalOf { get; set; }
    public decimal Amount { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
}
