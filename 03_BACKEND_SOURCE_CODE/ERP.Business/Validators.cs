using FluentValidation;
namespace ERP.Business;

/// <summary>Belge tarihleri için ortak doğrulama kuralı.</summary>
public static class DateRules
{
    public static IRuleBuilderOptions<T, DateTimeOffset> PlausibleDate<T>(this IRuleBuilder<T, DateTimeOffset> rule) =>
     rule.Must(BusinessCalendar.IsPlausibleDocumentDate).WithMessage("Tarih 2000 yılından önce veya bugünden 5 yıldan ileri olamaz.");
}

public sealed class ProductValidator : AbstractValidator<ProductWrite>
{
    public ProductValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Unit).NotEmpty().MaximumLength(20);
        RuleFor(x => x.CriticalStock).InclusiveBetween(0, 99999999999999m).PrecisionScale(18, 4, true);
    }
}

public sealed class AccountValidator : AbstractValidator<AccountWrite>
{
    public AccountValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Type).IsInEnum().WithMessage("Cari türü geçersiz.");
        RuleFor(x => x.TaxNumber).Must(x => Matches(x, "[0-9]{10,11}"))
            .WithMessage("Vergi numarası 10, T.C. kimlik numarası 11 rakam olmalıdır.");
        RuleFor(x => x.Phone).Must(x => string.IsNullOrWhiteSpace(x) ||
            (Matches(x, @"\+?[0-9() -]{7,30}") && x.Count(char.IsAsciiDigit) is >= 7 and <= 15))
            .WithMessage("Telefon 7–15 rakam içermelidir. Başta +, aralarda boşluk, - ve parantez kullanılabilir.");
        RuleFor(x => x.Email).Must(x => Matches(x,
            @"(?!\.)(?![^@]*\.\.)[^@\s]{1,64}(?<!\.)@(?:[\p{L}\d](?:[\p{L}\d-]{0,61}[\p{L}\d])?\.)+[\p{L}]{2,63}")).WithMessage("E-posta adresi geçersiz.")
            .MaximumLength(254);
        RuleFor(x => x.Address).MaximumLength(500);
    }

    /// <summary>İsteğe bağlı alan: boş bırakılabilir, doldurulduysa kalıba tamamen uymalıdır.</summary>
    private static bool Matches(string? value, string pattern) =>
     string.IsNullOrWhiteSpace(value) || System.Text.RegularExpressions.Regex.IsMatch(value.Trim(), $@"\A{pattern}\z");
}

public sealed class VersionValidator : AbstractValidator<VersionWrite>
{
    public VersionValidator() { RuleFor(x => x.RowVersion).NotNull().Must(x => x is { Length: 8 }); }
}

public sealed class LineValidator : AbstractValidator<LineWrite>
{
    public LineValidator()
    {
        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.Quantity).GreaterThan(0).LessThanOrEqualTo(1000000000m).PrecisionScale(18, 4, true);
        RuleFor(x => x.UnitPrice).InclusiveBetween(0, 1000000000m).PrecisionScale(18, 4, true);
        RuleFor(x => x.TaxRate).InclusiveBetween(0, 100).PrecisionScale(5, 2, true);
    }
}

public sealed class InvoiceValidator : AbstractValidator<InvoiceWrite>
{
    public InvoiceValidator()
    {
        RuleFor(x => x.Number).NotEmpty().MaximumLength(50);
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(100);
        RuleFor(x => x.AccountId).NotEmpty();
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.InvoiceDate).PlausibleDate();
        RuleFor(x => x.Items).NotNull().NotEmpty().Must(x => x is { Count: <= 500 });
        RuleForEach(x => x.Items).NotNull().SetValidator(new LineValidator());
    }
}
