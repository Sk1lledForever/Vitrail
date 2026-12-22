using System.Text.Json;
using System.Windows.Threading;

namespace Vitrail.Widgets.Custom;

/// <summary>Widgets personnels : un dossier par widget dans « widgets », relu dès qu'un fichier change.</summary>
public static class Library
{
    const string FileName = "widget.json", Prefix = "custom:";
    static FileSystemWatcher? _watcher;
    static Dictionary<string, (string Json, WidgetKind Kind)> _loaded = [];

    public static string Folder => Path.Combine(Store.Folder, "widgets");
    public static IEnumerable<WidgetKind> Kinds => _loaded.Values.Select(x => x.Kind).OrderBy(k => k.Name, StringComparer.CurrentCultureIgnoreCase);

    /// <summary>Types ajoutés, modifiés ou supprimés.</summary>
    public static event Action<IReadOnlySet<string>>? Changed;

    /// <summary>Widget livré avec Vitrail, décrit dans le même format.</summary>
    public static WidgetKind BuiltIn(string id)
    {
        using var s = typeof(Library).Assembly.GetManifestResourceStream($"Vitrail.{id}.json")!;
        return ToKind(id, Definition.Parse(new StreamReader(s).ReadToEnd()));
    }

    static WidgetKind ToKind(string id, Definition d) => new(id, d.Name, d.Description, char.ConvertFromUtf32(Convert.ToInt32(d.Glyph, 16)), [.. d.Sizes.Distinct().Order()],
        () => new CustomWidget(d), [.. d.Options.Select(o => new OptionDef(o.Key, o.Label.Length > 0 ? o.Label : o.Key, o.Type, o.Default, o.Choices))]) { Category = d.Category };

    public static void Start()
    {
        Load();
        try
        {
            Directory.CreateDirectory(Folder);
            var ui = Dispatcher.CurrentDispatcher;
            var settle = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
            settle.Tick += (_, _) => { settle.Stop(); Load(); };
            void Soon() => ui.BeginInvoke(() => { settle.Stop(); settle.Start(); }); // les éditeurs écrivent souvent en plusieurs fois
            _watcher = new(Folder) { IncludeSubdirectories = true };
            _watcher.Changed += (_, _) => Soon(); _watcher.Created += (_, _) => Soon();
            _watcher.Deleted += (_, _) => Soon(); _watcher.Renamed += (_, _) => Soon(); _watcher.Error += (_, _) => Soon();
            _watcher.EnableRaisingEvents = true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { Log.Write(e); }
    }

    public static void Load()
    {
        var next = new Dictionary<string, (string Json, WidgetKind Kind)>();
        try
        {
            if (Directory.Exists(Folder))
                foreach (var dir in Directory.EnumerateDirectories(Folder))
                {
                    string file = Path.Combine(dir, FileName), id = Prefix + Path.GetFileName(dir);
                    if (!File.Exists(file)) continue;
                    try
                    {
                        string json = File.ReadAllText(file);
                        next[id] = _loaded.TryGetValue(id, out var old) && old.Json == json ? old : (json, Read(id, json));
                    }
                    // Fichier en cours d'écriture : on garde la version précédente, un nouvel événement suivra.
                    catch (IOException) when (_loaded.ContainsKey(id)) { next[id] = _loaded[id]; }
                    catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log.Write(e); }
                }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log.Write(e); return; }
        var changed = next.Where(x => !_loaded.TryGetValue(x.Key, out var o) || o.Json != x.Value.Json).Select(x => x.Key).Concat(_loaded.Keys.Except(next.Keys)).ToHashSet();
        _loaded = next;
        if (changed.Count > 0) Changed?.Invoke(changed);
    }

    static WidgetKind Read(string id, string json)
    {
        try { return ToKind(id, Definition.Parse(json)); }
        catch (JsonException e)
        {
            string where = e.LineNumber is { } n ? $"Ligne {n + 1} : " : "";
            return new(id, id[Prefix.Length..], where + e.Message, "\uE783", [WidgetSize.S, WidgetSize.M, WidgetSize.L], () => new BrokenWidget(where + e.Message)) { Category = "Perso" };
        }
    }

    /// <summary>Crée un exemple si le dossier est vide, puis l'ouvre dans l'Explorateur.</summary>
    public static void OpenFolder()
    {
        try
        {
            if (!Directory.Exists(Folder) || !Directory.EnumerateDirectories(Folder).Any())
            {
                string dir = Path.Combine(Folder, "exemple");
                Directory.CreateDirectory(dir);
                using var s = typeof(Library).Assembly.GetManifestResourceStream("Vitrail.exemple.json")!;
                File.WriteAllText(Path.Combine(dir, FileName), new StreamReader(s).ReadToEnd());
            }
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Folder) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception) { Log.Write(e); }
    }
}
