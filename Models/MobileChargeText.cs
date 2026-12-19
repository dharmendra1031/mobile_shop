namespace Garage_spare_parts.Models;
public static class MobileChargeText
{
 public static string Label(int kind)=>kind switch
 {
  1=>UiText.Pick("Call-out charge","رسوم الزيارة"),
  2=>UiText.Pick("Travel charge","رسوم التنقل"),
  3=>UiText.Pick("On-site service charge","رسوم الخدمة الميدانية"),
  4=>UiText.Pick("Other workshop services","خدمات الورشة الأخرى"),
  5=>UiText.Pick("Labour","الأجور"),
  6=>UiText.Pick("Spare parts","قطع الغيار"),
  _=>UiText.Pick("Unclassified mobile service","خدمة متنقلة غير مصنفة")
 };
}
