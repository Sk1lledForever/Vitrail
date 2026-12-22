using System.Windows.Media.Effects;

namespace Vitrail.Views;

/// <summary>Un widget complet : plaque de verre + contenu, utilisable sur le bureau comme dans les aperçus.</summary>
public sealed class WidgetSurface : Grid
{
    const double Shadow = 28, Padding = 17;

    readonly Image _glass = new() { Stretch = Stretch.Fill };
    readonly GlassRenderer _renderer = new();
    readonly Decorator _host = new();
    readonly System.Windows.Shapes.Path _rim = new() { StrokeThickness = 1.2, IsHitTestVisible = false };
    readonly double _w, _h, _scale;
    GlassStyle _style = new();
    bool? _darkText;
    double _paletteLum = -1;

    public Widget? Widget { get; }
    public double Dpi { get; private set; } = 1;
    /// <summary>Taille du verre et marge d'ombre, en pixels physiques.</summary>
    public int GlassW { get; private set; }
    public int GlassH { get; private set; }
    public int Pad { get; private set; }

    public WidgetSurface(WidgetModel model, GlassStyle style, double scale, bool preview)
    {
        (_w, _h) = WidgetCatalog.SizeOf(model.Size);
        _scale = scale;
        Widget = WidgetCatalog.Find(model.Kind)?.Create();
        _host.LayoutTransform = new ScaleTransform(scale, scale);
        SetPalette(false, style);
        if (Widget is not null)
        {
            _host.Child = Widget;
            Widget.Init(model, preview);
        }
        else _host.Child = Ui.Text("Aa", 64, "Fg", FontWeights.SemiBold, HorizontalAlignment.Center).V(VerticalAlignment.Center);
        Children.Add(_glass);
        Children.Add(_host);
        Children.Add(_rim);
        Configure(style, 1);
    }

    public void Configure(GlassStyle style, double dpi)
    {
        _style = style;
        Dpi = dpi;
        double s = dpi * _scale;
        GlassW = (int)Math.Round(_w * s); GlassH = (int)Math.Round(_h * s); Pad = (int)Math.Ceiling(Shadow * s);
        _renderer.Configure(GlassW, GlassH, Pad, s, style);
        _glass.Source = _renderer.Bitmap;
        Width = (GlassW + 2 * Pad) / dpi;
        Height = (GlassH + 2 * Pad) / dpi;

        double pad = Pad / dpi, inner = Widget?.FullBleed == true ? 0 : Padding * _scale;
        _host.Margin = new(pad + inner);
        _host.Clip = null;
        _rim.Data = null;
        if (Widget?.FullBleed == true)
        {
            var g = Squircle.Geometry(_w, _h, style.Radius);
            Widget.Clip = g;
            _rim.Data = Squircle.Geometry(_w * _scale - 1, _h * _scale - 1, style.Radius * _scale);
            _rim.Margin = new(pad + 0.5);
            byte a = (byte)(200 * style.Specular);
            _rim.Stroke = new LinearGradientBrush(
                [new(Color.FromArgb(a, 255, 255, 255), 0), new(Color.FromArgb((byte)(a / 6), 255, 255, 255), .5), new(Color.FromArgb((byte)(a / 1.5), 255, 255, 255), 1)], 55);
        }
        System.Windows.Documents.TextElement.SetFontFamily(this, new FontFamily($"{style.Font}, Segoe UI"));
        _darkText = null;
    }

    public void Render(Backdrop bd, int x, int y)
    {
        _renderer.Render(bd, x, y);
        double l = _renderer.Luminance;
        bool dark = _style.Text switch
        {
            TextMode.Dark => true, TextMode.Light => false,
            // Sur un verre teinté, le blanc reste préférable plus longtemps. Hystérésis : pas de clignotement en glissant.
            _ => l > (_style.Resolved == Material.Tinted ? 0.62 : 0.56) + (_darkText switch { true => -0.04, false => 0.04, _ => 0 }),
        };
        if (dark == _darkText && Math.Abs(l - _paletteLum) < 0.05) return;
        _darkText = dark;
        _paletteLum = l;
        SetPalette(dark, _style, l);
        _host.Effect = _style.Resolved == Material.Clear && Widget?.FullBleed != true
            ? new DropShadowEffect { BlurRadius = dark ? 7 : 5, ShadowDepth = 0, Opacity = dark ? 0.3 : 0.85, Color = dark ? Colors.White : Colors.Black }
            : null;
    }

    void SetPalette(bool dark, GlassStyle st, double lum = 0)
    {
        var c = dark ? Color.FromRgb(16, 16, 20) : Colors.White;
        SolidColorBrush B(Color k, double a = 1) { var b = new SolidColorBrush(Color.FromArgb((byte)(a * 255), k.R, k.G, k.B)); b.Freeze(); return b; }
        var accent = GlassStyle.Parse(st.Accent, Colors.Orange);
        Resources["Fg"] = B(c);
        Resources["Fg2"] = B(c, dark ? 0.66 : 0.74);
        Resources["Fg3"] = B(c, dark ? 0.15 : 0.24);
        Resources["Cloud"] = dark ? B(Color.FromRgb(116, 134, 158)) : B(Colors.White, 0.95);
        Resources["Accent"] = B(accent);
        Resources["AccentText"] = B(Readable(accent, c, lum));
        Resources["OnAccent"] = B(0.299 * accent.R + 0.587 * accent.G + 0.114 * accent.B > 165 ? Color.FromRgb(16, 16, 20) : Colors.White);
    }

    /// <summary>Rapproche l'accent de la couleur du texte jusqu'à un contraste d'au moins 3:1 avec le verre.</summary>
    static Color Readable(Color accent, Color text, double glass)
    {
        static double Lin(double v) => v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
        double bg = Lin(glass);
        for (double k = 0; ; k += 0.1)
        {
            var c = Color.FromRgb((byte)(accent.R + (text.R - accent.R) * k), (byte)(accent.G + (text.G - accent.G) * k), (byte)(accent.B + (text.B - accent.B) * k));
            double l = 0.2126 * Lin(c.R / 255.0) + 0.7152 * Lin(c.G / 255.0) + 0.0722 * Lin(c.B / 255.0);
            if (k > 0.85 || (Math.Max(l, bg) + 0.05) / (Math.Min(l, bg) + 0.05) >= 3) return c;
        }
    }
}

public sealed record StageItem(WidgetModel Model, double X, double Y);

/// <summary>Morceau de fond d'écran sur lequel sont posés de vrais widgets, pour les aperçus.</summary>
public sealed class PreviewStage : Border
{
    readonly StageItem[] _items;
    readonly double _w, _h, _zoom;
    readonly Canvas _canvas = new() { ClipToBounds = true };
    GlassStyle _style;
    List<(WidgetSurface s, StageItem i)> _surfaces = [];
    bool _queued;

    public PreviewStage(double w, double h, double zoom, GlassStyle style, params StageItem[] items)
    {
        (_w, _h, _zoom, _style, _items) = (w, h, zoom, style, items);
        Width = w; Height = h;
        Child = _canvas;
        IsHitTestVisible = false;
        Clip = new RectangleGeometry(new(0, 0, w, h), 10, 10);
        Loaded += (_, _) => Rebuild();
    }

    /// <summary>Un seul widget, centré.</summary>
    public static PreviewStage Single(double w, double h, double zoom, GlassStyle style, WidgetModel m)
    {
        var (sw, sh) = WidgetCatalog.SizeOf(m.Size);
        return new(w, h, zoom, style, new StageItem(m, (w - sw * zoom) / 2, (h - sh * zoom) / 2));
    }

    public void Rebuild()
    {
        double dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
        var bd = Wallpaper.ForPreview;
        int pw = (int)Math.Ceiling(_w * dpi), ph = (int)Math.Ceiling(_h * dpi);
        int ox = bd.X + (bd.Width - pw) / 2, oy = bd.Y + (bd.Height - ph) / 2;
        _canvas.Children.Clear();
        _canvas.Children.Add(new Image { Source = bd.Crop(ox, oy, pw, ph), Width = pw / dpi, Height = ph / dpi, Stretch = Stretch.Fill });
        _surfaces = [];
        foreach (var i in _items)
        {
            var s = new WidgetSurface(i.Model, _style, _zoom, true);
            _canvas.Children.Add(s);
            _surfaces.Add((s, i));
        }
        Paint();
    }

    public void Apply(GlassStyle style)
    {
        _style = style;
        if (_queued) return; // les curseurs émettent plus vite que l'affichage
        _queued = true;
        Dispatcher.BeginInvoke(() => { _queued = false; Paint(); }, System.Windows.Threading.DispatcherPriority.Input);
    }

    void Paint()
    {
        double dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
        var bd = Wallpaper.ForPreview;
        int ox = bd.X + (bd.Width - (int)Math.Ceiling(_w * dpi)) / 2, oy = bd.Y + (bd.Height - (int)Math.Ceiling(_h * dpi)) / 2;
        foreach (var (s, i) in _surfaces)
        {
            s.Configure(_style, dpi);
            int x = (int)Math.Round(i.X * dpi), y = (int)Math.Round(i.Y * dpi);
            Canvas.SetLeft(s, (x - s.Pad) / dpi);
            Canvas.SetTop(s, (y - s.Pad) / dpi);
            s.Render(bd, ox + x, oy + y);
        }
    }
}
