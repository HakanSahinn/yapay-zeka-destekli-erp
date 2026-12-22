using ERP.Business;

namespace ERP.WebAPI;

/// <summary>Tahmin servisi bağlantısı ve ikmal uç noktaları. Güvensiz adres veya kısa anahtarla uygulama başlamaz.</summary>
public static class MrpRegistration
{
    public static IServiceCollection AddMrp(this IServiceCollection services, IConfiguration config)
    {
        var url = config["Ai:BaseUrl"];

        Uri uri = new("http://127.0.0.1:8000/");
        if (url is not null && (!Uri.TryCreate(url, UriKind.Absolute, out uri!) ||
            !(uri.Scheme == "https" || uri.Scheme == "http" && uri.IsLoopback) ||
            !string.IsNullOrEmpty(uri.UserInfo) || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment)
                || !uri.AbsolutePath.EndsWith('/')))
            throw new InvalidOperationException("Ai__BaseUrl must be HTTPS (or loopback HTTP), contain no credentials/query/fragment and end with '/'.");
        var keys = new Dictionary<Guid, string>();
        foreach (var child in config.GetSection("Ai:TenantKeys").GetChildren())
        {
            if (!Guid.TryParse(child.Key, out var tenant) || tenant == Guid.Empty || child.Value is not { Length: >= 32 } key
                || key.Any(char.IsWhiteSpace))
                throw new InvalidOperationException("Ai tenant keys must use nonzero GUIDs and secrets of at least 32 non-whitespace characters.");
            keys.Add(tenant, key);
        }
        if (keys.Values.Distinct().Count() != keys.Count)
            throw new InvalidOperationException("AI service secrets must be distinct per tenant.");
        services.AddSingleton(new ForecastSettings(uri, keys, TimeSpan.FromSeconds(30)));
        services.AddSingleton(TimeProvider.System);
        services.AddHttpClient<IForecastClient, ForecastClient>(client => client.Timeout = Timeout.InfiniteTimeSpan)
            .ConfigurePrimaryHttpMessageHandler(() =>
                new SocketsHttpHandler
                {
                    AllowAutoRedirect = false,
                    UseCookies = false,
                    PooledConnectionLifetime = TimeSpan.FromMinutes(5)
                });
        services.AddScoped<MrpService>();
        return services;
    }
}
