using System.Globalization;
using Forms = System.Windows.Forms;

namespace Vitrail;

public static class Program
{
    /// <summary>Icône embarquée, absente seulement lors de la toute première génération.</summary>
    public static Uri? IconUri { get; private set; }

    [STAThread]
    public static void Main(string[] args)
    {
        if (args.Contains("--version")) { Console.Write(Updater.Current); return; } // aussi l'essai de démarrage d'une mise à jour
        Run(args);
        if (!Updater.Restarting) return;
        // Après la fermeture complète, pour que la nouvelle version ne trouve pas l'ancienne encore ouverte.
        var again = new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false };
        foreach (var a in args.Where(a => a != "--silent").Append("--silent")) again.ArgumentList.Add(a);
        System.Diagnostics.Process.Start(again)?.Dispose();
    }

    static void Run(string[] args)
    {
        string? Arg(string n) { int i = Array.IndexOf(args, n); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.DefaultThreadCurrentUICulture =
            CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = new CultureInfo("fr-FR");
        FrameworkElement.LanguageProperty.OverrideMetadata(typeof(FrameworkElement),
            new FrameworkPropertyMetadata(System.Windows.Markup.XmlLanguage.GetLanguage("fr-FR")));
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
        if (!first) { signal.Set(); return; } // déjà lancé : on ouvre simplement sa fenêtre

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
        // Au premier plan, le menu reçoit le clavier et se ferme quand on clique ailleurs.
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
        Add("Ouvrir Vitrail", "\uE8A7", () => MainWindow.Open());
        Add("Ajouter un widget", "\uE710", () => MainWindow.Open(AppPage.Gallery));
        Add("Apparence", "\uE790", () => MainWindow.Open(AppPage.Look));
        m.Items.Add(new Separator());
        if (WidgetManager.RemovedName is { } name) Add($"Rétablir « {name} »", "\uE7A7", WidgetManager.UndoRemove);
        Add("Masquer les widgets", null, () => WidgetManager.SetHidden(!Store.Current.Hidden), Store.Current.Hidden);
        Add("Verrouiller les positions", null, () => WidgetManager.SetLocked(!Store.Current.Locked), Store.Current.Locked);
        m.Items.Add(new Separator());
        Add("Quitter", "\uE7E8", () => app.Shutdown());
        return m;
    }
}
