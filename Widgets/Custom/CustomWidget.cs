using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows.Input;

namespace Vitrail.Widgets.Custom;

/// <summary>Affiche une <see cref="Definition"/> : construit ses blocs, lit ses sources et met à jour le contenu.</summary>
public sealed class CustomWidget(Definition def) : Widget
{
    readonly Dictionary<string, JsonNode?> _data = [];
    readonly Dictionary<string, (DateTime Next, bool Busy, string? Error)> _state = [];
    readonly List<Action<Scope>> _updates = [];
    readonly Grid _body = new();
    readonly StackPanel _message = new() { VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };
    Scope _options = new([]);
    string? _source; // source à l'origine de la mise à jour en cours

    protected override void Build()
    {
        var o = new JsonObject();
        foreach (var x in def.Options) o[x.Key] = Model.Get(x.Key, x.Default);
        _data["option"] = o;
        _options = new(new() { ["option"] = o });
        _body.Children.Add(Make(def.LayoutFor(def.Sizes.Contains(Format) ? Format : def.Sizes[0]), _updates));
        Children.Add(_body);
        Children.Add(_message);
        if (Preview) foreach (var (k, v) in def.Sample) _data[k] = v;
        Refresh();
    }

    protected override void Tick()
    {
        if (Preview) return;
        foreach (var (name, s) in def.Sources)
        {
            var st = _state.GetValueOrDefault(name);
            if (!st.Busy && DateTime.UtcNow >= st.Next) Read(name, s);
        }
    }

    async void Read(string name, Source s)
    {
        _state[name] = (DateTime.MaxValue, true, null);
        string? error = null;
        try { _data[name] = await Sources.Read(s, _options); }
        catch (Exception e) when (Sources.Expected(e)) { error = Sources.Explain(e); }
        // Une marge évite de sauter un tour quand la minuterie passe juste avant l'échéance.
        var wait = error is null ? Sources.Period(s) : TimeSpan.FromSeconds(Math.Max(30, Sources.Period(s).TotalSeconds));
        _state[name] = (DateTime.UtcNow + wait - TimeSpan.FromMilliseconds(200), false, error);
        _source = error is null ? name : null;
        Refresh();
        _source = null;
    }

    void Refresh()
    {
        // Une source qui n'a jamais répondu remplace le contenu ; sinon, les dernières données restent affichées.
        var failed = _state.FirstOrDefault(x => x.Value.Error is not null && !_data.ContainsKey(x.Key));
        bool waiting = !Preview && failed.Key is null && def.Sources.Keys.Any(k => !_data.ContainsKey(k));
        bool show = failed.Key is not null || waiting;
        _message.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        _body.Visibility = show ? Visibility.Collapsed : Visibility.Visible;
        if (show)
        {
            _message.Children.Clear();
            Fill(_message, waiting ? "Chargement…" : def.Name, waiting ? "" : $"{failed.Value.Error} (source « {failed.Key} »)");
            return;
        }
        var scope = new Scope(_data);
        foreach (var u in _updates) u(scope);
    }

    internal static void Fill(StackPanel p, string title, string detail)
    {
        p.Children.Add(Ui.Text(title, 14, "Fg", FontWeights.SemiBold));
        var t = Ui.Text(detail, 11.5, "Fg2");
        t.TextWrapping = TextWrapping.Wrap;
        p.Children.Add(t.Margin(0, 4));
        p.ToolTip = detail;
    }

    // ---- Blocs

    static string Glyph(string hex) => char.ConvertFromUtf32(Convert.ToInt32(hex, 16));

    static void Paint(FrameworkElement e, DependencyProperty p, string color)
    {
        if (color.StartsWith('#')) e.SetValue(p, new SolidColorBrush((Color)ColorConverter.ConvertFromString(color)));
        else e.SetResourceReference(p, color);
    }

    static FontWeight Weight(string? w) => w?.ToLowerInvariant() switch
    {
        "light" => FontWeights.Light, "medium" => FontWeights.Medium, "semibold" => FontWeights.SemiBold, "bold" => FontWeights.Bold, _ => FontWeights.Normal
    };

    FrameworkElement Make(Block b, List<Action<Scope>> up)
    {
        FrameworkElement e = b.Type switch
        {
            BlockType.Text => MakeText(b, up),
            BlockType.Icon => MakeIcon(b),
            BlockType.Image => MakeImage(b, up),
            BlockType.Ring => MakeRing(b, up),
            BlockType.Bar => MakeBar(b, up),
            BlockType.Spark => MakeSpark(b, up),
            BlockType.Button => MakeButton(b, up),
            BlockType.List => MakeList(b, up),
            BlockType.Grid => MakeGrid(b, up),
            BlockType.Spacer => new Border { Width = b.Size ?? 0, Height = b.Size ?? 0 },
            _ => MakeLine(b, up),
        };
        if (b.Margin is { } m) e.Margin = m.Length switch { 1 => new(m[0]), 2 => new(m[0], m[1], m[0], m[1]), _ => new(m[0], m[1], m[2], m[3]) };
        if (b.Align is { } h) e.HorizontalAlignment = h switch { "center" => HorizontalAlignment.Center, "end" => HorizontalAlignment.Right, "stretch" => HorizontalAlignment.Stretch, _ => HorizontalAlignment.Left };
        if (b.Valign is { } v) e.VerticalAlignment = v switch { "center" => VerticalAlignment.Center, "end" => VerticalAlignment.Bottom, "stretch" => VerticalAlignment.Stretch, _ => VerticalAlignment.Top };
        if (b.If is { } cond) up.Add(s => e.Visibility = s.Test(cond) ? Visibility.Visible : Visibility.Collapsed);
        if (b.Click is { } act && b.Type != BlockType.Button) Clickable(e, act, up);
        return e;
    }

    static TextBlock MakeText(Block b, List<Action<Scope>> up)
    {
        var t = Ui.Text("", b.Size ?? 13, "Fg", Weight(b.Weight));
        Paint(t, TextBlock.ForegroundProperty, b.Color ?? "Fg");
        if (b.Wrap) t.TextWrapping = TextWrapping.Wrap;
        up.Add(s => t.Text = s.Fill(b.Text!));
        return t;
    }

    static TextBlock MakeIcon(Block b)
    {
        var t = Ui.Icon(Glyph(b.Glyph!), b.Size ?? 18);
        Paint(t, TextBlock.ForegroundProperty, b.Color ?? "Fg");
        return t;
    }

    Image MakeImage(Block b, List<Action<Scope>> up)
    {
        double size = b.Size ?? 48;
        var img = new Image { Width = size, Height = size, Stretch = Stretch.UniformToFill };
        if (b.Radius is > 0) img.Clip = new RectangleGeometry(new(0, 0, size, size), b.Radius.Value, b.Radius.Value);
        string shown = "";
        up.Add(async s =>
        {
            string url = s.Fill(b.Url!);
            if (Preview || url == shown) return;
            shown = url;
            try
            {
                using var ms = new MemoryStream(await Sources.Http.GetByteArrayAsync(Sources.Web(url)));
                var bmp = Images.Load(ms, (int)(size * 2));
                if (url == shown) img.Source = bmp;
            }
            catch (Exception e) when (Sources.Expected(e) || e is FileFormatException or OverflowException) { if (url == shown) img.Source = null; }
        });
        return img;
    }

    static double Ratio(Block b, Scope s)
    {
        double max = b.Max is null ? 1 : s.Num(b.Max);
        return max > 0 ? Math.Clamp(s.Num(b.Value!) / max, 0, 1) : 0;
    }

    Grid MakeRing(Block b, List<Action<Scope>> up)
    {
        double size = b.Size ?? 74;
        var ring = new Ring { Width = size, Height = size, Thickness = size * 0.105 };
        if (b.Color is { } c)
        {
            // La couleur du thème est relue à chaque mise à jour : elle change avec le fond.
            up.Add(_ => ring.Color = c.StartsWith('#') ? new SolidColorBrush((Color)ColorConverter.ConvertFromString(c)) : TryFindResource(c) as Brush);
        }
        up.Add(s => ring.Value = Ratio(b, s));
        var g = new Grid { Width = size, Height = size };
        g.Children.Add(ring);
        foreach (var k in b.Children)
        {
            var e = Make(k, up);
            if (k.Align is null) e.HorizontalAlignment = HorizontalAlignment.Center;
            if (k.Valign is null) e.VerticalAlignment = VerticalAlignment.Center;
            g.Children.Add(e);
        }
        return g;
    }

    static Grid MakeBar(Block b, List<Action<Scope>> up)
    {
        double h = b.Size ?? 6;
        Border Part(string color) { var x = new Border { Height = h, CornerRadius = new(h / 2) }; Paint(x, Border.BackgroundProperty, color); return x; }
        var fill = Part(b.Color ?? "Accent");
        var inner = Ui.Grid("*", "* *", fill);
        up.Add(s =>
        {
            double v = Ratio(b, s);
            inner.ColumnDefinitions[0].Width = new(v, GridUnitType.Star);
            inner.ColumnDefinitions[1].Width = new(1 - v, GridUnitType.Star);
        });
        return Ui.Grid("*", "*", Part("Fg3"), inner);
    }

    Sparkline MakeSpark(Block b, List<Action<Scope>> up)
    {
        var line = new Sparkline { MinHeight = b.Size ?? 40 };
        if (Preview) for (int i = 0; i < 60; i++) line.Add(.4 + .25 * Math.Sin(i / 4.0) + .1 * Math.Sin(i / 1.7));
        else up.Add(s => { if (_source == b.Value!.Split('.')[0].Trim()) line.Add(Ratio(b, s)); }); // un point par relevé
        return line;
    }

    Button MakeButton(Block b, List<Action<Scope>> up)
    {
        Scope? last = null;
        up.Add(s => last = s);
        var btn = Ui.Button(Glyph(b.Glyph!), b.Size ?? 14, b.Text!, () => Run(b.Click!, last));
        if (b.Color is { } c) Paint((TextBlock)btn.Content, TextBlock.ForegroundProperty, c);
        return btn;
    }

    Panel MakeLine(Block b, List<Action<Scope>> up)
    {
        bool row = b.Type == BlockType.Row;
        var g = new Grid();
        for (int i = 0; i < b.Children.Length; i++)
        {
            var k = b.Children[i];
            var len = k.Grow > 0 ? new GridLength(k.Grow, GridUnitType.Star) : GridLength.Auto;
            if (row) g.ColumnDefinitions.Add(new() { Width = len }); else g.RowDefinitions.Add(new() { Height = len });
            var e = Make(k, up);
            if (row && k.Valign is null) e.VerticalAlignment = VerticalAlignment.Center;
            // L'écart passe par un cadre : la marge du bloc reste la sienne, et l'écart disparaît avec un bloc masqué.
            var cell = new Border { Child = e };
            if (i > 0) cell.Margin = row ? new(b.Gap, 0, 0, 0) : new(0, b.Gap, 0, 0);
            if (k.If is not null) cell.SetBinding(VisibilityProperty, new System.Windows.Data.Binding(nameof(Visibility)) { Source = e });
            g.Children.Add(cell.At(row ? 0 : i, row ? i : 0));
        }
        return g;
    }

    Panel MakeGrid(Block b, List<Action<Scope>> up)
    {
        var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = b.Columns };
        foreach (var k in b.Children) g.Children.Add(Make(k, up));
        return g;
    }

    StackPanel MakeList(Block b, List<Action<Scope>> up)
    {
        var p = new StackPanel();
        string shown = "\0";
        up.Add(s =>
        {
            var items = (s.Get(b.Items!) as JsonArray)?.Take(b.Limit).ToArray() ?? [];
            string key = string.Join('\n', items.Select(i => i?.ToJsonString()));
            if (key == shown) return;
            shown = key;
            p.Children.Clear();
            foreach (var i in items)
            {
                var row = new List<Action<Scope>>();
                var e = Make(b.Template!, row);
                var inner = s.With("item", i);
                foreach (var u in row) u(inner);
                if (p.Children.Count > 0) { var m = e.Margin; m.Top += b.Gap; e.Margin = m; }
                p.Children.Add(e);
            }
        });
        return p;
    }

    // ---- Actions

    void Clickable(FrameworkElement e, Action act, List<Action<Scope>> up)
    {
        Scope? last = null;
        up.Add(s => last = s);
        if (e is Panel { Background: null } p) p.Background = Brushes.Transparent; // toute la surface réagit
        e.Cursor = Cursors.Hand;
        e.MouseLeftButtonDown += (_, a) =>
        {
            if (Window.GetWindow(this) is not { } win) return;
            // La fenêtre capture la souris pour le glisser : c'est elle qui reçoit le relâchement.
            Native.GetCursorPos(out var from);
            void Up(object o, MouseButtonEventArgs x)
            {
                win.MouseLeftButtonUp -= Up;
                Native.GetCursorPos(out var to);
                if (Math.Abs(to.X - from.X) + Math.Abs(to.Y - from.Y) < 5) Run(act, last);
            }
            win.MouseLeftButtonUp += Up;
        };
    }

    void Run(Action act, Scope? scope)
    {
        if (Preview) return;
        if (act.Refresh)
            foreach (var (k, v) in _state.ToArray())
                if (!v.Busy) { Sources.Expire(def.Sources[k], _options); _state[k] = v with { Next = DateTime.MinValue }; }
        if (act.Open is null || scope is null) return;
        // Uniquement des liens : un widget ne peut pas lancer un programme.
        if (!Uri.TryCreate(scope.Fill(act.Open, null), UriKind.Absolute, out var u) || u.Scheme is not ("https" or "http" or "discord")) return;
        try { Process.Start(new ProcessStartInfo(u.AbsoluteUri) { UseShellExecute = true })?.Dispose(); }
        catch (System.ComponentModel.Win32Exception e) { Log.Write(e); }
    }
}

/// <summary>Remplace un widget dont le fichier ne peut pas être lu.</summary>
public sealed class BrokenWidget(string error) : Widget
{
    protected override TimeSpan Interval => TimeSpan.FromHours(1);
    protected override void Build()
    {
        var p = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        CustomWidget.Fill(p, "Widget à corriger", error);
        Children.Add(p);
    }
}
