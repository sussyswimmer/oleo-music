using System.Runtime.InteropServices;
using System.Text;

namespace Cadence;

/// <summary>
/// The Win32 calls Cadence needs, all documented APIs. Nothing else in the app uses
/// P/Invoke. Everything here degrades to "not full screen" or "no change" on failure.
/// </summary>
internal static class NativeMethods
{
    public const int GWL_EXSTYLE = -20;
    /// <summary>Style for the hidden windows that only receive notifications.</summary>
    public const int WS_POPUP = unchecked((int)0x80000000);
    public const int WM_POWERBROADCAST = 0x0218;
    public const long WS_EX_TOOLWINDOW = 0x00000080;
    public const long WS_EX_NOACTIVATE = 0x08000000;

    public const uint ABM_NEW = 0x00000000;
    public const uint ABM_REMOVE = 0x00000001;
    public const int ABN_FULLSCREENAPP = 0x00000002;

    private const int PBT_POWERSETTINGCHANGE = 0x8013;
    private const int DEVICE_NOTIFY_WINDOW_HANDLE = 0;
    private static Guid consoleDisplayState = new("6FE69556-704A-47A0-8F24-C28D936FDA47");

    private const uint MONITOR_DEFAULTTONULL = 0;
    private const uint MONITOR_DEFAULTTOPRIMARY = 1;

    /// <summary>Keeps a window out of Alt+Tab and stops clicks from taking focus from the app you're using.</summary>
    public static void MakeToolWindowThatNeverActivates(IntPtr hwnd)
    {
        var style = GetWindowLong(hwnd, GWL_EXSTYLE).ToInt64();
        SetWindowLong(hwnd, GWL_EXSTYLE, new IntPtr(style | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE));
    }

    /// <summary>
    /// Whether the window in front fills its whole monitor, and that monitor is the primary
    /// one. The desktop and taskbar don't count.
    /// </summary>
    public static bool IsForegroundFullScreenOnPrimary()
    {
        var foreground = GetForegroundWindow();
        if (foreground == IntPtr.Zero || foreground == GetShellWindow())
        {
            return false;
        }
        var className = new StringBuilder(64);
        if (GetClassName(foreground, className, className.Capacity) > 0 &&
            className.ToString() is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd")
        {
            return false;
        }
        var monitor = MonitorFromWindow(foreground, MONITOR_DEFAULTTONULL);
        if (monitor == IntPtr.Zero || monitor != MonitorFromPoint(default, MONITOR_DEFAULTTOPRIMARY))
        {
            return false;
        }
        var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        if (!GetMonitorInfo(monitor, ref info) || !GetWindowRect(foreground, out var window))
        {
            return false;
        }
        var screen = info.rcMonitor;
        return window.Left <= screen.Left && window.Top <= screen.Top && window.Right >= screen.Right && window.Bottom >= screen.Bottom;
    }

    /// <summary>
    /// Asks Windows to tell <paramref name="hwnd"/> whenever the display turns off or on. Returns a
    /// handle for <see cref="UnregisterDisplayStateNotifications"/>, or zero if it failed.
    /// </summary>
    public static IntPtr RegisterDisplayStateNotifications(IntPtr hwnd) =>
        RegisterPowerSettingNotification(hwnd, ref consoleDisplayState, DEVICE_NOTIFY_WINDOW_HANDLE);

    public static void UnregisterDisplayStateNotifications(IntPtr handle)
    {
        if (handle != IntPtr.Zero)
        {
            UnregisterPowerSettingNotification(handle);
        }
    }

    /// <summary>
    /// If a WM_POWERBROADCAST message is a display change, whether the display is now on. A
    /// dimmed display counts as on.
    /// </summary>
    public static bool TryReadDisplayState(IntPtr wParam, IntPtr lParam, out bool isOn)
    {
        isOn = true;
        if (wParam.ToInt64() != PBT_POWERSETTINGCHANGE || lParam == IntPtr.Zero)
        {
            return false;
        }
        var setting = Marshal.PtrToStructure<POWERBROADCAST_SETTING>(lParam);
        if (setting.PowerSetting != consoleDisplayState || setting.DataLength < sizeof(uint))
        {
            return false;
        }
        isOn = setting.Data != 0; // 0 off, 1 on, 2 dimmed
        return true;
    }

    private static IntPtr GetWindowLong(IntPtr hwnd, int index) =>
        IntPtr.Size == 8 ? GetWindowLongPtr64(hwnd, index) : new IntPtr(GetWindowLong32(hwnd, index));

    private static void SetWindowLong(IntPtr hwnd, int index, IntPtr value)
    {
        if (IntPtr.Size == 8)
        {
            SetWindowLongPtr64(hwnd, index, value);
        }
        else
        {
            SetWindowLong32(hwnd, index, value.ToInt32());
        }
    }

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern IntPtr GetWindowLongPtr64(IntPtr hwnd, int index);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static extern int GetWindowLong32(IntPtr hwnd, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern IntPtr SetWindowLongPtr64(IntPtr hwnd, int index, IntPtr value);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
    private static extern int SetWindowLong32(IntPtr hwnd, int index, int value);

    [DllImport("shell32.dll")]
    public static extern UIntPtr SHAppBarMessage(uint message, ref APPBARDATA data);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "RegisterWindowMessageW")]
    public static extern uint RegisterWindowMessage(string name);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr RegisterPowerSettingNotification(IntPtr recipient, ref Guid powerSettingGuid, int flags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnregisterPowerSettingNotification(IntPtr handle);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern IntPtr GetShellWindow();

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetClassNameW")]
    private static extern int GetClassName(IntPtr hwnd, StringBuilder className, int maxCount);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(POINT point, uint flags);

    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MONITORINFO info);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);

    [StructLayout(LayoutKind.Sequential)]
    public struct APPBARDATA
    {
        public int cbSize;
        public IntPtr hWnd;
        public uint uCallbackMessage;
        public uint uEdge;
        public RECT rc;
        public IntPtr lParam;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    /// <summary>For the display setting, Data is a DWORD; the C header declares it as one byte.</summary>
    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    private struct POWERBROADCAST_SETTING
    {
        public Guid PowerSetting;
        public uint DataLength;
        public uint Data;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }
}
