using Microsoft.Win32;
using System.IO;

namespace Cadence;

/// <summary>
/// Starts Cadence when you sign in, through the per-user Run key. Windows lists it in
/// Settings → Apps → Startup, where it can also be switched off.
/// </summary>
public static class LaunchAtLogin
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string StartupApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    private const string ValueName = "Cadence";

    private static string Command => $"\"{Environment.ProcessPath}\"";

    public static bool IsEnabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(ValueName) is string;
        }
    }

    /// <summary>
    /// Windows' Startup apps page and Task Manager turn an entry off without removing it:
    /// they mark it in StartupApproved, where an odd first byte means disabled.
    /// </summary>
    public static bool IsBlockedByWindows
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(StartupApprovedKey);
            return key?.GetValue(ValueName) is byte[] { Length: > 0 } flags && (flags[0] & 1) == 1;
        }
    }

    public static void SetEnabled(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (enabled)
            {
                key.SetValue(ValueName, Command);
            }
            else
            {
                key.DeleteValue(ValueName, throwOnMissingValue: false);
            }
            Log.Info($"Launch at login {(enabled ? "on" : "off")}");
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            Log.Error("Couldn't change launch at login", exception);
        }
    }

    /// <summary>If Cadence was moved since launch at login was turned on, points the entry at the new copy.</summary>
    public static void RefreshPath()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        if (key?.GetValue(ValueName) is string current && !string.Equals(current, Command, StringComparison.OrdinalIgnoreCase))
        {
            SetEnabled(true);
        }
    }
}
