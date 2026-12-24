using System.Diagnostics;
using System.IO;

namespace Cadence;

/// <summary>Opens Windows Settings pages and folders.</summary>
public static class SystemSettings
{
    public static void OpenStartupApps() => Open("ms-settings:startupapps");

    public static void OpenFolder(string path)
    {
        Directory.CreateDirectory(path);
        Open(path);
    }

    private static void Open(string target)
    {
        try
        {
            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
        }
        catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            Log.Error($"Couldn't open {target}", exception);
        }
    }
}
