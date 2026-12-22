using ERP.DataAccess;
using ERP.Entities;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace ERP.Business;

public sealed record DailyQuantity(DateOnly Date, decimal Quantity);
public sealed record MrpInput(Guid ProductId, int LeadTimeDays, decimal ConfirmedIncomingQuantity);
public sealed record MrpRequest(List<MrpInput> Items);
public sealed record MrpSuggestion(Guid ProductId, string Code, int LeadTimeDays, decimal CurrentStock,
    decimal SafetyStock, decimal ConfirmedIncomingQuantity, decimal PredictedDemand, decimal SuggestedPurchaseQuantity,
    string SelectedModel, double SelectedModelTestMae, double BaselineTestMae, bool ModelUnderperformsBaseline,
    byte[] StockRowVersion)
{
    public decimal? OverdueIncomingQuantity { get; init; }
    public double SelectedModelTestRmse { get; init; }
    public double BaselineTestRmse { get; init; }
    public double? SelectedModelTestMapePercent { get; init; }
    public double? BaselineTestMapePercent { get; init; }
    /// <summary>Dünde biten 60 günün onaylı satışları ve önümüzdeki 30 günün tahmini.</summary>
    public List<DailyQuantity> RecentSales { get; init; } = [];
    public List<DailyQuantity> DailyForecast { get; init; } = [];
}

/// <summary>Satış geçmişi yetersiz olduğu için önerisi hesaplanamayan ürün; sessizce sıfır talep varsayılmaz.</summary>
public sealed record MrpSkipped(Guid ProductId, string Code, string Reason);
public sealed record MrpResult(DateTimeOffset GeneratedAt, DateOnly PlanningDate, string IncomingQuantitySource,
    List<MrpSuggestion> Suggestions, List<MrpSkipped> Skipped);

public sealed class MrpValidator : AbstractValidator<MrpRequest>
{
    public MrpValidator()
    {
        RuleFor(x => x.Items).NotNull().NotEmpty().Must(x => x is { Count: <= 10 })
            .Must(x => x is null || x.All(y => y is not null) && x.Select(y => y.ProductId).Distinct().Count() == x.Count);
        RuleForEach(x => x.Items).NotNull().ChildRules(item =>
        {
            item.RuleFor(x => x.ProductId).NotEmpty();
            item.RuleFor(x => x.LeadTimeDays).InclusiveBetween(1, 30);
            item.RuleFor(x => x.ConfirmedIncomingQuantity).InclusiveBetween(0, 1_000_000_000_000m).PrecisionScale(18, 4, true);
        });
    }
}

/// <summary>İkmal önerisi: tahmini talep + emniyet stoğu − mevcut stok − beklenen giriş. Yalnızca okur, sipariş oluşturmaz.</summary>
public sealed class MrpService(ErpDbContext db, ICurrentTenant tenant, IForecastClient forecast, TimeProvider clock)
{
    private const int HistoryDays = 60;

    public async Task<MrpResult> Suggest(MrpRequest request, CancellationToken ct)
    {
        await new MrpValidator().ValidateAndThrowAsync(request, ct);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(TimeSpan.FromSeconds(60));
        var date = BusinessCalendar.Today(clock);
        var ids = request.Items.Select(x => x.ProductId).ToArray();
        try
        {
            var products = await db.Products.AsNoTracking().Where(x => ids.Contains(x.Id)).ToDictionaryAsync(x => x.Id, deadline.Token);
            if (products.Count != ids.Length)
                throw new BusinessException(404, "Planlanacak ürün bulunamadı.");
            var history = await RecentSales(ids, date, deadline.Token);
            var suggestions = new List<MrpSuggestion>();
            var skipped = new List<MrpSkipped>();
            foreach (var input in request.Items)
            {
                var product = products[input.ProductId];
                ForecastResponse prediction;
                try
                {
                    prediction = await forecast.Get(tenant.TenantId, product.Id, date, deadline.Token);
                }
                catch (BusinessException e) when (e.Status == 422)
                {
                    skipped.Add(new(product.Id, product.Code, e.Message));
                    continue;
                }
                decimal demand = prediction.DailyForecast.Take(input.LeadTimeDays).Sum(x => x.Quantity);
                decimal shortage = Math.Max(0, demand + product.CriticalStock - product.CurrentStock - input.ConfirmedIncomingQuantity);
                decimal quantity = ProductRules.RoundUpToOrder(shortage, product.Unit);
                var baseline = prediction.TestMetrics.SeasonalNaive;
                var chosen = prediction.SelectedModel == "xgboost" ? prediction.TestMetrics.Xgboost : baseline;
                suggestions.Add(new(product.Id, product.Code, input.LeadTimeDays, product.CurrentStock,
                    product.CriticalStock, input.ConfirmedIncomingQuantity, demand, quantity, prediction.SelectedModel,
                    chosen.Mae, baseline.Mae, chosen.Mae > baseline.Mae, product.RowVersion)
                {
                    SelectedModelTestRmse = chosen.Rmse,
                    BaselineTestRmse = baseline.Rmse,
                    SelectedModelTestMapePercent = chosen.MapePercent,
                    BaselineTestMapePercent = baseline.MapePercent,
                    RecentSales = Enumerable.Range(-HistoryDays, HistoryDays).Select(i => date.AddDays(i))
                        .Select(day => new DailyQuantity(day, history.GetValueOrDefault((product.Id, day)))).ToList(),
                    DailyForecast = prediction.DailyForecast.Select(x => new DailyQuantity(x.Date, x.Quantity)).ToList()
                });
            }

            if (suggestions.Count == 0)
                throw new BusinessException(422, skipped[0].Reason);
            var versions = await db.Products.AsNoTracking().Where(x => ids.Contains(x.Id)).Select(x => new { x.Id, x.RowVersion })
                .ToListAsync(deadline.Token);
            if (versions.Count != products.Count || versions.Any(x => !x.RowVersion.SequenceEqual(products[x.Id].RowVersion)))
                throw new BusinessException(409, "Stok bilgisi hesaplama sırasında değişti; tekrar hesaplayın.");
            if (BusinessCalendar.Today(clock) != date)
                throw new BusinessException(409, "Planlama günü değişti; tekrar hesaplayın.");
            return new(clock.GetUtcNow(), date, "planner_input", suggestions, skipped);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new BusinessException(503, "Planlama zaman sınırını aştı; tekrar deneyin.");
        }
    }

    /// <summary>Tahminin yanında gösterilen onaylı satışlar; hesaba katılmaz, model kendi geçmişini kullanır.</summary>
    private async Task<Dictionary<(Guid, DateOnly), decimal>> RecentSales(Guid[] ids, DateOnly today, CancellationToken ct)
    {
        var from = BusinessCalendar.StartOf(today.AddDays(-HistoryDays));
        var to = BusinessCalendar.StartOf(today);
        var lines = await db.InvoiceItems.Where(x => ids.Contains(x.ProductId) && x.Invoice.Type == InvoiceType.Sale
                && x.Invoice.Status == InvoiceStatus.Posted && x.Invoice.InvoiceDate >= from && x.Invoice.InvoiceDate < to)
            .Select(x => new { x.ProductId, x.Invoice.InvoiceDate, x.Quantity }).ToListAsync(ct);
        return lines.GroupBy(x => (x.ProductId, BusinessCalendar.Day(x.InvoiceDate))).ToDictionary(x => x.Key, x => x.Sum(l => l.Quantity));
    }
}
