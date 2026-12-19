namespace Garage_spare_parts.Data;

internal static class DinarWords
{
    private static readonly string[] English = "Zero One Two Three Four Five Six Seven Eight Nine Ten Eleven Twelve Thirteen Fourteen Fifteen Sixteen Seventeen Eighteen Nineteen".Split();
    private static readonly string[] Arabic = "صفر|واحد|اثنان|ثلاثة|أربعة|خمسة|ستة|سبعة|ثمانية|تسعة|عشرة|أحد عشر|اثنا عشر|ثلاثة عشر|أربعة عشر|خمسة عشر|ستة عشر|سبعة عشر|ثمانية عشر|تسعة عشر".Split('|');
    private static readonly string[] Tens = ["", "", "Twenty", "Thirty", "Forty", "Fifty", "Sixty", "Seventy", "Eighty", "Ninety"];
    private static readonly string[] TensAr = ["", "", "عشرون", "ثلاثون", "أربعون", "خمسون", "ستون", "سبعون", "ثمانون", "تسعون"];
    private static readonly string[] HundredsAr = ["", "مائة", "مائتان", "ثلاثمائة", "أربعمائة", "خمسمائة", "ستمائة", "سبعمائة", "ثمانمائة", "تسعمائة"];
    private static readonly string[] Units = ["Dinars", "Thousand", "Million", "Billion", "Trillion"];
    private static readonly string[] UnitsAr = ["دينار كويتي", "ألف", "مليون", "مليار", "تريليون"];
    private static readonly string[] PluralAr = ["دنانير كويتية", "آلاف", "ملايين", "مليارات", "تريليونات"];

    private static string Group(int n, bool ar)
    {
        if (n < 20) return ar ? Arabic[n] : English[n];
        if (n < 100)
        {
            var tens = ar ? TensAr[n / 10] : Tens[n / 10];
            if (n % 10 == 0) return tens;
            return ar ? Arabic[n % 10] + " و" + tens : tens + " " + English[n % 10];
        }
        var hundreds = ar ? HundredsAr[n / 100] : English[n / 100] + " Hundred";
        return n % 100 == 0 ? hundreds : hundreds + (ar ? " و" : " ") + Group(n % 100, ar);
    }

    public static string Format(decimal amount, bool ar)
    {
        var whole = (long)amount;
        var fils = (int)((amount - whole) * 1000);
        var parts = new List<string>();
        for (int scale = 0; whole > 0 || scale == 0; scale++, whole /= 1000)
        {
            int n = (int)(whole % 1000);
            if (n == 0 && whole != 0) continue;
            if (!ar)
                parts.Insert(0, Group(n, false) + (scale == 0 ? "" : " " + Units[scale]));
            else if (n == 1) parts.Insert(0, UnitsAr[scale]);
            else if (n == 2) parts.Insert(0, scale == 0 ? "ديناران كويتيان" : UnitsAr[scale] + "ان");
            else parts.Insert(0, Group(n, true) + " " + (n % 100 is >= 3 and <= 10 ? PluralAr[scale] : UnitsAr[scale]));
        }
        if (!ar) return $"Kuwaiti {(amount is >= 1 and < 2 ? "Dinar" : Units[0])} {string.Join(" ", parts)} and {fils:000} Fils Only";
        if (amount >= 1000 && (long)amount % 1000 == 0) parts[^1] += " دينار كويتي";
        return string.Join(" و", parts) + $" و{fils:000} فلس فقط";
    }
}
