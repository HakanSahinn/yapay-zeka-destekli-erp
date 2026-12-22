using System.Text.Json;
namespace ERP.WebAPI;

/// <summary>OpenAPI sözleşmesini, ApiDocs:Enabled açıkken sunar.</summary>
public static class ApiDocsRegistration
{
    public static void UseErpApiDocs(this WebApplication app)
    {
        if (!app.Configuration.GetValue<bool>("ApiDocs:Enabled"))
            return;
        using var stream = typeof(ApiDocsRegistration).Assembly.GetManifestResourceStream("ERP.WebAPI.OpenApi.v1.json")
            ?? throw new InvalidOperationException("Embedded ERP OpenAPI contract is missing.");
        using var reader = new StreamReader(stream);
        var document = reader.ReadToEnd();
        using var parsed = JsonDocument.Parse(document);
        app.MapGet("/openapi/v1.json", (HttpContext context) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            context.Response.Headers["X-Content-Type-Options"] = "nosniff";
            return Results.Text(document, "application/json; charset=utf-8");
        }).AllowAnonymous();
    }
}
