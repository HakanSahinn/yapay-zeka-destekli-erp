using ERP.Business;
using ERP.DataAccess;
using ERP.WebAPI;
using FluentValidation;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

ErpApplication.Build(args).Run();
/// <summary>Uygulamanın kurulumu: servisler, kimlik doğrulama, roller ve uç noktalar.</summary>
public static class ErpApplication
{
    public static WebApplication Build(string[] args, Action<WebApplicationBuilder>? customize = null)
    {
        var builder = WebApplication.CreateBuilder(args);
        builder.AddOperations();
        var authority = builder.Configuration["Jwt:Authority"];
        var audience = builder.Configuration["Jwt:Audience"];
        if (!Uri.TryCreate(authority, UriKind.Absolute, out var uri) || uri.Scheme != "https" || string.IsNullOrWhiteSpace(audience))
            throw new InvalidOperationException("Jwt__Authority (HTTPS) and Jwt__Audience must be configured.");
        var connection = builder.Configuration.GetConnectionString("ERP")
            ?? throw new InvalidOperationException("ConnectionStrings__ERP must be configured.");
        // Bozuk istekler her ortamda ErrorMiddleware'e düşsün ve aynı 400 yanıtını alsın.
        builder.Services.Configure<RouteHandlerOptions>(o => o.ThrowOnBadRequest = true);
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<ICurrentTenant, CurrentTenant>();
        builder.Services.AddDbContext<ErpDbContext>(o => o.UseSqlServer(connection));
        builder.Services.AddScoped<QueryService>();
        builder.Services.AddScoped<MasterService>();
        builder.Services.AddScoped<InvoiceService>();
        builder.Services.AddScoped<CashTransactionService>();
        builder.Services.AddScoped<ProcurementService>();
        builder.Services.AddScoped<OrderPlanningService>();
        builder.Services.AddScoped<FinancialControlService>();
        builder.Services.AddMrp(builder.Configuration);
        builder.AddAssistant();
        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
        {
            o.Authority = authority;
            o.Audience = audience;
            o.RequireHttpsMetadata = true;
            o.MapInboundClaims = false;
            o.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                RequireSignedTokens = true,
                ClockSkew = TimeSpan.FromSeconds(30),
                NameClaimType = "sub",
                RoleClaimType = "role"
            };
        });
        builder.Services.AddAuthorization(o =>
        {
            o.AddPolicy("Admin", p => p.RequireAuthenticatedUser().RequireRole("Admin")
                .RequireAssertion(c => Guid.TryParse(c.User.FindFirst("tenant_id")?.Value, out var id) && id != Guid.Empty
                && Guid.TryParse(c.User.FindFirst("sub")?.Value, out var uid) && uid != Guid.Empty));
            o.AddPolicy("Read", p => p.RequireAuthenticatedUser().RequireRole("Admin", "Operator", "Viewer")
                .RequireAssertion(c => Guid.TryParse(c.User.FindFirst("tenant_id")?.Value, out var id) && id != Guid.Empty
                && Guid.TryParse(c.User.FindFirst("sub")?.Value, out var uid) && uid != Guid.Empty));
            o.AddPolicy("Write", p => p.RequireAuthenticatedUser().RequireRole("Admin", "Operator")
                .RequireAssertion(c => Guid.TryParse(c.User.FindFirst("tenant_id")?.Value, out var id) && id != Guid.Empty
                && Guid.TryParse(c.User.FindFirst("sub")?.Value, out var uid) && uid != Guid.Empty));
        });
        customize?.Invoke(builder);
        var app = builder.Build();
        app.UseMiddleware<RequestObservationMiddleware>();
        app.UseMiddleware<ErrorMiddleware>();
        app.UseHttpsRedirection();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseMiddleware<AuditReasonMiddleware>();
        app.UseErpApiDocs();
        app.UseErpUi();
        app.MapAssistant();
        app.MapGet("/health/live", () => Results.Ok(new { status = "alive" }));
        var read = app.MapGroup("/api").RequireAuthorization("Read");
        read.MapGet("/session", (System.Security.Claims.ClaimsPrincipal user) =>
            new
            {
                subject = user.FindFirst("sub")!.Value,
                name = user.FindFirst("preferred_username")?.Value
            ?? user.FindFirst("sub")!.Value,
                tenantId = user.FindFirst("tenant_id")!.Value,
                roles = user.FindAll("role")
            .Select(x => x.Value).Distinct().ToArray()
            });
        read.MapGet("/products", ([AsParameters] ProductQuery q, QueryService s, CancellationToken ct) => s.Products(q, ct));
        read.MapGet("/accounts", ([AsParameters] AccountQuery q, QueryService s, CancellationToken ct) => s.Accounts(q, ct));
        read.MapGet("/invoices", ([AsParameters] InvoiceQuery q, QueryService s, CancellationToken ct) => s.Invoices(q, ct));
        read.MapGet("/products/{id:guid}/movements", (Guid id, [AsParameters] StatementQuery q, QueryService s, CancellationToken ct) =>
            s.Stock(id, q, ct));
        read.MapGet("/accounts/{id:guid}/statement", (Guid id, [AsParameters] StatementQuery q, QueryService s, CancellationToken ct) =>
            s.Account(id, q, ct));
        read.MapGet("/overview", (QueryService s, CancellationToken ct) => s.Overview(ct));
        read.MapGet("/products/{id:guid}", (Guid id, MasterService s, CancellationToken ct) => s.Product(id, ct));
        read.MapGet("/accounts/{id:guid}", (Guid id, MasterService s, CancellationToken ct) => s.Account(id, ct));
        read.MapGet("/invoices/{id:guid}", (Guid id, InvoiceService s, CancellationToken ct) => s.Get(id, ct));
        var write = app.MapGroup("/api").RequireAuthorization("Write");
        read.MapGet("/cash-transactions", ([AsParameters] CashTransactionQuery q, CashTransactionService s, CancellationToken ct) =>
            s.List(q, ct));
        read.MapGet("/cash-transactions/{id:guid}", (Guid id, CashTransactionService s, CancellationToken ct) => s.Get(id, ct));
        read.MapGet("/v2/accounts/{id:guid}/statement", (Guid id, [AsParameters] StatementQuery q, QueryService s, CancellationToken ct) =>
            s.AccountV2(id, q, ct));
        write.MapPost("/cash-transactions", (CashTransactionWrite r, CashTransactionService s, CancellationToken ct) => s.Create(r, ct));
        write.MapPut("/cash-transactions/{id:guid}", (Guid id, CashTransactionEdit r, CashTransactionService s, CancellationToken ct) =>
            r.Value is null ? throw new BusinessException(400, "Belge bilgileri zorunludur.") : s.Update(id, r.Value, r.RowVersion, ct));
        write.MapPost("/cash-transactions/{id:guid}/post", (Guid id, VersionWrite r, CashTransactionService s, CancellationToken ct) =>
            s.Post(id, r.RowVersion, ct));
        write.MapPost("/cash-transactions/{id:guid}/cancel", (Guid id, VersionWrite r, CashTransactionService s, CancellationToken ct) =>
            s.Cancel(id, r.RowVersion, ct));
        write.MapPost("/products",
            async (ProductWrite r, MasterService s, CancellationToken ct) =>
            {
                await new ProductValidator()
            .ValidateAndThrowAsync(r, ct);
                return Results.Ok(await s.Create(r, ct));
            });
        write.MapPost("/accounts",
            async (AccountWrite r, MasterService s, CancellationToken ct) =>
            {
                await new AccountValidator()
            .ValidateAndThrowAsync(r, ct);
                return Results.Ok(await s.Create(r, ct));
            });
        write.MapPut("/products/{id:guid}",
            async (Guid id, ProductEdit r, MasterService s, CancellationToken ct) =>
            {
                if (r.Value is null)
                    throw new BusinessException(400, "Ürün bilgileri zorunludur.");
                await new ProductValidator()
                .ValidateAndThrowAsync(r.Value, ct);
                await new VersionValidator()
                .ValidateAndThrowAsync(new(r.RowVersion), ct);
                return Results.Ok(await s.Update(id, r.Value, r.RowVersion, ct));
            });
        write.MapPut("/accounts/{id:guid}",
            async (Guid id, AccountEdit r, MasterService s, CancellationToken ct) =>
            {
                if (r.Value is null)
                    throw new BusinessException(400, "Cari bilgileri zorunludur.");
                await new AccountValidator()
                .ValidateAndThrowAsync(r.Value, ct);
                await new VersionValidator()
                .ValidateAndThrowAsync(new(r.RowVersion), ct);
                return Results.Ok(await s.Update(id, r.Value, r.RowVersion, ct));
            });
        write.MapDelete("/products/{id:guid}", (Guid id, string rowVersion, MasterService s, CancellationToken ct) =>
            s.DeleteProduct(id, Version(rowVersion), ct));
        write.MapDelete("/accounts/{id:guid}", (Guid id, string rowVersion, MasterService s, CancellationToken ct) =>
            s.DeleteAccount(id, Version(rowVersion), ct));
        read.MapGet("/stock-alerts", ([AsParameters] StockAlertQuery q, QueryService s, CancellationToken ct) => s.StockAlerts(q, ct));
        write.MapPut("/products/{id:guid}/archive", (Guid id, ArchiveWrite value, MasterService service, CancellationToken ct) =>
            service.ArchiveProduct(id, value, ct));
        write.MapPut("/accounts/{id:guid}/archive", (Guid id, ArchiveWrite value, MasterService service, CancellationToken ct) =>
            service.ArchiveAccount(id, value, ct));
        read.MapGet("/dashboard", ([AsParameters] DashboardQuery query, QueryService service, CancellationToken ct) =>
            service.Dashboard(query, ct));
        write.MapPost("/invoices",
            async (InvoiceWrite r, InvoiceService s, CancellationToken ct) =>
            {
                await new InvoiceValidator()
            .ValidateAndThrowAsync(r, ct);
                return Results.Ok(await s.Create(r, ct));
            });
        write.MapPut("/invoices/{id:guid}",
            async (Guid id, InvoiceEdit r, InvoiceService s, CancellationToken ct) =>
            {
                if (r.Value is null)
                    throw new BusinessException(400, "Fatura bilgileri zorunludur.");
                await new InvoiceValidator()
                .ValidateAndThrowAsync(r.Value, ct);
                await new VersionValidator()
                .ValidateAndThrowAsync(new(r.RowVersion), ct);
                return Results.Ok(await s.Update(id, r.Value, r.RowVersion, ct));
            });
        write.MapPost("/invoices/{id:guid}/post",
            async (Guid id, VersionWrite r, InvoiceService s, CancellationToken ct) =>
            {
                await new VersionValidator()
            .ValidateAndThrowAsync(r, ct);
                return Results.Ok(await s.Post(id, r.RowVersion, ct));
            });
        write.MapPost("/invoices/{id:guid}/cancel",
            async (Guid id, VersionWrite r, InvoiceService s, CancellationToken ct) =>
            {
                await new VersionValidator()
            .ValidateAndThrowAsync(r, ct);
                return Results.Ok(await s.Cancel(id, r.RowVersion, ct));
            });
        write.MapPost("/mrp/suggestions", async (MrpRequest request, MrpService service, CancellationToken ct) =>
            Results.Ok(await service.Suggest(request, ct)));
        app.MapProcurement();
        app.MapFinancialControls();
        app.MapOperations();
        return app;
    }

    /// <summary>DELETE gövde taşımadığı için kart sürümü sorgu parametresinde base64 olarak gelir.</summary>
    private static byte[] Version(string value)
    {
        var bytes = new byte[8];
        return Convert.TryFromBase64String(value, bytes, out var count) && count == 8 ? bytes
            : throw new BusinessException(400, "Kart sürümü geçersiz.");
    }
}
public sealed record ProductEdit(ProductWrite Value, byte[] RowVersion);
public sealed record AccountEdit(AccountWrite Value, byte[] RowVersion);
