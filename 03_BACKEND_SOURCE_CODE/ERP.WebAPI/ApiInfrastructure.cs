using System.Security.Claims;
using ERP.Business;
using ERP.DataAccess;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
namespace ERP.WebAPI;

/// <summary>Firma ve kullanıcı kimliğini yalnızca doğrulanmış JWT içinden okur; istek gövdesine güvenmez.</summary>
public sealed class CurrentTenant(IHttpContextAccessor accessor) : ICurrentTenant
{
    public Guid TenantId => Guid.TryParse(accessor.HttpContext?.User.FindFirstValue("tenant_id"), out var id) && id != Guid.Empty ? id
        : throw new UnauthorizedAccessException();
    public string? Username => accessor.HttpContext?.User.FindFirstValue("preferred_username");
    public Guid? UserId => Guid.TryParse(accessor.HttpContext?.User.FindFirstValue("sub"), out var id) ? id : null;
}

/// <summary>Bütün hataları tek biçimde (ProblemDetails) ve Türkçe açıklamayla döndürür; beklenmeyen hatanın ayrıntısını sızdırmaz.</summary>
public sealed class ErrorMiddleware(RequestDelegate next, ILogger<ErrorMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (Exception ex) when (!context.Response.HasStarted)
        {
            if (ex is OperationCanceledException && context.RequestAborted.IsCancellationRequested)
                return;
            var status = ex switch
            {
                ValidationException => 400,
                BusinessException b => b.Status,
                BadHttpRequestException b => b.StatusCode,
                DbUpdateConcurrencyException => 409,
                SqlException { Number: 1205 or 1222 } => 409,
                DbUpdateException { InnerException: SqlException { Number: 2601 or 2627 or 1205 or 1222 } } => 409,
                UnauthorizedAccessException => 401,
                OverflowException => 400,
                _ => 500
            };
            if (status == 500)
                logger.LogError(ex, "Request failed {TraceId}", context.TraceIdentifier);
            var detail = ex switch
            {
                ValidationException v => string.Join("; ", v.Errors.Select(x => x.ErrorMessage)),
                BusinessException => ex.Message,
                DbUpdateConcurrencyException => "Kayıt değişti; güncel veriyi alıp tekrar deneyin.",
                BadHttpRequestException => "Gönderilen verinin biçimi geçersiz; alanları kontrol edin.",
                DbUpdateException { InnerException: SqlException { Number: 2601 or 2627 } duplicate } => DuplicateDetail(duplicate.Message),
                SqlException { Number: 1205 or 1222 } or DbUpdateException { InnerException: SqlException { Number: 1205 or 1222 } } =>
                    "Kayıt şu anda başka bir işlemde; tekrar deneyin.",
                _ => null
            };
            var traceId = System.Diagnostics.Activity.Current?.TraceId.ToString() ?? context.TraceIdentifier;
            await Results.Problem(statusCode: status, title: status == 500 ? "İşlem tamamlanamadı." : "İstek reddedildi.", detail: detail,
                extensions: new Dictionary<string, object?> { { "traceId", traceId } }).ExecuteAsync(context);
        }
    }

    /// <summary>SQL Server iletisindeki indeks adından, kullanıcının hangi alanı düzeltmesi gerektiğini çıkarır.</summary>
    private static string DuplicateDetail(string message) =>
     message.Contains("_IdempotencyKey'") ? "Bu işlem anahtarı daha önce kullanıldı; sayfayı yenileyip tekrar deneyin." :
     message.Contains("_Code'") ? "Bu kod başka bir kartta kullanılıyor (arşivdekiler dahil)." :
     message.Contains("_Number'") ? "Bu belge numarası daha önce kullanıldı." : "Aynı kayıt zaten var.";
}
