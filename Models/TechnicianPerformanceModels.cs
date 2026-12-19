namespace Garage_spare_parts.Models;

public sealed class TechnicianPerformanceRow
{
    public int TechnicianId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public int Jobs { get; set; }
    public long Sessions { get; set; }
    public long WorkSeconds { get; set; }
    public decimal Hours => WorkSeconds / 3600m;

    public static string[] Headers =>
    [
        UiText.Pick("Technician code","رمز الفني"), UiText.Pick("Technician","الفني"),
        UiText.Pick("Worked jobs","الأعمال المنفذة"), UiText.Pick("Closed sessions","الجلسات المغلقة"),
        UiText.Pick("Recorded hours","الساعات المسجلة")
    ];

    public string[] Cells() =>
    [
        Code, Name, Jobs.ToString(System.Globalization.CultureInfo.InvariantCulture),
        Sessions.ToString(System.Globalization.CultureInfo.InvariantCulture),
        Hours.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)
    ];
}

public sealed record TechnicianPerformancePage(DateOnly From, DateOnly To, int? TechnicianId, int Page,
    bool HasNext, IReadOnlyList<TechnicianPerformanceRow> Rows);
