using System.Text.Json;
using System.Text.Json.Serialization;

namespace Vitrail.Widgets.Custom;

/// <summary>Un widget décrit en JSON. Le format est expliqué dans WIDGETS.md.</summary>
public sealed class Definition
{
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    /// <summary>Code hexadécimal d'une icône Segoe Fluent Icons.</summary>
    public string Glyph { get; set; } = "E74C";
    public string Category { get; set; } = "Perso";
    public WidgetSize[] Sizes { get; set; } = [WidgetSize.S];
    public Option[] Options { get; set; } = [];
    public Dictionary<string, Source> Sources { get; set; } = [];
    /// <summary>Données fictives de l'aperçu, par source.</summary>
    public Dictionary<string, System.Text.Json.Nodes.JsonNode?> Sample { get; set; } = [];
    public Block? Layout { get; set; }
    /// <summary>Contenu propre à une taille ; à défaut, <see cref="Layout"/>.</summary>
    public Dictionary<WidgetSize, Block> Layouts { get; set; } = [];

    static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, // une faute de frappe est signalée, pas ignorée
        RespectNullableAnnotations = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, false) },
    };

    /// <summary>Lit et vérifie une définition ; lève <see cref="JsonException"/> avec un message lisible.</summary>
    public static Definition Parse(string json)
    {
        var d = JsonSerializer.Deserialize<Definition>(json, Json) ?? throw new JsonException("Le fichier est vide.");
        if (d.Name.Trim().Length == 0) throw new JsonException("« name » est obligatoire.");
        if (d.Sizes.Length == 0) throw new JsonException("« sizes » doit contenir S, M ou L.");
        if (!IsGlyph(d.Glyph)) throw new JsonException($"Icône inconnue : « {d.Glyph} ».");
        foreach (var o in d.Options)
            if (o is null || o.Key.Length == 0 || o.Type == OptionType.Choice && o.Choices is not { Length: > 0 }) throw new JsonException("Une option doit avoir « key », et « choices » si c'est une liste.");
        foreach (var (k, s) in d.Sources)
        {
            if (s is null) throw new JsonException($"La source « {k} » est vide.");
            if (k is "option" or "item") throw new JsonException($"« {k} » est un nom réservé.");
            if (s.Type == SourceType.Http && s.Url.Length == 0) throw new JsonException($"Source « {k} » : « url » est obligatoire.");
            if (s.Type == SourceType.File && s.Path.Length == 0) throw new JsonException($"Source « {k} » : « path » est obligatoire.");
        }
        foreach (var s in d.Sizes) d.LayoutFor(s).Check(0);
        return d;
    }

    internal static bool IsGlyph(string hex) => int.TryParse(hex, System.Globalization.NumberStyles.HexNumber, null, out int c) && c is >= 0x20 and <= 0x10FFFF and not (>= 0xD800 and <= 0xDFFF);

    public Block LayoutFor(WidgetSize s) => Layouts.GetValueOrDefault(s) ?? Layout ?? throw new JsonException($"Aucun « layout » pour la taille {s}.");
}

public sealed class Option
{
    public string Key { get; set; } = "";
    public string Label { get; set; } = "";
    public OptionType Type { get; set; }
    public string Default { get; set; } = "";
    public string[]? Choices { get; set; }
}

public enum SourceType { Http, File, Time, System, Discord }

public sealed class Source
{
    public SourceType Type { get; set; }
    /// <summary>Adresse ; seules les options du widget y sont remplacées, jamais les données d'une autre source.</summary>
    public string Url { get; set; } = "";
    public string Path { get; set; } = "";
    /// <summary>Secondes entre deux lectures.</summary>
    public double? Every { get; set; }
}

public enum BlockType { Text, Icon, Image, Ring, Bar, Spark, Button, List, Row, Column, Grid, Spacer }

public sealed class Action
{
    public string? Open { get; set; }
    public bool Refresh { get; set; }
}

public sealed class Block
{
    public BlockType Type { get; set; }
    /// <summary>Condition d'affichage : « a.b », « !a.b » ou « a.b &gt; 0 ».</summary>
    public string? If { get; set; }
    public double[]? Margin { get; set; }
    /// <summary>start, center, end ou stretch.</summary>
    public string? Align { get; set; }
    public string? Valign { get; set; }
    /// <summary>Part de la place restante, dans une ligne ou une colonne.</summary>
    public double Grow { get; set; }

    public string? Text { get; set; }
    public string? Glyph { get; set; }
    public string? Url { get; set; }
    public string? Value { get; set; }
    public string? Max { get; set; }
    public double? Size { get; set; }
    public double? Radius { get; set; }
    public string? Weight { get; set; }
    public string? Color { get; set; }
    public bool Wrap { get; set; }
    public Action? Click { get; set; }

    public double Gap { get; set; }
    public int Columns { get; set; } = 2;
    public Block[] Children { get; set; } = [];
    public string? Items { get; set; }
    public int Limit { get; set; } = 5;
    public Block? Template { get; set; }

    internal void Check(int depth)
    {
        if (depth > 20) throw new JsonException("Trop de blocs imbriqués.");
        void Need(string? v, string name) { if (string.IsNullOrEmpty(v)) throw new JsonException($"Bloc « {Type} » : « {name} » est obligatoire."); }
        switch (Type)
        {
            case BlockType.Text: Need(Text, "text"); break;
            case BlockType.Icon: Need(Glyph, "glyph"); break;
            case BlockType.Image: Need(Url, "url"); break;
            case BlockType.Ring or BlockType.Bar or BlockType.Spark: Need(Value, "value"); break;
            case BlockType.Button: Need(Glyph, "glyph"); Need(Text, "text"); if (Click is null) throw new JsonException("Bloc « Button » : « click » est obligatoire."); break;
            case BlockType.List: Need(Items, "items"); if (Template is null) throw new JsonException("Bloc « List » : « template » est obligatoire."); break;
        }
        if (Glyph is not null && !Definition.IsGlyph(Glyph)) throw new JsonException($"Icône inconnue : « {Glyph} ».");
        if (Margin is { Length: not (1 or 2 or 4) }) throw new JsonException("« margin » attend 1, 2 ou 4 nombres.");
        if (Size is <= 0 or > 1000 || Columns is < 1 or > 20 || Limit is < 1 or > 100 || Grow < 0 || Radius < 0 || Gap < 0) throw new JsonException($"Bloc « {Type} » : nombre hors limites.");
        if (Color is { } c && !IsColor(c)) throw new JsonException($"Couleur inconnue : « {c} ».");
        foreach (var k in Children) (k ?? throw new JsonException($"Bloc « {Type} » : un élément est vide.")).Check(depth + 1);
        Template?.Check(depth + 1);
    }

    static bool IsColor(string c)
    {
        if (c is "Fg" or "Fg2" or "Fg3" or "Accent" or "AccentText" or "OnAccent" or "Cloud") return true;
        try { return c.StartsWith('#') && ColorConverter.ConvertFromString(c) is Color; } catch (FormatException) { return false; }
    }
}
