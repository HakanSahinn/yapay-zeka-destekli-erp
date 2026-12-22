using System.Security.Cryptography;
using Microsoft.Extensions.FileProviders;
namespace ERP.WebAPI;

/// <summary>React arayüzünü API ile aynı adresten, içerik güvenlik politikasıyla sunar.</summary>
public static class UiRegistration
{
    private const string NonceKey = "csp-nonce";
    public static void UseErpUi(this WebApplication app)
    {
        if (!app.Configuration.GetValue<bool>("Ui:Enabled"))
            return;
        var authority = app.Configuration["Jwt:Authority"]!;
        var files = Path.GetFullPath(app.Configuration["Ui:Directory"] ?? Path.Combine(app.Environment.ContentRootPath, "wwwroot"));
        if (!File.Exists(Path.Combine(files, "index.html")))
            throw new InvalidOperationException("Build 06_FRONTEND and configure Ui__Directory before enabling the UI.");
        app.Use(async (context, next) =>
        {
            // Açılır pencereler çalışırken <style> ekler; yalnızca bu yanıtın tek kullanımlık anahtarını taşıyanlara izin verilir.
            var nonce = Convert.ToBase64String(RandomNumberGenerator.GetBytes(16));
            context.Items[NonceKey] = nonce;
            if (context.Request.Path == "/index.html")
            {
                context.Response.Redirect("/");
                return;
            }
            context.Response.Headers["X-Content-Type-Options"] = "nosniff";
            context.Response.Headers["Referrer-Policy"] = "no-referrer";
            context.Response.Headers["Content-Security-Policy"] = $"default-src 'self'; script-src 'self'; style-src 'self' 'nonce-{nonce}'; img-src 'self' data:; font-src 'self'; connect-src 'self' {new Uri(authority).GetLeftPart(UriPartial.Authority)}; object-src 'none'; base-uri 'self'; frame-ancestors 'none'; form-action 'self'";
            if (context.Request.Path.StartsWithSegments("/api") || context.Request.Path.StartsWithSegments("/ui")
                || context.Request.Path == "/" || context.Request.Path.StartsWithSegments("/auth"))
                context.Response.Headers.CacheControl = "no-store";
            await next();
        });
        var provider = new PhysicalFileProvider(files);
        app.Lifetime.ApplicationStopped.Register(provider.Dispose);
        app.UseStaticFiles(new StaticFileOptions { FileProvider = provider });
        app.MapGet("/ui/config", () => Results.Ok(new { authority, clientId = "erp-web" }));
        app.MapFallback(async context =>
        {
            if (context.Request.Path.StartsWithSegments("/api") || context.Request.Path.StartsWithSegments("/ui")
                || context.Request.Path.StartsWithSegments("/health") || Path.HasExtension(context.Request.Path))
            {
                context.Response.StatusCode = 404;
                return;
            }
            context.Response.Headers.CacheControl = "no-store";
            context.Response.ContentType = "text/html; charset=utf-8";
            var page = await File.ReadAllTextAsync(Path.Combine(files, "index.html"), context.RequestAborted);
            await context.Response.WriteAsync(page.Replace("<head>",
                $"<head><meta name=\"csp-nonce\" content=\"{context.Items[NonceKey]}\">"), context.RequestAborted);
        });
    }
}
