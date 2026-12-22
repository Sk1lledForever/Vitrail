using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows.Threading;

namespace Vitrail.Core;

public enum WidgetSize { S, M, L }

public sealed class WidgetModel
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Kind { get; set; } = "";
    public WidgetSize Size { get; set; }
    /// <summary>Top-left corner of the glass, in physical pixels; null = place automatically.</summary>
    public int? X { get; set; }
    public int? Y { get; set; }
    /// <summary>The widget's own style; null = global style.</summary>
    public GlassStyle? Style { get; set; }
    public Dictionary<string, string> Data { get; set; } = [];

    public string Get(string key, string fallback = "") => Data.TryGetValue(key, out var v) ? v : fallback;
}

public sealed class Settings
{
    public GlassStyle Style { get; set; } = new();
    public List<WidgetModel> Widgets { get; set; } = [];
    public double Scale { get; set; } = 1;
    public bool Locked { get; set; }
    public bool Snap { get; set; } = true;
    public bool Hidden { get; set; }
    public bool AutoUpdate { get; set; } = true;
    /// <summary>Seconds between two reads of an animated wallpaper (Wallpaper Engine, Lively…).</summary>
    public double LivePeriod { get; set; } = 0.5;
}

public static class Store
{
    static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };
    static DispatcherTimer? _timer;

    public static string Folder { get; set; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Vitrail");

    static string FilePath => Path.Combine(Folder, "settings.json");
    public static Settings Current { get; private set; } = new();
    public static bool FirstRun { get; private set; }

    public static void Load()
    {
        FirstRun = !File.Exists(FilePath);
        if (FirstRun) return;
        try
        {
            Current = JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath), Json) ?? new();
            Translate(Current);
            Current.LivePeriod = Math.Clamp(Current.LivePeriod, 0.1, 60);
            Current.Scale = Math.Clamp(Current.Scale, 0.6, 1.6);
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            // Keep a copy of the unreadable file instead of overwriting it.
            try { File.Copy(FilePath, FilePath + ".corrupt", true); } catch (IOException) { }
        }
    }

    /// <summary>Option values saved by the French versions (before 1.2).</summary>
    static readonly Dictionary<string, string> French = new()
    {
        ["Londres"] = "London", ["Bruxelles"] = "Brussels", ["Genève"] = "Geneva", ["Athènes"] = "Athens", ["Moscou"] = "Moscow", ["Alger"] = "Algiers",
        ["Le Caire"] = "Cairo", ["Dubaï"] = "Dubai", ["Téhéran"] = "Tehran", ["Pékin"] = "Beijing", ["Singapour"] = "Singapore", ["Séoul"] = "Seoul",
        ["Montréal"] = "Montreal", ["Mexico"] = "Mexico City", ["1 jour"] = "1 day",
    };

    /// <summary>Only the fixed choices are converted, never what the user typed.</summary>
    static void Translate(Settings s)
    {
        foreach (var w in s.Widgets)
            foreach (var key in w.Kind switch { "world" => new[] { "c1", "c2", "c3", "c4" }, "photos" => ["every"], _ => [] })
                if (French.TryGetValue(w.Get(key), out var english)) w.Data[key] = english;
    }

    /// <summary>Grouped saving: at most one write every half second.</summary>
    public static void SaveSoon()
    {
        if (_timer is null)
        {
            _timer = new() { Interval = TimeSpan.FromMilliseconds(500) };
            _timer.Tick += (_, _) => Save();
        }
        _timer.Stop();
        _timer.Start();
    }

    public static void Save()
    {
        _timer?.Stop();
        try
        {
            Directory.CreateDirectory(Folder);
            string tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(Current, Json));
            File.Move(tmp, FilePath, true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log.Write(e); }
    }
}

public static class Log
{
    public static void Write(Exception e)
    {
        try
        {
            Directory.CreateDirectory(Store.Folder);
            string f = Path.Combine(Store.Folder, "vitrail.log");
            if (File.Exists(f) && new FileInfo(f).Length > 500_000) File.Delete(f);
            File.AppendAllText(f, $"[{DateTime.Now:s}] {e}\n");
        }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException) { }
    }
}
