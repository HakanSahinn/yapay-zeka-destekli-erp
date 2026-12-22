using System.Diagnostics;
using System.Diagnostics.Metrics;
using ERP.Business;
using ERP.DataAccess;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using OpenTelemetry;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using OpenTelemetry.Metrics;
using OpenTelemetry.Exporter;
namespace ERP.WebAPI;

public sealed record ReadinessView(string Status, bool Database, bool Ai);

/// <summary>Bağımlılıkların hazır olup olmadığını denetler.</summary>
public interface IReadinessProbe { Task<ReadinessView> Check(CancellationToken ct); }

/// <summary>SQL Server ve tahmin servisini üç saniye içinde yoklar.</summary>
public sealed class ReadinessProbe(ErpDbContext db, IHttpClientFactory clients, ForecastSettings settings) : IReadinessProbe
{
    public async Task<ReadinessView> Check(CancellationToken ct)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(TimeSpan.FromSeconds(3));
        async Task<bool> Sql()
        {
            try
            {
                await db.Database.ExecuteSqlRawAsync("SELECT 1", deadline.Token);
                return true;
            }
            catch (Exception e) when (e is not OutOfMemoryException) { return false; }
        }
        async Task<bool> Ai()
        {
            try
            {
                using var r = await clients.CreateClient("readiness").GetAsync(new Uri(settings.BaseUrl, "health/ready"), deadline.Token);
                return r.IsSuccessStatusCode;
            }
            catch (Exception e) when (e is not OutOfMemoryException) { return false; }
        }
        var sql = Sql();
        var ai = Ai();
        await Task.WhenAll(sql, ai);
        return new(sql.Result && ai.Result ? "ready" : "unavailable", sql.Result, ai.Result);
    }
}

/// <summary>Günlük, ölçüm ve sağlık uç noktaları.</summary>
public static class OperationsRegistration
{
    public static readonly Meter Meter = new("RotaERP", "1.0");
    public static readonly Histogram<double> Latency = Meter.CreateHistogram<double>("erp.request.duration", "ms");
    public static readonly Counter<long> Requests = Meter.CreateCounter<long>("erp.requests");
    public static void AddOperations(this WebApplicationBuilder b)
    {
        b.Logging.AddJsonConsole(o => { o.IncludeScopes = true; o.UseUtcTimestamp = true; o.TimestampFormat = "O"; });
        b.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.Warning);
        b.Logging.AddFilter("Microsoft.EntityFrameworkCore.Database.Command", LogLevel.Warning);
        b.Services.AddHttpClient("readiness", c => c.Timeout = TimeSpan.FromSeconds(3))
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false });
        b.Services.AddScoped<IReadinessProbe, ReadinessProbe>();

        if (!b.Configuration.GetValue<bool>("Telemetry:Enabled"))
            return;
        var value = b.Configuration["Telemetry:Endpoint"];
        if (!Uri.TryCreate(value, UriKind.Absolute, out var endpoint) || endpoint.Scheme != "https"
            && !(endpoint.Scheme == "http" && endpoint.IsLoopback) || !string.IsNullOrEmpty(endpoint.UserInfo)
            || !string.IsNullOrEmpty(endpoint.Query) || !string.IsNullOrEmpty(endpoint.Fragment))
            throw new InvalidOperationException("Telemetry endpoint must be explicit HTTPS or loopback HTTP without credentials/query/fragment.");
        b.Services.AddOpenTelemetry().ConfigureResource(r => r.AddService("RotaERP.API"))
         .WithTracing(t => t.AddAspNetCoreInstrumentation(o =>
         {
             o.RecordException = false;
             o.Filter = c =>
             !c.Request.Path.StartsWithSegments("/v1/traces") && !c.Request.Path.StartsWithSegments("/v1/metrics");
         })
             .AddHttpClientInstrumentation(o => o.RecordException = false)
          .AddSqlClientInstrumentation(o => { o.RecordException = false; })
          .AddProcessor(new SafeTelemetryProcessor())
              .AddOtlpExporter(o =>
              {
                  o.Endpoint = new Uri(endpoint.AbsoluteUri.TrimEnd('/') + "/v1/traces");
                  o.Protocol = OtlpExportProtocol.HttpProtobuf;
              }))
         .WithMetrics(m => m.AddMeter("RotaERP").AddAspNetCoreInstrumentation().AddHttpClientInstrumentation()
             .AddOtlpExporter(o =>
             {
                 o.Endpoint = new Uri(endpoint.AbsoluteUri.TrimEnd('/') + "/v1/metrics");
                 o.Protocol = OtlpExportProtocol.HttpProtobuf;
             }));
    }

    public static void MapOperations(this WebApplication app) =>
        app.MapGet("/health/ready",
        async (IReadinessProbe p, CancellationToken ct) =>
        {
            var r = await p.Check(ct);
            return Results.Json(r, statusCode: r.Status == "ready" ? 200 : 503);
        });
}

/// <summary>İzleme kayıtlarında yalnızca izin verilen teknik alanları bırakır; kişisel veriyi temizler.</summary>
public sealed class SafeTelemetryProcessor : BaseProcessor<Activity>
{
    private static readonly HashSet<string> Allowed = ["http.request.method", "http.response.status_code", "http.route", "server.address",
        "server.port", "db.system", "db.system.name", "db.operation.name", "network.protocol.version", "error.type"];
    public override void OnEnd(Activity a)
    {
        foreach (var t in a.TagObjects.ToArray())
            if (!Allowed.Contains(t.Key))
                a.SetTag(t.Key, null);
        a.DisplayName = a.Kind == ActivityKind.Server ? a.GetTagItem("http.route")?.ToString() ?? "HTTP" : a.Source.Name;
    }
}

/// <summary>Her isteğin süresini ve durumunu, izleme numarasıyla birlikte kaydeder.</summary>
public sealed class RequestObservationMiddleware(RequestDelegate next, ILogger<RequestObservationMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext c)
    {
        var start = Stopwatch.GetTimestamp();
        var trace = Activity.Current?.TraceId.ToString() ?? c.TraceIdentifier;
        c.Response.OnStarting(() => { c.Response.Headers["X-Trace-Id"] = trace; return Task.CompletedTask; });
        try
        {
            await next(c);
        }
        finally
        {
            var route = (c.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText ?? "unmatched";
            var elapsed = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            var tags = new TagList { { "http.route", route }, { "http.request.method", c.Request.Method },
                { "http.response.status_code", c.Response.StatusCode } };
            OperationsRegistration.Requests.Add(1, tags);
            OperationsRegistration.Latency.Record(elapsed, tags);
            logger.LogInformation("HTTP {Method} {Route} {Status} {ElapsedMs}ms TraceId={TraceId}", c.Request.Method, route,
                c.Response.StatusCode, elapsed, trace);
        }
    }
}
