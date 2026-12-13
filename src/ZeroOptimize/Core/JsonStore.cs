using System.Text.Json;
using System.Text.Json.Serialization;

namespace ZeroOptimize.Core;

/// <summary>Atomare JSON-Persistenz (erst temp-Datei schreiben, dann ersetzen) - schuetzt Zustandsdateien vor Korruption.</summary>
public static class JsonStore
{
    public static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() },
    };

    private static readonly object Gate = new();

    public static T Load<T>(string path, Func<T> fallback)
    {
        try
        {
            if (File.Exists(path))
            {
                var json = File.ReadAllText(path);
                var v = JsonSerializer.Deserialize<T>(json, Options);
                if (v != null) return v;
            }
        }
        catch (Exception ex)
        {
            Log.Error($"JSON konnte nicht gelesen werden: {path}", ex);
            try { File.Copy(path, path + $".corrupt-{DateTime.Now:yyyyMMddHHmmss}", true); } catch { }
        }
        return fallback();
    }

    public static void Save<T>(string path, T value)
    {
        lock (Gate)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var tmp = path + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(value, Options));
            if (File.Exists(path)) File.Replace(tmp, path, null, true);
            else File.Move(tmp, path);
        }
    }

    public static void AppendLine<T>(string path, T value)
    {
        lock (Gate)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var o = new JsonSerializerOptions(Options) { WriteIndented = false };
            File.AppendAllText(path, JsonSerializer.Serialize(value, o) + Environment.NewLine);
        }
    }

    public static List<T> ReadLines<T>(string path, int max = 5000)
    {
        var list = new List<T>();
        if (!File.Exists(path)) return list;
        try
        {
            foreach (var line in File.ReadLines(path).Reverse().Take(max))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                try { var v = JsonSerializer.Deserialize<T>(line, Options); if (v != null) list.Add(v); } catch { }
            }
        }
        catch (Exception ex) { Log.Error("Protokoll konnte nicht gelesen werden", ex); }
        return list;
    }
}
