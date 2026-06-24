using Microsoft.Win32;

namespace DisplayRelay.Services;

/// <summary>Manages the "run at login" entry under HKCU ...\Run.</summary>
public static class StartupService
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "DisplayRelay";

    private static string ExePath => Environment.ProcessPath ?? "";
    private static string LaunchCommand => $"\"{ExePath}\" --startup";

    public static bool IsEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            var val = key?.GetValue(ValueName) as string;
            return !string.IsNullOrEmpty(val);
        }
        catch { return false; }
    }

    public static void SetEnabled(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (key is null) return;
            if (enabled) key.SetValue(ValueName, LaunchCommand);
            else if (key.GetValue(ValueName) is not null) key.DeleteValue(ValueName, false);
        }
        catch { /* non-fatal */ }
    }
}
