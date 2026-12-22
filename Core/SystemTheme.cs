using Microsoft.Win32;

namespace Vitrail.Core;

public static class SystemTheme
{
    const string Key = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    public static bool IsLight => Registry.GetValue(Key, "AppsUseLightTheme", 1) is not 0;
}

public static class AutoStart
{
    const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public static bool Enabled
    {
        get { using var k = Registry.CurrentUser.OpenSubKey(Key); return k?.GetValue("Vitrail") is not null; }
        set
        {
            using var k = Registry.CurrentUser.CreateSubKey(Key);
            if (value) k.SetValue("Vitrail", $"\"{Environment.ProcessPath}\" --silent");
            else k.DeleteValue("Vitrail", false);
        }
    }
}
