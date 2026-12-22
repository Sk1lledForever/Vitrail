using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows.Input;
using System.Windows.Media.Animation;
using Windows.Media.Control;

namespace Vitrail.Widgets;

public sealed class NotesWidget : Widget
{
    public static string Summary(WidgetModel m)
    {
        string line = m.Get("text").Split('\n', '\r').FirstOrDefault(l => l.Trim().Length > 0, "").Trim();
        return line.Length > 0 ? line : m.Data.ContainsKey("title") ? m.Get("title") : "vide";
    }

    protected override TimeSpan Interval => TimeSpan.FromHours(1);

    protected override void Build()
    {
        string saved = Preview ? "Penser à arroser les plantes, puis appeler Camille." : Model.Get("text");
        var box = Ui.Input(saved, 14, true);
        box.IsReadOnly = Preview;
        box.SpellCheck.IsEnabled = false;
        var hint = Ui.Text("Cliquez pour écrire…", 14, "Fg2").Margin(2, 0);
        hint.IsHitTestVisible = false;
        void Hint() => hint.Visibility = box.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        box.TextChanged += (_, _) => { SetData("text", box.Text); Hint(); };
        Hint();
        Children.Add(Ui.Grid("auto *", "*", Ui.Text(Model.Get("title", "Note"), 14, "AccentText", FontWeights.Bold).Margin(0, 0, 0, 6),
            box.Margin(-2).At(1), hint.At(1)));
    }
}

public sealed class TaskItem { public string Text { get; set; } = ""; public bool Done { get; set; } }

public sealed class TasksWidget : Widget
{
    public static string Summary(WidgetModel m)
    {
        try
        {
            int n = JsonSerializer.Deserialize<List<TaskItem>>(m.Get("items", "[]"))?.Count(i => !i.Done) ?? 0;
            string t = m.Get("title", "Rappels");
            return t == "Rappels" ? $"{n} à faire" : $"{t}, {n} à faire";
        }
        catch (JsonException) { return ""; }
    }

    List<TaskItem> _items = [];
    StackPanel _list = null!; TextBlock _count = null!;
    protected override TimeSpan Interval => TimeSpan.FromHours(1);

    protected override void Build()
    {
        if (Preview) _items = [new() { Text = "Réserver le train" }, new() { Text = "Envoyer le devis", Done = true }, new() { Text = "Acheter du café" }];
        else try { _items = JsonSerializer.Deserialize<List<TaskItem>>(Model.Get("items", "[]")) ?? []; } catch (JsonException) { }

        _count = Ui.Text("", 22, "Fg", FontWeights.SemiBold, HorizontalAlignment.Right);
        _list = new StackPanel();
        var scroll = new ScrollViewer { Content = _list, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Focusable = false };
        var input = Ui.Input("", 13);
        input.IsReadOnly = Preview;
        var hint = Ui.Text("Ajouter un rappel", 13, "Fg2").Margin(2, 0);
        hint.IsHitTestVisible = false;
        input.TextChanged += (_, _) => hint.Visibility = input.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        input.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter || input.Text.Trim().Length == 0) return;
            _items.Add(new() { Text = input.Text.Trim() });
            input.Clear();
            Refresh(); Persist();
            scroll.ScrollToEnd();
        };
        Children.Add(Ui.Grid("auto * auto", "* auto",
            Ui.Text(Model.Get("title", "Rappels"), 15, "AccentText", FontWeights.Bold).V(VerticalAlignment.Center), _count.At(0, 1),
            scroll.Margin(0, 4, 0, 4).At(1, 0, 2),
            Ui.Grid("auto", "24 *", Ui.Icon("\uE710", 12, "Fg2").H(HorizontalAlignment.Left).Margin(2), input.At(0, 1), hint.At(0, 1)).At(2, 0, 2)));
        Refresh();
    }

    void Persist() => SetData("items", JsonSerializer.Serialize(_items));

    void Refresh()
    {
        _count.Text = _items.Count(i => !i.Done).ToString();
        _list.Children.Clear();
        foreach (var it in _items)
        {
            var text = Ui.Text(it.Text, 13, it.Done ? "Fg2" : "Fg").V(VerticalAlignment.Center);
            if (it.Done) text.TextDecorations = TextDecorations.Strikethrough;
            text.ToolTip = it.Text;
            var check = Ui.Button(it.Done ? "\uEC61" : "\uEA3A", 15, it.Done ? "Marquer à faire" : "Marquer comme fait",
                () => { if (Preview) return; it.Done = !it.Done; Refresh(); Persist(); }, it.Done ? "Accent" : "Fg2");
            check.Padding = new(2);
            var del = Ui.Button("\uE711", 9, "Supprimer", () => { _items.Remove(it); Refresh(); Persist(); }, "Fg2");
            del.Opacity = 0;
            var row = Ui.Grid("23", "24 *", check.H(HorizontalAlignment.Left), text.At(0, 1), del.H(HorizontalAlignment.Right).At(0, 1));
            row.Background = Brushes.Transparent;
            row.MouseEnter += (_, _) => { if (Preview) return; del.Opacity = 1; text.Margin = new(0, 0, 20, 0); };
            row.MouseLeave += (_, _) => { del.Opacity = 0; text.Margin = new(0); };
            _list.Children.Add(row);
        }
    }
}

public sealed class PhotosWidget : Widget
{
    public static readonly Dictionary<string, int> Periods = new() { ["15 s"] = 15, ["1 min"] = 60, ["10 min"] = 600, ["1 h"] = 3600, ["1 jour"] = 86400 };
    static readonly string[] Ext = [".jpg", ".jpeg", ".png", ".bmp", ".webp", ".heic", ".tif", ".tiff"];

    public override bool FullBleed => true;
    protected override TimeSpan Interval => TimeSpan.FromSeconds(Periods.GetValueOrDefault(Model.Get("every", "1 min"), 60));
    readonly Image _img = new() { Stretch = Stretch.UniformToFill, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    readonly StackPanel _msg = Ui.Stack(Orientation.Vertical, Ui.Icon("\uE8B9", 28), Ui.Text("Aucune photo", 13, "Fg", FontWeights.SemiBold, HorizontalAlignment.Center).Margin(0, 8),
        Ui.Text("Clic droit › Modifier", 11.5, "Fg2", null, HorizontalAlignment.Center));
    bool _busy;

    protected override void Build()
    {
        RenderOptions.SetBitmapScalingMode(_img, BitmapScalingMode.HighQuality);
        Children.Add(_msg.V(VerticalAlignment.Center));
        Children.Add(_img);
    }

    protected override async void Tick()
    {
        if (Preview) { _img.Source = Backdrop.Sample.Crop(300, 120, 900, 900); return; }
        if (_busy) return;
        _busy = true;
        try
        {
            string folder = Model.Get("folder");
            if (folder.Length == 0) folder = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
            var b = await Task.Run(() => Pick(folder));
            _msg.Visibility = b is null ? Visibility.Visible : Visibility.Collapsed;
            _img.Source = b;
            _img.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(600)));
        }
        finally { _busy = false; }
    }

    static BitmapSource? Pick(string folder)
    {
        if (!Directory.Exists(folder)) return null;
        string[] files;
        try
        {
            files = [.. Directory.EnumerateFiles(folder, "*", new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 3, IgnoreInaccessible = true })
                .Where(f => Ext.Contains(Path.GetExtension(f).ToLowerInvariant())).Take(5000)];
        }
        catch (IOException) { return null; }
        for (int i = 0; i < 5 && files.Length > 0; i++) // un fichier illisible ne doit pas vider le cadre
            try { return Images.Load(files[Random.Shared.Next(files.Length)], 900); }
            catch (Exception e) when (e is IOException or NotSupportedException or UnauthorizedAccessException or COMException or ArgumentException or OverflowException or FileFormatException) { }
        return null;
    }
}

public sealed class MusicWidget : Widget
{
    static Task<GlobalSystemMediaTransportControlsSessionManager>? _manager;
    readonly Image _art = new() { Stretch = Stretch.UniformToFill };
    readonly TextBlock _title = Ui.Text("", 14, "Fg", FontWeights.SemiBold), _artist = Ui.Text("", 12.5, "Fg2");
    readonly Border _bar = new() { Height = 4, CornerRadius = new(2), HorizontalAlignment = HorizontalAlignment.Left };
    readonly Border _track = new() { Height = 4, CornerRadius = new(2) };
    Button _play = null!;
    TextBlock _note = null!;
    string _key = "\0";
    bool _busy;

    protected override void Build()
    {
        _bar.SetResourceReference(Border.BackgroundProperty, "Accent");
        _track.SetResourceReference(Border.BackgroundProperty, "Fg3");
        bool s = Format == WidgetSize.S;
        double size = s ? 58 : 128;
        _note = Ui.Icon("\uE8D6", s ? 24 : 40, "Fg2");
        var back = new Border();
        back.SetResourceReference(Border.BackgroundProperty, "Fg3");
        var cover = Ui.Grid("*", "*", back, _note, _art);
        cover.Width = cover.Height = size;
        cover.Clip = Squircle.Geometry(size, size, s ? 14 : 20);
        double b = s ? 14 : 18;
        _play = Ui.Button("\uE768", b + 3, "Lecture / pause", () => Do(x => x.TryTogglePlayPauseAsync().AsTask()));
        var buttons = Ui.Stack(Orientation.Horizontal, Ui.Button("\uE892", b, "Précédent", () => Do(x => x.TrySkipPreviousAsync().AsTask())),
            _play.Margin(s ? 4 : 10, 0, s ? 4 : 10), Ui.Button("\uE893", b, "Suivant", () => Do(x => x.TrySkipNextAsync().AsTask())));
        buttons.HorizontalAlignment = HorizontalAlignment.Center;
        if (s)
        {
            Children.Add(cover.H(HorizontalAlignment.Left).V(VerticalAlignment.Top));
            Children.Add(Ui.Stack(Orientation.Vertical, _title, _artist, buttons.Margin(0, 3, 0, -6)).V(VerticalAlignment.Bottom));
        }
        else
            Children.Add(Ui.Grid("*", "128 *", cover.V(VerticalAlignment.Center), Ui.Grid("* auto auto", "*",
                Ui.Stack(Orientation.Vertical, _title, _artist.Margin(0, 2)).Margin(0, 4), Ui.Grid("auto", "*", _track, _bar).Margin(0, 0, 0, 8).At(1), buttons.At(2)).Margin(16).At(0, 1)));
    }

    static async Task<GlobalSystemMediaTransportControlsSession?> Session() =>
        (await (_manager ??= GlobalSystemMediaTransportControlsSessionManager.RequestAsync().AsTask())).GetCurrentSession();

    async void Do(Func<GlobalSystemMediaTransportControlsSession, Task> act)
    {
        if (Preview) return;
        try { if (await Session() is { } s) await act(s); }
        catch (Exception e) when (e is COMException or InvalidOperationException) { }
    }

    void SetPlay(bool playing) => ((TextBlock)_play.Content).Text = playing ? "\uE769" : "\uE768";

    protected override async void Tick()
    {
        if (Preview)
        {
            (_title.Text, _artist.Text) = ("Lumière bleue", "Les Vitraux");
            _art.Source = Backdrop.Sample.Crop(900, 0, 400, 400);
            _bar.Width = 60; SetPlay(true);
            return;
        }
        if (_busy) return;
        _busy = true;
        try
        {
            var s = await Session();
            if (s is null) { Empty(); return; }
            var p = await s.TryGetMediaPropertiesAsync();
            if (p is null) { Empty(); return; }
            SetPlay(s.GetPlaybackInfo()?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing);
            var t = s.GetTimelineProperties();
            double len = (t.EndTime - t.StartTime).TotalSeconds;
            _bar.Width = len > 0 ? _track.ActualWidth * Math.Clamp((t.Position - t.StartTime).TotalSeconds / len, 0, 1) : 0;
            string key = $"{s.SourceAppUserModelId}|{p.Title}|{p.Artist}|{p.Thumbnail is not null}";
            if (key == _key) return;
            _key = key;
            _title.Text = string.IsNullOrWhiteSpace(p.Title) ? "Lecture en cours" : p.Title;
            _artist.Text = p.Artist;
            _art.Source = null;
            if (p.Thumbnail is null) return;
            using var ras = await p.Thumbnail.OpenReadAsync();
            using var ms = new MemoryStream();
            using (var st = ras.AsStreamForRead()) await st.CopyToAsync(ms);
            ms.Position = 0;
            _art.Source = Images.Load(ms, 300);
        }
        catch (Exception e) when (e is COMException or InvalidOperationException or IOException or NotSupportedException or ArgumentException or FileFormatException) { }
        finally { _busy = false; }
    }

    void Empty()
    {
        if (_key == "") return;
        _key = "";
        (_title.Text, _artist.Text) = ("Rien en lecture", "Lancez un morceau");
        _art.Source = null; _bar.Width = 0; SetPlay(false);
    }
}
