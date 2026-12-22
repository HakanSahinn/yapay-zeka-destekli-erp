using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ERP.Business;

public sealed record ForecastSettings(Uri BaseUrl, IReadOnlyDictionary<Guid, string> TenantKeys, TimeSpan Timeout);

/// <summary>Talep tahmini kaynağı; testlerde sahtesiyle değiştirilebilir.</summary>
public interface IForecastClient
{
    Task<ForecastResponse> Get(Guid tenantId, Guid productId, DateOnly planningDate, CancellationToken ct);
}

/// <summary>Python tahmin servisini çağırır. Yanıtı doğrular; hata durumunda sıfır talep varsaymaz, hatayı bildirir.</summary>
public sealed class ForecastClient(HttpClient http, ForecastSettings settings) : IForecastClient
{
    public async Task<ForecastResponse> Get(Guid tenantId, Guid productId, DateOnly planningDate, CancellationToken ct)
    {
        if (!settings.TenantKeys.TryGetValue(tenantId, out var key) || string.IsNullOrWhiteSpace(key))
            throw new BusinessException(503, "Bu firma için tahmin servisi yapılandırılmamış.");
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(settings.Timeout);
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(settings.BaseUrl, $"v1/forecast/{productId:D}"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        request.Headers.Add("X-Tenant-Id", tenantId.ToString("D"));
        try
        {
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, deadline.Token);
            if (response.StatusCode == HttpStatusCode.UnprocessableEntity)
                throw new BusinessException(422, "Ürün için yeterli veya geçerli satış geçmişi yok.");
            if (response.StatusCode is HttpStatusCode.ServiceUnavailable or HttpStatusCode.TooManyRequests)
                throw new BusinessException(503, "Tahmin servisi şu anda kullanılamıyor; tekrar deneyin.");
            if (!response.IsSuccessStatusCode)
                throw new BusinessException(502, "Tahmin servisi isteği tamamlayamadı.");
            await using var stream = await response.Content.ReadAsStreamAsync(deadline.Token);
            using var buffer = new MemoryStream();
            var chunk = new byte[8192];
            int count;
            while ((count = await stream.ReadAsync(chunk, deadline.Token)) > 0)
            {
                if (buffer.Length + count > 65536)
                    throw InvalidResponse();
                buffer.Write(chunk, 0, count);
            }
            var result = JsonSerializer.Deserialize<ForecastResponse>(buffer.ToArray()) ?? throw InvalidResponse();
            Validate(result, tenantId, productId, planningDate);
            return result;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new BusinessException(503, "Tahmin servisi zaman sınırını aştı.");
        }
        catch (HttpRequestException)
        {
            throw new BusinessException(503, "Tahmin servisine ulaşılamadı.");
        }
        catch (JsonException) { throw InvalidResponse(); }
        catch (IOException) { throw new BusinessException(503, "Tahmin servisi bağlantısı kesildi."); }
    }

    private static BusinessException InvalidResponse() => new(502, "Tahmin servisinden geçersiz veya eski veri alındı.");
    private static void Validate(ForecastResponse r, Guid tenant, Guid product, DateOnly date)
    {
        if (r.SchemaVersion != 1 || r.TenantId != tenant || r.ProductId != product ||
            r.HorizonDays != 30 || r.TrainedThrough != date.AddDays(-1) || r.TotalPredictedQuantity < 0
                || r.TotalPredictedQuantity > 30_000_000_000_000m ||
            r.SelectedModel is not ("xgboost" or "seasonal_naive") || r.DailyForecast is not { Count: 30 } ||
            r.TestMetrics?.Xgboost is null || r.TestMetrics.SeasonalNaive is null)
            throw InvalidResponse();
        foreach (var m in new[] { r.TestMetrics.Xgboost, r.TestMetrics.SeasonalNaive })
            if (!double.IsFinite(m.Mae) || !double.IsFinite(m.Rmse) || m.Mae < 0 || m.Rmse < 0 ||
                m.MapePercent is { } mape && (!double.IsFinite(mape) || mape < 0))
                throw InvalidResponse();
        for (var i = 0; i < 30; i++)
            if (r.DailyForecast[i] is not { } day || day.Date != date.AddDays(i) || day.Quantity < 0 || day.Quantity > 1_000_000_000_000m)
                throw InvalidResponse();
        if (Math.Abs(r.DailyForecast.Sum(x => x.Quantity) - r.TotalPredictedQuantity) > .001m)
            throw InvalidResponse();
    }
}

public sealed record ForecastResponse
{
    [JsonPropertyName("schema_version")] public required int SchemaVersion { get; init; }
    [JsonPropertyName("tenant_id")] public required Guid TenantId { get; init; }
    [JsonPropertyName("product_id")] public required Guid ProductId { get; init; }
    [JsonPropertyName("horizon_days")] public required int HorizonDays { get; init; }
    [JsonPropertyName("trained_through")] public required DateOnly TrainedThrough { get; init; }
    [JsonPropertyName("selected_model")] public required string SelectedModel { get; init; }
    [JsonPropertyName("total_predicted_quantity")] public required decimal TotalPredictedQuantity { get; init; }
    [JsonPropertyName("daily_forecast")] public required List<ForecastDay> DailyForecast { get; init; }
    [JsonPropertyName("test_metrics")] public required ForecastCandidates TestMetrics { get; init; }
}
public sealed record ForecastDay
{
    [JsonPropertyName("date")] public required DateOnly Date { get; init; }
    [JsonPropertyName("quantity")] public required decimal Quantity { get; init; }
}
public sealed record ForecastCandidates
{
    [JsonPropertyName("xgboost")] public required ForecastMetrics Xgboost { get; init; }
    [JsonPropertyName("seasonal_naive")] public required ForecastMetrics SeasonalNaive { get; init; }
}
public sealed record ForecastMetrics
{
    [JsonPropertyName("mae")] public required double Mae { get; init; }
    [JsonPropertyName("rmse")] public required double Rmse { get; init; }
    [JsonPropertyName("mape_percent")] public double? MapePercent { get; init; }
}
