using System.Globalization;
using System.Resources;

namespace Garage_spare_parts.Models;

public static class UiText
{
    private static readonly ResourceManager Resources = new("Garage_spare_parts.Resources.UiStrings", typeof(UiText).Assembly);
    public static bool Arabic => CultureInfo.CurrentUICulture.TextInfo.IsRightToLeft;
    public static string Get(string key) => Resources.GetString(key, CultureInfo.CurrentUICulture) ?? key;
    public static string Pick(string en, string ar) => Arabic ? ar : en;
}
