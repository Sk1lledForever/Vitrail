using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Vitrail.Widgets.Custom;

/// <summary>Data a block can see: one entry per source, “option”, and “item” inside a list.</summary>
public sealed class Scope(Dictionary<string, JsonNode?> roots)
{
    public Scope With(string name, JsonNode? value) => new(new(roots) { [name] = value });

    public JsonNode? Get(string path)
    {
        var parts = path.Trim().Split('.');
        var n = roots.GetValueOrDefault(parts[0]);
        foreach (var p in parts.Skip(1))
            n = n switch
            {
                JsonObject o => o.TryGetPropertyValue(p, out var v) ? v : null,
                JsonArray a => int.TryParse(p, out int i) && i >= 0 && i < a.Count ? a[i] : null,
                _ => null,
            };
        return n;
    }

    /// <summary>Replaces “{source.field}” and “{source.field|format}”; “{{” gives a brace.</summary>
    public string Fill(string template, Func<string, string>? encode = null)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < template.Length; i++)
        {
            char c = template[i];
            if (c is '{' or '}' && i + 1 < template.Length && template[i + 1] == c) { sb.Append(c); i++; continue; }
            int end = c == '{' ? template.IndexOf('}', i) : -1;
            if (end < 0) { sb.Append(c); continue; }
            var parts = template[(i + 1)..end].Split('|', 2);
            string v = Format(Get(parts[0]), parts.Length > 1 ? parts[1].Trim() : null);
            sb.Append(encode is null ? v : encode(v));
            i = end;
        }
        return sb.ToString();
    }

    static string Format(JsonNode? n, string? format)
    {
        if (n is null) return "—";
        if (n is not JsonValue) return n.ToJsonString();
        var ci = CultureInfo.CurrentCulture;
        try
        {
            switch (n.GetValueKind())
            {
                case JsonValueKind.Number: return Number(n)!.Value.ToString(format ?? "#,0.##", ci);
                case JsonValueKind.True: return "yes";
                case JsonValueKind.False: return "no";
            }
            string s = n.ToString();
            if (format is null) return s;
            if (format == "upper") return s.ToUpper(ci);
            // Number first: “12.5” would also pass for 5 December.
            if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double x)) return x.ToString(format, ci);
            return DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d.ToString(format, ci) : s;
        }
        catch (FormatException) { return "format ?"; }
    }

    /// <summary>A literal number, or one read from the data (APIs often return numbers as text).</summary>
    public double Num(string expr) =>
        double.TryParse(expr, NumberStyles.Float, CultureInfo.InvariantCulture, out double x) ? x : Number(Get(expr)) ?? 0;

    static double? Number(JsonNode? n) => n is JsonValue && n.GetValueKind() is JsonValueKind.Number or JsonValueKind.String
        && double.TryParse(n.GetValueKind() == JsonValueKind.Number ? n.ToJsonString() : n!.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out double x) ? x : null;

    static readonly string[] Ops = [">=", "<=", "!=", "==", ">", "<"];

    public bool Test(string cond)
    {
        foreach (var op in Ops)
        {
            int i = cond.IndexOf(op, StringComparison.Ordinal);
            if (i < 0) continue;
            var left = Get(cond[..i]);
            string right = cond[(i + op.Length)..].Trim().Trim('"', '\'');
            if (Number(left) is { } a && double.TryParse(right, NumberStyles.Float, CultureInfo.InvariantCulture, out double b))
                return op switch { ">=" => a >= b, "<=" => a <= b, "!=" => a != b, "==" => a == b, ">" => a > b, _ => a < b };
            bool eq = (left?.ToString() ?? "") == right;
            return op switch { "==" => eq, "!=" => !eq, _ => false };
        }
        cond = cond.Trim();
        return cond.StartsWith('!') ? !Truthy(Get(cond[1..])) : Truthy(Get(cond));
    }

    static bool Truthy(JsonNode? n) => n switch
    {
        null => false,
        JsonArray a => a.Count > 0,
        JsonObject => true,
        _ => n.GetValueKind() switch
        {
            JsonValueKind.True => true, JsonValueKind.False => false, JsonValueKind.Number => Number(n) != 0,
            _ => n.ToString() is not ("" or "0"), // yes/no options are "1" or "0"
        },
    };
}
