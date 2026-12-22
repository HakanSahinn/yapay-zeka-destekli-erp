using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
internal static class Phase7Checks
{
    public static async Task Run(string connection)
    {
        int passed = 0;
        void Check(bool ok, string name)
        {
            if (!ok)
                throw new Exception("FAIL Phase7: " + name);
            passed++;
            Console.WriteLine("PASS Phase7: " + name);
        }
        using var rsa = RSA.Create(2048);
        var key = new RsaSecurityKey(rsa) { KeyId = "phase7" };
        var directory = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../06_FRONTEND/dist"));
        var app = ErpApplication.Build(new[] { "--Jwt:Authority", "https://phase7.example", "--Jwt:Audience", "phase7",
            "--ConnectionStrings:ERP", connection, "--Ui:Enabled", "true", "--Ui:Directory", directory }, b =>
        {
            b.WebHost.UseUrls("http://127.0.0.1:0");
            b.Services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, o =>
            {
                o.Configuration = new OpenIdConnectConfiguration { Issuer = "https://phase7.example" };
                o.Configuration.SigningKeys.Add(key);
                o.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(o.Configuration);
            });
        });
        await app.StartAsync();
        try
        {
            var url = app.Services.GetRequiredService<Microsoft.AspNetCore.Hosting.Server.IServer>().Features.Get<Microsoft.AspNetCore.Hosting.Server.Features.IServerAddressesFeature>()!.Addresses.Single();
            using var http = new HttpClient { BaseAddress = new Uri(url) };
            using var root = await http.GetAsync("/");
            var html = await root.Content.ReadAsStringAsync();
            Check(root.IsSuccessStatusCode && html.Contains("Rota ERP") && html.Contains("lang=\"tr\""), "React entry HTML served");
            Check(root.Headers.CacheControl?.NoStore == true, "entry HTML not cached");
            var csp = root.Headers.GetValues("Content-Security-Policy").Single();
            Check(csp.Contains("script-src 'self'") && csp.Contains("frame-ancestors 'none'") && !csp.Contains("unsafe-"),
                "CSP limits scripts and framing");
            Check(root.Headers.GetValues("X-Content-Type-Options").Single() == "nosniff" && root.Headers.GetValues("Referrer-Policy")
                .Single() == "no-referrer", "MIME and callback referrer protection");
            using var config = JsonDocument.Parse(await http.GetStringAsync("/ui/config"));
            Check(config.RootElement.GetProperty("clientId").GetString() == "erp-web" && config.RootElement.GetProperty("authority")
                .GetString() == "https://phase7.example" && config.RootElement.EnumerateObject().Count() == 2,
                "public configuration contains no secrets");
            string? Nonce(string page) =>
                Regex.Match(page, "<meta name=\"csp-nonce\" content=\"([A-Za-z0-9+/=]{22,})\"") is { Success: true } m ? m.Groups[1].Value
                : null;
            string WithoutNonce(string page) => Nonce(page) is { } value ? page.Replace(value, "") : page;
            var nonce = Nonce(html);
            Check(nonce != null && csp.Contains($"style-src 'self' 'nonce-{nonce}'"),
                "runtime styles of open dialogs are allowed by a nonce");
            using (var again = await http.GetAsync("/"))
            {
                var next = Nonce(await again.Content.ReadAsStringAsync());
                Check(next != null && next != nonce, "every page response has its own nonce");
            }
            using (var file = await http.GetAsync("/index.html"))
                Check((int)file.StatusCode == 404 || Nonce(await file.Content.ReadAsStringAsync()) != null,
                    "entry file is never served without a nonce");
            foreach (var path in new[] { "/products", "/auth/callback" })
                Check(WithoutNonce(await http.GetStringAsync(path)) == WithoutNonce(html), "SPA route served: " + path);
            foreach (var path in new[] { "/api/no-such-endpoint", "/assets/no-such-file.js", "/ui/no-such-endpoint" })
            {
                using var result = await http.GetAsync(path);
                Check((int)result.StatusCode == 404, "missing resource stays 404: " + path);
            }
            foreach (Match asset in Regex.Matches(html, "(?:src|href)=\"(/assets/[^\"]+)\""))
            {
                using var result = await http.GetAsync(asset.Groups[1].Value);
                Check(result.IsSuccessStatusCode, "built asset served: " + asset.Groups[1].Value);
            }
            using (var result = await http.GetAsync("/api/session"))
                Check((int)result.StatusCode == 401, "anonymous session forbidden");
            http.DefaultRequestHeaders.Add("Cookie", "ERP=fake; access_token=fake");
            using (var result = await http.GetAsync("/api/session"))
                Check((int)result.StatusCode == 401, "cookies do not authenticate Bearer API");
            var tenant = Guid.NewGuid().ToString();
            var subject = Guid.NewGuid().ToString();
            var jwt = new JwtSecurityToken("https://phase7.example", "phase7",
                new[] { new Claim("sub", subject), new Claim("tenant_id", tenant), new Claim("preferred_username", "viewer-check"),
                new Claim("role", "Viewer") }, DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow.AddMinutes(5),
                new SigningCredentials(key, SecurityAlgorithms.RsaSha256));
            http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", new JwtSecurityTokenHandler()
                .WriteToken(jwt));
            using var session = JsonDocument.Parse(await http.GetStringAsync("/api/session"));
            Check(session.RootElement.GetProperty("subject").GetString() == subject && session.RootElement.GetProperty("tenantId")
                .GetString() == tenant && session.RootElement.GetProperty("name").GetString() == "viewer-check"
                && session.RootElement.GetProperty("roles")[0].GetString() == "Viewer", "session derived from verified claims");
        }
        finally { await app.StopAsync(); await app.DisposeAsync(); }
        Console.WriteLine($"SUCCESS: {passed} Phase7 hosting/session HTTP checks");
    }
}
