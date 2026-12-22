namespace ERP.Entities;

/// <summary>
/// Kritik stok alarmı. Stok eşiğe indiğinde açılır, eşiğin üstüne çıktığında kapanır; geçmişi silinmez.
/// Bir ürünün aynı anda en fazla bir açık alarmı vardır.
/// </summary>
public sealed class StockAlert : BaseEntity
{
    public Guid ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public decimal StockAtAlert { get; set; }
    public decimal CriticalStock { get; set; }
    public DateTimeOffset? ResolvedAt { get; set; }
}
