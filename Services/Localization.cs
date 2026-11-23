using System.Globalization;

namespace SubFrenzy.Services;

public static class L
{
    public static bool IsPt => Plugin.Config.Language == "pt";

    public static string T(string pt, string en) => IsPt ? pt : en;

    public static string FormatGil(long gil)
    {
        var culture = IsPt ? CultureInfo.GetCultureInfo("pt-BR") : CultureInfo.InvariantCulture;
        return $"{gil.ToString("N0", culture)} gil";
    }

    public static string FormatCompact(long gil)
    {
        if (gil >= 1_000_000_000) return $"{gil / 1_000_000_000.0:0.##}B";
        if (gil >= 1_000_000) return $"{gil / 1_000_000.0:0.##}M";
        if (gil >= 1_000) return $"{gil / 1_000.0:0.#}k";
        return gil.ToString(CultureInfo.InvariantCulture);
    }

    public static string FormatNumber(long n)
    {
        var culture = IsPt ? CultureInfo.GetCultureInfo("pt-BR") : CultureInfo.InvariantCulture;
        return n.ToString("N0", culture);
    }

    public static string MonthLabel(int year, int month)
    {
        var dt = new System.DateTime(year, month, 1);
        var culture = IsPt ? CultureInfo.GetCultureInfo("pt-BR") : CultureInfo.InvariantCulture;
        var text = dt.ToString("MMM/yyyy", culture);
        return char.ToUpper(text[0]) + text[1..];
    }

    public static string ShortMonthLabel(int month)
    {
        var dt = new System.DateTime(2026, month, 1);
        var culture = IsPt ? CultureInfo.GetCultureInfo("pt-BR") : CultureInfo.InvariantCulture;
        var text = dt.ToString("MMM", culture).TrimEnd('.');
        return char.ToUpper(text[0]) + text[1..];
    }
}
