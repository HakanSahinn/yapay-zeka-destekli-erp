using System.Globalization;
using System.Linq.Expressions;
using ERP.Entities;
using ERP.DataAccess;
using Microsoft.EntityFrameworkCore;

namespace ERP.Business;

/// <summary>Stok kartının her ekranda aynı yorumlanan kuralları.</summary>
public static class ProductRules
{
    /// <summary>Kritik eşik 0 ise ürün izlenmez; aksi halde stok eşiğe indiğinde kritiktir.</summary>
    public static readonly Expression<Func<Product, bool>> IsCritical = x => x.CriticalStock > 0 && x.CurrentStock <= x.CriticalStock;
    public static readonly Expression<Func<Product, bool>> IsNotCritical = x => x.CriticalStock <= 0 || x.CurrentStock > x.CriticalStock;

    private static readonly string[] MeasuredUnits =
        ["KG", "KILOGRAM", "G", "GR", "GRAM", "TON", "L", "LT", "LITRE", "ML", "KM", "M", "MT", "METRE", "CM", "MM", "M2", "M3"];

    /// <summary>Ağırlık, hacim ve uzunluk kesirli olabilir; adet, kutu, koli gibi birimler bölünemez.</summary>
    public static bool IsMeasuredUnit(string unit) => MeasuredUnits.Any(x => CultureInfo.InvariantCulture.CompareInfo.Compare(
        x, unit.Trim(), CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace | CompareOptions.IgnoreWidth) == 0);

    public static void CheckQuantity(string unit, decimal quantity)
    {
        if (decimal.Truncate(quantity) != quantity && !IsMeasuredUnit(unit))
            throw new BusinessException(400, $"{unit} birimi için tam sayı miktar girin.");
    }

    /// <summary>Satın alma önerisini, stok açığı kalmayacak biçimde sipariş edilebilir miktara yuvarlar.</summary>
    public static decimal RoundUpToOrder(decimal quantity, string unit) =>
        IsMeasuredUnit(unit) ? decimal.Ceiling(quantity * 10000m) / 10000m : decimal.Ceiling(quantity);
}

/// <summary>Aramada büyük/küçük harf ve aksan farkını yok sayan SQL Server sıralaması.</summary>
public static class SearchRules
{
    /// <summary>
    /// Aramada büyük/küçük harf ve aksan ayrımı yapmaz: "istanbul", "İSTANBUL" ve "ISTANBUL" aynı kaydı bulur.
    /// Kodların benzersizliği bundan etkilenmez; o, veritabanının kendi sıralama kuralıyla denetlenir.
    /// </summary>
    public const string Collation = "Latin1_General_100_CI_AI";
}

/// <summary>Belge türü ile cari ve stok kartı bilgilerini birlikte doğrular.</summary>
internal static class DocumentRules
{
    public static void CheckType(AccountType? type, InvoiceType document)
    {
        if (type is not null and not AccountType.Both &&
            type != (document == InvoiceType.Purchase ? AccountType.Supplier : AccountType.Customer))
            throw new BusinessException(409, document == InvoiceType.Purchase
                ? "Alış işlemi için tedarikçi seçin." : "Satış işlemi için müşteri seçin.");
    }

    public static async Task CheckAccount(ErpDbContext db, Guid id, InvoiceType type, CancellationToken ct)
    {
        var account = await db.Accounts.Where(x => x.Id == id).Select(x => new { x.Type }).SingleOrDefaultAsync(ct)
            ?? throw new BusinessException(404, "Cari bulunamadı.");
        CheckType(account.Type, type);
    }

    public static async Task CheckItems(ErpDbContext db, IEnumerable<LineWrite> lines, CancellationToken ct)
    {
        var ids = lines.Select(x => x.ProductId).Distinct().ToArray();
        var units = await db.Products.Where(x => ids.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Unit, ct);
        if (units.Count != ids.Length)
            throw new BusinessException(404, "Ürün bulunamadı.");
        foreach (var line in lines)
            ProductRules.CheckQuantity(units[line.ProductId], line.Quantity);
    }
}
