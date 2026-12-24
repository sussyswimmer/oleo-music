using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows.Threading;

namespace Cadence;

/// <summary>
/// The live settings. Every change takes effect at once (windows listen for
/// <see cref="PropertyChanged"/>) and is saved half a second later. UI thread only.
/// </summary>
public sealed class AppSettings : INotifyPropertyChanged
{
    private static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Cadence", "settings.json");

    private readonly SettingsData data;
    private readonly DispatcherTimer saveTimer;

    private AppSettings(SettingsData data)
    {
        this.data = data;
        saveTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(0.5) };
        saveTimer.Tick += (_, _) => SaveNow();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public bool PlayerBarEnabled
    {
        get => data.PlayerBarEnabled;
        set => Set(data.PlayerBarEnabled, value, v => data.PlayerBarEnabled = v);
    }

    public double HoverDelaySeconds
    {
        get => data.HoverDelaySeconds;
        set => Set(data.HoverDelaySeconds, SettingsData.ClampHoverDelay(value), v => data.HoverDelaySeconds = v);
    }

    public bool ShowTitleWhenCollapsed
    {
        get => data.ShowTitleWhenCollapsed;
        set => Set(data.ShowTitleWhenCollapsed, value, v => data.ShowTitleWhenCollapsed = v);
    }

    public bool DimArtworkWhenPaused
    {
        get => data.DimArtworkWhenPaused;
        set => Set(data.DimArtworkWhenPaused, value, v => data.DimArtworkWhenPaused = v);
    }

    public bool HideOverFullScreenApps
    {
        get => data.HideOverFullScreenApps;
        set => Set(data.HideOverFullScreenApps, value, v => data.HideOverFullScreenApps = v);
    }

    public bool ShowClockSeconds
    {
        get => data.ShowClockSeconds;
        set => Set(data.ShowClockSeconds, value, v => data.ShowClockSeconds = v);
    }

    /// <summary>Stored in the registry, not the settings file.</summary>
    public bool LaunchAtLogin
    {
        get => Cadence.LaunchAtLogin.IsEnabled;
        set
        {
            if (value == Cadence.LaunchAtLogin.IsEnabled)
            {
                return;
            }
            Cadence.LaunchAtLogin.SetEnabled(value);
            OnPropertyChanged();
            OnPropertyChanged(nameof(LaunchAtLoginBlocked));
        }
    }

    /// <summary>On in Cadence, but switched off in Windows' Startup apps list.</summary>
    public bool LaunchAtLoginBlocked => Cadence.LaunchAtLogin.IsEnabled && Cadence.LaunchAtLogin.IsBlockedByWindows;

    public static AppSettings Load()
    {
        string? json = null;
        try
        {
            if (File.Exists(FilePath))
            {
                json = File.ReadAllText(FilePath);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Log.Warn($"Couldn't read settings, using defaults: {exception.Message}");
        }
        return new AppSettings(SettingsData.Parse(json));
    }

    /// <summary>Re-reads the registry-backed values, which can change outside Cadence.</summary>
    public void RefreshLaunchAtLogin()
    {
        OnPropertyChanged(nameof(LaunchAtLogin));
        OnPropertyChanged(nameof(LaunchAtLoginBlocked));
    }

    public void SaveNow()
    {
        saveTimer.Stop();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, data.ToJson());
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Log.Warn($"Couldn't save settings: {exception.Message}");
        }
    }

    private void Set<T>(T current, T value, Action<T> store, [CallerMemberName] string name = "")
    {
        if (EqualityComparer<T>.Default.Equals(current, value))
        {
            return;
        }
        store(value);
        OnPropertyChanged(name);
        saveTimer.Stop();
        saveTimer.Start();
    }

    private void OnPropertyChanged([CallerMemberName] string name = "") =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
