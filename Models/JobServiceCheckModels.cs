using System.ComponentModel.DataAnnotations;
namespace Garage_spare_parts.Models;
public sealed class JobServiceCheckInput
{
    [Range(1,int.MaxValue)] public int Id {get;set;}
    public byte[]? Version {get;set;}
    public int Module {get;set;}
    [Range(1,int.MaxValue)] public int EstimateLineId {get;set;}
    [Required,StringLength(40)] public string Component {get;set;}="";
    public Dictionary<string,string?> Readings {get;set;}=new();
    [Range(1,2)] public int Stage {get;set;}
    [Required,StringLength(1000)] public string Findings {get;set;}="";
    [Required,StringLength(1000)] public string Measurements {get;set;}="";
    [Required] public bool? Passed {get;set;}
}
public sealed class JobServiceCheckRow
{
    public int Id {get;set;}
    public int Module {get;set;}
    public int Stage {get;set;}
    public int? EstimateLineId {get;set;}
    public string? Service {get;set;}
    public string? Component {get;set;}
    public string? ReadingsJson {get;set;}
    public string Findings {get;set;}="";
    public string Measurements {get;set;}="";
    public bool Passed {get;set;}
    public DateTime RecordedUtc {get;set;}
    public string Recorder {get;set;}="";
    public static bool Supported(int module)=>module is 1 or 2 or 3 or 5 or 6 or 7 or 8 or 9;
    public static string Hint(int module)=>module switch
    {
        1=>UiText.Pick("Oil, filters, fluids, spark plugs, next service KM/date where applicable","الزيت والفلاتر والسوائل وشمعات الإشعال وموعد الصيانة القادم عند الاقتضاء"),
        2=>UiText.Pick("Affected component, observed fault, repair performed, road/functional test","المكون والعطل والإصلاح واختبار الطريق أو التشغيل"),
        3=>UiText.Pick("Circuit/component, voltage or continuity readings, repair and electrical test","الدائرة أو المكون وقراءات الجهد أو الاستمرارية والإصلاح والاختبار"),
        5=>UiText.Pick("Refrigerant type and quantity, leak test, pressures, vent temperature and cooling test","نوع وكمية وسيط التبريد واختبار التسرب والضغوط وحرارة الهواء واختبار التبريد"),
        6=>UiText.Pick("Wheel position, tyre pressure, condition, balancing/alignment readings where applicable","موضع العجلة وضغط الإطار وحالته وقراءات التوازن والمحاذاة عند الاقتضاء"),
        7=>UiText.Pick("Battery identity, voltage, load test, charging/replacement and final test","هوية البطارية والجهد واختبار الحمل والشحن أو الاستبدال والاختبار النهائي"),
        8=>UiText.Pick("Damage area, paint code/matching, repair details, finish and quality findings","منطقة الضرر ورمز الطلاء ومطابقته وتفاصيل الإصلاح وجودة التشطيب"),
        9=>UiText.Pick("Wash/detailing tasks, treatment used, interior/exterior condition and finish","مهام الغسيل والتنظيف والمعالجة وحالة الداخل والخارج والتشطيب"),
        _=>""
    };
}
public sealed record JobServiceChecksPage(int JobId,int Status,byte[] Version,IReadOnlyList<JobServiceCheckTarget> Targets,IReadOnlyList<JobServiceCheckRow> Rows);

public sealed class JobServiceCheckTarget
{
 public int Id {get;set;}
 public int Module {get;set;}
 public string Service {get;set;}="";
}
public sealed record ServiceCheckComponent(string Code,string English,string Arabic)
{
 public string Label=>UiText.Pick(English,Arabic);
}
public sealed record ServiceCheckField(string Key,string English,string Arabic,bool Numeric,decimal Minimum=0,decimal Maximum=0)
{
 public string Label=>UiText.Pick(English,Arabic);
}
public static class ServiceCheckCatalog
{
 public static IReadOnlyList<ServiceCheckComponent> Components(int module)=>module switch
 {
  1=>[new("minor","Minor service","خدمة بسيطة"),new("major","Major service","خدمة رئيسية"),new("full","Full service","خدمة كاملة"),new("oil","Engine oil","زيت المحرك"),new("oil-filter","Oil filter","فلتر الزيت"),new("air-filter","Air filter","فلتر الهواء"),new("fuel-filter","Fuel filter","فلتر الوقود"),new("spark-plugs","Spark plugs","شمعات الإشعال"),new("fluids","Fluid checks","فحص السوائل"),new("coolant","Coolant","سائل التبريد"),new("inspection","General inspection","الفحص العام"),new("periodic","Periodic maintenance","الصيانة الدورية")],
  2=>[new("engine","Engine repair","إصلاح المحرك"),new("overhaul","Engine overhaul","عمرة المحرك"),new("gearbox","Gearbox","ناقل الحركة"),new("clutch","Clutch","القابض"),new("brakes","Brakes / discs","الفرامل والأقراص"),new("suspension","Suspension","التعليق"),new("shock","Shock absorber","ممتص الصدمات"),new("steering","Steering","التوجيه"),new("radiator","Radiator","المبرد"),new("water-pump","Water pump","مضخة الماء"),new("cooling","Cooling system","نظام التبريد"),new("timing","Timing belt / chain","سير أو سلسلة التوقيت"),new("drive-belt","Drive belt","سير الإدارة"),new("bearing","Bearing","المحمل"),new("exhaust","Exhaust","العادم"),new("brake-pad","Brake pad replacement","استبدال وسادات الفرامل")],
  3=>[new("battery","Battery","البطارية"),new("alternator","Alternator","المولد"),new("starter","Starter","بادئ التشغيل"),new("wiring","Wiring","الأسلاك"),new("fuse","Fuse","المصهر"),new("relay","Relay","المرحل"),new("lights","Lighting","الإضاءة"),new("sensor","Sensor","الحساس"),new("window","Power window","النافذة الكهربائية"),new("lock","Central locking","القفل المركزي"),new("fault","Other electrical fault","عطل كهربائي آخر"),new("inspection","Electrical inspection","الفحص الكهربائي")],
  5=>[new("refill","Gas refill","تعبئة الغاز"),new("leak","Leak test","اختبار التسرب"),new("compressor","Compressor","الضاغط"),new("condenser","Condenser","المكثف"),new("evaporator","Evaporator","المبخر"),new("filter","Cabin filter","فلتر المقصورة"),new("blower","Blower","المنفاخ"),new("electrical","AC electrical","كهرباء المكيف"),new("cooling","Cooling test","اختبار التبريد"),new("inspection","AC inspection","فحص المكيف"),new("gas-check","Refrigerant check","فحص وسيط التبريد")],
  6=>[new("sale","Tyre sale / fitting","بيع وتركيب الإطار"),new("replace","Tyre replacement","استبدال الإطار"),new("puncture","Puncture repair","إصلاح الثقب"),new("balance","Wheel balancing","موازنة العجلة"),new("alignment","Wheel alignment","محاذاة العجلة"),new("rotation","Tyre rotation","تدوير الإطارات"),new("pressure","Pressure check","فحص الضغط"),new("inspection","Tyre inspection","فحص الإطار"),new("rim","Rim repair","إصلاح الجنط"),new("repair","Tyre repair","إصلاح الإطار")],
  7=>[new("test","Battery test","اختبار البطارية"),new("sale","Battery sale","بيع البطارية"),new("replace","Replacement","الاستبدال"),new("charge","Charging","الشحن"),new("jump","Jump-start","التشغيل بالمساعدة"),new("warranty","Warranty check","فحص الضمان"),new("core","Old battery receipt","استلام البطارية القديمة")],
  8=>[new("accident","Accident damage","ضرر حادث"),new("dent","Dent repair","إصلاح الانبعاج"),new("panel","Panel repair / replacement","إصلاح أو استبدال اللوح"),new("bumper","Bumper","المصد"),new("scratch","Scratch","الخدش"),new("alignment","Body alignment","محاذاة الهيكل"),new("paint","Paint matching / painting","مطابقة الطلاء والدهان"),new("polish","Polishing","التلميع"),new("quality","Final finish","التشطيب النهائي"),new("damage-assessment","Damage assessment","تقييم الأضرار"),new("full-paint","Full body painting","دهان الهيكل بالكامل"),new("paint-match","Paint colour matching","مطابقة لون الطلاء")],
  9=>[new("wash","Normal wash","غسيل عادي"),new("exterior","Exterior cleaning","تنظيف خارجي"),new("interior","Interior cleaning","تنظيف داخلي"),new("vacuum","Vacuum","تنظيف بالمكنسة"),new("dashboard","Dashboard polish","تلميع لوحة القيادة"),new("wax","Waxing","التشميع"),new("detail","Detailing","العناية التفصيلية"),new("engine","Engine cleaning","تنظيف المحرك"),new("ceramic","Ceramic coating","طلاء سيراميك"),new("polish","Polishing","التلميع"),new("interior-detail","Interior detailing","العناية الداخلية التفصيلية"),new("exterior-detail","Exterior detailing","العناية الخارجية التفصيلية")],
  _=>[]
 };
 public static IReadOnlyList<ServiceCheckField> Fields(int module)=>module switch
 {
  1=>[new("oilGrade","Oil specification","مواصفة الزيت",false),new("oilLitres","Oil volume (L)","كمية الزيت (لتر)",true,0m,1000m),new("filterReference","Filter / plug reference","مرجع الفلتر أو الشمعة",false),new("fluidCondition","Fluid condition","حالة السوائل",false)],
  2=>[new("location","Component / position","المكون والموضع",false),new("fault","Diagnosed fault","العطل المشخص",false),new("repair","Repair / replacement performed","الإصلاح أو الاستبدال",false),new("functionalTest","Functional / road test","اختبار التشغيل أو الطريق",false)],
  3=>[new("circuit","Circuit / location","الدائرة والموضع",false),new("voltage","Voltage (V)","الجهد (فولت)",true,0m,1000m),new("resistance","Resistance (Ω)","المقاومة (أوم)",true,0m,10000000m),new("continuity","Continuity / test result","نتيجة الاستمرارية أو الاختبار",false)],
  5=>[new("refrigerant","Refrigerant type","نوع وسيط التبريد",false),new("gasGrams","Refrigerant added (g)","الوسيط المضاف (غرام)",true,0m,100000m),new("lowPsi","Low-side pressure (psi)","ضغط الجانب المنخفض (psi)",true,-15m,10000m),new("highPsi","High-side pressure (psi)","ضغط الجانب المرتفع (psi)",true,-15m,10000m),new("ventC","Vent temperature (°C)","حرارة فتحة الهواء (°C)",true,-100m,200m),new("leakResult","Leak test result","نتيجة اختبار التسرب",false)],
  6=>[new("wheel","Wheel position","موضع العجلة",false),new("size","Tyre size","مقاس الإطار",false),new("pressurePsi","Pressure (psi)","الضغط (psi)",true,0m,1000m),new("toeDeg","Toe (degrees)","زاوية التقارب (درجة)",true,-180m,180m),new("camberDeg","Camber (degrees)","زاوية الميل (درجة)",true,-180m,180m),new("balanceGrams","Balance correction (g)","تصحيح الموازنة (غرام)",true,0m,10000m),new("condition","Tyre / rim condition","حالة الإطار أو الجنط",false)],
  7=>[new("identity","Battery identity","هوية البطارية",false),new("voltage","Voltage (V)","الجهد (فولت)",true,0m,1000m),new("capacityAh","Capacity (Ah)","السعة (أمبير ساعة)",true,0m,100000m),new("cca","Cold cranking amps (A)","تيار التشغيل البارد (أمبير)",true,0m,100000m),new("testResult","Load / condition test","اختبار الحمل والحالة",false)],
  8=>[new("area","Body area","منطقة الهيكل",false),new("severity","Damage severity","شدة الضرر",false),new("paintCode","Paint code / colour","رمز ولون الطلاء",false),new("material","Material / finish reference","مرجع المواد والتشطيب",false),new("finish","Quality result","نتيجة الجودة",false)],
  9=>[new("area","Treatment area","منطقة المعالجة",false),new("treatment","Treatment / product used","المعالجة أو المنتج المستخدم",false),new("condition","Condition / final result","الحالة والنتيجة النهائية",false)],
  _=>[]
 };
 public static bool TryReadings(JobServiceCheckInput input,out string json)
 {
  json="{}";
  if(!Components(input.Module).Any(c=>c.Code==input.Component)||input.Readings.Count>10)return false;
  var values=new Dictionary<string,object>();
  foreach(var item in input.Readings)
  {
   var field=Fields(input.Module).SingleOrDefault(f=>f.Key==item.Key);
   if(field==null)return false;
   if(string.IsNullOrWhiteSpace(item.Value))continue;
   var value=item.Value.Trim();
   if(field.Numeric)
   {
    if(!decimal.TryParse(value,System.Globalization.NumberStyles.AllowLeadingSign|System.Globalization.NumberStyles.AllowDecimalPoint,System.Globalization.CultureInfo.InvariantCulture,out var number)||
        number<field.Minimum||number>field.Maximum||number!=decimal.Round(number,3))return false;
    values.Add(field.Key,number);
   }
   else {if(value.Length>150)return false;values.Add(field.Key,value);}
  }
  json=System.Text.Json.JsonSerializer.Serialize(values,new System.Text.Json.JsonSerializerOptions{Encoder=System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping});
  return json.Length<=2000;
 }
 public static string Display(int module,string? json)
 {
  if(string.IsNullOrWhiteSpace(json))return "";
  using var doc=System.Text.Json.JsonDocument.Parse(json);
  return string.Join(" | ",Fields(module).Where(f=>doc.RootElement.TryGetProperty(f.Key,out _)).Select(f=>f.Label+": "+doc.RootElement.GetProperty(f.Key).ToString()));
 }
}
