using System.Globalization;
using System.Windows.Automation;
using System.Windows.Threading;

namespace Vitrail.Views;

/// <summary>Pages « Mes widgets », « Galerie » et « Apparence ».</summary>
public static class Pages
{
    public static StackPanel Header(string title, string sub) => Ui.Stack(Orientation.Vertical,
        Theme.Label(title, 26, false, FontWeights.SemiBold), Theme.Label(sub, 14, true).Margin(0, 2));

    public static ScrollViewer Scroll(params UIElement[] items) => Scroll(new ScrollViewer(), items);

    public static T Scroll<T>(T v, params UIElement[] items) where T : ScrollViewer
    {
        v.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        v.Focusable = false;
        // La marge basse laisse la place au message temporaire.
        v.Content = Ui.Stack(Orientation.Vertical, items).Margin(20, 14, 20, 76);
        return v;
    }

    // ---- Mes widgets

    public static ScrollViewer Mine(MainWindow win)
    {
        var head = Ui.Grid("auto", "* auto", Header("Mes widgets", "Les widgets posés sur le bureau."),
            Theme.Button("Ajouter", () => win.Navigate(AppPage.Gallery), true, "\uE710", "Ajouter un widget").At(0, 1)).Margin(0, 0, 0, 16);
        var cards = new CardGrid();
        foreach (var m in Store.Current.Widgets)
            if (WidgetCatalog.Find(m.Kind) is { } k && WidgetManager.Get(m.Id) is { } w) cards.Children.Add(MineCard(win, w, k));

        if (cards.Children.Count == 0)
        {
            var empty = Ui.Stack(Orientation.Vertical, Theme.Glyph("\uECA5", 34).H(HorizontalAlignment.Center),
                Theme.Label("Votre bureau est vide", 18, false, FontWeights.SemiBold).H(HorizontalAlignment.Center).Margin(0, 12, 0, 2),
                Theme.Label("Ajoutez un premier widget depuis la galerie.", 14, true).H(HorizontalAlignment.Center).Margin(0, 0, 0, 16),
                Theme.Button("Ouvrir la galerie", () => win.Navigate(AppPage.Gallery)).H(HorizontalAlignment.Center));
            return Scroll(head, Theme.Card(empty, 48));
        }
        if (!Store.Current.Hidden) return Scroll(head, cards);
        var hidden = Theme.Card(Ui.Grid("auto", "* auto", Theme.Label("Les widgets sont masqués."),
            Theme.Button("Afficher", () => WidgetManager.SetHidden(false), name: "Afficher les widgets").At(0, 1)), 12);
        return Scroll(head, hidden, cards);
    }

    static Border MineCard(MainWindow win, WidgetWindow w, WidgetKind k)
    {
        var m = w.Model;
        string detail = k.Detail(m), style = m.Style is null ? "Style global" : Theme.MaterialName(m.Style.Material);
        var name = Theme.Label(detail.Length > 0 ? $"{k.Name} · {detail}" : k.Name, 15, false, FontWeights.SemiBold);
        name.TextWrapping = TextWrapping.NoWrap; name.TextTrimming = TextTrimming.CharacterEllipsis;
        var edit = Theme.Button("Modifier", () => win.ShowEditor(w), name: $"Modifier {k.Name} {detail}".Trim());
        var del = Theme.Button("Retirer", () => WidgetManager.Remove(m), name: $"Retirer {k.Name} {detail}".Trim());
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

    // ---- Galerie

    public static ScrollViewer Gallery(MainWindow win)
    {
        var cards = new CardGrid();
        var all = WidgetCatalog.All.Select(k => (Kind: k, Card: GalleryCard(win, k))).ToArray();
        foreach (var (_, c) in all) cards.Children.Add(c);
        var none = Theme.Label("Aucun widget ne correspond à cette recherche.", 14, true).Margin(2, 12);
        string[] categories = ["Tous", .. new[] { "Temps", "Infos", "Système", "Personnel" }.Union(all.Select(x => x.Kind.Category))];
        string cat = categories[0];

        var search = new TextBox { Width = 220, VerticalAlignment = VerticalAlignment.Top };
        AutomationProperties.SetName(search, "Rechercher un widget");
        var hint = Theme.Label("Rechercher", 14, true).Margin(12);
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
        foreach (var c in categories) chips.Children.Add(Theme.Chip(c, "categorie", c == cat, () => { cat = c; Filter(); }));
        Filter();
        var folder = Theme.Button("Mes créations", Widgets.Custom.Library.OpenFolder, glyph: "\uE8B7", name: "Ouvrir le dossier de mes créations");
        folder.ToolTip = "Ouvre le dossier où créer vos propres widgets";
        return Scroll(Ui.Grid("auto", "* auto", Header("Galerie", "Choisissez un widget et sa taille : il se pose sur le bureau."), folder.At(0, 1)).Margin(0, 0, 0, 16),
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
                var c = Theme.Chip(s.ToString(), "taille-" + k.Id, s == size, () => { size = s; Preview(); });
                c.ToolTip = Theme.SizeName(s); c.Margin = new(0, 0, 4, 0);
                AutomationProperties.SetName(c, $"{k.Name}, {Theme.SizeName(s)}");
                sizes.Children.Add(c);
            }
        var add = Theme.Button("Ajouter", () => { WidgetManager.Add(k.Id, size); win.Notify($"« {k.Name} » ajouté au bureau."); }, true, name: "Ajouter " + k.Name);
        return Tile(frame, Theme.Label(k.Name, 15, false, FontWeights.SemiBold), Theme.Label(k.Description, 12.5, true),
            Ui.Grid("auto", "* auto", sizes.V(VerticalAlignment.Center), add.At(0, 1)));
    }

    // ---- Apparence

    public static UIElement Look(MainWindow win)
    {
        static WidgetModel M(string k, WidgetSize s) => new() { Kind = k, Size = s };
        var style = Store.Current.Style;
        PreviewStage? stage = null;
        var editor = new StyleEditor(style, () => new GlassStyle(), "Réinitialiser", () =>
        {
            stage?.Apply(style);
            WidgetManager.ApplyStyles();
            Store.SaveSoon();
        }, win.Notify);
        return new PreviewSplit(Scroll(Header("Apparence", "Le style de tous les widgets, sauf ceux qui ont le leur.").Margin(0, 0, 0, 16), editor), compact =>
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

/// <summary>Options, taille et style propre d'un widget, à côté de son aperçu réel.</summary>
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

        _back = Theme.Button("Mes widgets", () => win.Navigate(AppPage.Mine), glyph: "\uE72B", name: "Retour à Mes widgets");
        _back.ToolTip = "Retour (Échap)";
        var opts = new List<UIElement>();
        if (kind.Sizes.Length > 1) opts.Add(Theme.Row("Taille", Theme.Combo(kind.Sizes, w.Model.Size, Theme.SizeName, w.Resize)));
        foreach (var o in kind.Options) opts.Add(Option(o));

        var items = new List<UIElement> { _back.H(HorizontalAlignment.Left).Margin(0, 0, 0, 12), Pages.Header(kind.Name, kind.Description).Margin(0, 0, 0, 8) };
        if (opts.Count > 0) items.Add(Theme.Section("Options", [.. opts]));
        items.Add(Theme.Section("Style", Theme.Row("Style personnalisé", Theme.Switch(w.Model.Style is not null, on =>
        {
            w.Model.Style = on ? Store.Current.Style.Clone() : null;
            ShowStyle(); Changed();
        }), "Sinon, ce widget suit la page Apparence.")));
        items.Add(_style);
        items.Add(Theme.Button("Retirer du bureau", () => WidgetManager.Remove(w.Model), glyph: "\uE74D").H(HorizontalAlignment.Left).Margin(0, 6));
        ShowStyle();
        Content = _split = new PreviewSplit(Pages.Scroll([.. items]), compact => compact
            ? Theme.Frame(new Mirror(w, 900, 170, 0.8), 170)
            : Theme.Frame(new Mirror(w, 360, 400, 0.95), 400));
    }

    public void FocusBack() => Dispatcher.BeginInvoke(() => _back.Focus(), DispatcherPriority.Input);

    public void RefreshPreview() => _split.Refresh();

    /// <summary>Applique tout de suite une option encore en attente.</summary>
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
            _style.Children.Add(new StyleEditor(s, () => Store.Current.Style, "Reprendre le style global", Changed, _win.Notify));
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
                var path = Theme.Label(cur.Length == 0 ? "Images" : cur, 12, true);
                var pick = Theme.Button("Choisir…", () =>
                {
                    var dlg = new Microsoft.Win32.OpenFolderDialog { Title = "Dossier de photos" };
                    if (dlg.ShowDialog(_win) != true) return;
                    Set(dlg.FolderName);
                    path.Text = dlg.FolderName;
                });
                AutomationProperties.SetName(pick, "Choisir le dossier de photos");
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
        _updateButton = Theme.Button("Rechercher", async () => { if (Updater.State == UpdateState.Ready) Updater.Restart(); else await Updater.Run(); });
        AutomationProperties.SetLiveSetting(_update, AutomationLiveSetting.Polite);
        ShowUpdate();
        Loaded += (_, _) => { Updater.Changed += ShowUpdate; ShowUpdate(); };
        Unloaded += (_, _) => Updater.Changed -= ShowUpdate;
        Pages.Scroll(this, Pages.Header("Réglages", "Comportement de l'application.").Margin(0, 0, 0, 8),
            Theme.Section("Démarrage",
                Theme.Row("Lancer Vitrail au démarrage de Windows", Theme.Switch(AutoStart.Enabled, v => AutoStart.Enabled = v))),
            Theme.Section("Bureau",
                Theme.Row("Taille des widgets", Theme.Combo(scales, cur, x => $"{x * 100:0} %", v => { s.Scale = v; Store.SaveSoon(); WidgetManager.ApplyScale(); })),
                Theme.Row("Aligner sur la grille", Theme.Switch(s.Snap, v => { s.Snap = v; Store.SaveSoon(); }), "Les widgets se rangent sans se chevaucher."),
                Theme.Row("Verrouiller les positions", _locked, "Empêche les déplacements accidentels."),
                Theme.Row("Masquer tous les widgets", _hidden)),
            Theme.Section("Performances",
                Theme.Row("Suivi des fonds animés", Theme.Combo([0.1, 0.5, 2, 10], s.LivePeriod,
                    x => x switch { 0.1 => "Fluide (10 images/s)", 0.5 => "Équilibré (2 images/s)", 2 => "Économe (toutes les 2 s)", _ => "Minimal (toutes les 10 s)" },
                    v => { s.LivePeriod = v; Store.SaveSoon(); }), "Wallpaper Engine, Lively… En pause quand les widgets sont recouverts.")),
            Theme.Section("Mises à jour",
                Theme.Row("Mettre à jour automatiquement", Theme.Switch(s.AutoUpdate, v => { s.AutoUpdate = v; Store.SaveSoon(); }), "Vitrail interroge GitHub toutes les six heures et redémarre quand sa fenêtre est fermée."),
                Ui.Grid("auto", "* auto", Ui.Stack(Orientation.Vertical, Theme.Label($"Version {Updater.Current}"), _update).V(VerticalAlignment.Center).Margin(0, 3, 16, 3), _updateButton.At(0, 1))),
            Theme.Label($"Vitrail {typeof(Program).Assembly.GetName().Version?.ToString(3)} · Météo : Open-Meteo.com (CC BY 4.0), qui reçoit uniquement la ville choisie.", 12, true).Margin(2, 8));
    }

    void ShowUpdate()
    {
        _update.Text = Updater.Supported ? Updater.Message : "Version de développement : pas de mise à jour.";
        _update.Visibility = _update.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        _updateButton.Content = Updater.State == UpdateState.Ready ? "Redémarrer" : "Rechercher";
        AutomationProperties.SetName(_updateButton, Updater.State == UpdateState.Ready ? "Redémarrer Vitrail" : "Rechercher une mise à jour");
        _updateButton.IsEnabled = Updater.Supported && Updater.State is not (UpdateState.Checking or UpdateState.Downloading);
    }

    /// <summary>Reprend l'état changé ailleurs (zone de notification, clic droit sur un widget).</summary>
    public void Sync() => (_locked.IsChecked, _hidden.IsChecked) = (Store.Current.Locked, Store.Current.Hidden);
}
