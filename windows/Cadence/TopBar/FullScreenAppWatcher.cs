using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Threading;

namespace Cadence;

/// <summary>
/// Knows when a full-screen app (a game, a video, a slideshow) is in front on the primary
/// display, without polling. It registers a hidden app bar, which reserves no space, so
/// Windows sends it the same "full-screen app opened/closed" notices the taskbar gets.
/// <list type="bullet">
/// <item>Each notice is only a hint to look: the answer comes from checking the window in
/// front. Clicking the desktop can send a notice, and the notices don't say which display.</item>
/// <item>It checks again a few times over the next second, because a game or video can take a
/// moment to come to the front at full size, and no second notice follows.</item>
/// <item>Registers again after Explorer restarts, which forgets app bars.</item>
/// </list>
/// </summary>
public sealed class FullScreenAppWatcher : IDisposable
{
    private const int FollowUpChecks = 3;

    private readonly HwndSource window;
    private readonly uint callbackMessage;
    private readonly uint taskbarCreatedMessage;
    private readonly DispatcherTimer followUp = new() { Interval = TimeSpan.FromMilliseconds(350) };
    private int followUpsLeft;
    private bool registered;

    public FullScreenAppWatcher()
    {
        callbackMessage = NativeMethods.RegisterWindowMessage("Cadence.AppBarNotify");
        taskbarCreatedMessage = NativeMethods.RegisterWindowMessage("TaskbarCreated");
        window = new HwndSource(new HwndSourceParameters("Cadence app bar notifications")
        {
            Width = 0,
            Height = 0,
            WindowStyle = NativeMethods.WS_POPUP, // never shown
        });
        window.AddHook(WndProc);
        followUp.Tick += (_, _) =>
        {
            if (--followUpsLeft <= 0)
            {
                followUp.Stop();
            }
            Evaluate();
        };

        Register();
        IsFullScreenAppActive = NativeMethods.IsForegroundFullScreenOnPrimary();
    }

    public event EventHandler? Changed;

    public bool IsFullScreenAppActive { get; private set; }

    public void Dispose()
    {
        followUp.Stop();
        Unregister();
        window.RemoveHook(WndProc);
        window.Dispose();
    }

    private NativeMethods.APPBARDATA NewAppBarData() => new()
    {
        cbSize = Marshal.SizeOf<NativeMethods.APPBARDATA>(),
        hWnd = window.Handle,
        uCallbackMessage = callbackMessage,
    };

    private void Register()
    {
        var data = NewAppBarData();
        registered = NativeMethods.SHAppBarMessage(NativeMethods.ABM_NEW, ref data) != UIntPtr.Zero;
        if (!registered)
        {
            Log.Warn("Couldn't register for full-screen app notices; the player bar won't hide over full-screen apps");
        }
    }

    private void Unregister()
    {
        if (registered)
        {
            var data = NewAppBarData();
            NativeMethods.SHAppBarMessage(NativeMethods.ABM_REMOVE, ref data);
            registered = false;
        }
    }

    private void Evaluate()
    {
        var active = NativeMethods.IsForegroundFullScreenOnPrimary();
        if (active != IsFullScreenAppActive)
        {
            IsFullScreenAppActive = active;
            Log.Info(active ? "A full-screen app is in front" : "No full-screen app in front");
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    private void CheckNowAndSoon()
    {
        Evaluate();
        followUpsLeft = FollowUpChecks;
        followUp.Stop();
        followUp.Start();
    }

    private IntPtr WndProc(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if ((uint)message == callbackMessage && wParam.ToInt64() == NativeMethods.ABN_FULLSCREENAPP)
        {
            CheckNowAndSoon();
            handled = true;
        }
        else if ((uint)message == taskbarCreatedMessage)
        {
            Log.Info("Explorer restarted; registering for full-screen notices again");
            registered = false;
            Register();
            CheckNowAndSoon();
        }
        return IntPtr.Zero;
    }
}
