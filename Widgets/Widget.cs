using System.Windows.Threading;

namespace Vitrail.Widgets;

/// <summary>Base of a widget: content only, the glass is drawn by <see cref="WidgetSurface"/>.</summary>
public abstract class Widget : Grid
{
    DispatcherTimer? _timer;

    public WidgetModel Model { get; private set; } = new();
    /// <summary>Gallery preview: made-up data, no requests, no writes.</summary>
    public bool Preview { get; private set; }
    public WidgetSize Format => Model.Size;

    /// <summary>The content fills the whole surface (photo).</summary>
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
    public string Category { get; init; } = "Info";
    /// <summary>What tells two widgets of the same kind apart: start of the note, city, title…</summary>
    public Func<WidgetModel, string> Detail { get; init; } = _ => "";
}

public static class WidgetCatalog
{
    static readonly string[] Cities = [.. WorldClockWidget.Zones.Keys];

    /// <summary>Vitrail's widgets, then those in the “widgets” folder.</summary>
    public static IEnumerable<WidgetKind> All => BuiltIn.Concat(Custom.Library.Kinds);

    static readonly WidgetKind[] BuiltIn =
    [
        new("clock", "Clock", "Analogue face with a second hand.", "\uE823", [WidgetSize.S, WidgetSize.L], () => new ClockWidget(),
            new OptionDef("numbers", "Show numbers", OptionType.Bool, "1"),
            new OptionDef("seconds", "Show second hand", OptionType.Bool, "1")) { Category = "Time" },
        new("digital", "Digital clock", "The time in large digits and today's date.", "\uE916", [WidgetSize.S, WidgetSize.M], () => new DigitalWidget(),
            new OptionDef("h12", "12-hour format", OptionType.Bool, "0")) { Category = "Time" },
        new("world", "World clocks", "Four cities at a glance.", "\uE774", [WidgetSize.M], () => new WorldClockWidget(),
            new OptionDef("c1", "City 1", OptionType.Choice, "Paris", Cities), new OptionDef("c2", "City 2", OptionType.Choice, "New York", Cities),
            new OptionDef("c3", "City 3", OptionType.Choice, "Tokyo", Cities), new OptionDef("c4", "City 4", OptionType.Choice, "Sydney", Cities)) { Category = "Time" },
        new("calendar", "Calendar", "The current month, with today highlighted.", "\uE787", [WidgetSize.S, WidgetSize.M], () => new CalendarWidget()) { Category = "Time" },
        new("weather", "Weather", "Conditions and forecast (Open-Meteo).", "\uE706", [WidgetSize.S, WidgetSize.M, WidgetSize.L], () => new WeatherWidget(),
            new OptionDef("city", "City", OptionType.Text, "Paris"),
            new OptionDef("unit", "Unit", OptionType.Choice, "°C", ["°C", "°F"])) { Detail = m => m.Get("city", "Paris") },
        new("system", "System", "Processor, memory and disk.", "\uE9D9", [WidgetSize.S, WidgetSize.M, WidgetSize.L], () => new SystemWidget()) { Category = "System" },
        new("battery", "Battery", "Charge level and power source.", "\uE83F", [WidgetSize.S], () => new BatteryWidget()) { Category = "System" },
        new("music", "Now playing", "Controls the music being played (Spotify, browser…).", "\uE8D6", [WidgetSize.S, WidgetSize.M], () => new MusicWidget()) { Category = "Personal" },
        new("notes", "Note", "A sticky note you can edit in place.", "\uE70B", [WidgetSize.S, WidgetSize.M, WidgetSize.L], () => new NotesWidget(),
            new OptionDef("title", "Title", OptionType.Text, "Note")) { Category = "Personal", Detail = NotesWidget.Summary },
        new("tasks", "Reminders", "A list of things to do.", "\uE9D5", [WidgetSize.S, WidgetSize.M, WidgetSize.L], () => new TasksWidget(),
            new OptionDef("title", "Title", OptionType.Text, "Reminders")) { Category = "Personal", Detail = TasksWidget.Summary },
        new("photos", "Photos", "Slideshow of a folder of your choice.", "\uE8B9", [WidgetSize.S, WidgetSize.M, WidgetSize.L], () => new PhotosWidget(),
            new OptionDef("folder", "Folder", OptionType.Folder),
            new OptionDef("every", "Change every", OptionType.Choice, "1 min", [.. PhotosWidget.Periods.Keys])) { Category = "Personal", Detail = m => Path.GetFileName(m.Get("folder").TrimEnd('\\', '/')) },
        new("countdown", "Countdown", "The days until an important date.", "\uE7C1", [WidgetSize.S], () => new CountdownWidget(),
            new OptionDef("title", "Event", OptionType.Text, "New Year"), new OptionDef("date", "Date", OptionType.Date)) { Category = "Time", Detail = m => m.Get("title", "New Year") },
        Custom.Library.BuiltIn("discord"),
    ];

    public static WidgetKind? Find(string id) => All.FirstOrDefault(k => k.Id == id);

    public static (double W, double H) SizeOf(WidgetSize s) => s switch
    {
        WidgetSize.S => (164, 164), WidgetSize.M => (344, 164), _ => (344, 344)
    };
}
