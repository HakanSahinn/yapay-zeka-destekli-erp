using ERP.DataAccess;
using ERP.Entities;
using Microsoft.EntityFrameworkCore;

namespace ERP.Business;

/// <summary>Ürün ve cari kartları. Stok ve bakiye buradan değiştirilemez; yalnızca belgeler değiştirir.</summary>
public sealed partial class MasterService(ErpDbContext db)
{
    public static ProductView View(Product p) => new(p.Id, p.Code, p.Name, p.Unit, p.CriticalStock, p.CurrentStock, p.RowVersion);

    public static AccountView View(Account a) =>
        new(a.Id, a.Code, a.Name, a.CurrentBalance, a.RowVersion, a.Type, a.TaxNumber, a.Phone, a.Email, a.Address);

    public async Task<ProductView> Product(Guid id, CancellationToken ct) => View(await FindProduct(id, ct));

    public async Task<AccountView> Account(Guid id, CancellationToken ct) => View(await FindAccount(id, ct));

    public async Task<ProductView> Create(ProductWrite input, CancellationToken ct)
    {
        var product = new Product { Code = input.Code, Name = input.Name, Unit = input.Unit, CriticalStock = input.CriticalStock };
        db.Products.Add(product);
        await StockAlarm.Evaluate(db, [product], ct);
        await db.SaveChangesAsync(ct);
        return View(product);
    }

    public async Task<AccountView> Create(AccountWrite input, CancellationToken ct)
    {
        var account = new Account();
        Assign(account, input);
        db.Accounts.Add(account);
        await db.SaveChangesAsync(ct);
        return View(account);
    }

    public async Task<ProductView> Update(Guid id, ProductWrite input, byte[] version, CancellationToken ct)
    {
        var product = await FindProduct(id, ct);
        if (product.Unit != input.Unit && await IsUsed(id, ct))
            throw new BusinessException(409, "Belgelerde kullanılan ürünün birimi değiştirilemez; miktarların anlamı değişir.");
        db.Entry(product).Property(x => x.RowVersion).OriginalValue = version;
        product.Code = input.Code;
        product.Name = input.Name;
        product.Unit = input.Unit;
        product.CriticalStock = input.CriticalStock;
        await StockAlarm.Evaluate(db, [product], ct);
        await db.SaveChangesAsync(ct);
        return View(product);
    }

    public async Task<AccountView> Update(Guid id, AccountWrite input, byte[] version, CancellationToken ct)
    {
        var account = await FindAccount(id, ct);
        db.Entry(account).Property(x => x.RowVersion).OriginalValue = version;
        Assign(account, input);
        await db.SaveChangesAsync(ct);
        return View(account);
    }

    private async Task<Product> FindProduct(Guid id, CancellationToken ct) =>
        await db.Products.SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw new BusinessException(404, "Ürün bulunamadı.");

    private async Task<Account> FindAccount(Guid id, CancellationToken ct) =>
        await db.Accounts.SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw new BusinessException(404, "Cari bulunamadı.");

    private static void Assign(Account account, AccountWrite input)
    {
        account.Code = input.Code;
        account.Name = input.Name;
        if (input.Has(nameof(input.Type)))
            account.Type = input.Type;
        if (input.Has(nameof(input.TaxNumber)))
            account.TaxNumber = Optional(input.TaxNumber);
        if (input.Has(nameof(input.Phone)))
            account.Phone = Optional(input.Phone);
        if (input.Has(nameof(input.Email)))
            account.Email = Optional(input.Email);
        if (input.Has(nameof(input.Address)))
            account.Address = Optional(input.Address);
    }

    private static string? Optional(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
