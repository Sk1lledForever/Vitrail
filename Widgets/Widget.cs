using System.Windows.Threading;

namespace Vitrail.Widgets;

/// <summary>Base d'un widget : contenu seul, le verre est dessiné par <see cref="WidgetSurface"/>.</summary>
public abstract class Widget : Grid
{
    DispatcherTimer? _timer;

    public WidgetModel Model { get; private set; } = new();
    /// <summary>Aperçu de la galerie : données fictives, aucune requête, aucune écriture.</summary>
    public bool Preview { get; private set; }
    public WidgetSize Format => Model.Size;

    /// <summary>Le contenu occupe toute la surface (photo).</summary>
    public virtual bool FullBleed => false;
    protected virtual TimeSpan Interval => TimeSpan.FromSeconds(1);

    protected abstract void Build();
    protected virtual void Tick() { }

    public void Init(WidgetModel model, bool preview)
    {
        Model = model;
        Preview = preview;
        Build();
        Tick();
        if (preview) return;
        Loaded += (_, _) => { _timer ??= MakeTimer(); _timer.Start(); };
        Unloaded += (_, _) => _timer?.Stop();
    }

    DispatcherTimer MakeTimer()
    {
        var t = new DispatcherTimer(DispatcherPriority.Background) { Interval = Interval };
        t.Tick += (_, _) => Tick();
        return t;
    }

    protected void SetData(string key, string value)
    {
        if (Preview) return;
        Model.Data[key] = value;
        Store.SaveSoon();
    }
}

public enum OptionType { Text, Choice, Bool, Folder, Date }
public sealed record OptionDef(string Key, string Label, OptionType Type, string Default = "", string[]? Choices = null);

public sealed record WidgetKind(string Id, string Name, string Description, string Glyph, WidgetSize[] Sizes,
    Func<Widget> Create, params OptionDef[] Options)
{
    public string Category { get; init; } = "Infos";
    /// <summary>Ce qui distingue deux widgets du même type : début de la note, ville, titre…</summary>
    public Func<WidgetModel, string> Detail { get; init; } = _ => "";
}

public static class WidgetCatalog
{
    static readonly string[] Cities = [.. WorldClockWidget.Zones.Keys];

    /// <summary>Widgets de Vitrail, puis ceux du dossier « widgets ».</summary>
    public static IEnumerable<WidgetKind> All => BuiltIn.Concat(Custom.Library.Kinds);

    static readonly WidgetKind[] BuiltIn =
    [
        new("clock", "Horloge", "Cadran analogique avec trotteuse.", "\uE823", [WidgetSize.S, WidgetSize.L], () => new ClockWidget(),
            new OptionDef("numbers", "Afficher les chiffres", OptionType.Bool, "1"),
            new OptionDef("seconds", "Afficher la trotteuse", OptionType.Bool, "1")) { Category = "Temps" },
        new("digital", "Heure", "L'heure en grand et la date du jour.", "\uE916", [WidgetSize.S, WidgetSize.M], () => new DigitalWidget(),
            new OptionDef("h12", "Format 12 heures", OptionType.Bool, "0")) { Category = "Temps" },
        new("world", "Horloges mondiales", "Quatre villes en un coup d'œil.", "\uE774", [WidgetSize.M], () => new WorldClockWidget(),
            new OptionDef("c1", "Ville 1", OptionType.Choice, "Paris", Cities), new OptionDef("c2", "Ville 2", OptionType.Choice, "New York", Cities),
            new OptionDef("c3", "Ville 3", OptionType.Choice, "Tokyo", Cities), new OptionDef("c4", "Ville 4", OptionType.Choice, "Sydney", Cities)) { Category = "Temps" },
        new("calendar", "Calendrier", "Le mois en cours, avec le jour mis en avant.", "\uE787", [WidgetSize.S, WidgetSize.M], () => new CalendarWidget()) { Category = "Temps" },
        new("weather", "Météo", "Conditions et prévisions (Open-Meteo).", "\uE706", [WidgetSize.S, WidgetSize.M, WidgetSize.L], () => new WeatherWidget(),
            new OptionDef("city", "Ville", OptionType.Text, "Paris"),
            new OptionDef("unit", "Unité", OptionType.Choice, "°C", ["°C", "°F"])) { Detail = m => m.Get("city", "Paris") },
        new("system", "Système", "Processeur, mémoire et disque.", "\uE9D9", [WidgetSize.S, WidgetSize.M, WidgetSize.L], () => new SystemWidget()) { Category = "Système" },
        new("battery", "Batterie", "Niveau de charge et alimentation.", "\uE83F", [WidgetSize.S], () => new BatteryWidget()) { Category = "Système" },
        new("music", "À l'écoute", "Contrôle la musique en cours (Spotify, navigateur…).", "\uE8D6", [WidgetSize.S, WidgetSize.M], () => new MusicWidget()) { Category = "Personnel" },
        new("notes", "Note", "Un pense-bête à modifier directement.", "\uE70B", [WidgetSize.S, WidgetSize.M, WidgetSize.L], () => new NotesWidget(),
            new OptionDef("title", "Titre", OptionType.Text, "Note")) { Category = "Personnel", Detail = NotesWidget.Summary },
        new("tasks", "Rappels", "Une liste de choses à faire.", "\uE9D5", [WidgetSize.S, WidgetSize.M, WidgetSize.L], () => new TasksWidget(),
            new OptionDef("title", "Titre", OptionType.Text, "Rappels")) { Category = "Personnel", Detail = TasksWidget.Summary },
        new("photos", "Photos", "Diaporama d'un dossier de votre choix.", "\uE8B9", [WidgetSize.S, WidgetSize.M, WidgetSize.L], () => new PhotosWidget(),
            new OptionDef("folder", "Dossier", OptionType.Folder),
            new OptionDef("every", "Changer toutes les", OptionType.Choice, "1 min", [.. PhotosWidget.Periods.Keys])) { Category = "Personnel", Detail = m => Path.GetFileName(m.Get("folder").TrimEnd('\\', '/')) },
        new("countdown", "Compte à rebours", "Les jours avant une date importante.", "\uE7C1", [WidgetSize.S], () => new CountdownWidget(),
            new OptionDef("title", "Événement", OptionType.Text, "Nouvel An"), new OptionDef("date", "Date", OptionType.Date)) { Category = "Temps", Detail = m => m.Get("title", "Nouvel An") },
        Custom.Library.BuiltIn("discord"),
    ];

    public static WidgetKind? Find(string id) => All.FirstOrDefault(k => k.Id == id);

    public static (double W, double H) SizeOf(WidgetSize s) => s switch
    {
        WidgetSize.S => (164, 164), WidgetSize.M => (344, 164), _ => (344, 344)
    };
}
