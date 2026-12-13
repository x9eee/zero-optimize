using System.Globalization;

namespace ZeroOptimize.Core;

public static class Fmt
{
    public static CultureInfo Culture => Loc.Instance.Culture;

    public static string Bytes(double b)
    {
        string[] u = { "B", "KB", "MB", "GB", "TB" };
        int i = 0;
        while (Math.Abs(b) >= 1024 && i < u.Length - 1) { b /= 1024; i++; }
        return b.ToString(i == 0 ? "0" : b >= 100 ? "0" : "0.0", Culture) + " " + u[i];
    }

    public static string Rate(double bytesPerSec)
    {
        var bits = bytesPerSec * 8;
        string[] u = { "bit/s", "Kbit/s", "Mbit/s", "Gbit/s" };
        int i = 0;
        while (bits >= 1000 && i < u.Length - 1) { bits /= 1000; i++; }
        return bits.ToString(bits >= 100 ? "0" : "0.0", Culture) + " " + u[i];
    }

    public static string Pct(double v) => double.IsNaN(v) ? "—" : v.ToString("0", Culture) + " %";
    public static string Num(double v, string f = "0.0") => double.IsNaN(v) ? "—" : v.ToString(f, Culture);
    public static string Temp(double? c) => c is null or double.NaN ? Loc.T("Common.NA") : c.Value.ToString("0", Culture) + " °C";
    public static string Mhz(double mhz) => mhz <= 0 ? "—" : mhz >= 1000 ? (mhz / 1000).ToString("0.00", Culture) + " GHz" : mhz.ToString("0", Culture) + " MHz";
    public static string Date(DateTime d) => d.ToString(Loc.Instance.Language == "de" ? "dd.MM.yyyy HH:mm" : "yyyy-MM-dd HH:mm", Culture);
    public static string Duration(TimeSpan t) => t.TotalHours >= 1 ? $"{(int)t.TotalHours}h {t.Minutes:00}m" : t.TotalMinutes >= 1 ? $"{t.Minutes}m {t.Seconds:00}s" : $"{t.TotalSeconds:0.0}s";
}
