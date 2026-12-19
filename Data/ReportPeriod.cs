using Garage_spare_parts.Models;
namespace Garage_spare_parts.Data;

internal static class ReportPeriod
{
    public static string Range(DateOnly? from,DateOnly? to)=>
        UiText.Pick("From date","من تاريخ")+": "+(from?.ToString("dd-MM-yyyy")??UiText.Get("All"))+
        "     |     "+UiText.Pick("To date","إلى تاريخ")+": "+(to?.ToString("dd-MM-yyyy")??UiText.Get("All"));
}
