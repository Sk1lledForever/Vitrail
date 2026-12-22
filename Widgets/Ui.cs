using System.Windows.Data;
using System.Windows.Markup;

namespace Vitrail.Widgets;

/// <summary>Petites fabriques d'éléments. Couleurs par ressources dynamiques : Fg, Fg2, Fg3, Accent, Cloud.</summary>
public static class Ui
{
    public static readonly FontFamily Icons = new("Segoe Fluent Icons, Segoe MDL2 Assets");

    public static TextBlock Text(string s, double size, string brush = "Fg", FontWeight? weight = null, HorizontalAlignment h = HorizontalAlignment.Left)
    {
        var t = new TextBlock
        {
            Text = s, FontSize = size, FontWeight = weight ?? FontWeights.Normal, HorizontalAlignment = h,
            TextTrimming = TextTrimming.CharacterEllipsis, TextWrapping = TextWrapping.NoWrap,
        };
        t.SetResourceReference(TextBlock.ForegroundProperty, brush);
        return t;
    }

    public static TextBlock Icon(string glyph, double size, string brush = "Fg")
    {
        var t = Text(glyph, size, brush, FontWeights.Normal, HorizontalAlignment.Center);
        t.FontFamily = Icons;
        t.VerticalAlignment = VerticalAlignment.Center;
        return t;
    }

    public static T At<T>(this T e, int row = 0, int col = 0, int colSpan = 1) where T : UIElement
    {
        System.Windows.Controls.Grid.SetRow(e, row); System.Windows.Controls.Grid.SetColumn(e, col); System.Windows.Controls.Grid.SetColumnSpan(e, colSpan);
        return e;
    }

    public static T Margin<T>(this T e, double l, double t = 0, double r = 0, double b = 0) where T : FrameworkElement
    { e.Margin = new(l, t, r, b); return e; }

    public static T V<T>(this T e, VerticalAlignment v) where T : FrameworkElement { e.VerticalAlignment = v; return e; }
    public static T H<T>(this T e, HorizontalAlignment h) where T : FrameworkElement { e.HorizontalAlignment = h; return e; }

    public static StackPanel Stack(Orientation o, params UIElement[] items)
    {
        var p = new StackPanel { Orientation = o };
        foreach (var i in items) p.Children.Add(i);
        return p;
    }

    /// <summary>Grille décrite par tailles : "auto", "*", "2*" ou un nombre.</summary>
    public static Grid Grid(string rows, string cols, params UIElement[] items)
    {
        var g = new Grid();
        Define(g, rows, cols);
        foreach (var i in items) g.Children.Add(i);
        return g;
    }

    public static void Define(Grid g, string rows, string cols)
    {
        var c = new GridLengthConverter();
        foreach (var r in rows.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            g.RowDefinitions.Add(new() { Height = (GridLength)c.ConvertFromInvariantString(r)! });
        foreach (var r in cols.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            g.ColumnDefinitions.Add(new() { Width = (GridLength)c.ConvertFromInvariantString(r)! });
    }

    static readonly ResourceDictionary Styles = (ResourceDictionary)XamlReader.Parse("""
        <ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
          <Style x:Key="Flat" TargetType="Button">
            <Setter Property="Cursor" Value="Hand"/>
            <Setter Property="Focusable" Value="False"/>
            <Setter Property="Template"><Setter.Value>
              <ControlTemplate TargetType="Button">
                <Border x:Name="b" Background="#01808080" CornerRadius="99" Padding="{TemplateBinding Padding}">
                  <ContentPresenter HorizontalAlignment="Center" VerticalAlignment="Center"/>
                </Border>
                <ControlTemplate.Triggers>
                  <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="b" Property="Background" Value="#38909090"/></Trigger>
                  <Trigger Property="IsPressed" Value="True"><Setter Property="Opacity" Value="0.6"/></Trigger>
                </ControlTemplate.Triggers>
              </ControlTemplate>
            </Setter.Value></Setter>
          </Style>
          <Style x:Key="Input" TargetType="TextBox">
            <Setter Property="Background" Value="Transparent"/>
            <Setter Property="BorderThickness" Value="0"/>
            <Setter Property="Foreground" Value="{DynamicResource Fg}"/>
            <Setter Property="CaretBrush" Value="{DynamicResource Fg}"/>
            <Setter Property="SelectionBrush" Value="{DynamicResource Accent}"/>
            <Setter Property="FocusVisualStyle" Value="{x:Null}"/>
            <Setter Property="Template"><Setter.Value>
              <ControlTemplate TargetType="TextBox">
                <ScrollViewer x:Name="PART_ContentHost" Background="#01808080" VerticalScrollBarVisibility="Hidden" HorizontalScrollBarVisibility="Hidden"/>
              </ControlTemplate>
            </Setter.Value></Setter>
          </Style>
        </ResourceDictionary>
        """);

    public static Button Button(string glyph, double size, string tip, Action click, string brush = "Fg")
    {
        var b = new Button { Style = (Style)Styles["Flat"], Content = Icon(glyph, size, brush), Padding = new(size * 0.42), ToolTip = tip };
        System.Windows.Automation.AutomationProperties.SetName(b, tip);
        b.Click += (_, _) => click();
        return b;
    }

    public static TextBox Input(string text, double size, bool multiline = false) => new()
    {
        Style = (Style)Styles["Input"], Text = text, FontSize = size,
        AcceptsReturn = multiline, TextWrapping = multiline ? TextWrapping.Wrap : TextWrapping.NoWrap,
    };
}

/// <summary>Élément dessiné à la main, redessiné quand les couleurs du thème changent.</summary>
public abstract class Drawn : FrameworkElement
{
    static DependencyProperty Reg(string n) => DependencyProperty.Register(n, typeof(Brush), typeof(Drawn),
        new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty FgProperty = Reg("Fg"), Fg3Property = Reg("Fg3"), AccentProperty = Reg("Accent"), CloudProperty = Reg("Cloud");
    protected Brush Fg => (Brush)GetValue(FgProperty);
    protected Brush Fg3 => (Brush)GetValue(Fg3Property);
    protected Brush Accent => (Brush)GetValue(AccentProperty);
    protected Brush Cloud => (Brush)GetValue(CloudProperty);

    protected Drawn()
    {
        SetResourceReference(FgProperty, "Fg");
        SetResourceReference(Fg3Property, "Fg3");
        SetResourceReference(AccentProperty, "Accent");
        SetResourceReference(CloudProperty, "Cloud");
    }

    protected static Pen Pen(Brush b, double w) => new(b, w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };

    protected FormattedText Fmt(string s, double size, Brush b, FontWeight w) =>
        new(s, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            new Typeface(System.Windows.Documents.TextElement.GetFontFamily(this), FontStyles.Normal, w, FontStretches.Normal), size, b, 1.5);
}

/// <summary>Anneau de progression avec un contenu central.</summary>
public sealed class Ring : Drawn
{
    double _value;
    public double Value { get => _value; set { _value = Math.Clamp(value, 0, 1); InvalidateVisual(); } }
    public double Thickness { get; init; } = 7;
    public Brush? Color { get; set; }

    protected override void OnRender(DrawingContext dc)
    {
        double r = Math.Min(ActualWidth, ActualHeight) / 2 - Thickness / 2;
        if (r <= 0) return;
        var c = new Point(ActualWidth / 2, ActualHeight / 2);
        dc.DrawEllipse(null, new Pen(Fg3, Thickness), c, r, r);
        if (_value <= 0.002) return;
        double a = Math.Min(_value, 0.9999) * 2 * Math.PI;
        var g = new StreamGeometry();
        using (var x = g.Open())
        {
            x.BeginFigure(new(c.X, c.Y - r), false, false);
            x.ArcTo(new(c.X + r * Math.Sin(a), c.Y - r * Math.Cos(a)), new(r, r), 0, a > Math.PI, SweepDirection.Clockwise, true, false);
        }
        dc.DrawGeometry(null, Pen(Color ?? Accent, Thickness), g);
    }
}

/// <summary>Courbe d'historique (valeurs de 0 à 1).</summary>
public sealed class Sparkline : Drawn
{
    readonly Queue<double> _v = new();
    const int Max = 60;
    public void Add(double v) { _v.Enqueue(v); while (_v.Count > Max) _v.Dequeue(); InvalidateVisual(); }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        for (int i = 0; i <= 2; i++) dc.DrawLine(new Pen(Fg3, 1), new(0, h * i / 2), new(w, h * i / 2));
        if (_v.Count < 2) return;
        double x0 = w - (_v.Count - 1) * w / (Max - 1);
        var pts = _v.Select((v, i) => new Point(x0 + i * w / (Max - 1), h - v * (h - 3) - 1.5)).ToList();
        StreamGeometry Make(bool fill)
        {
            var g = new StreamGeometry();
            using var c = g.Open();
            c.BeginFigure(fill ? new(x0, h) : pts[0], fill, fill);
            c.PolyLineTo(pts, true, true);
            if (fill) c.LineTo(new(w, h), false, false);
            return g;
        }
        dc.PushOpacity(0.25); dc.DrawGeometry(Accent, null, Make(true)); dc.Pop();
        dc.DrawGeometry(null, Pen(Accent, 2), Make(false));
    }
}
