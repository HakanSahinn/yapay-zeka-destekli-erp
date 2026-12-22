namespace ERP.Entities;

/// <summary>Bir kaydın kim tarafından, neden ve nasıl değiştirildiği.</summary>
public sealed class AuditEvent : BaseEntity
{
    public string EntityType { get; set; } = "";
    public Guid EntityId { get; set; }
    public string Action { get; set; } = "";
    public string ChangesJson { get; set; } = "";
    public string? Reason { get; set; }
    public string? TraceId { get; set; }
}

/// <summary>Bir ödemenin bir faturaya sayılan kısmı.</summary>
public sealed class PaymentAllocation : BaseEntity
{
    public string IdempotencyKey { get; set; } = "";
    public Guid AccountId { get; set; }
    public Guid InvoiceId { get; set; }
    public Invoice Invoice { get; set; } = null!;
    public Guid CashTransactionId { get; set; }
    public CashTransaction CashTransaction { get; set; } = null!;
    public decimal Amount { get; set; }
    public bool IsReversed { get; set; }
    public DateTimeOffset? ReversedAt { get; set; }
}

/// <summary>Faturanın vadesi.</summary>
public sealed class InvoiceTerm : BaseEntity
{
    public Guid InvoiceId { get; set; }
    public Invoice Invoice { get; set; } = null!;
    public DateOnly DueDate { get; set; }
}

/// <summary>Firmanın son kapattığı mali gün.</summary>
public sealed class FinancialControl : BaseEntity
{
    public DateOnly ClosedThrough { get; set; }
}
