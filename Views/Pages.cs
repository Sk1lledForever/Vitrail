using System.Globalization;
using System.Windows.Automation;
using System.Windows.Threading;

namespace Vitrail.Views;

/// <summary>“My widgets”, “Gallery” and “Appearance” pages.</summary>
public static class Pages
{
    public static StackPanel Header(string title, string sub) => Ui.Stack(Orientation.Vertical,
        Theme.Label(title, 26, false, FontWeights.SemiBold), Theme.Label(sub, 14, true).Margin(0, 2));

    public static ScrollViewer Scroll(params UIElement[] items) => Scroll(new ScrollViewer(), items);

    public static T Scroll<T>(T v, params UIElement[] items) where T : ScrollViewer
    {
        v.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        v.Focusable = false;
        // The bottom margin leaves room for the temporary message.
        v.Content = Ui.Stack(Orientation.Vertical, items).Margin(20, 14, 20, 76);
        return v;
    }

    // ---- My widgets

    public static ScrollViewer Mine(MainWindow win)
    {
        var head = Ui.Grid("auto", "* auto", Header("My widgets", "The widgets on your desktop."),
            Theme.Button("Add", () => win.Navigate(AppPage.Gallery), true, "\uE710", "Add a widget").At(0, 1)).Margin(0, 0, 0, 16);
        var cards = new CardGrid();
        foreach (var m in Store.Current.Widgets)
            if (WidgetCatalog.Find(m.Kind) is { } k && WidgetManager.Get(m.Id) is { } w) cards.Children.Add(MineCard(win, w, k));

        if (cards.Children.Count == 0)
        {
            var empty = Ui.Stack(Orientation.Vertical, Theme.Glyph("\uECA5", 34).H(HorizontalAlignment.Center),
                Theme.Label("Your desktop is empty", 18, false, FontWeights.SemiBold).H(HorizontalAlignment.Center).Margin(0, 12, 0, 2),
                Theme.Label("Add your first widget from the gallery.", 14, true).H(HorizontalAlignment.Center).Margin(0, 0, 0, 16),
                Theme.Button("Open the gallery", () => win.Navigate(AppPage.Gallery)).H(HorizontalAlignment.Center));
            return Scroll(head, Theme.Card(empty, 48));
        }
        if (!Store.Current.Hidden) return Scroll(head, cards);
        var hidden = Theme.Card(Ui.Grid("auto", "* auto", Theme.Label("The widgets are hidden."),
            Theme.Button("Show", () => WidgetManager.SetHidden(false), name: "Show widgets").At(0, 1)), 12);
        return Scroll(head, hidden, cards);
    }

    static Border MineCard(MainWindow win, WidgetWindow w, WidgetKind k)
    {
        var m = w.Model;
        string detail = k.Detail(m), style = m.Style is null ? "Global style" : Theme.MaterialName(m.Style.Material);
        var name = Theme.Label(detail.Length > 0 ? $"{k.Name} · {detail}" : k.Name, 15, false, FontWeights.SemiBold);
        name.TextWrapping = TextWrapping.NoWrap; name.TextTrimming = TextTrimming.CharacterEllipsis;
        var edit = Theme.Button("Edit", () => win.ShowEditor(w), name: $"Edit {k.Name} {detail}".Trim());
        var del = Theme.Button("Remove", () => WidgetManager.Remove(m), name: $"Remove {k.Name} {detail}".Trim());
        return Tile(Theme.Frame(new Mirror(w, 540, 170, m.Size == WidgetSize.S ? 0.8 : 0.66), 170), name,
            Theme.Label($"{Theme.SizeName(m.Size)} · {style}", 12.5, true),
            Ui.Stack(Orientation.Horizontal, edit.Margin(0, 0, 8), del));
    }

    static Border Tile(Border frame, TextBlock name, TextBlock sub, UIElement actions)
    {
        var c = Theme.Card(Ui.Grid("auto auto * auto", "*", frame, name.Margin(4, 10, 4, 1).At(1),
            sub.V(VerticalAlignment.Top).Margin(4, 0, 4, 10).At(2), ((FrameworkElement)actions).Margin(4, 0, 4, 2).At(3)), 8);
        c.Margin = new(0);
        return c;
    }

    // ---- Gallery

    public static ScrollViewer Gallery(MainWindow win)
    {
        var cards = new CardGrid();
        var all = WidgetCatalog.All.Select(k => (Kind: k, Card: GalleryCard(win, k))).ToArray();
        foreach (var (_, c) in all) cards.Children.Add(c);
        var none = Theme.Label("No widget matches this search.", 14, true).Margin(2, 12);
        string[] categories = ["All", .. new[] { "Time", "Info", "System", "Personal" }.Union(all.Select(x => x.Kind.Category))];
        string cat = categories[0];

        var search = new TextBox { Width = 220, VerticalAlignment = VerticalAlignment.Top };
        AutomationProperties.SetName(search, "Search for a widget");
        var hint = Theme.Label("Search", 14, true).Margin(12);
        hint.IsHitTestVisible = false;
        void Filter()
        {
            string q = search.Text.Trim();
            bool Has(string s) => CultureInfo.CurrentCulture.CompareInfo.IndexOf(s, q, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;
            int n = 0;
            foreach (var (k, c) in all)
            {
                bool on = (cat == categories[0] || k.Category == cat) && (q.Length == 0 || Has(k.Name) || Has(k.Description));
                c.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
                if (on) n++;
            }
            cards.InvalidateMeasure();
            none.Visibility = n == 0 ? Visibility.Visible : Visibility.Collapsed;
            hint.Visibility = search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        search.TextChanged += (_, _) => Filter();
        var chips = new WrapPanel();
        foreach (var c in categories) chips.Children.Add(Theme.Chip(c, "category", c == cat, () => { cat = c; Filter(); }));
        Filter();
        var folder = Theme.Button("My creations", Widgets.Custom.Library.OpenFolder, glyph: "\uE8B7", name: "Open the folder of my creations");
        folder.ToolTip = "Opens the folder where you can create your own widgets";
        return Scroll(Ui.Grid("auto", "* auto", Header("Gallery", "Choose a widget and its size: it goes straight to your desktop."), folder.At(0, 1)).Margin(0, 0, 0, 16),
            Ui.Grid("auto", "* auto", chips, Ui.Grid("auto", "*", search, hint).V(VerticalAlignment.Top).At(0, 1)).Margin(0, 0, 0, 12), cards, none);
    }

    static Border GalleryCard(MainWindow win, WidgetKind k)
    {
        var size = k.Sizes[0];
        var frame = Theme.Frame(new Border(), 190);
        void Preview()
        {
            var p = PreviewStage.Single(540, 190, size switch { WidgetSize.S => 0.95, WidgetSize.M => 0.7, _ => 0.5 }, Store.Current.Style, new WidgetModel { Kind = k.Id, Size = size });
            p.HorizontalAlignment = HorizontalAlignment.Center;
            frame.Child = p;
        }
        Preview();
        var sizes = Ui.Stack(Orientation.Horizontal);
        if (k.Sizes.Length > 1)
            foreach (var s in k.Sizes)
            {
                var c = Theme.Chip(s.ToString(), "size-" + k.Id, s == size, () => { size = s; Preview(); });
                c.ToolTip = Theme.SizeName(s); c.Margin = new(0, 0, 4, 0);
                AutomationProperties.SetName(c, $"{k.Name}, {Theme.SizeName(s)}");
                sizes.Children.Add(c);
            }
        var add = Theme.Button("Add", () => { WidgetManager.Add(k.Id, size); win.Notify($"“{k.Name}” added to the desktop."); }, true, name: "Add " + k.Name);
        return Tile(frame, Theme.Label(k.Name, 15, false, FontWeights.SemiBold), Theme.Label(k.Description, 12.5, true),
            Ui.Grid("auto", "* auto", sizes.V(VerticalAlignment.Center), add.At(0, 1)));
    }

    // ---- Appearance

    public static UIElement Look(MainWindow win)
    {
        static WidgetModel M(string k, WidgetSize s) => new() { Kind = k, Size = s };
        var style = Store.Current.Style;
        PreviewStage? stage = null;
        var editor = new StyleEditor(style, () => new GlassStyle(), "Reset", () =>
        {
            stage?.Apply(style);
            WidgetManager.ApplyStyles();
            Store.SaveSoon();
        }, win.Notify);
        return new PreviewSplit(Scroll(Header("Appearance", "The style of every widget, except those that have their own.").Margin(0, 0, 0, 16), editor), compact =>
        {
            const double g = 14;
            double z = compact ? 0.78 : 0.9, a = 164 * z, b = 344 * z, p = compact ? 14 : 22;
            return stage = compact
                ? new PreviewStage(a + b + g + 2 * p, a + 2 * p, z, style, new(M("clock", WidgetSize.S), p, p), new(M("weather", WidgetSize.M), p + a + g, p))
                : new PreviewStage(b + 2 * p, 3 * a + 2 * g + 2 * p, z, style,
                    new(M("clock", WidgetSize.S), p, p), new(M("calendar", WidgetSize.S), p + b - a, p),
                    new(M("weather", WidgetSize.M), p, p + a + g), new(M("music", WidgetSize.M), p, p + 2 * (a + g)));
        });
    }
}

/// <summary>A widget's options, size and own style, next to its real preview.</summary>
public sealed class EditPage : ContentControl
{
    readonly StackPanel _style = new();
    readonly DispatcherTimer _apply = new() { Interval = TimeSpan.FromMilliseconds(350) };
    readonly PreviewSplit _split;
    readonly Button _back;
    readonly MainWindow _win;

    public WidgetWindow Widget { get; }

    public EditPage(WidgetWindow w, MainWindow win)
    {
        (Widget, _win) = (w, win);
        Focusable = false;
        HorizontalContentAlignment = HorizontalAlignment.Stretch; VerticalContentAlignment = VerticalAlignment.Stretch;
        _apply.Tick += (_, _) => Flush();
        var kind = WidgetCatalog.Find(w.Model.Kind)!;

        _back = Theme.Button("My widgets", () => win.Navigate(AppPage.Mine), glyph: "\uE72B", name: "Back to My widgets");
        _back.ToolTip = "Back (Esc)";
        var opts = new List<UIElement>();
        if (kind.Sizes.Length > 1) opts.Add(Theme.Row("Size", Theme.Combo(kind.Sizes, w.Model.Size, Theme.SizeName, w.Resize)));
        foreach (var o in kind.Options) opts.Add(Option(o));

        var items = new List<UIElement> { _back.H(HorizontalAlignment.Left).Margin(0, 0, 0, 12), Pages.Header(kind.Name, kind.Description).Margin(0, 0, 0, 8) };
        if (opts.Count > 0) items.Add(Theme.Section("Options", [.. opts]));
        items.Add(Theme.Section("Style", Theme.Row("Custom style", Theme.Switch(w.Model.Style is not null, on =>
        {
            w.Model.Style = on ? Store.Current.Style.Clone() : null;
            ShowStyle(); Changed();
        }), "Otherwise, this widget follows the Appearance page.")));
        items.Add(_style);
        items.Add(Theme.Button("Remove from desktop", () => WidgetManager.Remove(w.Model), glyph: "\uE74D").H(HorizontalAlignment.Left).Margin(0, 6));
        ShowStyle();
        Content = _split = new PreviewSplit(Pages.Scroll([.. items]), compact => compact
            ? Theme.Frame(new Mirror(w, 900, 170, 0.8), 170)
            : Theme.Frame(new Mirror(w, 360, 400, 0.95), 400));
    }

    public void FocusBack() => Dispatcher.BeginInvoke(() => _back.Focus(), DispatcherPriority.Input);

    public void RefreshPreview() => _split.Refresh();

    /// <summary>Applies an option that is still pending right away.</summary>
    public void Flush()
    {
        if (!_apply.IsEnabled) return;
        _apply.Stop();
        if (WidgetManager.Get(Widget.Model.Id) == Widget) Widget.Rebuild();
    }

    void Changed() { Store.SaveSoon(); Widget.ApplyStyle(); }

    void ShowStyle()
    {
        _style.Children.Clear();
        if (Widget.Model.Style is { } s)
            _style.Children.Add(new StyleEditor(s, () => Store.Current.Style, "Use the global style", Changed, _win.Notify));
    }

    Grid Option(OptionDef o)
    {
        string cur = Widget.Model.Get(o.Key, o.Default);
        void Set(string v) { Widget.Model.Data[o.Key] = v; Store.SaveSoon(); _apply.Stop(); _apply.Start(); }
        switch (o.Type)
        {
            case OptionType.Bool: return Theme.Row(o.Label, Theme.Switch(cur == "1", v => Set(v ? "1" : "0")));
            case OptionType.Choice: return Theme.Row(o.Label, Theme.Combo(o.Choices!, cur, x => x, Set));
            case OptionType.Date:
                var d = new DatePicker { MinWidth = 170, SelectedDate = DateTime.TryParse(cur, CultureInfo.InvariantCulture, out var v) ? v : new DateTime(DateTime.Today.Year + 1, 1, 1) };
                d.SelectedDateChanged += (_, _) => { if (d.SelectedDate is { } x) Set(x.ToString("yyyy-MM-dd")); };
                return Theme.Row(o.Label, d);
            case OptionType.Folder:
                var path = Theme.Label(cur.Length == 0 ? "Pictures" : cur, 12, true);
                var pick = Theme.Button("Choose…", () =>
                {
                    var dlg = new Microsoft.Win32.OpenFolderDialog { Title = "Photo folder" };
                    if (dlg.ShowDialog(_win) != true) return;
                    Set(dlg.FolderName);
                    path.Text = dlg.FolderName;
                });
                AutomationProperties.SetName(pick, "Choose the photo folder");
                return Ui.Grid("auto", "* auto", Ui.Stack(Orientation.Vertical, Theme.Label(o.Label), path).Margin(0, 3, 16, 3), pick.At(0, 1));
            default:
                var t = new TextBox { Text = cur, MinWidth = 210, VerticalAlignment = VerticalAlignment.Center };
                t.TextChanged += (_, _) => Set(t.Text);
                return Theme.Row(o.Label, t);
        }
    }
}

public sealed class SettingsPage : ScrollViewer
{
    readonly CheckBox _locked, _hidden;
    readonly TextBlock _update = Theme.Label("", 12, true);
    readonly Button _updateButton;

    public SettingsPage()
    {
        var s = Store.Current;
        double[] scales = [0.7, 0.8, 0.9, 1, 1.15, 1.3, 1.5];
        double cur = scales.MinBy(x => Math.Abs(x - s.Scale));
        _locked = Theme.Switch(s.Locked, WidgetManager.SetLocked);
        _hidden = Theme.Switch(s.Hidden, WidgetManager.SetHidden);
        _updateButton = Theme.Button("Check", async () => { if (Updater.State == UpdateState.Ready) Updater.Restart(); else await Updater.Run(); });
        AutomationProperties.SetLiveSetting(_update, AutomationLiveSetting.Polite);
        ShowUpdate();
        Loaded += (_, _) => { Updater.Changed += ShowUpdate; ShowUpdate(); };
        Unloaded += (_, _) => Updater.Changed -= ShowUpdate;
        Pages.Scroll(this, Pages.Header("Settings", "How the app behaves.").Margin(0, 0, 0, 8),
            Theme.Section("Startup",
                Theme.Row("Start Vitrail with Windows", Theme.Switch(AutoStart.Enabled, v => AutoStart.Enabled = v))),
            Theme.Section("Desktop",
                Theme.Row("Widget size", Theme.Combo(scales, cur, x => $"{x * 100:0}%", v => { s.Scale = v; Store.SaveSoon(); WidgetManager.ApplyScale(); })),
                Theme.Row("Snap to grid", Theme.Switch(s.Snap, v => { s.Snap = v; Store.SaveSoon(); }), "Widgets line up without overlapping."),
                Theme.Row("Lock positions", _locked, "Prevents accidental moves."),
                Theme.Row("Hide all widgets", _hidden)),
            Theme.Section("Performance",
                Theme.Row("Animated wallpaper tracking", Theme.Combo([0.1, 0.5, 2, 10], s.LivePeriod,
                    x => x switch { 0.1 => "Smooth (10 frames/s)", 0.5 => "Balanced (2 frames/s)", 2 => "Light (every 2 s)", _ => "Minimal (every 10 s)" },
                    v => { s.LivePeriod = v; Store.SaveSoon(); }), "Wallpaper Engine, Lively… Paused when the widgets are covered.")),
            Theme.Section("Updates",
                Theme.Row("Update automatically", Theme.Switch(s.AutoUpdate, v => { s.AutoUpdate = v; Store.SaveSoon(); }), "Vitrail checks GitHub every six hours and restarts once its window is closed."),
                Ui.Grid("auto", "* auto", Ui.Stack(Orientation.Vertical, Theme.Label($"Version {Updater.Current}"), _update).V(VerticalAlignment.Center).Margin(0, 3, 16, 3), _updateButton.At(0, 1))),
            Theme.Label($"Vitrail {typeof(Program).Assembly.GetName().Version?.ToString(3)} · Weather: Open-Meteo.com (CC BY 4.0), which only receives the chosen city.", 12, true).Margin(2, 8));
    }

    void ShowUpdate()
    {
        _update.Text = Updater.Supported ? Updater.Message : "Development build: no updates.";
        _update.Visibility = _update.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        _updateButton.Content = Updater.State == UpdateState.Ready ? "Restart" : "Check";
        AutomationProperties.SetName(_updateButton, Updater.State == UpdateState.Ready ? "Restart Vitrail" : "Check for updates");
        _updateButton.IsEnabled = Updater.Supported && Updater.State is not (UpdateState.Checking or UpdateState.Downloading);
    }

    /// <summary>Picks up the state changed elsewhere (notification area, right click on a widget).</summary>
    public void Sync() => (_locked.IsChecked, _hidden.IsChecked) = (Store.Current.Locked, Store.Current.Hidden);
}
