using System.Diagnostics;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Windows.Automation;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;

namespace Vitrail.Widgets.Custom;

/// <summary>
/// Discord account signed in on this PC, without a token or login: the unread count comes from the badge
/// Discord publishes on the taskbar, the latest messages from Windows notifications.
/// </summary>
public static partial class Discord
{
    const string AppId = "com.squirrel.Discord"; // stable, PTB and Canary
    static Task<JsonNode?>? _last;
    static DateTime _at;
    static bool _asked, _access = true;
    static JsonNode _recent = new JsonArray();
    static Task? _listing;
    static int? _listedFor;
    static DateTime _listedAt;
    /// <summary>Notifications already examined (null: another app).</summary>
    static Dictionary<uint, (string From, string Text, DateTime At)?> _seen = [];

    [GeneratedRegex(@"\d+")] private static partial Regex Digits();

    /// <summary>A single reading every two seconds, however many widgets there are.</summary>
    public static Task<JsonNode?> Read()
    {
        if (_last is not null && (!_last.IsCompleted || DateTime.UtcNow - _at < TimeSpan.FromSeconds(1.9))) return _last;
        _at = DateTime.UtcNow;
        return _last = ReadNow();
    }

    static async Task<JsonNode?> ReadNow()
    {
        var (running, badge) = await Task.Run(() => (IsRunning(out bool old), Badge() is { } b ? (int?)Count(b, old) : null));
        // Windows takes 2 to 3 s to list its notifications: don't wait for it, and only ask when the count changes.
        if (_listing is null || _listing.IsCompleted && (badge != _listedFor || DateTime.UtcNow - _listedAt > TimeSpan.FromSeconds(30)))
        {
            (_listedFor, _listedAt) = (badge, DateTime.UtcNow);
            _listing = List();
        }
        return new JsonObject
        {
            ["running"] = running,
            ["known"] = badge is not null,          // the badge can be read
            ["unread"] = badge is > 0 ? badge : 0,
            ["dot"] = badge == -1,                  // unread channels, without any direct message or mention
            ["access"] = _access,        // Windows allows reading notifications
            ["recent"] = _recent.DeepClone(),
        };
    }

    static bool IsRunning(out bool old)
    {
        old = false;
        bool any = false;
        foreach (var p in Process.GetProcesses())
            using (p)
            {
                if (p.ProcessName is not ("Discord" or "DiscordPTB" or "DiscordCanary")) continue;
                any = true;
                try { old |= p.MainModule?.FileName.Contains(@"\app-") == true; }
                catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException) { }
            }
        return any;
    }

    /// <summary>“12 notifications”: 12; badge without a number: -1; none: 0.</summary>
    internal static int Count(string text, bool old)
    {
        if (Digits().Match(text) is { Success: true } m && int.TryParse(m.Value, out int n)) return old ? n + 1 : n; // the old Discord (1.x) announces one too few
        return text.Contains("nread", StringComparison.Ordinal) ? -1 : 0;
    }

    /// <summary>Badge text; null if Discord has no taskbar button.</summary>
    static string? Badge()
    {
        try
        {
            // By handle: walking the windows would query every open app.
            var bars = Native.Taskbars().Select(AutomationElement.FromHandle).ToArray();
            var req = new CacheRequest { TreeScope = TreeScope.Element, AutomationElementMode = AutomationElementMode.None };
            req.Add(AutomationElement.AutomationIdProperty); req.Add(AutomationElement.HelpTextProperty);
            string? found = null;
            using (req.Activate())
                foreach (var bar in bars)
                    foreach (AutomationElement b in bar.FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ClassNameProperty, "Taskbar.TaskListButtonAutomationPeer")))
                    {
                        if (!b.Cached.AutomationId.Contains(AppId, StringComparison.OrdinalIgnoreCase)) continue;
                        if (b.Cached.HelpText.Length > 0) return b.Cached.HelpText;
                        found = "";
                    }
            return found;
        }
        catch (Exception e) when (e is ElementNotAvailableException or System.Runtime.InteropServices.COMException or InvalidOperationException or ArgumentException or TimeoutException) { return null; }
    }

    static async Task List()
    {
        var l = await Recent(); // the access request must come from the UI thread
        (_access, _recent) = (l is not null, l ?? []);
    }

    /// <summary>Discord notifications still present in Windows, newest first; null without permission.</summary>
    static async Task<JsonArray?> Recent()
    {
        try
        {
            var l = UserNotificationListener.Current;
            var access = l.GetAccessStatus();
            if (access == UserNotificationListenerAccessStatus.Unspecified && !_asked) { _asked = true; access = await l.RequestAccessAsync(); }
            if (access != UserNotificationListenerAccessStatus.Allowed) return null;
            var list = await Task.Run(async () =>
            {
                var now = new Dictionary<uint, (string From, string Text, DateTime At)?>();
                foreach (var n in await l.GetNotificationsAsync(NotificationKinds.Toast))
                    now[n.Id] = _seen.TryGetValue(n.Id, out var known) ? known : Examine(n);
                _seen = now;
                return new JsonArray([.. now.Values.OfType<(string From, string Text, DateTime At)>().OrderByDescending(x => x.At).Take(20)
                    .Select(x => new JsonObject { ["from"] = x.From, ["text"] = x.Text, ["at"] = x.At.ToString("s") })]);
            });
            return list;
        }
        catch (Exception e) when (e is System.Runtime.InteropServices.COMException or UnauthorizedAccessException or InvalidOperationException) { return null; }
    }

    static (string, string, DateTime)? Examine(UserNotification n)
    {
        try
        {
            if (!n.AppInfo.AppUserModelId.StartsWith(AppId, StringComparison.OrdinalIgnoreCase)) return null; // the text of other apps is never read
            var text = n.Notification.Visual.Bindings.FirstOrDefault()?.GetTextElements().Select(t => t.Text).ToArray() ?? [];
            return text.Length == 0 ? null : (text[0], string.Join(" ", text.Skip(1)), n.CreationTime.LocalDateTime);
        }
        catch (Exception e) when (e is NotImplementedException or System.Runtime.InteropServices.COMException) { return null; } // app without an identity
    }
}
