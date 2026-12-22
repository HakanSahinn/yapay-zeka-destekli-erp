namespace ERP.Entities;

/// <summary>Ürün kartı. Mevcut stok yalnızca hareketlerle değişir.</summary>
public sealed class Product : BaseEntity
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Unit { get; set; } = "ADET";
    public decimal CriticalStock { get; set; }
    public decimal CurrentStock { get; private set; }
    internal void ApplyStockDelta(decimal delta) => CurrentStock += delta;
}
