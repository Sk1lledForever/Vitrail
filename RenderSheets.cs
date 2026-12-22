namespace Vitrail;

/// <summary>Mode « --render dossier » : produit les planches de contrôle et l'icône, sans toucher au bureau.</summary>
static class RenderSheets
{
    /// <param name="only">« planches », « pages » ou « editeurs » pour lancer les parties en parallèle ; null = tout.</param>
    public static async Task Run(string dir, string? only = null)
    {
        Directory.CreateDirectory(dir);
        if (only is null or "planches") Sheets(dir);
        if (only == "planches") return;
        Wallpaper.Init(); // vrai fond du bureau pour les aperçus de la fenêtre
        Store.Folder = Path.Combine(dir, "data"); // ne jamais écrire dans les vrais réglages
        Widgets.Custom.Library.Load();
        await Windows(dir, only);
    }

    static void Sheets(string dir)
    {
        SaveIcon(Path.Combine(dir, "vitrail.ico"));
        var bd = Backdrop.Sample;
        foreach (var m in Enum.GetValues<Material>().Skip(1))
        {
            var st = new GlassStyle();
            st.ApplyMaterial(m);
            Save(Sheet(bd, st), Path.Combine(dir, $"{m}.png"));
        }
        var bench = new WidgetSurface(new() { Kind = "clock", Size = WidgetSize.L }, new(), 1, true);
        bench.Render(bd, 200, 200);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < 100; i++) bench.Render(bd, 200 + i, 200);
        File.WriteAllText(Path.Combine(dir, "perf.txt"), $"Rendu d'un grand widget (344 px) : {sw.Elapsed.TotalMilliseconds / 100:0.00} ms");

        Wallpaper.Init(); // vrai fond du bureau pour les aperçus de la fenêtre
        foreach (var m in new[] { Material.Clear, Material.Light, Material.Dark })
        {
            var st = new GlassStyle();
            st.ApplyMaterial(m);
            Save(Sheet(Wallpaper.At(0, 0), st), Path.Combine(dir, $"bureau-{m}.png"));
        }
    }

    /// <summary>Capture hors écran chaque page, large puis étroite, l'éditeur de chaque widget et les menus.</summary>
    static async Task Windows(string dir, string? only)
    {
        // Widgets de démonstration, inscrits mais jamais affichés sur le bureau.
        WidgetWindow Demo(string kind, WidgetSize size, int x, int y, params (string, string)[] data)
        {
            var w = new WidgetWindow(new() { Kind = kind, Size = size, X = x, Y = y, Data = data.ToDictionary(d => d.Item1, d => d.Item2) });
            w.MoveTo(x, y);
            WidgetManager.Attach(w);
            return w;
        }
        Demo("clock", WidgetSize.S, 100, 100);
        Demo("notes", WidgetSize.S, 300, 100, ("text", "Arroser les plantes"));
        Demo("notes", WidgetSize.M, 500, 100, ("text", "Idées de cadeaux\nUn livre"));
        Demo("tasks", WidgetSize.M, 100, 300, ("items", """[{"Text":"Réserver le train","Done":false},{"Text":"Acheter du café","Done":true}]"""));
        var last = Demo("calendar", WidgetSize.M, 500, 300);

        var win = new MainWindow { WindowStartupLocation = WindowStartupLocation.Manual, Left = -12000, Top = 0, ShowInTaskbar = false, ShowActivated = false, Height = 800 };
        win.Show();
        if (only != "editeurs") foreach (var (w, h, tag, theme) in new[] { (1120, 800, "-clair", ThemeMode.Light), (1120, 800, "-sombre", ThemeMode.Dark), (640, 480, "-min", ThemeMode.System) })
        {
            win.ThemeMode = theme;
            (win.Width, win.Height) = (w, h);
            foreach (var p in Enum.GetValues<AppPage>())
            {
                win.Navigate(p);
                await Task.Delay(1000);
                Save(Shot(win), Path.Combine(dir, $"fenetre-{p}{tag}.png"));
            }
            win.ShowEditor(last);
            await Task.Delay(600);
            Save(Shot(win), Path.Combine(dir, $"edition{tag}.png"));
        }
        (win.Width, win.Height) = (1120, 800);
        WidgetManager.Remove(last.Model); // l'éditeur se ferme et le message propose d'annuler
        await Task.Delay(600);
        Save(Shot(win), Path.Combine(dir, "retrait.png"));

        if (only != "pages") foreach (var k in WidgetCatalog.All) // ouvre chaque éditeur dans chaque taille
        {
            var w = Demo(k.Id, k.Sizes[0], 100, 100);
            w.Model.Style = new() { Material = Material.Tinted };
            foreach (var s in k.Sizes) { w.Model.Size = s; w.Rebuild(); }
            win.ShowEditor(w);
            await Task.Delay(300);
            Save(Shot(win), Path.Combine(dir, $"edition-{k.Id.Replace(':', '-')}.png"));
        }
        foreach (var (m, name) in new[] { (last.BuildMenu(), "menu"), (Program.TrayMenu(Application.Current), "menu-zone") })
        {
            m.PlacementTarget = win;
            m.IsOpen = true;
            await Task.Delay(400);
            Save(Bmp(m, (int)m.ActualWidth, (int)m.ActualHeight), Path.Combine(dir, name + ".png"));
            m.IsOpen = false;
        }
        win.Close();
    }

    static BitmapSource Shot(Window win)
    {
        var root = (FrameworkElement)win.Content;
        var v = new DrawingVisual();
        using (var dc = v.RenderOpen())
        {
            var r = new Rect(0, 0, root.ActualWidth, root.ActualHeight);
            dc.DrawRectangle(new SolidColorBrush(win.ThemeMode == ThemeMode.Dark || win.ThemeMode == ThemeMode.System && !SystemTheme.IsLight ? Color.FromRgb(32, 32, 32) : Color.FromRgb(243, 243, 243)), null, r);
            dc.DrawRectangle(new VisualBrush(root) { Stretch = Stretch.None }, null, r);
        }
        return Bmp(v, (int)root.ActualWidth, (int)root.ActualHeight);
    }

    static BitmapSource Sheet(Backdrop bd, GlassStyle st)
    {
        const int w = 1500, h = 940;
        (string, WidgetSize, int, int)[] items =
        [
            ("clock", WidgetSize.S, 0, 0), ("digital", WidgetSize.S, 2, 0), ("weather", WidgetSize.M, 4, 0), ("weather", WidgetSize.L, 8, 0), ("music", WidgetSize.M, 12, 0),
            ("world", WidgetSize.M, 0, 2), ("system", WidgetSize.M, 4, 2), ("calendar", WidgetSize.S, 12, 2), ("battery", WidgetSize.S, 14, 2),
            ("calendar", WidgetSize.M, 0, 4), ("clock", WidgetSize.L, 4, 4), ("system", WidgetSize.L, 8, 4), ("tasks", WidgetSize.S, 12, 4), ("notes", WidgetSize.S, 14, 4),
            ("photos", WidgetSize.S, 0, 6), ("countdown", WidgetSize.S, 2, 6), ("music", WidgetSize.S, 12, 6), ("system", WidgetSize.S, 14, 6),
            ("weather", WidgetSize.S, 0, 8), ("digital", WidgetSize.M, 2, 8), ("tasks", WidgetSize.M, 6, 8), ("notes", WidgetSize.M, 10, 8), ("discord", WidgetSize.S, 14, 8),
        ];
        var c = new Canvas { Width = w, Height = h };
        c.Children.Add(new Image { Source = bd.Crop(0, 0, w, h), Width = w, Height = h });
        foreach (var (k, s, gx, gy) in items)
        {
            var e = new WidgetSurface(new() { Kind = k, Size = s }, st, 1, true);
            int x = 30 + gx * 90, y = 24 + gy * 90;
            e.Render(bd, x, y);
            Canvas.SetLeft(e, x - e.Pad); Canvas.SetTop(e, y - e.Pad);
            c.Children.Add(e);
        }
        c.Measure(new(w, h)); c.Arrange(new(0, 0, w, h)); c.UpdateLayout();
        return Bmp(c, w, h);
    }

    static RenderTargetBitmap Bmp(Visual v, int w, int h)
    {
        var r = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        r.Render(v);
        return r;
    }

    static byte[] Png(BitmapSource b)
    {
        var e = new PngBitmapEncoder { Frames = { BitmapFrame.Create(b) } };
        using var ms = new MemoryStream();
        e.Save(ms);
        return ms.ToArray();
    }

    static void Save(BitmapSource b, string f) => File.WriteAllBytes(f, Png(b));

    static void SaveIcon(string file)
    {
        const int n = 256;
        var back = new DrawingVisual();
        using (var dc = back.RenderOpen())
        {
            dc.DrawRectangle(new LinearGradientBrush([new(Color.FromRgb(38, 198, 255), 0), new(Color.FromRgb(98, 84, 255), .5), new(Color.FromRgb(255, 92, 138), 1)], 50), null, new(0, 0, n, n));
            dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(150, 255, 214, 90)), null, new(196, 200), 58, 58);
            dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(110, 255, 255, 255)), null, new(54, 60), 50, 50);
        }
        var bd = Backdrop.FromVisual(back, n, n, 0, 0);
        var st = new GlassStyle();
        st.ApplyMaterial(Material.Clear);
        (st.TintOpacity, st.Radius, st.Bezel, st.Shadow) = (0.34, 13, 9, 0.8);
        var v = new DrawingVisual();
        using (var dc = v.RenderOpen())
        {
            dc.PushTransform(new TranslateTransform(8, 8));
            dc.PushClip(Squircle.Geometry(n - 16, n - 16, 62));
            dc.PushTransform(new TranslateTransform(-8, -8));
            dc.DrawImage(bd.Crop(0, 0, n, n), new(0, 0, n, n));
            foreach (var (x, y, w, h) in new[] { (46, 46, 76, 76), (134, 46, 76, 76), (46, 134, 164, 76) })
            {
                var r = new GlassRenderer();
                r.Configure(w, h, 30, 2, st);
                r.Render(bd, x, y);
                dc.DrawImage(r.Bitmap, new(x - 30, y - 30, w + 60, h + 60));
            }
        }
        var big = Bmp(v, n, n);
        int[] sizes = [16, 20, 24, 32, 48, 64, 256];
        var pngs = sizes.Select(s =>
        {
            var d = new DrawingVisual();
            RenderOptions.SetBitmapScalingMode(d, BitmapScalingMode.HighQuality);
            using (var dc = d.RenderOpen()) dc.DrawImage(big, new(0, 0, s, s));
            return Png(Bmp(d, s, s));
        }).ToArray();
        using var o = new BinaryWriter(File.Create(file));
        o.Write((short)0); o.Write((short)1); o.Write((short)sizes.Length);
        int off = 6 + 16 * sizes.Length;
        for (int i = 0; i < sizes.Length; i++)
        {
            byte b = (byte)(sizes[i] == 256 ? 0 : sizes[i]);
            o.Write(b); o.Write(b); o.Write((short)0); o.Write((short)1); o.Write((short)32); o.Write(pngs[i].Length); o.Write(off);
            off += pngs[i].Length;
        }
        foreach (var p in pngs) o.Write(p);
    }
}
