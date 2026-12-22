namespace Vitrail.Glass;

public enum Material { Auto, Light, Dark, Tinted, Clear, Solid }
public enum TextMode { Auto, Light, Dark }

/// <summary>Tout ce qui définit l'apparence d'un widget. Les longueurs sont en DIP.</summary>
public sealed class GlassStyle
{
    public Material Material { get; set; } = Material.Auto;
    public string Tint { get; set; } = "#3B82F6";
    public string Accent { get; set; } = "#FF9F0A";
    public double TintOpacity { get; set; } = 0.5;
    public double Blur { get; set; } = 14;
    public double Refraction { get; set; } = 1;
    public double Bezel { get; set; } = 22;
    public double Dispersion { get; set; } = 0.15;
    public double Specular { get; set; } = 0.7;
    public double Saturation { get; set; } = 1.5;
    public double Radius { get; set; } = 32;
    public double Shadow { get; set; } = 0.5;
    public TextMode Text { get; set; } = TextMode.Auto;
    public string Font { get; set; } = DefaultFont;

    public const string DefaultFont = "Segoe UI Variable Display";

    public GlassStyle Clone() => (GlassStyle)MemberwiseClone();

    /// <summary>Change la matière et recale l'optique ; couleurs, police et arrondi sont conservés.</summary>
    public void ApplyMaterial(Material m)
    {
        Material = m;
        (TintOpacity, Blur, Refraction, Bezel, Dispersion, Specular, Saturation) = m switch
        {
            Material.Tinted => (0.52, 12, 1.0, 22, 0.15, 0.75, 1.3),
            Material.Clear => (0.06, 3, 1.5, 28, 0.35, 1.0, 1.15),
            Material.Solid => (1.0, 0, 0, 22, 0, 0.25, 1.0),
            _ => (0.5, 14, 1.0, 22, 0.15, 0.7, 1.5),
        };
        Text = TextMode.Auto;
    }

    /// <summary>« Auto » devient Clair ou Sombre selon le thème de Windows.</summary>
    public Material Resolved => Material == Material.Auto
        ? (SystemTheme.IsLight ? Material.Light : Material.Dark) : Material;

    public Color TintColor => Resolved switch
    {
        Material.Light or Material.Clear => Colors.White,
        Material.Dark => Color.FromRgb(0x14, 0x14, 0x18),
        _ => Parse(Tint, Colors.SteelBlue),
    };

    public static Color Parse(string? hex, Color fallback)
    {
        try { return hex is null ? fallback : (Color)ColorConverter.ConvertFromString(hex); }
        catch (Exception e) when (e is FormatException or NotSupportedException) { return fallback; }
    }
}
