using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Markup;
using System.Windows.Threading;

namespace Vitrail.Views;

/// <summary>Fabriques de contrôles de la fenêtre principale, aux couleurs du thème Fluent de Windows.</summary>
public static class Theme
{
    static ResourceDictionary? _fluent;
    public static ResourceDictionary Fluent => _fluent ??= new() { Source = new("pack://application:,,,/PresentationFramework.Fluent;component/Themes/Fluent.xaml") };

    static readonly ResourceDictionary Styles = (ResourceDictionary)XamlReader.Parse("""
        <ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
          <Style x:Key="Switch" TargetType="CheckBox">
            <Setter Property="Template"><Setter.Value>
              <ControlTemplate TargetType="CheckBox">
                <Border x:Name="track" Width="40" Height="20" CornerRadius="10" BorderThickness="1"
                        Background="{DynamicResource ControlAltFillColorSecondaryBrush}" BorderBrush="{DynamicResource ControlStrongStrokeColorDefaultBrush}">
                  <Ellipse x:Name="thumb" Width="12" Height="12" Margin="3,0" HorizontalAlignment="Left" Fill="{DynamicResource TextFillColorSecondaryBrush}"/>
                </Border>
                <ControlTemplate.Triggers>
                  <Trigger Property="IsMouseOver" Value="True">
                    <Setter TargetName="thumb" Property="Width" Value="14"/><Setter TargetName="thumb" Property="Height" Value="14"/>
                    <Setter TargetName="thumb" Property="Margin" Value="2,0"/>
                  </Trigger>
                  <Trigger Property="IsChecked" Value="True">
                    <Setter TargetName="track" Property="Background" Value="{DynamicResource AccentFillColorDefaultBrush}"/>
                    <Setter TargetName="track" Property="BorderBrush" Value="{DynamicResource AccentFillColorDefaultBrush}"/>
                    <Setter TargetName="thumb" Property="Fill" Value="{DynamicResource TextOnAccentFillColorPrimaryBrush}"/>
                    <Setter TargetName="thumb" Property="HorizontalAlignment" Value="Right"/>
                  </Trigger>
                </ControlTemplate.Triggers>
              </ControlTemplate>
            </Setter.Value></Setter>
          </Style>
          <Style x:Key="Chip" TargetType="RadioButton">
            <Setter Property="Foreground" Value="{DynamicResource TextFillColorPrimaryBrush}"/>
            <Setter Property="Template"><Setter.Value>
              <ControlTemplate TargetType="RadioButton">
                <Border x:Name="b" CornerRadius="14" Padding="13,5,13,6" BorderThickness="1"
                        Background="{DynamicResource ControlFillColorDefaultBrush}" BorderBrush="{DynamicResource CardStrokeColorDefaultBrush}">
                  <ContentPresenter HorizontalAlignment="Center" VerticalAlignment="Center"/>
                </Border>
                <ControlTemplate.Triggers>
                  <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="b" Property="Background" Value="{DynamicResource ControlFillColorSecondaryBrush}"/></Trigger>
                  <Trigger Property="IsChecked" Value="True">
                    <Setter TargetName="b" Property="Background" Value="{DynamicResource AccentFillColorDefaultBrush}"/>
                    <Setter TargetName="b" Property="BorderBrush" Value="{DynamicResource AccentFillColorDefaultBrush}"/>
                    <Setter Property="Foreground" Value="{DynamicResource TextOnAccentFillColorPrimaryBrush}"/>
                  </Trigger>
                </ControlTemplate.Triggers>
              </ControlTemplate>
            </Setter.Value></Setter>
          </Style>
        </ResourceDictionary>
        """);

    public static string SizeName(WidgetSize s) => s switch { WidgetSize.S => "Petit", WidgetSize.M => "Moyen", _ => "Grand" };
    public static string MaterialName(Material m) => m switch
    {
        Material.Auto => "Auto", Material.Light => "Clair", Material.Dark => "Sombre", Material.Tinted => "Teinté",
        Material.Clear => "Transparent", _ => "Opaque"
    };

    public static TextBlock Label(string s, double size = 14, bool secondary = false, FontWeight? w = null)
    {
        var t = new TextBlock { Text = s, FontSize = size, TextWrapping = TextWrapping.Wrap, FontWeight = w ?? FontWeights.Normal, VerticalAlignment = VerticalAlignment.Center };
        t.SetResourceReference(TextBlock.ForegroundProperty, secondary ? "TextFillColorSecondaryBrush" : "TextFillColorPrimaryBrush");
        return t;
    }

    public static TextBlock Glyph(string glyph, double size = 16)
    {
        var t = Label(glyph, size);
        t.FontFamily = Ui.Icons;
        return t;
    }

    public static Border Card(UIElement child, double pad = 16)
    {
        var b = new Border { Child = child, CornerRadius = new(8), Padding = new(pad), BorderThickness = new(1), Margin = new(0, 0, 0, 10) };
        b.SetResourceReference(Border.BackgroundProperty, "CardBackgroundFillColorDefaultBrush");
        b.SetResourceReference(Border.BorderBrushProperty, "CardStrokeColorDefaultBrush");
        return b;
    }

    /// <summary>Titre de groupe suivi d'une carte qui réunit plusieurs lignes.</summary>
    public static StackPanel Section(string title, params UIElement[] rows) => Ui.Stack(Orientation.Vertical,
        Label(title, 14, false, FontWeights.SemiBold).Margin(2, 8, 0, 8), Card(Ui.Stack(Orientation.Vertical, rows)));

    public static Grid Row(string label, UIElement control, string? hint = null)
    {
        var text = Ui.Stack(Orientation.Vertical, Label(label));
        if (hint is not null) text.Children.Add(Label(hint, 12, true));
        text.VerticalAlignment = VerticalAlignment.Center;
        AutomationProperties.SetName(control, label);
        var g = Ui.Grid("*", "* auto", text.Margin(0, 0, 16), control.At(0, 1));
        g.MinHeight = 40; g.Margin = new(0, 3, 0, 3);
        return g;
    }

    public static CheckBox Switch(bool on, Action<bool> set)
    {
        var c = new CheckBox { Style = (Style)Styles["Switch"], IsChecked = on, VerticalAlignment = VerticalAlignment.Center };
        c.Click += (_, _) => set(c.IsChecked == true);
        return c;
    }

    public static RadioButton Chip(string text, string group, bool on, Action pick)
    {
        var r = new RadioButton { Style = (Style)Styles["Chip"], Content = text, GroupName = group, IsChecked = on, Margin = new(0, 0, 6, 6) };
        r.Checked += (_, _) => pick();
        return r;
    }

    public static Button Button(string text, Action click, bool accent = false, string? glyph = null, string? name = null)
    {
        // Le texte hérite de la couleur du bouton, lisible sur l'accent comme sur le gris.
        object content = text;
        if (glyph is not null)
            content = Ui.Stack(Orientation.Horizontal, new TextBlock { Text = glyph, FontFamily = Ui.Icons, FontSize = 13, VerticalAlignment = VerticalAlignment.Center },
                new TextBlock { Text = text, Margin = new(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
        var b = new Button { Content = content, VerticalAlignment = VerticalAlignment.Center };
        if (accent) b.SetResourceReference(FrameworkElement.StyleProperty, "AccentButtonStyle");
        AutomationProperties.SetName(b, name ?? text);
        b.Click += (_, _) => click();
        return b;
    }

    public static ComboBox Combo<T>(IEnumerable<T> items, T current, Func<T, string> name, Action<T> set)
    {
        var list = items.ToArray();
        var c = new ComboBox { MinWidth = 170, VerticalAlignment = VerticalAlignment.Center };
        foreach (var i in list) c.Items.Add(name(i));
        c.SelectedIndex = Array.IndexOf(list, current);
        c.SelectionChanged += (_, _) => { if (c.SelectedIndex >= 0) set(list[c.SelectedIndex]); };
        return c;
    }

    /// <summary>Cadre d'aperçu : contenu centré, recadré sur les côtés si la carte est plus étroite.</summary>
    public static Border Frame(FrameworkElement child, double height)
    {
        child.HorizontalAlignment = HorizontalAlignment.Center;
        var b = new Border { Child = child, Height = height };
        b.SizeChanged += (_, e) => b.Clip = new RectangleGeometry(new(e.NewSize), 7, 7);
        return b;
    }
}

/// <summary>Colonnes égales, autant que la largeur le permet ; les éléments masqués ne laissent pas de trou.</summary>
public sealed class CardGrid : Panel
{
    const double Gap = 12;
    public double MinItem { get; init; } = 260;

    (int Cols, double W) Layout(double width)
    {
        if (double.IsInfinity(width)) width = 3 * MinItem;
        int n = Math.Max(1, (int)((width + Gap) / (MinItem + Gap)));
        return (n, Math.Max(0, (width - (n - 1) * Gap) / n));
    }

    IEnumerable<UIElement[]> Rows(int cols) => InternalChildren.Cast<UIElement>().Where(c => c.Visibility != Visibility.Collapsed).Chunk(cols);

    protected override Size MeasureOverride(Size avail)
    {
        var (n, w) = Layout(avail.Width);
        double h = 0;
        foreach (UIElement c in InternalChildren) c.Measure(new(w, double.PositiveInfinity));
        foreach (var r in Rows(n)) h += r.Max(c => c.DesiredSize.Height) + Gap;
        return new(double.IsInfinity(avail.Width) ? n * (w + Gap) - Gap : avail.Width, Math.Max(0, h - Gap));
    }

    protected override Size ArrangeOverride(Size size)
    {
        var (n, w) = Layout(size.Width);
        double y = 0;
        foreach (var r in Rows(n))
        {
            double h = r.Max(c => c.DesiredSize.Height);
            for (int i = 0; i < r.Length; i++) r[i].Arrange(new(i * (w + Gap), y, w, h));
            y += h + Gap;
        }
        return size;
    }
}

/// <summary>Réglages à gauche et aperçu à droite ; l'aperçu passe au-dessus quand la place manque.</summary>
public sealed class PreviewSplit : Grid
{
    readonly UIElement _body;
    readonly Func<bool, FrameworkElement> _preview;
    bool? _compact;

    public PreviewSplit(UIElement body, Func<bool, FrameworkElement> preview)
    {
        (_body, _preview) = (body, preview);
        SizeChanged += (_, e) => Arrange(e.NewSize.Width < 780 || e.NewSize.Height < 580);
    }

    void Arrange(bool compact)
    {
        if (compact == _compact) return;
        _compact = compact;
        Refresh();
    }

    /// <summary>Recrée l'aperçu en gardant les réglages, leur défilement et le focus.</summary>
    public void Refresh()
    {
        if (_compact is not bool compact) return;
        if (!Children.Contains(_body)) Children.Add(_body);
        if (Children.Count > 1) Children.RemoveAt(1);
        RowDefinitions.Clear(); ColumnDefinitions.Clear();
        Ui.Define(this, compact ? "auto *" : "*", compact ? "*" : "* auto");
        _body.At(compact ? 1 : 0);
        var p = _preview(compact);
        p.VerticalAlignment = VerticalAlignment.Top;
        p.Margin = compact ? new(20, 14, 20, 0) : new(4, 20, 20, 0);
        Children.Add(p.At(0, compact ? 0 : 1));
    }
}

/// <summary>Message temporaire en bas de la fenêtre, avec une action facultative.</summary>
public sealed class Toast : Border
{
    readonly TextBlock _text = Theme.Label("");
    readonly Button _act;
    readonly DispatcherTimer _timer = new();
    Action? _action;

    public Toast()
    {
        _act = Theme.Button("Annuler", () => { var a = _action; Hide(); a?.Invoke(); });
        _act.Margin = new(16, 0, 0, 0);
        AutomationProperties.SetLiveSetting(_text, AutomationLiveSetting.Polite);
        Child = Ui.Grid("auto", "auto auto", _text, _act.At(0, 1));
        CornerRadius = new(8); BorderThickness = new(1); Padding = new(16, 9, 12, 9); MinHeight = 48;
        Margin = new(20);
        HorizontalAlignment = HorizontalAlignment.Center; VerticalAlignment = VerticalAlignment.Bottom;
        SetResourceReference(BackgroundProperty, "SolidBackgroundFillColorQuarternaryBrush");
        SetResourceReference(BorderBrushProperty, "ControlStrongStrokeColorDefaultBrush");
        Visibility = Visibility.Collapsed;
        _timer.Tick += (_, _) => { if (IsMouseOver || IsKeyboardFocusWithin) return; Hide(); };
    }

    public void Show(string text, Action? undo = null)
    {
        _text.Text = text;
        _action = undo;
        _act.Visibility = undo is null ? Visibility.Collapsed : Visibility.Visible;
        Visibility = Visibility.Visible;
        _timer.Stop();
        _timer.Interval = TimeSpan.FromSeconds(undo is null ? 4 : 10);
        _timer.Start();
        UIElementAutomationPeer.CreatePeerForElement(_text)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }

    public void Hide() { _timer.Stop(); _action = null; Visibility = Visibility.Collapsed; }
}

/// <summary>Copie vivante d'un widget du bureau, avec son vrai contenu et son vrai fond.</summary>
public sealed class Mirror : Canvas
{
    public Mirror(WidgetWindow w, double width, double height, double maxZoom)
    {
        Width = width; Height = height;
        ClipToBounds = true; IsHitTestVisible = false;
        var s = w.Surface;
        if (!w.IsVisible) // fenêtre masquée : WPF ne met pas son contenu en page
        {
            s.Measure(new(s.Width, s.Height));
            s.Arrange(new(0, 0, s.Width, s.Height));
        }
        var (uw, uh) = WidgetCatalog.SizeOf(w.Model.Size);
        double zoom = Math.Min(maxZoom, Math.Min((width - 28) / uw, (height - 28) / uh));
        double px = s.GlassW / (uw * zoom); // pixels d'écran par unité affichée ici
        int cw = (int)Math.Ceiling(width * px), ch = (int)Math.Ceiling(height * px);
        int cx = w.X + s.GlassW / 2, cy = w.Y + s.GlassH / 2;
        Children.Add(new Image { Source = Wallpaper.At(cx, cy).Crop(cx - cw / 2, cy - ch / 2, cw, ch), Width = width, Height = height, Stretch = Stretch.Fill });

        double fw = (s.GlassW + 2 * s.Pad) / px, fh = (s.GlassH + 2 * s.Pad) / px;
        var copy = new System.Windows.Shapes.Rectangle
        {
            Width = fw, Height = fh,
            Fill = new VisualBrush(s) { ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new(0, 0, s.Width, s.Height), Stretch = Stretch.Fill },
        };
        SetLeft(copy, (width - fw) / 2); SetTop(copy, (height - fh) / 2);
        Children.Add(copy);
    }
}
