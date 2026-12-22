using System.Windows.Automation;

namespace Vitrail.Views;

/// <summary>
/// Réglages d'un <see cref="GlassStyle"/> : l'essentiel d'abord, l'optique sous « Avancé ».
/// Les contrôles sont créés une fois puis resynchronisés, pour garder le focus et le défilement.
/// </summary>
public sealed class StyleEditor : StackPanel
{
    static readonly string[] Swatches = ["#3B82F6", "#5E5CE6", "#BF5AF2", "#FF375F", "#FF453A", "#FF9F0A", "#FFD60A", "#30D158", "#40C8E0", "#8E8E93", "#1C1C1E", "#FFFFFF"];
    static string[]? _fonts;
    static bool _advanced; // « Avancé » reste ouvert d'une page à l'autre

    readonly GlassStyle _s;
    readonly Action _changed;
    readonly List<Action> _sync = [];
    bool _syncing;

    /// <param name="style">Style modifié sur place.</param>
    /// <param name="baseline">Style de référence repris par le bouton de réinitialisation.</param>
    /// <param name="resetName">Texte de ce bouton.</param>
    /// <param name="changed">Appelé après chaque modification.</param>
    /// <param name="notify">Affiche un message avec une annulation possible.</param>
    public StyleEditor(GlassStyle style, Func<GlassStyle> baseline, string resetName, Action changed, Action<string, Action?> notify)
    {
        (_s, _changed) = (style, changed);

        var tiles = new WrapPanel();
        foreach (var m in Enum.GetValues<Material>()) tiles.Children.Add(Tile(m));
        Children.Add(Theme.Section("Matière", tiles));

        var tint = ColorRow("Teinte du verre", () => _s.Tint, v => _s.Tint = v);
        _sync.Add(() => tint.Visibility = _s.Material is Material.Tinted or Material.Solid ? Visibility.Visible : Visibility.Collapsed);
        Children.Add(Theme.Section("Couleurs", tint, ColorRow("Accent (trotteuse, titres, jour)", () => _s.Accent, v => _s.Accent = v)));

        _fonts ??= [.. Fonts.SystemFontFamilies.Select(f => f.Source).Append(GlassStyle.DefaultFont).Distinct().Order()];
        Children.Add(Theme.Section("Texte et forme",
            Theme.Row("Couleur du texte", Combo(Enum.GetValues<TextMode>(), () => _s.Text,
                t => t switch { TextMode.Auto => "Auto (selon le fond)", TextMode.Light => "Toujours clair", _ => "Toujours sombre" }, v => _s.Text = v)),
            Theme.Row("Police", Combo(_fonts, () => _s.Font, f => f, v => _s.Font = v)),
            Slide("Arrondi", 0, 82, () => _s.Radius, v => _s.Radius = v, Num),
            Slide("Ombre", 0, 1, () => _s.Shadow, v => _s.Shadow = v, Pct)));

        var opacity = Slide("Intensité de la teinte", 0, 1, () => _s.TintOpacity, v => _s.TintOpacity = v, Pct);
        _sync.Add(() => ((TextBlock)opacity.Children[0]).Text = _s.Material == Material.Solid ? "Opacité" : "Intensité de la teinte");
        var advanced = new Expander
        {
            Header = "Avancé : optique du verre", IsExpanded = _advanced, Margin = new(0, 6, 0, 14), HorizontalAlignment = HorizontalAlignment.Stretch,
            Content = Ui.Stack(Orientation.Vertical, opacity,
                Slide("Flou", 0, 40, () => _s.Blur, v => _s.Blur = v, Num),
                Slide("Réfraction", 0, 3, () => _s.Refraction, v => _s.Refraction = v, Pct),
                Slide("Épaisseur du bord", 4, 60, () => _s.Bezel, v => _s.Bezel = v, Num),
                Slide("Dispersion", 0, 1, () => _s.Dispersion, v => _s.Dispersion = v, Pct),
                Slide("Reflets", 0, 1, () => _s.Specular, v => _s.Specular = v, Pct),
                Slide("Saturation", 0, 2.5, () => _s.Saturation, v => _s.Saturation = v, Pct)),
        };
        advanced.Expanded += (_, _) => _advanced = true;
        advanced.Collapsed += (_, _) => _advanced = false;
        Children.Add(advanced);

        Children.Add(Theme.Button(resetName, () =>
        {
            var before = _s.Clone();
            Copy(baseline(), _s);
            Sync(); _changed();
            notify("Style réinitialisé.", () => { Copy(before, _s); Sync(); _changed(); });
        }, glyph: "\uE777").H(HorizontalAlignment.Left));
        Sync();
    }

    static string Pct(double v) => $"{v * 100:0} %";
    static string Num(double v) => $"{v:0}";

    static void Copy(GlassStyle from, GlassStyle to)
    {
        foreach (var p in typeof(GlassStyle).GetProperties())
            if (p.CanWrite) p.SetValue(to, p.GetValue(from));
    }

    /// <summary>Remet chaque contrôle en accord avec le style, sans déclencher de modification.</summary>
    void Sync()
    {
        _syncing = true;
        try { foreach (var a in _sync) a(); }
        finally { _syncing = false; }
    }

    static void Select(Button b, string name, bool on)
    {
        AutomationProperties.SetName(b, name + (on ? " (sélectionné)" : ""));
        if (on) b.SetResourceReference(Control.BorderBrushProperty, "AccentFillColorDefaultBrush");
        else b.BorderBrush = Brushes.Transparent;
    }

    Button Tile(Material m)
    {
        GlassStyle Sample()
        {
            var st = _s.Clone();
            if (m != _s.Material) st.ApplyMaterial(m);
            st.Radius = 32;
            return st;
        }
        var stage = PreviewStage.Single(86, 64, 0.29, Sample(), new WidgetModel());
        var name = Theme.Label(Theme.MaterialName(m), 12).H(HorizontalAlignment.Center).Margin(0, 5);
        var b = new Button { Content = Ui.Stack(Orientation.Vertical, stage, name), Padding = new(5), Margin = new(0, 0, 6, 6), BorderThickness = new(2) };
        b.Click += (_, _) => { _s.ApplyMaterial(m); Sync(); _changed(); };
        _sync.Add(() =>
        {
            bool on = m == _s.Material;
            Select(b, Theme.MaterialName(m), on);
            name.FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal;
            stage.Apply(Sample());
        });
        return b;
    }

    ComboBox Combo<T>(T[] items, Func<T> get, Func<T, string> name, Action<T> set)
    {
        var c = Theme.Combo(items, get(), name, v => { if (_syncing) return; set(v); _changed(); });
        _sync.Add(() => c.SelectedIndex = Array.IndexOf(items, get()));
        return c;
    }

    Grid Slide(string label, double min, double max, Func<double> get, Action<double> set, Func<double, string> fmt)
    {
        var val = Theme.Label(fmt(get()), 13, true).H(HorizontalAlignment.Right);
        var s = new Slider { Minimum = min, Maximum = max, Value = get(), SmallChange = (max - min) / 100, LargeChange = (max - min) / 10, IsMoveToPointEnabled = true, VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(s, label);
        s.ValueChanged += (_, e) =>
        {
            val.Text = fmt(e.NewValue);
            if (_syncing) return;
            set(e.NewValue); _changed();
        };
        _sync.Add(() => { s.Value = get(); val.Text = fmt(get()); });
        return Ui.Grid("38", "160 * 54", Theme.Label(label), s.At(0, 1), val.At(0, 2));
    }

    StackPanel ColorRow(string label, Func<string> get, Action<string> set)
    {
        var wrap = new WrapPanel { Margin = new(0, 4, 0, 8) };
        void Pick(string hex) { set(hex); Sync(); _changed(); }
        (Button B, Border Dot) Add(string tip, Action act)
        {
            var dot = new Border { Width = 24, Height = 24, CornerRadius = new(12), BorderThickness = new(1), BorderBrush = new SolidColorBrush(Color.FromArgb(70, 128, 128, 128)) };
            var b = new Button { Content = dot, Padding = new(3), Margin = new(0, 0, 3, 3), MinWidth = 0, MinHeight = 0, Background = Brushes.Transparent, BorderThickness = new(2), ToolTip = tip };
            b.Click += (_, _) => act();
            wrap.Children.Add(b);
            return (b, dot);
        }
        static SolidColorBrush Fill(string hex) => new(GlassStyle.Parse(hex, Colors.Gray));
        foreach (var h in Swatches)
        {
            var (b, dot) = Add(h, () => Pick(h));
            dot.Background = Fill(h);
            _sync.Add(() => Select(b, h, h.Equals(get(), StringComparison.OrdinalIgnoreCase)));
        }
        var (own, ownDot) = Add("", () => { }); // couleur choisie hors de la palette
        _sync.Add(() =>
        {
            string h = get();
            own.Visibility = Swatches.Contains(h, StringComparer.OrdinalIgnoreCase) ? Visibility.Collapsed : Visibility.Visible;
            ownDot.Background = Fill(h);
            own.ToolTip = h;
            Select(own, h, true);
        });
        wrap.Children.Add(Theme.Button("Autre…", () =>
        {
            var c = GlassStyle.Parse(get(), Colors.Gray);
            using var d = new System.Windows.Forms.ColorDialog { FullOpen = true, Color = System.Drawing.Color.FromArgb(c.R, c.G, c.B) };
            if (d.ShowDialog() == System.Windows.Forms.DialogResult.OK) Pick($"#{d.Color.R:X2}{d.Color.G:X2}{d.Color.B:X2}");
        }, name: label + " : autre couleur").Margin(4, 0, 0, 3));
        return Ui.Stack(Orientation.Vertical, Theme.Label(label), wrap);
    }
}
