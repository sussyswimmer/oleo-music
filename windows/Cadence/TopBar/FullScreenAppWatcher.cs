using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace Cadence;

/// <summary>
/// Knows when a full-screen app (a game, a video, a slideshow) is in front on the primary
/// display, without polling. It registers a hidden app bar, which reserves no space, so
/// Windows sends it the same "full-screen app opened/closed" notice the taskbar gets. Each
/// "opened" notice is double-checked against the window in front, since clicking the
/// desktop can send one too.
/// </summary>
public sealed class FullScreenAppWatcher : IDisposable
{
    private readonly HwndSource window;
    private readonly uint callbackMessage;
    private bool registered;

    public FullScreenAppWatcher()
    {
        callbackMessage = NativeMethods.RegisterWindowMessage("Cadence.AppBarNotify");
        window = new HwndSource(new HwndSourceParameters("Cadence app bar notifications")
        {
            Width = 0,
            Height = 0,
            WindowStyle = unchecked((int)0x80000000), // WS_POPUP, never shown
        });
        window.AddHook(WndProc);

        var data = NewAppBarData();
        registered = NativeMethods.SHAppBarMessage(NativeMethods.ABM_NEW, ref data) != UIntPtr.Zero;
        if (!registered)
        {
            Log.Warn("Couldn't register for full-screen app notices; the player bar won't hide over full-screen apps");
        }
        IsFullScreenAppActive = NativeMethods.IsForegroundFullScreenOnPrimary();
    }

    public event EventHandler? Changed;

    public bool IsFullScreenAppActive { get; private set; }

    public void Dispose()
    {
        if (registered)
        {
            var data = NewAppBarData();
            NativeMethods.SHAppBarMessage(NativeMethods.ABM_REMOVE, ref data);
            registered = false;
        }
        window.RemoveHook(WndProc);
        window.Dispose();
    }

    private NativeMethods.APPBARDATA NewAppBarData() => new()
    {
        cbSize = Marshal.SizeOf<NativeMethods.APPBARDATA>(),
        hWnd = window.Handle,
        uCallbackMessage = callbackMessage,
    };

    private IntPtr WndProc(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if ((uint)message == callbackMessage && wParam.ToInt64() == NativeMethods.ABN_FULLSCREENAPP)
        {
            var active = lParam != IntPtr.Zero && NativeMethods.IsForegroundFullScreenOnPrimary();
            if (active != IsFullScreenAppActive)
            {
                IsFullScreenAppActive = active;
                Log.Info(active ? "A full-screen app is in front" : "No full-screen app in front");
                Changed?.Invoke(this, EventArgs.Empty);
            }
            handled = true;
        }
        return IntPtr.Zero;
    }
}
