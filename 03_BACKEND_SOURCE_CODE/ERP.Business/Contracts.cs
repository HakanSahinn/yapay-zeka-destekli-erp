using ERP.Entities;
namespace ERP.Business;

public sealed record ProductWrite(string Code, string Name, string Unit, decimal CriticalStock);
public sealed record ProductView(Guid Id, string Code, string Name, string Unit, decimal CriticalStock, decimal CurrentStock,
    byte[] RowVersion)
{
    /// <summary>Dünde biten 30 günün günlük satış ortalaması. Yalnızca listede Outlook istendiğinde dolar.</summary>
    public decimal? AverageDailySales { get; init; }
    /// <summary>Bugünle biten 30 günün gün sonu stokları.</summary>
    public List<decimal>? DailyStock { get; init; }
}
public sealed record AccountWrite(string Code, string Name, AccountType? Type = null, string? TaxNumber = null,
    string? Phone = null, string? Email = null, string? Address = null)
{
    // Eski istemcilerin göndermediği alanları korur, açıkça null gönderilen alanları temizler.
    [System.Text.Json.Serialization.JsonConstructor]
    public AccountWrite() : this("", "") => supplied = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string>? supplied;
    internal bool Has(string property) => supplied == null || supplied.Contains(property);
    private readonly AccountType? type = Type;
    public AccountType? Type { get => type; init { type = value; supplied?.Add(nameof(Type)); } }
    private readonly string? taxNumber = TaxNumber;
    public string? TaxNumber { get => taxNumber; init { taxNumber = value; supplied?.Add(nameof(TaxNumber)); } }
    private readonly string? phone = Phone;
    public string? Phone { get => phone; init { phone = value; supplied?.Add(nameof(Phone)); } }
    private readonly string? email = Email;
    public string? Email { get => email; init { email = value; supplied?.Add(nameof(Email)); } }
    private readonly string? address = Address;
    public string? Address { get => address; init { address = value; supplied?.Add(nameof(Address)); } }
}
public sealed record AccountView(Guid Id, string Code, string Name, decimal CurrentBalance, byte[] RowVersion,
    AccountType? Type, string? TaxNumber, string? Phone, string? Email, string? Address);
public sealed record LineWrite(Guid ProductId, decimal Quantity, decimal UnitPrice, decimal TaxRate);
public sealed record InvoiceWrite(string Number, string IdempotencyKey, Guid AccountId, InvoiceType Type, DateTimeOffset InvoiceDate,
    List<LineWrite> Items);
public sealed record VersionWrite(byte[] RowVersion);
public sealed record LineView(Guid ProductId, int LineNumber, decimal Quantity, decimal UnitPrice, decimal TaxRate, decimal NetAmount,
    decimal TaxAmount, decimal TotalAmount);
public sealed record InvoiceView(Guid Id, string Number, Guid AccountId, InvoiceType Type, InvoiceStatus Status, DateTimeOffset InvoiceDate,
    decimal NetTotal, decimal TaxTotal, decimal GrandTotal, byte[] RowVersion, List<LineView> Items, string IdempotencyKey,
    Guid? GoodsReceiptId = null);
/// <summary>Kullanıcıya gösterilebilen iş kuralı hatası; Status, HTTP yanıt kodudur.</summary>
public sealed class BusinessException(int status, string message) : Exception(message) { public int Status { get; } = status; }
