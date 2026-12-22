using System.Windows.Threading;

namespace Vitrail.Views;

/// <summary>Opens, places and updates the desktop widgets.</summary>
public static class WidgetManager
{
    static readonly Dictionary<string, WidgetWindow> Open = [];
    static Native.WinEventProc? _proc; // kept alive for native code
    static bool _styleQueued;

    public static event Action? ListChanged;
    public static event Action? KindsChanged;
    /// <summary>A widget has just been removed (its name); <see cref="UndoRemove"/> can restore it.</summary>
    public static event Action<string>? Removed;
    /// <summary>“Hidden” or “Locked” has changed, wherever the request came from.</summary>
    public static event Action? StateChanged;

    static (WidgetModel Model, int Index)? _removed;
    public static string? RemovedName => _removed is { } r ? WidgetCatalog.Find(r.Model.Kind)?.Name : null;

    public static void Start()
    {
        Wallpaper.Init();
        Widgets.Custom.Library.Start();
        Widgets.Custom.Library.Changed += OnKindsChanged;
        foreach (var m in Store.Current.Widgets.ToArray())
            if (WidgetCatalog.Find(m.Kind) is not null) Show(m);
        if (Store.Current.Hidden) SetHidden(true);

        Wallpaper.Changed += () => { EnsureOnScreen(); foreach (var w in Open.Values) w.Paint(); };
        Wallpaper.Frame += () => { foreach (var w in Open.Values) if (w.Exposed) w.Paint(); };
        Wallpaper.RunLive(() => Open.Values.Any(w => w.Exposed));
        var poll = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        poll.Tick += async (_, _) => await Wallpaper.PollAsync();
        poll.Start();

        Microsoft.Win32.SystemEvents.UserPreferenceChanged += (_, e) =>
        {
            if (e.Category == Microsoft.Win32.UserPreferenceCategory.General) Application.Current.Dispatcher.BeginInvoke(ApplyStyles);
        };

        var settle = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
        settle.Tick += (_, _) => { settle.Stop(); WidgetWindow.OnForegroundChanged(Open.Values); };
        _proc = (_, _, _, _, _, _, _) => { settle.Stop(); settle.Start(); };
        Native.SetWinEventHook(3, 3, 0, _proc, 0, 0, 0); // EVENT_SYSTEM_FOREGROUND
    }

    static void Show(WidgetModel m)
    {
        var w = new WidgetWindow(m);
        Open[m.Id] = w;
        if (m is { X: int x, Y: int y } && IsVisible(new(x, y, w.Rect.Width, w.Rect.Height))) w.MoveTo(x, y);
        else
        {
            var wa = Native.MonitorAt(0, 0).Work;
            var (sx, sy) = FindSlot(w, wa.Right - w.Rect.Width, wa.Top);
            (m.X, m.Y) = (sx, sy);
            w.MoveTo(sx, sy);
        }
        if (!Store.Current.Hidden) w.Show();
    }

    /// <summary>A custom widget was added, changed or deleted in its folder.</summary>
    static void OnKindsChanged(IReadOnlySet<string> kinds)
    {
        foreach (var m in Store.Current.Widgets.Where(m => kinds.Contains(m.Kind)).ToArray())
        {
            var w = Get(m.Id);
            if (WidgetCatalog.Find(m.Kind) is not { } k)
            {
                // The file is gone: its place and settings are kept in case it comes back.
                if (Open.Remove(m.Id)) w!.Close();
            }
            else if (w is null) Show(m);
            else if (k.Sizes.Contains(m.Size)) w.Rebuild();
            else w.Resize(k.Sizes[0]);
        }
        KindsChanged?.Invoke();
        ListChanged?.Invoke();
    }

    static bool IsVisible(RectI r)
    {
        int cx = r.Left + r.Width / 2, cy = r.Top + r.Height / 2;
        return Native.MonitorAt(cx, cy).Bounds.Contains(cx, cy);
    }

    static void EnsureOnScreen()
    {
        foreach (var w in Open.Values)
            if (!IsVisible(w.Rect)) { var (x, y) = FindSlot(w, w.X, w.Y); w.GlideTo(x, y); }
    }

    /// <summary>Free grid cell closest to (x, y) that doesn't cover another widget.</summary>
    public static (int X, int Y) FindSlot(WidgetWindow w, int x, int y)
    {
        var me = w.Rect;
        var wa = Native.MonitorAt(x + me.Width / 2, y + me.Height / 2).Work;
        double u = me.Width / (w.Model.Size == WidgetSize.S ? 164.0 : 344.0); // pixels per unit, scale included
        double pitch = 90 * u, pad = 16 * u;
        // A gliding widget counts at its destination.
        var others = Open.Values.Where(o => o != w).Select(o => new RectI(o.Model.X ?? o.X, o.Model.Y ?? o.Y, o.Rect.Width, o.Rect.Height)).ToArray();
        (int, int)? best = null;
        double bestD = double.MaxValue;
        for (int i = 0; ; i++)
        {
            int gx = (int)Math.Round(wa.Right - pad - me.Width - i * pitch); // the grid starts from the top-right corner, as on macOS
            if (gx < wa.Left) break;
            for (int j = 0; ; j++)
            {
                int gy = (int)Math.Round(wa.Top + pad + j * pitch);
                if (gy + me.Height > wa.Bottom) break;
                double d = Math.Pow(gx - x, 2) + Math.Pow(gy - y, 2);
                if (d >= bestD) continue;
                var r = new RectI(gx, gy, me.Width, me.Height);
                if (others.Any(o => o.Intersects(r, (int)(pad / 2)))) continue;
                (best, bestD) = ((gx, gy), d);
            }
        }
        return best ?? (Math.Clamp(x, wa.Left, Math.Max(wa.Left, wa.Right - me.Width)), Math.Clamp(y, wa.Top, Math.Max(wa.Top, wa.Bottom - me.Height)));
    }

    public static void Add(string kind, WidgetSize size, Dictionary<string, string>? data = null)
    {
        var m = new WidgetModel { Kind = kind, Size = size, Data = data ?? [] };
        Store.Current.Widgets.Add(m);
        if (Store.Current.Hidden) SetHidden(false);
        Show(m);
        Store.SaveSoon();
        ListChanged?.Invoke();
    }

    public static void Remove(WidgetModel m)
    {
        if (Open.Remove(m.Id, out var w)) w.Close();
        int i = Store.Current.Widgets.IndexOf(m);
        if (i < 0) return;
        Store.Current.Widgets.RemoveAt(i);
        _removed = (m, i); // keeps the text of notes and reminders until Vitrail closes
        Store.SaveSoon();
        ListChanged?.Invoke();
        Removed?.Invoke(RemovedName ?? "Widget");
    }

    /// <summary>Restores the last removed widget, with its data and its place.</summary>
    public static void UndoRemove()
    {
        if (_removed is not { } r) return;
        _removed = null;
        Store.Current.Widgets.Insert(Math.Min(r.Index, Store.Current.Widgets.Count), r.Model);
        Show(r.Model);
        Store.SaveSoon();
        ListChanged?.Invoke();
    }

    /// <summary>A desktop widget's content was recreated: copies shown elsewhere must be redone.</summary>
    internal static void OnRebuilt(WidgetWindow w) { if (Get(w.Model.Id) == w) ListChanged?.Invoke(); }

    /// <summary>Registers a window without showing it (check sheets).</summary>
    internal static void Attach(WidgetWindow w) { Open[w.Model.Id] = w; Store.Current.Widgets.Add(w.Model); }

    public static WidgetWindow? Get(string id) => Open.GetValueOrDefault(id);

    /// <summary>Reapplies the styles; calls close together (sliders) are grouped.</summary>
    public static void ApplyStyles()
    {
        if (_styleQueued) return;
        _styleQueued = true;
        Application.Current.Dispatcher.BeginInvoke(() =>
        {
            _styleQueued = false;
            foreach (var w in Open.Values) w.ApplyStyle();
        }, DispatcherPriority.Background);
    }

    public static void ApplyScale()
    {
        foreach (var w in Open.Values) w.Rebuild();
        // Put everything back in reading order: the old grid no longer has the same pitch.
        var order = Open.Values.OrderBy(w => w.Y).ThenByDescending(w => w.X).ToArray();
        foreach (var w in order) { var (x, y) = FindSlot(w, w.X, w.Y); w.GlideTo(x, y); }
    }

    public static void SetHidden(bool hidden)
    {
        Store.Current.Hidden = hidden;
        foreach (var w in Open.Values) if (hidden) w.Hide(); else w.Show();
        Store.SaveSoon();
        StateChanged?.Invoke();
    }

    public static void SetLocked(bool locked)
    {
        Store.Current.Locked = locked;
        Store.SaveSoon();
        StateChanged?.Invoke();
    }
}
