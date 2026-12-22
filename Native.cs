using System.Text;
using System.Windows.Automation;

namespace Luma;

internal static class Native
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct Box
    {
        public int Left, Top, Right, Bottom;
        public readonly int Width => Right - Left;
        public readonly int Height => Bottom - Top;
        public readonly bool Covers(Box other) => Left <= other.Left && Top <= other.Top && Right >= other.Right && Bottom >= other.Bottom;
        public Box(int x, int y, int w, int h) { Left = x; Top = y; Right = x + w; Bottom = y + h; }
    }
    [StructLayout(LayoutKind.Sequential)]
    internal struct Power { public byte Line, Flags, Percent, Saver; public int Remaining, Full; }
    [StructLayout(LayoutKind.Sequential)]
    private struct BarData { public uint Size; public nint Hwnd; public uint Callback, Edge; public Box Rect; public nint Param; }
    [StructLayout(LayoutKind.Explicit, Size = 40)]
    private struct KeyInput
    {
        [FieldOffset(0)] public int Type;
        [FieldOffset(8)] public ushort Key;
        [FieldOffset(12)] public int Flags;
        [FieldOffset(24)] public nint Tag;
    }
    [StructLayout(LayoutKind.Sequential)]
    internal struct Thumbnail
    {
        public int Flags;
        public Box Destination, Source;
        public byte Opacity;
        public int Visible, OnlyClient;
    }
    internal const int NoActivate = 0x08000000, ToolWindow = 0x80;
    internal delegate bool WindowCallback(nint h, nint state);
    [DllImport("user32.dll")] public static extern bool EnumWindows(WindowCallback cb, nint state);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern nint FindWindowEx(nint parent, nint after, string? cls, string? title);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(nint h, StringBuilder name, int size);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(nint h, StringBuilder title, int size);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(nint h);
    [DllImport("user32.dll")] public static extern bool IsWindow(nint h);
    [DllImport("user32.dll")] public static extern bool IsIconic(nint h);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(nint h, out Box rect);
    [DllImport("user32.dll")] public static extern bool GetClientRect(nint h, out Box rect);
    [DllImport("user32.dll")] public static extern nint GetWindow(nint h, uint relation);
    [DllImport("user32.dll")] public static extern int GetWindowLongW(nint h, int index);
    [DllImport("user32.dll")] private static extern int SetWindowLongW(nint h, int index, int val);
    [DllImport("user32.dll")] public static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(nint h);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(nint h, nint after, int x, int y, int w, int height, int flags);
    [DllImport("user32.dll")] public static extern bool ShowWindowAsync(nint h, int how);
    [DllImport("user32.dll")] public static extern uint GetDpiForWindow(nint h);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(nint h, out uint process);
    [DllImport("user32.dll")] public static extern bool PostMessageW(nint h, int msg, nint w, nint l);
    [DllImport("user32.dll")] public static extern nint SendMessageTimeoutW(nint h, int msg, nint w, nint l, int flags, int timeout, out nint result);
    [DllImport("user32.dll")] public static extern nint GetClassLongPtrW(nint h, int index);
    [DllImport("user32.dll")] public static extern bool RegisterHotKey(nint h, int id, uint mod, uint key);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(nint h, int id);
    [DllImport("user32.dll")] private static extern uint SendInput(uint count, [In] KeyInput[] input, int size);
    [DllImport("user32.dll")] public static extern bool LockWorkStation();
    [DllImport("kernel32.dll")] public static extern bool GetSystemPowerStatus(out Power power);
    [DllImport("shell32.dll")] private static extern nuint SHAppBarMessage(uint code, ref BarData data);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(nint h, int key, out int val, int size);
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(nint h, int key, ref int val, int size);
    [DllImport("dwmapi.dll")] internal static extern int DwmRegisterThumbnail(nint dest, nint src, out nint thumb);
    [DllImport("dwmapi.dll")] internal static extern int DwmUnregisterThumbnail(nint thumb);
    [DllImport("dwmapi.dll")] internal static extern int DwmUpdateThumbnailProperties(nint thumb, ref Thumbnail props);
    [DllImport("dwmapi.dll")] internal static extern int DwmQueryThumbnailSourceSize(nint thumb, out System.Drawing.Size size);

    public static nint Tray => FindWindowEx(0, 0, "Shell_TrayWnd", null);
    public static nint Handle(Window w) => new WindowInteropHelper(w).Handle;
    public static void NonActivating(Window w)
    {
        var h = Handle(w);
        SetWindowLongW(h, -20, GetWindowLongW(h, -20) | ToolWindow | NoActivate);
    }
    public static void Round(Window w)
    {
        int dark = 1, round = 2;
        DwmSetWindowAttribute(Handle(w), 20, ref dark, sizeof(int));
        DwmSetWindowAttribute(Handle(w), 33, ref round, sizeof(int));
    }
    public static string Class(nint h)
    {
        var b = new StringBuilder(192);
        GetClassName(h, b, b.Capacity);
        return b.ToString();
    }
    public static string Caption(nint h)
    {
        var b = new StringBuilder(512);
        GetWindowText(h, b, b.Capacity);
        return b.ToString();
    }
    public static bool Cloaked(nint h) => DwmGetWindowAttribute(h, 14, out int hidden, sizeof(int)) == 0 && hidden != 0;
    public static bool IsAbove(nint h, nint other)
    {
        for (int i = 0; i < 1024 && (other = GetWindow(other, 3)) != 0; i++) if (other == h) return true;
        return false;
    }
    public static bool InTaskList(nint h)
    {
        if (!IsWindowVisible(h)) return false;
        int ex = GetWindowLongW(h, -20);
        if ((ex & 0x40000) == 0 && ((ex & (ToolWindow | NoActivate)) != 0 || GetWindow(h, 4) != 0)) return false;
        if (Cloaked(h)) return false;
        return Class(h) is not ("Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" or "Windows.UI.Core.CoreWindow");
    }
    public static void Switch(nint h)
    {
        if (!IsWindow(h)) return;
        if (GetForegroundWindow() == h && !IsIconic(h)) ShowWindowAsync(h, 6); else Activate(h);
    }
    // For lists and previews: picking the active window must not minimize it.
    public static void Activate(nint h)
    {
        if (!IsWindow(h)) return;
        if (IsIconic(h)) ShowWindowAsync(h, 9);
        SetForegroundWindow(h);
    }
    public static bool AutoHide()
    {
        var bar = new BarData { Size = (uint)Marshal.SizeOf<BarData>() };
        return (SHAppBarMessage(4, ref bar) & 1) != 0;
    }
    internal const int LumaInput = 0x4C554D41;
    internal static bool ReleaseWithoutStart(ushort key)
    {
        // VK_E8 is unassigned. Pair it with the Win release so Explorer sees a chord, not Start.
        KeyInput[] release = [new() { Type = 1, Key = 0xE8, Tag = LumaInput },
            new() { Type = 1, Key = 0xE8, Flags = 2, Tag = LumaInput },
            new() { Type = 1, Key = key, Flags = 3, Tag = LumaInput }];
        return SendInput(3, release, Marshal.SizeOf<KeyInput>()) == 3;
    }
    public static void WindowsKey(ushort key = 0)
    {
        static KeyInput Press(ushort k, bool release = false) => new() { Type = 1, Key = k, Flags = release ? 2 : 0, Tag = LumaInput };
        KeyInput[] inputs = key == 0 ? [Press(0x5B), Press(0x5B, true)] : [Press(0x5B), Press(key), Press(key, true), Press(0x5B, true)];
        if (SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<KeyInput>()) == 0) App.Warn("Pintasan Windows tidak tersedia.");
    }
    // The chevron is exposed as a regular button, just like a pinned tray app.
    // Never invoke a guessed index: if localization changes, reveal the real tray instead.
    public static bool OverflowButton(bool invoke)
    {
        try
        {
            nint h = Tray;
            if (h == 0) return false;
            var controls = AutomationElement.FromHandle(h).FindAll(TreeScope.Descendants,
                new PropertyCondition(AutomationElement.ClassNameProperty, "SystemTray.NormalButton"));
            foreach (AutomationElement item in controls)
            {
                string name = item.Current.Name.Trim().ToLowerInvariant();
                if (name is not ("show hidden icons" or "tampilkan ikon tersembunyi" or "tampilkan ikon yang tersembunyi" or "show hidden tray icons" or "tampilkan ikon tersembunyi lainnya")) continue;
                if (!item.TryGetCurrentPattern(InvokePattern.Pattern, out var pattern)) continue;
                if (invoke) ((InvokePattern)pattern).Invoke();
                return true;
            }
        }
        catch (Exception e) when (e is ElementNotAvailableException or InvalidOperationException or COMException or ArgumentException or UnauthorizedAccessException) { App.Log(e); }
        return false;
    }
}
