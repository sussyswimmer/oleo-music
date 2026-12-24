using Microsoft.Win32;

namespace Cadence;

/// <summary>
/// Whether anyone can see the screen: false while the PC is locked or asleep. Windows run
/// their timers and animations only while this is true.
/// </summary>
public sealed class SessionState : IDisposable
{
    private bool locked;
    private bool suspended;

    public SessionState()
    {
        // Handlers run on the subscribing (UI) thread.
        SystemEvents.SessionSwitch += OnSessionSwitch;
        SystemEvents.PowerModeChanged += OnPowerModeChanged;
    }

    public event EventHandler? Changed;

    public bool IsScreenInUse => !locked && !suspended;

    public void Dispose()
    {
        SystemEvents.SessionSwitch -= OnSessionSwitch;
        SystemEvents.PowerModeChanged -= OnPowerModeChanged;
    }

    private void OnSessionSwitch(object? sender, SessionSwitchEventArgs e)
    {
        var nowLocked = e.Reason switch
        {
            SessionSwitchReason.SessionLock or SessionSwitchReason.ConsoleDisconnect or SessionSwitchReason.RemoteDisconnect => true,
            SessionSwitchReason.SessionUnlock or SessionSwitchReason.ConsoleConnect or SessionSwitchReason.RemoteConnect => false,
            _ => locked,
        };
        if (nowLocked != locked)
        {
            locked = nowLocked;
            Log.Info(locked ? "Session locked" : "Session unlocked");
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    private void OnPowerModeChanged(object? sender, PowerModeChangedEventArgs e)
    {
        var nowSuspended = e.Mode switch
        {
            PowerModes.Suspend => true,
            PowerModes.Resume => false,
            _ => suspended,
        };
        if (nowSuspended != suspended)
        {
            suspended = nowSuspended;
            Log.Info(suspended ? "Going to sleep" : "Woke up");
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }
}
