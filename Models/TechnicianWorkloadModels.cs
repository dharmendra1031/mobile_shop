namespace Garage_spare_parts.Models;
public sealed class TechnicianWorkloadRow
{
    public int TechnicianId {get;set;}
    public string Code {get;set;}="";
    public string Name {get;set;}="";
    public string? Specialization {get;set;}
    public int AssignedJobs {get;set;}
    public int AwaitingWork {get;set;}
    public int InService {get;set;}
    public int WaitingParts {get;set;}
    public int Finishing {get;set;}
    public int RunningSessions {get;set;}
    public static string[] Headers()=>[UiText.Pick("Technician","الفني"),UiText.Pick("Specialization","التخصص"),UiText.Pick("Open jobs","الأعمال المفتوحة"),UiText.Pick("Awaiting work","بانتظار العمل"),UiText.Pick("In service","قيد الخدمة"),UiText.Pick("Waiting parts","بانتظار القطع"),UiText.Pick("Finishing","الإنهاء"),UiText.Pick("Running timers","المؤقتات الجارية")];
    public string[] Cells()=>[Code+" — "+Name,Specialization??"",AssignedJobs.ToString(System.Globalization.CultureInfo.InvariantCulture),AwaitingWork.ToString(System.Globalization.CultureInfo.InvariantCulture),InService.ToString(System.Globalization.CultureInfo.InvariantCulture),WaitingParts.ToString(System.Globalization.CultureInfo.InvariantCulture),Finishing.ToString(System.Globalization.CultureInfo.InvariantCulture),RunningSessions.ToString(System.Globalization.CultureInfo.InvariantCulture)];
}
public sealed record TechnicianWorkloadPage(int Page,bool HasNext,IReadOnlyList<TechnicianWorkloadRow> Rows,string Search="");
