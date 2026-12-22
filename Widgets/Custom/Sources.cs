using System.Text.Json;
using System.Text.Json.Nodes;

namespace Vitrail.Widgets.Custom;

/// <summary>Lecture des sources. Appelé depuis le fil d'interface ; le travail lent se fait ailleurs.</summary>
public static class Sources
{
    const int MaxBytes = 2_000_000;
    internal static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(12), MaxResponseContentBufferSize = MaxBytes };
    static readonly Dictionary<string, (DateTime At, Task<JsonNode?> Data)> Cache = [];

    static Sources() => Http.DefaultRequestHeaders.UserAgent.ParseAdd("Vitrail/1.0");

    public static TimeSpan Period(Source s)
    {
        var (def, min) = s.Type switch { SourceType.Http => (300, 30), SourceType.File => (10, 2), SourceType.Discord => (4, 2), _ => (1, 1) };
        return TimeSpan.FromSeconds(Math.Clamp(s.Every ?? def, min, 86400));
    }

    public static Task<JsonNode?> Read(Source s, Scope options) => s.Type switch
    {
        SourceType.Http => Get(options.Fill(s.Url, Uri.EscapeDataString), Period(s)),
        SourceType.File => Task.Run(() => ReadFile(Environment.ExpandEnvironmentVariables(s.Path))),
        SourceType.Time => Task.FromResult<JsonNode?>(new JsonObject { ["now"] = DateTime.Now.ToString("s") }),
        SourceType.System => Task.FromResult<JsonNode?>(System()),
        _ => Discord.Read(),
    };

    /// <summary>Une même adresse n'est demandée qu'une fois par période, même après une modification du widget.</summary>
    static Task<JsonNode?> Get(string url, TimeSpan period)
    {
        if (Cache.TryGetValue(url, out var c) && DateTime.UtcNow - c.At < (c.Data.IsFaulted || c.Data.IsCanceled ? TimeSpan.FromSeconds(30) : period - TimeSpan.FromSeconds(1))) return c.Data;
        foreach (var old in Cache.Where(x => DateTime.UtcNow - x.Value.At > TimeSpan.FromDays(1)).Select(x => x.Key).ToArray()) Cache.Remove(old);
        var t = Fetch(url);
        Cache[url] = (DateTime.UtcNow, t);
        return t;
    }

    /// <summary>Actualisation demandée par un clic ; au plus une toutes les cinq secondes par adresse.</summary>
    public static void Expire(Source s, Scope options)
    {
        if (s.Type != SourceType.Http) return;
        string url = options.Fill(s.Url, Uri.EscapeDataString);
        if (Cache.TryGetValue(url, out var c) && c.Data.IsCompleted && DateTime.UtcNow - c.At > TimeSpan.FromSeconds(5)) Cache.Remove(url);
    }

    static async Task<JsonNode?> Fetch(string url) => JsonNode.Parse(await Http.GetStringAsync(Web(url)));

    internal static Uri Web(string url) => Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme is "https" or "http"
        ? u! : throw new InvalidOperationException("Adresse web invalide.");

    static JsonNode? ReadFile(string path)
    {
        if (!Path.IsPathFullyQualified(path)) throw new IOException("Le chemin du fichier doit être complet.");
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        if (fs.Length > MaxBytes) throw new IOException("Fichier trop volumineux (2 Mo au plus).");
        string text = new StreamReader(fs).ReadToEnd();
        return Path.GetExtension(path).Equals(".json", StringComparison.OrdinalIgnoreCase) ? JsonNode.Parse(text) : new JsonObject { ["text"] = text.TrimEnd() };
    }

    static JsonObject System()
    {
        var (cpu, mem) = SystemStats.Read();
        var (disk, free) = SystemStats.Disk();
        Native.GetSystemPowerStatus(out var p);
        const double gb = 1 << 30;
        return new()
        {
            ["cpu"] = cpu, ["memory"] = mem, ["memoryUsed"] = SystemStats.MemUsed / gb, ["memoryTotal"] = SystemStats.MemTotal / gb,
            ["disk"] = disk, ["diskFree"] = free / gb, ["battery"] = p.Percent <= 100 ? p.Percent / 100.0 : null, ["plugged"] = p.AC == 1,
        };
    }

    /// <summary>Erreurs attendues d'une source : elles s'affichent dans le widget.</summary>
    public static bool Expected(Exception e) => e is HttpRequestException or TaskCanceledException or JsonException or IOException or UnauthorizedAccessException
        or InvalidOperationException or NotSupportedException or ArgumentException or global::System.Runtime.InteropServices.COMException;

    public static string Explain(Exception e) => e switch
    {
        HttpRequestException { StatusCode: { } c } => $"Le site a répondu {(int)c}.",
        HttpRequestException => "Site injoignable.",
        TaskCanceledException => "Le site ne répond pas.",
        JsonException => "La réponse n'est pas du JSON.",
        FileNotFoundException or DirectoryNotFoundException => "Fichier introuvable.",
        _ => e.Message,
    };
}
