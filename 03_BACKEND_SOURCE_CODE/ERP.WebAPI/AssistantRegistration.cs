using System.Net.Http.Json;
using System.Text.Json;
using ERP.Business;

namespace ERP.WebAPI;

public sealed record AssistantAvailability(bool Enabled);
public sealed record AssistantQuestion(string Question);
public sealed record AssistantAnswer(string Answer, string Model);

/// <summary>İsteğe bağlı yerel sohbet yardımcısının uç noktaları.</summary>
public static class AssistantRegistration
{
    public static void AddAssistant(this WebApplicationBuilder builder)
    {
        builder.Services.AddHttpClient<LocalAssistant>(client =>
        {
            client.BaseAddress = new Uri("http://127.0.0.1:11434/");
            client.Timeout = TimeSpan.FromSeconds(42);
            client.MaxResponseContentBufferSize = 256 * 1024;
        }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false });
    }

    public static void MapAssistant(this WebApplication app)
    {
        var reader = app.MapGroup("/api/assistant").RequireAuthorization("Read");
        reader.MapGet("/status", (LocalAssistant assistant) => new AssistantAvailability(assistant.Enabled));
        reader.MapPost("/chat", (AssistantQuestion input, LocalAssistant assistant, QueryService query, CancellationToken ct) =>
            assistant.Ask(input, query, ct));
    }
}

/// <summary>Aynı bilgisayardaki Ollama modeline yalnızca özet sayıları gönderir. Model ayarlanmamışsa kapalıdır.</summary>
public sealed class LocalAssistant(HttpClient client, IConfiguration configuration)
{
    private static readonly SemaphoreSlim Capacity = new(1, 1);
    private string? Model => configuration["Assistant:LocalModel"]?.Trim();
    public bool Enabled => Model is { Length: > 0 and <= 120 } name &&
        !name.Contains("cloud", StringComparison.OrdinalIgnoreCase) &&
        name.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.' or ':' or '/');

    public async Task<AssistantAnswer> Ask(AssistantQuestion input, QueryService query, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input.Question) || input.Question.Trim().Length > 1000)
            throw new BusinessException(400, "Sorunuz 1–1000 karakter arasında olmalıdır.");
        if (!Enabled)
            throw new BusinessException(503, "Yerel sohbet modeli yapılandırılmamış.");
        if (!await Capacity.WaitAsync(0, ct))
            throw new BusinessException(429, "Model başka bir yanıt üretiyor. Biraz sonra tekrar deneyin.");

        try
        {
            var data = await query.Dashboard(new DashboardQuery(PageSize: 1), ct);
            var facts = JsonSerializer.Serialize(new
            {
                AylikOnayliSatis = data.MonthlyRevenue,
                AktifSiparis = data.ActiveOrders,
                TamamlananSiparis = data.OrderCounts.Completed,
                BekleyenSiparis = data.OrderCounts.Pending,
                GecikmisSiparis = data.OrderCounts.Critical,
                IptalEdilenSiparis = data.OrderCounts.Cancelled,
                KritikUrun = data.CriticalStock
            });
            var inputBody = new
            {
                model = Model,
                stream = false,
                options = new { num_predict = 350, temperature = 0.2 },
                messages = new[]
                {
                    new { role = "system",
                        content = "Türkçe ERP operasyon yardımcısısın. Yalnızca verilen özet sayıları kullan. Kısa yanıt ver. Sipariş veya finans işlemi yapamazsın. Verilmeyen tahmin, tutar, müşteri bilgisi veya tasarruf uydurma. Özet: " + facts },
                    new { role = "user", content = input.Question.Trim() }
                }
            };
            using var response = await client.PostAsJsonAsync("api/chat", inputBody, ct);
            if (!response.IsSuccessStatusCode)
                throw new BusinessException(503, "Yerel sohbet modeli yanıt veremedi.");
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            if (!json.RootElement.TryGetProperty("message", out var message) || message.ValueKind != JsonValueKind.Object ||
                !message.TryGetProperty("content", out var content) || content.ValueKind != JsonValueKind.String ||
                string.IsNullOrWhiteSpace(content.GetString()))
                throw new BusinessException(502, "Yerel model geçerli bir yanıt döndürmedi.");
            var answer = content.GetString()!.Trim();
            return new(answer.Length > 4000 ? answer[..4000] : answer, Model!);
        }
        catch (Exception error) when (error is HttpRequestException or JsonException || error is OperationCanceledException
            && !ct.IsCancellationRequested)
        {
            throw new BusinessException(503, "Yerel sohbet modeline ulaşılamadı.");
        }
        finally { Capacity.Release(); }
    }
}
