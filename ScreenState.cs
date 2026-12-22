namespace Luma;

// Decides, for one monitor, whether a full-screen app owns it and whether the desktop can be seen.
// The foreground window alone is not enough: focus also moves to dialogs, Alt+Tab and other monitors.
internal static class ScreenState
{
    internal readonly record struct Result(bool Full, bool Covered);
    private const int Caption = 0xC00000, SizeFrame = 0x40000, Maximized = 0x1000000;
    private const int Topmost = 0x8, ClickThrough = 0x20, AppWindow = 0x40000, Layered = 0x80000;

    internal static Result Scan(Native.Box monitor, Native.Box work, bool autoHide)
    {
        nint foreground = Native.GetForegroundWindow();
        Native.GetWindowThreadProcessId(Native.Tray, out uint shell);
        bool Fills(nint h) => h != 0 && Native.IsWindowVisible(h) && !Native.IsIconic(h) && !Native.Cloaked(h)
            && Native.GetWindowRect(h, out var r) && r.Covers(monitor)
            // With an auto-hidden taskbar, ordinary maximized windows cover the whole monitor too.
            && !(autoHide && Native.GetWindowLongW(h, -16) is var style && (style & Maximized) != 0 && ((style & Caption) == Caption || (style & SizeFrame) != 0));
        // Dialogs and toolbars owned by a full-screen app must not bring the taskbar back.
        bool Full(nint h)
        {
            for (int i = 0; h != 0 && i < 16; i++, h = Native.GetWindow(h, 4)) if (Fills(h)) return true;
            return false;
        }

        bool full = false, covered = false, decided = false;
        if (IsApp(foreground, true, shell) && Native.GetWindowRect(foreground, out var front) && On(front, monitor))
        {
            full = Full(foreground);
            decided = true;
        }
        // Top to bottom in z-order.
        Native.EnumWindows((h, _) =>
        {
            if (!Native.IsWindowVisible(h) || Native.IsIconic(h) || !Native.GetWindowRect(h, out var rect) || !On(rect, monitor)) return true;
            if (Native.Class(h) is "Progman" or "WorkerW") return !rect.Covers(monitor);
            if (!IsApp(h, h == foreground, shell) || Native.Cloaked(h)) return true;
            covered |= rect.Covers(work);
            if (!decided)
            {
                full = Full(h);
                // A small always-on-top window does not say what is behind it.
                decided = full || (Native.GetWindowLongW(h, -20) & Topmost) == 0;
            }
            return !(decided && covered);
        }, 0);
        return new(full, covered);
    }
    private static bool On(Native.Box window, Native.Box monitor)
    {
        int x = window.Left + window.Width / 2, y = window.Top + window.Height / 2;
        return (x >= monitor.Left && x < monitor.Right && y >= monitor.Top && y < monitor.Bottom) || window.Covers(monitor);
    }
    private static bool IsApp(nint h, bool foreground, uint shell)
    {
        if (h == 0) return false;
        string name = Native.Class(h);
        // Start, Search, Task View and Alt+Tab span the monitor without being full-screen apps.
        if (name is "Windows.UI.Core.CoreWindow" or "Progman" or "WorkerW") return false;
        Native.GetWindowThreadProcessId(h, out uint pid);
        if (pid == shell) return name is "CabinetWClass" or "ExploreWClass";
        int ex = Native.GetWindowLongW(h, -20);
        if ((ex & AppWindow) != 0) return true;
        if (pid == Environment.ProcessId) return false;
        return foreground || ((ex & (Native.ToolWindow | Native.NoActivate | ClickThrough)) == 0 && (ex & (Layered | Topmost)) != (Layered | Topmost));
    }
}

// Reports focus changes and moves of the focused window immediately instead of waiting for the next poll.
internal sealed class ForegroundWatch : IDisposable
{
    private delegate void Callback(nint hook, uint action, nint hwnd, int target, int child, uint thread, uint time);
    [DllImport("user32.dll")] private static extern nint SetWinEventHook(uint first, uint last, nint module, Callback callback, uint process, uint thread, uint flags);
    [DllImport("user32.dll")] private static extern bool UnhookWinEvent(nint hook);
    private const uint Foreground = 0x0003, LocationChange = 0x800B;
    private readonly Callback _callback;
    private readonly Action _switched;
    private readonly Action<Native.Box> _moved;
    private readonly nint _focus;
    private nint _location, _window;
    private uint _process;
    public ForegroundWatch(Action switched, Action<Native.Box> moved)
    {
        (_switched, _moved, _callback) = (switched, moved, OnEvent);
        _focus = SetWinEventHook(Foreground, Foreground, 0, _callback, 0, 0, 0);
        Follow(Native.GetForegroundWindow());
    }
    private void Follow(nint window)
    {
        _window = window;
        Native.GetWindowThreadProcessId(window, out uint process);
        if (process == _process && _location != 0) return;
        if (_location != 0) UnhookWinEvent(_location);
        // Listening to one process avoids an event for every pointer movement on the system.
        _process = process;
        _location = process == 0 ? 0 : SetWinEventHook(LocationChange, LocationChange, 0, _callback, process, 0, 0);
    }
    private void OnEvent(nint hook, uint action, nint hwnd, int target, int child, uint thread, uint time)
    {
        if (action == Foreground) { Follow(hwnd); _switched(); }
        else if (target == 0 && hwnd == _window && Native.GetWindowRect(hwnd, out var rect)) _moved(rect);
    }
    public void Dispose()
    {
        if (_focus != 0) UnhookWinEvent(_focus);
        if (_location != 0) UnhookWinEvent(_location);
        _location = 0;
    }
}
