using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ERP.Business;
using ERP.Entities;
using FluentValidation;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using static TestDays;

/// <summary>Son incelemede bulunan hataların geri gelmesini önleyen kontroller. Her senaryo kendi firmasında çalışır.</summary>
internal static class Phase15Checks
{
    private static readonly List<string> failures = [];
    private static int passed;

    private static void Check(bool ok, string label)
    {
        if (ok)
        {
            passed++;
            Console.WriteLine("PASS Phase15: " + label);
        }
        else
        {
            failures.Add(label);
            Console.WriteLine("FAIL Phase15: " + label);
        }
    }

    private static async Task Rejects(int status, string label, Func<Task> action, string? message = null)
    {
        try
        {
            await action();
            Check(false, label + " (kabul edildi)");
        }
        catch (BusinessException e)
        {
            Check(e.Status == status && (message is null || e.Message.Contains(message)), label + $" [{e.Status} {e.Message}]");
        }
        catch (ValidationException e) { Check(status == 400, label + $" [{e.Message}]"); }
    }

    private static async Task Scenario(string name, Func<Task> run)
    {
        try
        {
            await run();
        }
        catch (Exception e) { Check(false, name + ": " + e.GetType().Name + " " + e.Message); }
    }

    public static async Task Run(string connection)
    {
        await Scenario("dönem ve gün sınırı", () => BusinessDayRules(new Company(connection)));
        await Scenario("geciken sipariş", () => OverdueOrders(new Company(connection)));
        await Scenario("aylık ciro", () => MonthlyRevenue(new Company(connection)));
        await Scenario("aylık satış serisi", () => MonthlySales(new Company(connection)));
        await Scenario("vadesi geçen tutar", () => OverdueAmounts(new Company(connection)));
        await Scenario("stok görünümü", () => StockOutlook(new Company(connection)));
        await Scenario("planlama günü", () => PlanningDay(new Company(connection)));
        await Scenario("belge tarihi", () => DocumentDates(new Company(connection)));
        await Scenario("vade", () => DueDateAfterEdit(new Company(connection)));
        await Scenario("birim", () => UnitChange(new Company(connection)));
        await Scenario("kritik eşik", () => CriticalThreshold(new Company(connection)));
        await Scenario("arama", () => TurkishSearch(new Company(connection)));
        await Scenario("ikmal önerisi", () => Planning(new Company(connection)));
        foreach (var environment in new[] { "Production", "Development" })
            await Scenario("HTTP " + environment, () => HttpErrors(connection, environment));
        if (failures.Count > 0)
            throw new Exception("FAIL Phase15: " + string.Join(" | ", failures));
        Console.WriteLine($"SUCCESS: {passed} Phase15 review checks");
    }

    private static async Task BusinessDayRules(Company c)
    {
        var product = await c.Product("GUN-1");
        var account = await c.Account("GUN-C");
        var closed = Today.AddDays(-2);
        await c.Finance(s => s.Close(new(closed, "Ay sonu"), default));

        var firstOpenDay = await c.Draft("GUN-ACIK", account, InvoiceType.Purchase, StartOf(closed.AddDays(1)), product, 5);
        var posted = await c.Post(firstOpenDay);
        Check(posted.Status == InvoiceStatus.Posted, "kapalı dönemi izleyen günün belgesi onaylanır");

        var lastClosedMinute = await c.Draft("GUN-KAPALI", account, InvoiceType.Purchase, StartOf(closed.AddDays(1)).AddMinutes(-1),
            product, 5);
        await Rejects(409, "kapalı dönemin son dakikasındaki belge onaylanamaz", () => c.Post(lastClosedMinute));

        var open = (await c.Finance(s => s.OpenInvoices(new(), default))).Items.Single();
        Check(open.DueDate == closed.AddDays(1) && open.DaysOverdue == 1, "varsayılan vade ve gecikme günü belge gününe göre hesaplanır");
        await Rejects(400, "vade belge gününden önce olamaz",
            () => c.Finance(s => s.SetDue(posted.Id, new(closed, open.RowVersion), default)));
        var due = await c.Finance(s => s.SetDue(posted.Id, new(closed.AddDays(1), open.RowVersion), default));
        Check(due.DueDate == closed.AddDays(1), "vade belge günüyle aynı olabilir");
        await Rejects(400, "içinde bulunulan gün kapatılamaz", () => c.Finance(s => s.Close(new(Today, "Bugün"), default)));
    }

    private static async Task OverdueOrders(Company c)
    {
        var product = await c.Product("SIP-1");
        var account = await c.Account("SIP-C");
        foreach (var (number, day) in new[] { ("SIP-BUGUN", Today), ("SIP-DUN", Today.AddDays(-1)) })
        {
            var order = await c.Orders(s => s.CreateOrder(new(number, number, account, StartOf(day), [new(product, 5, 10, 20)]), default));
            await c.Orders(s => s.ChangeOrder(order.Id, order.RowVersion, false, default));
        }
        var dashboard = await c.Query(s => s.Dashboard(new(), default));
        Check(dashboard.OverdueOrders == 1, $"bugün beklenen sipariş gecikmiş sayılmaz [{dashboard.OverdueOrders}]");
        Check(dashboard.Orders.Items.Single(x => x.Number == "SIP-BUGUN").Status == "pending", "bugün beklenen sipariş beklemede görünür");
        Check(dashboard.Orders.Items.Single(x => x.Number == "SIP-DUN").Status == "critical", "dün beklenen sipariş kritik görünür");
    }

    private static async Task MonthlyRevenue(Company c)
    {
        var product = await c.Product("CIRO-1");
        var account = await c.Account("CIRO-C");
        var month = new DateOnly(Today.Year, Today.Month, 1);
        await c.Post(await c.Draft("CIRO-ALIS", account, InvoiceType.Purchase, StartOf(month).AddDays(-1), product, 100));
        await c.Post(await c.Draft("CIRO-AYBASI", account, InvoiceType.Sale, StartOf(month), product, 1));
        await c.Post(await c.Draft("CIRO-ONCEKI", account, InvoiceType.Sale, StartOf(month).AddMinutes(-1), product, 2));
        var revenue = (await c.Query(s => s.Dashboard(new(), default))).MonthlyRevenue;
        Check(revenue == 12, $"aylık ciro ayın ilk gününü sayar, önceki ayı saymaz [{revenue}]");
    }

    private static async Task MonthlySales(Company c)
    {
        var product = await c.Product("SERI-1");
        var account = await c.Account("SERI-C");
        var month = new DateOnly(Today.Year, Today.Month, 1);
        await c.Post(await c.Draft("SERI-ALIS", account, InvoiceType.Purchase, StartOf(month.AddMonths(-13)), product, 100));
        await c.Post(await c.Draft("SERI-BUAY", account, InvoiceType.Sale, StartOf(month), product, 1));
        await c.Post(await c.Draft("SERI-GECEN", account, InvoiceType.Sale, StartOf(month).AddMinutes(-1), product, 2));
        await c.Post(await c.Draft("SERI-ILK", account, InvoiceType.Sale, StartOf(month.AddMonths(-11)), product, 3));
        await c.Post(await c.Draft("SERI-ESKI", account, InvoiceType.Sale, StartOf(month.AddMonths(-11)).AddMinutes(-1), product, 4));
        await c.Draft("SERI-TASLAK", account, InvoiceType.Sale, StartOf(month), product, 5);
        var dashboard = await c.Query(s => s.Dashboard(new(), default));
        var sales = dashboard.MonthlySales;
        Check(sales.Select(x => x.Month).SequenceEqual(Enumerable.Range(-11, 12).Select(i => month.AddMonths(i))),
            "satış serisi bu ay dahil on iki aydır, satışsız ay atlanmaz");
        Check(sales[^1].Total == 12 && sales[^2].Total == 24 && sales[0].Total == 36 && sales.Sum(x => x.Total) == 72,
            $"onaylı satışlar Türkiye saatine göre ayına yazılır [{string.Join(", ", sales.Select(x => x.Total))}]");
        Check(sales[^1].Total == dashboard.MonthlyRevenue, "serinin son ayı aylık ciroya eşittir");
    }

    private static async Task OverdueAmounts(Company c)
    {
        var product = await c.Product("GEC-1");
        var account = await c.Account("GEC-C");
        await c.Post(await c.Draft("GEC-ALIS", account, InvoiceType.Purchase, StartOf(Today), product, 100));
        var late = await c.Post(await c.Draft("GEC-VADELI", account, InvoiceType.Sale, StartOf(Today.AddDays(-9)), product, 10));
        await c.Post(await c.Draft("GEC-VADESIZ", account, InvoiceType.Sale, StartOf(Today).AddMinutes(-1), product, 1));
        await c.Post(await c.Draft("GEC-BUGUN", account, InvoiceType.Sale, StartOf(Today), product, 1));
        var future = await c.Post(await c.Draft("GEC-ILERI", account, InvoiceType.Sale, StartOf(Today.AddDays(-9)), product, 1));
        await SetDue(late.Id, Today.AddDays(-1));
        await SetDue(future.Id, Today);
        await using (var db = c.Open())
        {
            var service = new CashTransactionService(db, c.Tenant);
            var draft = await service.Create(new("GEC-TAH", "GEC-TAH", account, CashTransactionType.Collection, StartOf(Today), 20, null),
                default);
            var cash = await service.Post(draft.Id, draft.RowVersion, default);
            await c.Finance(s => s.Allocate(new("GEC-ESLEME", late.Id, cash.Id, 20), default));
        }
        var dashboard = await c.Query(s => s.Dashboard(new(), default));
        Check(dashboard.OverdueReceivables == new OverdueTotal(2, 112),
            $"vadesi geçen alacak, ödenen kısmı düşülerek toplanır [{dashboard.OverdueReceivables}]");
        Check(dashboard.OverduePayables == new OverdueTotal(0, 0), "vadesi bugün olan alış gecikmiş sayılmaz");

        async Task SetDue(Guid id, DateOnly day)
        {
            var version = (await c.Invoices(s => s.Get(id, default))).RowVersion;
            await c.Finance(s => s.SetDue(id, new(day, version), default));
        }
    }

    private static async Task StockOutlook(Company c)
    {
        var fast = await c.Product("GOR-HIZLI", threshold: 5);
        var slow = await c.Product("GOR-YAVAS");
        await c.Product("GOR-DURGUN");
        var account = await c.Account("GOR-C");
        foreach (var (product, name) in new[] { (fast, "H"), (slow, "Y") })
            await c.Post(await c.Draft("GOR-ALIS-" + name, account, InvoiceType.Purchase, StartOf(Today.AddDays(-40)), product, 100));
        await c.Post(await c.Draft("GOR-S1", account, InvoiceType.Sale, StartOf(Today.AddDays(-30)), fast, 30));
        await c.Post(await c.Draft("GOR-S2", account, InvoiceType.Sale, StartOf(Today).AddMinutes(-1), fast, 30));
        await c.Post(await c.Draft("GOR-S3", account, InvoiceType.Sale, StartOf(Today), fast, 9));
        await c.Post(await c.Draft("GOR-S4", account, InvoiceType.Sale, StartOf(Today.AddDays(-31)), slow, 50));
        await c.Post(await c.Draft("GOR-S5", account, InvoiceType.Sale, StartOf(Today.AddDays(-2)), slow, 3));

        // Onay, hareketi o anın saatiyle yazar; geçmiş günleri kurmak için hareketler fatura gününe alınır.
        await using (var db = c.Open())
            await db.Database.ExecuteSqlAsync($"""
                UPDATE m SET OccurredAt = i.InvoiceDate FROM StockMovements m
                JOIN InvoiceItems l ON l.Id = m.InvoiceItemId JOIN Invoices i ON i.Id = l.InvoiceId
                WHERE m.TenantId = {c.Tenant.TenantId}
                """);

        var plain = await c.Query(s => s.Products(new(), default));
        Check(plain.Items.All(x => x.AverageDailySales is null && x.DailyStock is null), "stok görünümü yalnızca istendiğinde hesaplanır");
        var rows = (await c.Query(s => s.Products(new(Sort: "coverage", Outlook: true), default))).Items;
        Check(rows.Select(x => x.Code).SequenceEqual(["GOR-HIZLI", "GOR-YAVAS", "GOR-DURGUN"]),
            "önce bitecek ürün başta, satışı olmayan ürün sonda sıralanır");
        Check(rows[0].AverageDailySales == 2 && rows[1].AverageDailySales == .1m && rows[2].AverageDailySales == 0,
            $"günlük satış, dünde biten 30 günün ortalamasıdır [{string.Join(", ", rows.Select(x => x.AverageDailySales))}]");
        var stock = rows[0].DailyStock!;
        Check(stock.Count == 30 && stock[0] == 70 && stock[27] == 70 && stock[28] == 40 && stock[29] == 31 && stock[29] == rows[0].CurrentStock,
            $"gün sonu stokları hareketlerle tutar [{string.Join(", ", stock)}]");
    }

    private static async Task PlanningDay(Company c)
    {
        var product = await c.Product("PLAN-1");
        var account = await c.Account("PLAN-C");
        var clock = new FixedClock(new(2026, 12, 1, 22, 30, 0, TimeSpan.Zero));
        foreach (var (number, day) in new[] { ("PLAN-ICI", new DateOnly(2026, 12, 8)), ("PLAN-DISI", new DateOnly(2026, 12, 9)) })
        {
            var order = await c.Orders(s => s.CreateOrder(new(number, number, account, StartOf(day), [new(product, 5, 10, 20)]), default));
            await c.Orders(s => s.ChangeOrder(order.Id, order.RowVersion, false, default));
        }
        await using var db = c.Open();
        var mrp = new MrpService(db, c.Tenant, new FakeForecast(1m), clock);
        var result = await new OrderPlanningService(db, mrp, clock).Suggest(new([new(product, 7)]), default);
        Check(result.PlanningDate == new DateOnly(2026, 12, 2), $"planlama günü Türkiye saatine göredir [{result.PlanningDate}]");
        Check(result.Suggestions.Single().ConfirmedIncomingQuantity == 5, "yalnızca tedarik penceresindeki sipariş girişi sayılır");
    }

    private static async Task DocumentDates(Company c)
    {
        var product = await c.Product("TARIH-1");
        var account = await c.Account("TARIH-C");
        await Rejects(400, "2000 yılından önceki fatura tarihi kabul edilmez",
            () => c.Draft("TARIH-1900", account, InvoiceType.Purchase, new(1900, 1, 1, 0, 0, 0, TimeSpan.Zero), product, 1));
        await Rejects(400, "çok ileri fatura tarihi kabul edilmez",
            () => c.Draft("TARIH-2099", account, InvoiceType.Purchase, new(2099, 1, 1, 0, 0, 0, TimeSpan.Zero), product, 1));
        var tomorrow = await c.Draft("TARIH-YARIN", account, InvoiceType.Purchase, StartOf(Today.AddDays(1)), product, 1);
        await Rejects(409, "ileri tarihli fatura onaylanamaz", () => c.Post(tomorrow), "ileri");
        var today = await c.Draft("TARIH-BUGUN", account, InvoiceType.Purchase, StartOf(Today.AddDays(1)).AddSeconds(-1), product, 1);
        Check((await c.Post(today)).Status == InvoiceStatus.Posted, "bugünün son saniyesindeki fatura onaylanır");

        var order = await c.Orders(s =>
            s.CreateOrder(new("TARIH-SIP", "TARIH-SIP", account, StartOf(Today), [new(product, 5, 10, 20)]), default));
        order = await c.Orders(s => s.ChangeOrder(order.Id, order.RowVersion, false, default));
        await Rejects(409, "ileri tarihli mal kabul yapılamaz", () => c.Orders(s =>
            s.Receive(new("TARIH-MK", "TARIH-MK", order.Id, StartOf(Today.AddDays(1)), [new(order.Items[0].Id, 5)]), default)), "ileri");
        await using var db = c.Open();
        var cash = new CashTransactionService(db, c.Tenant);
        var draft = await cash.Create(new("TARIH-TAH", "TARIH-TAH", account, CashTransactionType.Collection, StartOf(Today.AddDays(1)), 10,
            null), default);
        await Rejects(409, "ileri tarihli tahsilat onaylanamaz", () => cash.Post(draft.Id, draft.RowVersion, default), "ileri");
    }

    private static async Task DueDateAfterEdit(Company c)
    {
        var product = await c.Product("VADE-1");
        var account = await c.Account("VADE-C");
        var draft = await c.Draft("VADE-F", account, InvoiceType.Purchase, StartOf(Today.AddDays(-10)), product, 1);
        await c.Finance(s => s.SetDue(draft.Id, new(Today.AddDays(-5), draft.RowVersion), default));
        draft = await c.Invoices(s => s.Get(draft.Id, default));
        InvoiceWrite Moved(DateOnly day) => new("VADE-F", "VADE-F", account, InvoiceType.Purchase, StartOf(day), [new(product, 1, 10, 20)]);

        draft = await c.Invoices(s => s.Update(draft.Id, Moved(Today.AddDays(-7)), draft.RowVersion, default));
        Check(await Due() == Today.AddDays(-5), "geçerli kalan vade taslak düzenlemesinde korunur");
        await c.Invoices(s => s.Update(draft.Id, Moved(Today.AddDays(-1)), draft.RowVersion, default));
        Check(await Due() == Today.AddDays(-1), "vade, ileri alınan fatura tarihinin gerisinde kalmaz");

        async Task<DateOnly> Due()
        {
            await using var db = c.Open();
            return (await db.InvoiceTerms.SingleAsync()).DueDate;
        }
    }

    private static async Task UnitChange(Company c)
    {
        var used = await c.Product("BIRIM-1");
        var unused = await c.Product("BIRIM-2");
        var account = await c.Account("BIRIM-C");
        await c.Post(await c.Draft("BIRIM-F", account, InvoiceType.Purchase, StartOf(Today), used, 5));
        await Rejects(409, "hareketi olan ürünün birimi değiştirilemez", () => c.EditProduct(used, new("BIRIM-1", "BIRIM-1", "KG", 0)),
            "birim");
        Check((await c.EditProduct(used, new("BIRIM-1", "Yeni ad", "ADET", 3))).Name == "Yeni ad",
            "hareketi olan ürünün diğer bilgileri düzenlenir");
        Check((await c.EditProduct(unused, new("BIRIM-2", "BIRIM-2", "KG", 0))).Unit == "KG", "kullanılmamış ürünün birimi değişir");
    }

    private static async Task CriticalThreshold(Company c)
    {
        await c.Product("ESIK-YOK");
        await c.Product("ESIK-VAR", threshold: 5);
        var critical = await c.Query(s => s.Products(new(CriticalOnly: true), default));
        Check(critical.Items.Select(x => x.Code).SequenceEqual(["ESIK-VAR"]), "eşiği tanımlanmamış ürün kritik listesine girmez");
        Check((await c.Query(s => s.Products(new(CriticalOnly: false), default))).Items.Single().Code == "ESIK-YOK",
            "kritik olmayanlar listesi eşiksiz ürünü içerir");
        Check((await c.Query(s => s.Overview(default))).CriticalProductCount == 1, "genel özet aynı kritik kuralını kullanır");
        Check((await c.Query(s => s.Dashboard(new(), default))).CriticalStock == 1, "panel aynı kritik kuralını kullanır");
    }

    private static async Task TurkishSearch(Company c)
    {
        var product = await c.Product("KRT-1", "Kırtasiye Işık Kalemi");
        var account = await c.Account("ISTANBUL-1", "İstanbul Güneş Ltd.");
        await c.Draft("FAT-İLK", account, InvoiceType.Purchase, StartOf(Today), product, 1);
        await c.Orders(s => s.CreateOrder(new("SIPARIŞ-1", "SIPARIŞ-1", account, StartOf(Today), [new(product, 5, 10, 20)]), default));
        foreach (var text in new[] { "ışık", "IŞIK", "KIRTASİYE", "kirtasiye", "krt" })
            Check((await c.Query(s => s.Products(new(Search: text), default))).TotalCount == 1, "ürün araması bulur: " + text);
        foreach (var text in new[] { "istanbul", "İSTANBUL", "ISTANBUL", "güneş", "gunes" })
        {
            Check((await c.Query(s => s.Accounts(new AccountQuery(Search: text), default))).TotalCount == 1, "cari araması bulur: " + text);
            Check((await c.Query(s => s.Invoices(new(Search: text), default))).TotalCount == 1,
                "fatura araması cari adıyla bulur: " + text);
            Check((await c.Query(s => s.Dashboard(new(Search: text), default))).Orders.TotalCount == 1,
                "sipariş araması cari adıyla bulur: " + text);
        }
        Check((await c.Orders(s => s.Orders(new(Search: "sipariş"), default))).TotalCount == 1, "sipariş numarası araması bulur");
        Check((await c.Query(s => s.Products(new(Search: "100%"), default))).TotalCount == 0, "yüzde işareti joker olarak yorumlanmaz");
    }

    private static async Task Planning(Company c)
    {
        var piece = await c.Product("MRP-ADET");
        var weight = await c.Product("MRP-KG", unit: "KG");
        var fresh = await c.Product("MRP-YENI");
        await using var db = c.Open();
        MrpService Service(IForecastClient forecast) => new(db, c.Tenant, forecast, TimeProvider.System);

        var result = await Service(new FakeForecast(1.23456m)).Suggest(new([new(piece, 10, 0), new(weight, 10, 0)]), default);
        Check(result.Suggestions.Single(x => x.Code == "MRP-ADET").SuggestedPurchaseQuantity == 13,
            "adetle izlenen ürün için tam sayı önerilir");
        Check(result.Suggestions.Single(x => x.Code == "MRP-KG").SuggestedPurchaseQuantity == 12.3456m,
            "ağırlıkla izlenen ürün için kesirli miktar önerilir");

        var account = await c.Account("MRP-C");
        await Rejects(400, "kesirli adet girilemez", () =>
            c.Draft("KESIR", account, InvoiceType.Purchase, StartOf(Today), piece, 1.5m));
        var late = await c.Orders(s => s.CreateOrder(new("GEC", "GEC", account, StartOf(Today.AddDays(-1)),
            [new(piece, 3, 1.005m, 20)]), default));
        late = await c.Orders(s => s.ChangeOrder(late.Id, late.RowVersion, false, default));
        Check((await c.Orders(s => s.Orders(new(OverdueOnly: true), default))).Items.Single().Id == late.Id,
            "geciken siparişler süzülür");
        Check((await c.Query(s => s.Dashboard(new(), default))).Orders.Items.Single().Amount == 3.62m,
            "panel sipariş tutarını net ve vergi üzerinden kuruşa yuvarlar");
        await Rejects(400, "kesirli mal kabul reddedilir", () => c.Orders(s =>
            s.Receive(new("KESIR-MK", "KESIR-MK", late.Id, StartOf(Today), [new(late.Items.Single().Id, 0.5m)]), default)));
        var planner = new OrderPlanningService(db, Service(new FakeForecast(1)), TimeProvider.System);
        var plan = new OrderMrpRequest([new(piece, 10)]);
        Check((await planner.Suggest(plan, default)).Suggestions.Single() is
            { OverdueIncomingQuantity: 3, ConfirmedIncomingQuantity: 3, SuggestedPurchaseQuantity: 7 }, "geciken giriş gösterilir");
        Check((await planner.Suggest(plan with { IncludeOverdue = false }, default)).Suggestions.Single() is
            { OverdueIncomingQuantity: 3, ConfirmedIncomingQuantity: 0, SuggestedPurchaseQuantity: 10 }, "geciken giriş dışlanabilir");
        await c.Post(await c.Draft("MRP-ALIS", account, InvoiceType.Purchase, StartOf(Today.AddDays(-70)), piece, 50));
        await c.Post(await c.Draft("MRP-S1", account, InvoiceType.Sale, StartOf(Today.AddDays(-60)), piece, 4));
        await c.Post(await c.Draft("MRP-S2", account, InvoiceType.Sale, StartOf(Today).AddMinutes(-1), piece, 6));
        await c.Post(await c.Draft("MRP-S3", account, InvoiceType.Sale, StartOf(Today), piece, 7));
        var series = (await Service(new FakeForecast(2m)).Suggest(new([new(piece, 10, 0)]), default)).Suggestions.Single();
        Check(series.RecentSales.Count == 60 && series.RecentSales[0] == new DailyQuantity(Today.AddDays(-60), 4)
            && series.RecentSales[^1] == new DailyQuantity(Today.AddDays(-1), 6) && series.RecentSales.Sum(x => x.Quantity) == 10,
            "satış geçmişi dünde biten 60 gündür, satışsız gün sıfırdır");
        Check(series.DailyForecast.Count == 30 && series.DailyForecast[0] == new DailyQuantity(Today, 2)
            && series.DailyForecast.Take(10).Sum(x => x.Quantity) == series.PredictedDemand,
            "günlük tahminin tedarik süresi kadar olan kısmı tahmini talebe eşittir");

        var partial = await Service(new FakeForecast(1m, fresh)).Suggest(new([new(piece, 10, 0), new(fresh, 10, 0)]), default);
        Check(partial.Suggestions.Single().Code == "MRP-ADET", "geçmişi olmayan ürün diğer ürünlerin önerisini engellemez");
        var skipped = JsonSerializer.SerializeToElement(partial).TryGetProperty("Skipped", out var rows) ? rows.EnumerateArray().ToList()
            : [];
        Check(skipped.Count == 1 && skipped[0].GetProperty("Code").GetString() == "MRP-YENI" && skipped[0].GetProperty("Reason")
            .GetString()!.Contains("satış geçmişi"),
            "hesaplanamayan ürün nedeni ile bildirilir");
        await Rejects(422, "hiçbir ürün hesaplanamıyorsa hata döner", () => Service(new FakeForecast(1m, fresh))
            .Suggest(new([new(fresh, 10, 0)]), default), "satış geçmişi");
    }

    private static async Task HttpErrors(string connection, string environment)
    {
        using var rsa = RSA.Create(2048);
        var key = new RsaSecurityKey(rsa) { KeyId = "review" };
        var app = ErpApplication.Build(["--environment", environment, "--Jwt:Authority", "https://review.example", "--Jwt:Audience",
            "review",
            "--ConnectionStrings:ERP", connection], b =>
        {
            b.WebHost.UseUrls("http://127.0.0.1:0");
            b.Services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, o =>
            {
                o.Configuration = new OpenIdConnectConfiguration { Issuer = "https://review.example" };
                o.Configuration.SigningKeys.Add(key);
                o.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(o.Configuration);
            });
        });
        await app.StartAsync();
        try
        {
            using var http = new HttpClient
            {
                BaseAddress = new(app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single())
            };
            var claims = new[] { new Claim("sub", Guid.NewGuid().ToString()), new Claim("tenant_id", Guid.NewGuid().ToString()),
                new Claim("role", "Operator") };
            var token = new JwtSecurityToken("https://review.example", "review", claims, DateTime.UtcNow.AddMinutes(-1),
                DateTime.UtcNow.AddMinutes(5),
                new SigningCredentials(key, SecurityAlgorithms.RsaSha256));
            http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", new JwtSecurityTokenHandler()
                .WriteToken(token));

            async Task Problem(HttpResponseMessage response, int status, string expected, string label)
            {
                using (response)
                {
                    var body = await response.Content.ReadAsStringAsync();
                    var detail = body.StartsWith('{') && JsonDocument.Parse(body).RootElement.TryGetProperty("detail", out var d)
                        ? d.GetString() : null;
                    Check((int)response.StatusCode == status && detail?.Contains(expected) == true,
                        $"{environment}: {label} [{(int)response.StatusCode} {detail}]");
                }
            }
            StringContent Json(string text) => new(text, Encoding.UTF8, "application/json");
            await Problem(await http.PostAsync("/api/products", Json("{\"code\":")), 400, "biçimi", "bozuk JSON 400 döner");
            await Problem(await http.PostAsync("/api/products",
                Json("{\"code\":\"X\",\"name\":\"X\",\"unit\":\"ADET\",\"criticalStock\":\"çok\"}")), 400, "biçimi",
                "yanlış alan türü 400 döner");
            await Problem(await http.GetAsync("/api/products?page=abc"), 400, "biçimi", "sayı olmayan sayfa 400 döner");

            var card = new ProductWrite("TEKRAR", "Tekrar", "ADET", 0);
            (await http.PostAsJsonAsync("/api/products", card)).EnsureSuccessStatusCode();
            await Problem(await http.PostAsJsonAsync("/api/products", card), 409, "kod", "aynı ürün kodu nedenini açıklar");
            var account = await (await http.PostAsJsonAsync("/api/accounts",
                new AccountWrite("TEKRAR", "Tekrar"))).Content.ReadFromJsonAsync<AccountView>();
            await Problem(await http.PostAsJsonAsync("/api/accounts", new AccountWrite("TEKRAR", "Tekrar")), 409, "kod",
                "aynı cari kodu nedenini açıklar");
            var product = (await http.GetFromJsonAsync<PageResult<ProductView>>("/api/products"))!.Items.Single();
            PurchaseOrderWrite Order(string idempotency) =>
                new("SIP-TEKRAR", idempotency, account!.Id, StartOf(Today), [new(product.Id, 1, 1, 0)]);
            (await http.PostAsJsonAsync("/api/purchase-orders", Order("A"))).EnsureSuccessStatusCode();
            await Problem(await http.PostAsJsonAsync("/api/purchase-orders", Order("B")), 409, "numara",
                "aynı belge numarası nedenini açıklar");
        }
        finally { await app.StopAsync(); await app.DisposeAsync(); }
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider { public override DateTimeOffset GetUtcNow() => now; }

    /// <summary>Her gün aynı miktarı öngörür; listelenen ürünler için gerçek istemci gibi "geçmiş yok" hatası verir.</summary>
    private sealed class FakeForecast(decimal daily, params Guid[] withoutHistory) : IForecastClient
    {
        public Task<ForecastResponse> Get(Guid tenantId, Guid productId, DateOnly planningDate, CancellationToken ct)
        {
            if (withoutHistory.Contains(productId))
                throw new BusinessException(422, "Ürün için yeterli veya geçerli satış geçmişi yok.");
            var metric = new ForecastMetrics { Mae = 1, Rmse = 1, MapePercent = 1 };
            return Task.FromResult(new ForecastResponse
            {
                SchemaVersion = 1,
                TenantId = tenantId,
                ProductId = productId,
                HorizonDays = 30,
                TrainedThrough = planningDate.AddDays(-1),
                SelectedModel = "xgboost",
                TotalPredictedQuantity = daily * 30,
                TestMetrics = new() { Xgboost = metric, SeasonalNaive = metric },
                DailyForecast = Enumerable.Range(0, 30).Select(i => new ForecastDay { Date = planningDate.AddDays(i), Quantity = daily })
                    .ToList()
            });
        }
    }
}
