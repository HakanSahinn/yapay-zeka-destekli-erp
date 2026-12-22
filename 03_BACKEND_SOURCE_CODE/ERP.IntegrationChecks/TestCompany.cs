using ERP.Business;
using ERP.DataAccess;
using ERP.Entities;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

/// <summary>Testlerin gün hesabı, denetlenen BusinessCalendar'dan bağımsızdır (Türkiye 2016'dan beri sabit +03:00).</summary>
internal static class TestDays
{
    private static readonly TimeSpan Turkey = TimeSpan.FromHours(3);
    public static DateOnly Today => DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(Turkey).DateTime);
    public static DateTimeOffset StartOf(DateOnly day) => new(day.ToDateTime(TimeOnly.MinValue), Turkey);
}

/// <summary>Testin kendi firması: her çağrı, gerçek istekte olduğu gibi yeni bir DbContext kullanır.</summary>
internal sealed class Company(string connection)
{
    public Tenant Tenant { get; } = new(Guid.NewGuid());
    public ErpDbContext Open() => new(new DbContextOptionsBuilder<ErpDbContext>().UseSqlServer(connection).Options, Tenant);
    public async Task<T> Finance<T>(Func<FinancialControlService, Task<T>> run)
    {
        await using var db = Open();
        return await run(new(db, Tenant));
    }

    public async Task<T> Orders<T>(Func<ProcurementService, Task<T>> run)
    {
        await using var db = Open();
        return await run(new(db, Tenant));
    }

    public async Task<T> Invoices<T>(Func<InvoiceService, Task<T>> run) { await using var db = Open(); return await run(new(db, Tenant)); }
    public async Task<T> Query<T>(Func<QueryService, Task<T>> run) { await using var db = Open(); return await run(new(db)); }

    public async Task<Guid> Product(string code, string? name = null, string unit = "ADET", decimal threshold = 0)
    {
        await using var db = Open();
        return (await new MasterService(db).Create(new ProductWrite(code, name ?? code, unit, threshold), default)).Id;
    }

    public async Task<Guid> Account(string code, string? name = null)
    {
        await using var db = Open();
        return (await new MasterService(db).Create(new AccountWrite(code, name ?? code), default)).Id;
    }

    public async Task<ProductView> EditProduct(Guid id, ProductWrite value)
    {
        await using var db = Open();
        var service = new MasterService(db);
        return await service.Update(id, value, (await service.Product(id, default)).RowVersion, default);
    }

    public async Task<InvoiceView> Draft(string number, Guid account, InvoiceType type, DateTimeOffset date, Guid product, decimal quantity)
    {
        var request = new InvoiceWrite(number, number, account, type, date, [new(product, quantity, 10, 20)]);
        await new InvoiceValidator().ValidateAndThrowAsync(request);
        return await Invoices(s => s.Create(request, default));
    }

    public Task<InvoiceView> Post(InvoiceView draft) => Invoices(s => s.Post(draft.Id, draft.RowVersion, default));
}
