using System.Windows.Interop;
using Microsoft.Win32;

namespace Cadence;

/// <summary>
/// Whether anyone can see the screen: false while the PC is locked, asleep, or has turned the
/// display off (many desktops do that without locking). Windows run their timers and animations
/// only while this is true.
/// </summary>
public sealed class SessionState : IDisposable
{
    private readonly HwndSource window;
    private readonly IntPtr displayNotifications;
    private bool locked;
    private bool suspended;
    private bool displayOff;

    public SessionState()
    {
        // Handlers run on the subscribing (UI) thread.
        SystemEvents.SessionSwitch += OnSessionSwitch;
        SystemEvents.PowerModeChanged += OnPowerModeChanged;

        // A hidden window that Windows tells when the display turns off or on. It's told the
        // current state straight away.
        window = new HwndSource(new HwndSourceParameters("Cadence display notifications")
        {
            Width = 0,
            Height = 0,
            WindowStyle = NativeMethods.WS_POPUP,
        });
        window.AddHook(WndProc);
        displayNotifications = NativeMethods.RegisterDisplayStateNotifications(window.Handle);
        if (displayNotifications == IntPtr.Zero)
        {
            Log.Warn("Couldn't register for display on/off notices; animations only pause when locked or asleep");
        }
    }

    public event EventHandler? Changed;

    public bool IsScreenInUse => !locked && !suspended && !displayOff;

    public void Dispose()
    {
        SystemEvents.SessionSwitch -= OnSessionSwitch;
        SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        NativeMethods.UnregisterDisplayStateNotifications(displayNotifications);
        window.RemoveHook(WndProc);
        window.Dispose();
    }

    private IntPtr WndProc(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message == NativeMethods.WM_POWERBROADCAST && NativeMethods.TryReadDisplayState(wParam, lParam, out var isOn))
        {
            Set(ref displayOff, !isOn, isOn ? "Display on" : "Display off");
        }
        return IntPtr.Zero;
    }

    private void OnSessionSwitch(object? sender, SessionSwitchEventArgs e)
    {
        var nowLocked = e.Reason switch
        {
            SessionSwitchReason.SessionLock or SessionSwitchReason.ConsoleDisconnect or SessionSwitchReason.RemoteDisconnect => true,
            SessionSwitchReason.SessionUnlock or SessionSwitchReason.ConsoleConnect or SessionSwitchReason.RemoteConnect => false,
            _ => locked,
        };
        Set(ref locked, nowLocked, nowLocked ? "Session locked" : "Session unlocked");
    }

    private void OnPowerModeChanged(object? sender, PowerModeChangedEventArgs e)
    {
        var nowSuspended = e.Mode switch
        {
            PowerModes.Suspend => true,
            PowerModes.Resume => false,
            _ => suspended,
        };
        Set(ref suspended, nowSuspended, nowSuspended ? "Going to sleep" : "Woke up");
    }

    private void Set(ref bool field, bool value, string message)
    {
        if (field == value)
        {
            return;
        }
        field = value;
        Log.Info(message);
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
