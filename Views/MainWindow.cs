using System.Windows.Automation;
using System.Windows.Input;

namespace Vitrail.Views;

public enum AppPage { Mine, Gallery, Look, General }

/// <summary>Fenêtre principale : navigation, page affichée et messages. Le contenu des pages est dans Pages.cs.</summary>
public sealed class MainWindow : Window
{
    static MainWindow? _open;
    static AppPage _last = AppPage.Mine; // retrouvée quand on rouvre la fenêtre

    readonly ContentControl _page = new() { Focusable = false };
    readonly ListBox _nav = new() { BorderThickness = new(0), Background = Brushes.Transparent };
    readonly List<TextBlock> _names = [];
    readonly ColumnDefinition _side;
    readonly Toast _toast = new();
    EditPage? _edit;

    static readonly (string Glyph, string Name)[] Items = [("\uE71D", "Mes widgets"), ("\uECA5", "Galerie"), ("\uE790", "Apparence"), ("\uE713", "Réglages")];

    static MainWindow Ensure()
    {
        if (_open is null)
        {
            _open = new MainWindow();
            _open.Closed += (_, _) => _open = null;
            _open.Show();
        }
        if (_open.WindowState == WindowState.Minimized) _open.WindowState = WindowState.Normal;
        _open.Activate();
        return _open;
    }

    /// <summary>Ouvre la fenêtre, sur la dernière page vue si aucune n'est demandée.</summary>
    public static void Open(AppPage? page = null)
    {
        var w = Ensure();
        if (page is { } p) w.Navigate(p);
    }

    public static void Edit(WidgetWindow widget) => Ensure().ShowEditor(widget);

    public MainWindow()
    {
        ThemeMode = ThemeMode.System;
        Title = "Vitrail";
        Width = 1120; Height = Math.Min(780, SystemParameters.WorkArea.Height - 40); MinWidth = 640; MinHeight = 480;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        if (Program.IconUri is { } uri) Icon = BitmapFrame.Create(uri);

        foreach (var (g, n) in Items)
        {
            var name = Theme.Label(n).Margin(12);
            _names.Add(name);
            var item = new ListBoxItem { Content = Ui.Stack(Orientation.Horizontal, Theme.Glyph(g), name), Padding = new(12, 9, 12, 9), Margin = new(0, 1, 0, 1) };
            AutomationProperties.SetName(item, n);
            // Un clic sur la page déjà choisie quitte aussi l'éditeur.
            item.PreviewMouseLeftButtonUp += (_, _) => { if (_edit is not null) Navigate(AppPage.Mine); };
            _nav.Items.Add(item);
        }
        _nav.SelectionChanged += (_, _) => { if (_nav.SelectedIndex >= 0) Display(); };

        var title = Theme.Label("Vitrail", 20, false, FontWeights.SemiBold).Margin(10);
        _names.Add(title);
        var brand = Ui.Stack(Orientation.Horizontal, title);
        if (Icon is not null) brand.Children.Insert(0, new Image { Source = Icon, Width = 26, Height = 26 });
        var side = Ui.Grid("auto *", "*", brand.Margin(9, 10, 0, 16), _nav.At(1));
        var root = Ui.Grid("*", "210 *", side.Margin(8, 8, 4, 8), _page.At(0, 1), _toast.At(0, 1));
        _side = root.ColumnDefinitions[0];
        Content = root;

        SizeChanged += (_, _) => Collapse(ActualWidth < 960);
        PreviewKeyDown += (_, e) =>
        {
            if (_edit is null) return;
            bool back = e.Key == Key.System && e.SystemKey == Key.Left && Keyboard.Modifiers == ModifierKeys.Alt;
            if (back) { e.Handled = true; Navigate(AppPage.Mine); }
        };
        KeyDown += (_, e) => { if (_edit is not null && e.Key == Key.Escape) { e.Handled = true; Navigate(AppPage.Mine); } };

        WidgetManager.KindsChanged += OnKinds;
        WidgetManager.ListChanged += OnList;
        WidgetManager.Removed += OnRemoved;
        WidgetManager.StateChanged += OnState;
        Closed += (_, _) =>
        {
            LeaveEditor();
            WidgetManager.KindsChanged -= OnKinds;
            WidgetManager.ListChanged -= OnList;
            WidgetManager.Removed -= OnRemoved;
            WidgetManager.StateChanged -= OnState;
        };
        _nav.SelectedIndex = (int)_last;
    }

    /// <summary>Barre latérale réduite aux icônes quand la fenêtre est étroite.</summary>
    void Collapse(bool small)
    {
        _side.Width = new(small ? 64 : 210);
        foreach (var n in _names) n.Visibility = small ? Visibility.Collapsed : Visibility.Visible;
        for (int i = 0; i < Items.Length; i++) ((ListBoxItem)_nav.Items[i]).ToolTip = small ? Items[i].Name : null;
    }

    public void Navigate(AppPage p)
    {
        if (_nav.SelectedIndex == (int)p) Display();
        else _nav.SelectedIndex = (int)p;
    }

    public void Notify(string text, Action? undo = null) => _toast.Show(text, undo);

    void Display()
    {
        LeaveEditor();
        _last = (AppPage)_nav.SelectedIndex;
        _page.Content = _last switch
        {
            AppPage.Mine => Pages.Mine(this), AppPage.Gallery => Pages.Gallery(this), AppPage.Look => Pages.Look(this), _ => new SettingsPage(),
        };
    }

    public void ShowEditor(WidgetWindow w)
    {
        if (_edit?.Widget == w) return;
        Navigate(AppPage.Mine);
        _edit = new EditPage(w, this);
        _page.Content = _edit;
        _edit.FocusBack();
    }

    void LeaveEditor()
    {
        var e = _edit;
        _edit = null;
        e?.Flush();
    }

    void OnList()
    {
        if (_edit is not null)
        {
            if (WidgetManager.Get(_edit.Widget.Model.Id) == _edit.Widget) _edit.RefreshPreview();
            else Navigate(AppPage.Mine);
            return;
        }
        if (_last != AppPage.Mine) return;
        double y = (_page.Content as ScrollViewer)?.VerticalOffset ?? 0;
        Display();
        (_page.Content as ScrollViewer)?.ScrollToVerticalOffset(y);
    }

    void OnKinds() { if (_last == AppPage.Gallery) Display(); }

    void OnRemoved(string name) => Notify($"« {name} » retiré du bureau.", WidgetManager.UndoRemove);

    void OnState()
    {
        if (_last == AppPage.General) (_page.Content as SettingsPage)?.Sync();
        else if (_last == AppPage.Mine && _edit is null) OnList();
    }
}
