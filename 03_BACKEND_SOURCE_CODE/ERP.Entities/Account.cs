namespace ERP.Entities;

/// <summary>Bir firma aynı anda hem müşteri hem tedarikçi olabilir. JSON'da sayı olarak taşınır.</summary>
public enum AccountType { Customer = 1, Supplier = 2, Both = 3 }

/// <summary>Müşteri veya tedarikçi kartı. Bakiye artı ise cari bize, eksi ise biz cariye borçluyuz.</summary>
public sealed class Account : BaseEntity
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;

    /// <summary>Tür ve iletişim bilgileri sonradan eklendi; eski kartlarda boş olabilir.</summary>
    public AccountType? Type { get; set; }
    public string? TaxNumber { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Address { get; set; }

    public decimal CurrentBalance { get; private set; }
    internal void ApplyBalanceDelta(decimal delta) => CurrentBalance += delta;
}
