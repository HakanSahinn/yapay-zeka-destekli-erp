using ERP.Business;
using ERP.DataAccess;
using ERP.Entities;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using static TestDays;

/// <summary>Cari kartı bilgileri, kart silme ve kritik stok alarmının kontrolleri.</summary>
internal static class Phase16Checks
{
    private static int passed;

    private static void Check(bool ok, string label)
    {
        if (!ok)
            throw new Exception("FAIL Phase16: " + label);
        passed++;
        Console.WriteLine("PASS Phase16: " + label);
    }

    private static async Task Rejects(int status, string label, Func<Task> action)
    {
        var actual = 0;
        try
        {
            await action();
        }
        catch (BusinessException e) { actual = e.Status; }
        catch (ValidationException) { actual = 400; }
        Check(actual == status, label);
    }

    public static async Task Run(string connection)
    {
        await AccountCards(new Company(connection));
        await DeletingCards(new Company(connection));
        await AlarmFollowsStock(new Company(connection));
        await AlarmFollowsCard(new Company(connection));
        await AlarmList(new Company(connection), new Company(connection));
        Console.WriteLine($"SUCCESS: {passed} Phase16 account and stock alert checks");
    }

    private static async Task AccountCards(Company c)
    {
        Check((await Create(new("ESKI", "Eski istemci"))).Type is null, "tür göndermeyen eski istemci çalışmaya devam eder");
        var customer = await Create(new("M-1", "Müşteri", AccountType.Customer, " 1234567890 ", "+90 212 555 00 00", "bilgi@ornek.test",
            "  "));
        Check(customer is
        {
            Type: AccountType.Customer, TaxNumber: "1234567890", Phone: "+90 212 555 00 00", Email: "bilgi@ornek.test",
            Address: null
        },
            "müşteri kartı iletişim ve vergi bilgisiyle saklanır, boş alan null olur");
        var supplier = await Create(new("T-1", "Tedarikçi", AccountType.Supplier));
        var stockId = await c.Product("KART-URUN");
        await Rejects(409, "tedarikçiye satış faturası kesilmez", () =>
            c.Draft("HATALI-SATIS", supplier.Id, InvoiceType.Sale, DateTimeOffset.UtcNow, stockId, 1));
        await Rejects(409, "müşteriye satın alma siparişi açılmaz", () => c.Orders(s =>
            s.CreateOrder(new("HATALI-SIP", "HATALI-SIP", customer.Id, DateTimeOffset.UtcNow, [new(stockId, 1, 1, 0)]), default)));
        await Create(new("H-1", "Hem müşteri hem tedarikçi", AccountType.Both));

        Check(await Codes(AccountType.Customer) == "H-1,M-1", "müşteri filtresi iki yönlü çalışan cariyi de getirir");
        Check(await Codes(AccountType.Supplier) == "H-1,T-1", "tedarikçi filtresi iki yönlü çalışan cariyi de getirir");
        Check(await Codes(null) == "ESKI,H-1,M-1,T-1", "filtre yokken türü belirtilmemiş cari de görünür");
        Check((await c.Query(s => s.Accounts(new AccountQuery(Search: "1234567890"), default))).Items.Single().Code == "M-1",
            "vergi numarasıyla arama");

        await using (var db = c.Open())
        {
            var service = new MasterService(db);
            var updated = await service.Update(customer.Id, new AccountWrite("M-1", "Müşteri", AccountType.Both, Phone: "0212 555 00 01"),
                customer.RowVersion, default);
            Check(updated is { Type: AccountType.Both, Phone: "0212 555 00 01", TaxNumber: null },
                "cari kartı düzenlenir ve silinen bilgi boşalır");
        }

        foreach (var (label, card) in new (string, AccountWrite)[]
        {
            ("9 haneli vergi numarası", new("X", "X", TaxNumber: "123456789")),
                ("harfli vergi numarası", new("X", "X", TaxNumber: "12345678AB")),
            ("hatalı e-posta", new("X", "X", Email: "bilgi.ornek")), ("hatalı telefon", new("X", "X", Phone: "arayın")),
            ("rakamsız telefon", new("X", "X", Phone: "-------")),
            ("boş alan adı parçası", new("X", "X", Email: "abc@..x.test")),
            ("tanımsız cari türü", new("X", "X", (AccountType)9)),
                ("500 karakteri aşan adres", new("X", "X", Address: new string('a', 501)))
        })
            await Rejects(400, label + " kabul edilmez", () => new AccountValidator().ValidateAndThrowAsync(card));

        async Task<AccountView> Create(AccountWrite card)
        {
            await new AccountValidator().ValidateAndThrowAsync(card);
            await using var db = c.Open();
            return await new MasterService(db).Create(card, default);
        }
        async Task<string> Codes(AccountType? type) =>
            string.Join(",", (await c.Query(s => s.Accounts(new AccountQuery(Type: type), default))).Items.Select(x => x.Code));
    }

    private static async Task DeletingCards(Company c)
    {
        var used = await c.Product("SIL-DOLU");
        var unused = await c.Product("SIL-BOS");
        var account = await c.Account("SIL-C");
        var idle = await c.Account("SIL-BOS");
        await c.Post(await c.Draft("SIL-F", account, InvoiceType.Purchase, StartOf(Today), used, 1));

        await Rejects(409, "belgede kullanılan ürün silinemez",
            async () =>
            {
                await using var db = c.Open();
                var s = new MasterService(db);
                await s.DeleteProduct(used,
            (await s.Product(used, default)).RowVersion, default);
            });
        await Rejects(409, "belgede kullanılan cari silinemez",
            async () =>
            {
                await using var db = c.Open();
                var s = new MasterService(db);
                await s.DeleteAccount(account,
            (await s.Account(account, default)).RowVersion, default);
            });
        await Rejects(409, "eski sürümle silme reddedilir",
            async () => { await using var db = c.Open(); await new MasterService(db).DeleteProduct(unused, new byte[8], default); });
        await using (var db = c.Open())
        {
            var service = new MasterService(db);
            await service.DeleteProduct(unused, (await service.Product(unused, default)).RowVersion, default);
            await service.DeleteAccount(idle, (await service.Account(idle, default)).RowVersion, default);
        }
        await Rejects(404, "silinen ürün artık bulunmaz",
            async () => { await using var db = c.Open(); await new MasterService(db).Product(unused, default); });
        await Rejects(404, "silinen cari artık bulunmaz",
            async () => { await using var db = c.Open(); await new MasterService(db).Account(idle, default); });
        Check((await c.Query(s => s.Products(new(Archived: true), default))).Items.Single().Code == "SIL-BOS",
            "silinen kart arşivden geri alınabilir");
    }

    private static async Task AlarmFollowsStock(Company c)
    {
        var product = await c.Product("ALARM-1", threshold: 5);
        var account = await c.Account("ALARM-C");
        var first = (await Alerts(c)).Single();
        Check(first is { ResolvedAt: null, StockAtAlert: 0, CriticalStock: 5, ProductCode: "ALARM-1" },
            "stoksuz ve eşikli yeni ürün alarm üretir");

        await c.Post(await c.Draft("ALARM-ALIS", account, InvoiceType.Purchase, StartOf(Today), product, 10));
        Check((await Alerts(c)).Single().ResolvedAt is not null, "stok eşiğin üstüne çıkınca alarm kendiliğinden kapanır");
        await c.Post(await c.Draft("ALARM-S1", account, InvoiceType.Sale, StartOf(Today), product, 4));
        Check((await Alerts(c)).Count == 1, "eşiğin üstünde kalan satış alarm üretmez");

        var sale = await c.Post(await c.Draft("ALARM-S2", account, InvoiceType.Sale, StartOf(Today), product, 1));
        var open = (await Alerts(c)).Single(x => x.ResolvedAt is null);
        Check(open.StockAtAlert == 5 && open.CurrentStock == 5, "stok tam eşiğe indiğinde alarm üretilir");
        await c.Post(await c.Draft("ALARM-S3", account, InvoiceType.Sale, StartOf(Today), product, 2));
        var still = (await Alerts(c)).Single(x => x.ResolvedAt is null);
        Check(still.Id == open.Id && still.CurrentStock == 3, "açık alarm varken ikinci kayıt oluşmaz, güncel stok izlenir");

        await c.Invoices(s => s.Cancel(sale.Id, sale.RowVersion, default));
        Check((await Alerts(c)).Count(x => x.ResolvedAt is null) == 1, "iptal stoku yeterince artırmadıysa alarm açık kalır");
        var order = await c.Orders(s =>
            s.CreateOrder(new("ALARM-SIP", "ALARM-SIP", account, StartOf(Today), [new(product, 10, 1, 0)]), default));
        order = await c.Orders(s => s.ChangeOrder(order.Id, order.RowVersion, false, default));
        var receipt = await c.Orders(s =>
            s.Receive(new("ALARM-MK", "ALARM-MK", order.Id, StartOf(Today), [new(order.Items[0].Id, 10)]), default));
        Check((await Alerts(c)).All(x => x.ResolvedAt is not null), "mal kabul alarmı kapatır");
        await c.Orders(s => s.CancelReceipt(receipt.Id, receipt.RowVersion, default));
        Check((await Alerts(c)).Count(x => x.ResolvedAt is null) == 1, "mal kabul iptali yeni alarm üretir");

        await using var db = c.Open();
        db.StockAlerts.Remove(await db.StockAlerts.FirstAsync());
        var refused = false;
        try
        {
            await db.SaveChangesAsync();
        }
        catch (InvalidOperationException) { refused = true; }
        Check(refused, "alarm geçmişi silinemez");
    }

    private static async Task AlarmFollowsCard(Company c)
    {
        var product = await c.Product("KART-1");
        Check((await Alerts(c)).Count == 0, "eşiği olmayan ürün alarm üretmez");
        await c.EditProduct(product, new("KART-1", "KART-1", "ADET", 3));
        Check((await Alerts(c)).Single().ResolvedAt is null, "eşik tanımlanınca alarm üretilir");
        await c.EditProduct(product, new("KART-1", "KART-1", "ADET", 8));
        Check((await Alerts(c)).Single() is { CriticalStock: 8, ResolvedAt: null }, "açık alarm güncel eşiği gösterir");
        await using (var db = c.Open())
        {
            var service = new MasterService(db);
            var archived = await service.ArchiveProduct(product, new(true, (await service.Product(product, default)).RowVersion), default);
            Check((await Alerts(c)).All(x => x.ResolvedAt is not null), "arşivlenen ürünün alarmı kapanır");
            await service.ArchiveProduct(product, new(false, archived.RowVersion), default);
        }
        Check((await Alerts(c)).Count(x => x.ResolvedAt is null) == 1, "arşivden dönen kritik ürün yeniden alarm üretir");
        await c.EditProduct(product, new("KART-1", "KART-1", "ADET", 0));
        Check((await Alerts(c)).All(x => x.ResolvedAt is not null), "eşik kaldırılınca alarm kapanır");
    }

    private static async Task AlarmList(Company c, Company other)
    {
        await c.Product("LISTE-1", "Işık", threshold: 1);
        var second = await c.Product("LISTE-2", "Kablo", threshold: 1);
        await c.EditProduct(second, new("LISTE-2", "Kablo", "ADET", 0));
        await other.Product("BASKA-FIRMA", threshold: 1);

        var all = await c.Query(s => s.StockAlerts(new(), default));
        Check(all.TotalCount == 2 && all.Items.All(x => x.ProductCode.StartsWith("LISTE")),
            "alarm listesi yalnızca kendi firmasını gösterir");
        Check((await c.Query(s => s.StockAlerts(new(Open: true), default))).Items.Single().ProductCode == "LISTE-1",
            "açık alarmlar süzülür");
        Check((await c.Query(s => s.StockAlerts(new(Open: false), default))).Items.Single().ProductCode == "LISTE-2",
            "kapanan alarmlar süzülür");
        Check((await c.Query(s => s.StockAlerts(new(Search: "ISIK"), default))).TotalCount == 1, "alarm ürün adıyla aranır");
        Check((await c.Query(s => s.StockAlerts(new(PageSize: 1, Page: 2), default))) is { TotalCount: 2, Items.Count: 1 },
            "alarm listesi sayfalanır");
        await Rejects(400, "geçersiz sayfa reddedilir", () => c.Query(s => s.StockAlerts(new(Page: 0), default)));
    }

    private static async Task<List<StockAlertView>> Alerts(Company c) =>
        (await c.Query(s => s.StockAlerts(new(PageSize: 100), default))).Items;
}
