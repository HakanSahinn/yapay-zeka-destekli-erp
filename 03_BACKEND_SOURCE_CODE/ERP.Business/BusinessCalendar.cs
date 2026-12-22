namespace ERP.Business;

/// <summary>
/// İş günü kuralı: "bugün", ay başı, vade ve dönem kapanışı Türkiye saatine göre belirlenir.
/// Tarihler veritabanında anlık zaman (DateTimeOffset) olarak durur; güne yalnızca burada çevrilir.
/// Arayüzdeki karşılığı business-day.ts, tahmin servisindeki karşılığı repository.py dosyasıdır.
/// </summary>
public static class BusinessCalendar
{
    private static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");
    private static readonly DateOnly FirstDocumentDay = new(2000, 1, 1);
    private const int MaxYearsAhead = 5;

    public static DateOnly Day(DateTimeOffset instant) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, Zone).DateTime);

    public static DateOnly Today(TimeProvider? clock = null) => Day((clock ?? TimeProvider.System).GetUtcNow());

    /// <summary>Günün Türkiye saatiyle 00:00 anı. Aralık sorgularında bitiş, ertesi günün başlangıcıdır (hariç).</summary>
    public static DateTimeOffset StartOf(DateOnly day)
    {
        var midnight = day.ToDateTime(TimeOnly.MinValue);
        return new DateTimeOffset(midnight, Zone.GetUtcOffset(midnight));
    }

    /// <summary>1900 veya 2099 gibi yazım hatalarını yakalar; ileri tarihli taslağa izin verir.</summary>
    public static bool IsPlausibleDocumentDate(DateTimeOffset date) =>
        Day(date) is var day && day >= FirstDocumentDay && day <= Today().AddYears(MaxYearsAhead);
}
