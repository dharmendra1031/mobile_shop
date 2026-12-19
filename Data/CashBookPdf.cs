using Garage_spare_parts.Models;
namespace Garage_spare_parts.Data;
public static class CashBookPdf
{
    public static byte[] Render(CashDayRow day,CashClosureRow close,CompanyProfile? company,Branch branch,string user)
    {
        if(close.CashDayId!=day.Id || close.ExpectedAmount!=day.OpeningAmount+close.InAmount-close.OutAmount) throw new ArgumentException("Cash snapshot mismatch.");
        return SupplierStatementPdf.RenderTable(UiText.Pick("Daily cash closing","إغلاق النقد اليومي")+" — "+close.Id,day.BusinessDate.ToString("dd-MM-yyyy")+" | "+close.ClosedUtc.AddHours(3).ToString("dd-MM-yyyy HH:mm"),
            UiText.Pick("Cash difference (KD)","فرق النقد (د.ك)")+": "+close.Difference.ToString("N3"),
            day.Note+" | "+close.Note+" | "+close.ClosedByName,
            [UiText.Pick("Opening","افتتاحي"),UiText.Pick("Cash in","وارد نقدي"),UiText.Pick("Cash out","صادر نقدي"),UiText.Pick("Expected","متوقع"),UiText.Pick("Counted","معدود"),UiText.Pick("Difference","الفرق")],
            [new object[]{day.OpeningAmount.ToString("N3"),close.InAmount.ToString("N3"),close.OutAmount.ToString("N3"),close.ExpectedAmount,close.CountedAmount,close.Difference}],company,branch,user);
    }
}
