using System.Globalization;
using Forms = System.Windows.Forms;

namespace Vitrail;

public static class Program
{
    /// <summary>Embedded icon, missing only during the very first build.</summary>
    public static Uri? IconUri { get; private set; }

    [STAThread]
    public static void Main(string[] args)
    {
        if (args.Contains("--version")) { Console.Write(Updater.Current); return; } // also the start-up test of an update
        Run(args);
        if (!Updater.Restarting) return;
        // After closing completely, so that the new version doesn't find the old one still open.
        var again = new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false };
        foreach (var a in args.Where(a => a != "--silent").Append("--silent")) again.ArgumentList.Add(a);
        System.Diagnostics.Process.Start(again)?.Dispose();
    }

    static void Run(string[] args)
    {
        string? Arg(string n) { int i = Array.IndexOf(args, n); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.DefaultThreadCurrentUICulture =
            CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = new CultureInfo("en-GB");
        FrameworkElement.LanguageProperty.OverrideMetadata(typeof(FrameworkElement),
            new FrameworkPropertyMetadata(System.Windows.Markup.XmlLanguage.GetLanguage("en-GB")));
        if (Arg("--data") is { } data) Store.Folder = Path.GetFullPath(data);

        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        var icon = new Uri("pack://application:,,,/Vitrail;component/Assets/vitrail.ico");
        try { using var s = Application.GetResourceStream(icon).Stream; IconUri = icon; } catch (IOException) { }

        if (Arg("--render") is { } dir)
        {
            app.Startup += async (_, _) => { try { await RenderSheets.Run(Path.GetFullPath(dir), Arg("--only")); } catch (Exception e) { Console.Error.WriteLine(e); Environment.ExitCode = 1; } app.Shutdown(Environment.ExitCode); };
            app.Run();
            return;
        }

        string key = "Vitrail-" + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(Store.Folder.ToLowerInvariant())))[..12];
        using var mutex = new Mutex(true, key, out bool first);
        using var signal = new EventWaitHandle(false, EventResetMode.AutoReset, key + "-open");
        if (!first) { signal.Set(); return; } // already running: just open its window

        app.DispatcherUnhandledException += (_, e) => { Log.Write(e.Exception); e.Handled = true; };
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Log.Write((Exception)e.ExceptionObject);
        ThreadPool.RegisterWaitForSingleObject(signal, (_, _) => app.Dispatcher.BeginInvoke(() => MainWindow.Open()), null, -1, false);

        Store.Load();
        using var tray = Tray(app);
        app.Startup += (_, _) =>
        {
            if (Store.FirstRun)
            {
                foreach (var (k, s) in new[] { ("weather", WidgetSize.M), ("clock", WidgetSize.S), ("calendar", WidgetSize.S), ("system", WidgetSize.M) })
                    Store.Current.Widgets.Add(new() { Kind = k, Size = s });
                Store.SaveSoon();
            }
            WidgetManager.Start();
            Updater.Start();
            if (!args.Contains("--silent")) MainWindow.Open();
        };
        app.SessionEnding += (_, _) => Store.Save();
        app.Run();
        Store.Save();
    }

    static Forms.NotifyIcon Tray(Application app)
    {
        var icon = System.Drawing.SystemIcons.Application;
        if (IconUri is not null)
        {
            using var s = Application.GetResourceStream(IconUri).Stream;
            icon = new System.Drawing.Icon(s, Forms.SystemInformation.SmallIconSize);
        }
        var t = new Forms.NotifyIcon { Icon = icon, Text = "Vitrail", Visible = true };
        t.MouseUp += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left) MainWindow.Open();
            else if (e.Button == Forms.MouseButtons.Right) OpenTrayMenu(app);
        };
        return t;
    }

    static void OpenTrayMenu(Application app)
    {
        var m = TrayMenu(app);
        m.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint;
        // In the foreground, the menu gets the keyboard and closes when you click elsewhere.
        m.Opened += (_, _) => { if (PresentationSource.FromVisual(m) is System.Windows.Interop.HwndSource h) Native.SetForegroundWindow(h.Handle); m.Focus(); };
        m.IsOpen = true;
    }

    internal static ContextMenu TrayMenu(Application app)
    {
        var m = new ContextMenu();
        m.Resources.MergedDictionaries.Add(Theme.Fluent);
        void Add(string text, string? glyph, Action act, bool check = false)
        {
            var i = new MenuItem { Header = text, IsChecked = check, Icon = glyph is null ? null : new TextBlock { Text = glyph, FontFamily = Ui.Icons, FontSize = 14 } };
            i.Click += (_, _) => act();
            m.Items.Add(i);
        }
        Add("Open Vitrail", "\uE8A7", () => MainWindow.Open());
        Add("Add a widget", "\uE710", () => MainWindow.Open(AppPage.Gallery));
        Add("Appearance", "\uE790", () => MainWindow.Open(AppPage.Look));
        m.Items.Add(new Separator());
        if (WidgetManager.RemovedName is { } name) Add($"Restore “{name}”", "\uE7A7", WidgetManager.UndoRemove);
        Add("Hide widgets", null, () => WidgetManager.SetHidden(!Store.Current.Hidden), Store.Current.Hidden);
        Add("Lock positions", null, () => WidgetManager.SetLocked(!Store.Current.Locked), Store.Current.Locked);
        m.Items.Add(new Separator());
        Add("Quit", "\uE7E8", () => app.Shutdown());
        return m;
    }
}
