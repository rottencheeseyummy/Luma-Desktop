namespace Luma;

internal enum Destination { None, Search, Files, Quick, Calendar, Settings, Apps }

// Retain only modifier state and the mapped keys whose key-up must also be consumed.
internal sealed class WinChords
{
    private int _win;
    private bool _alone, _mask;
    private readonly HashSet<int> _consumed = [];
    public readonly record struct Result(bool Block = false, bool MaskStart = false, Destination Open = Destination.None);

    public Result Route(int key, bool down, bool ctrl, bool shift, bool alt, bool held = true)
    {
        // Win+L and UAC take the key-up to another desktop. Without this reset, plain S, Q or E
        // would keep opening Luma after unlocking.
        if (_win != 0 && !held && (down || key is not (0x5B or 0x5C))) { _win = 0; _alone = _mask = false; }
        if (_consumed.Contains(key))
        {
            if (!down) _consumed.Remove(key);
            return new(Block: true);
        }
        if (key is 0x5B or 0x5C)
        {
            int bit = key == 0x5B ? 1 : 2;
            if (down)
            {
                if (_win == 0) { _alone = !(ctrl || shift || alt); _mask = false; }
                _win |= bit;
                return default;
            }
            if ((_win & bit) == 0) return default;
            _win &= ~bit;
            if (_win != 0) return default;
            return new(MaskStart: _alone || _mask, Open: _alone ? Destination.Search : Destination.None);
        }
        if (!down) return default;
        if (_win != 0) _alone = false;
        if (shift || alt) return default;
        Destination dest = _win != 0 && !ctrl ? key switch
        {
            'S' or 'Q' => Destination.Search,
            'E' => Destination.Files,
            'A' => Destination.Quick,
            'N' => Destination.Calendar,
            'I' => Destination.Settings,
            9 => Destination.Apps,
            _ => Destination.None
        } : _win == 0 && ctrl && key == 0x1B ? Destination.Search : Destination.None;
        if (dest == Destination.None) return default;
        _mask = _win != 0;
        _consumed.Add(key);
        return new(Block: true, Open: dest);
    }
}

internal sealed class LumaKeys : IDisposable
{
    private delegate nint Callback(int code, nint message, nint data);
    [DllImport("user32.dll", SetLastError = true)] private static extern nint SetWindowsHookExW(int type, Callback callback, nint module, uint threadId);
    [DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(nint hook);
    [DllImport("user32.dll")] private static extern nint CallNextHookEx(nint hook, int code, nint message, nint data);
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
    [DllImport("kernel32.dll")] private static extern nint GetModuleHandleW(nint name);
    private readonly WinChords _chords = new();
    private readonly Thread _thread;
    private readonly Callback _callback;
    private readonly Dispatcher _ui = Dispatcher.CurrentDispatcher;
    private readonly TaskCompletionSource<Dispatcher> _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private volatile bool _stopped;
    public LumaKeys()
    {
        _callback = OnKey;
        _thread = new Thread(Run) { Name = "Luma shortcuts", IsBackground = true };
        _thread.Start();
        _ready.Task.GetAwaiter().GetResult();
    }
    private void Run()
    {
        // Keep shell calls and WPF rendering away from the input message pump.
        var pump = Dispatcher.CurrentDispatcher;
        nint hook = SetWindowsHookExW(13, _callback, GetModuleHandleW(0), 0);
        if (hook == 0) { _ready.SetException(new Win32Exception(Marshal.GetLastWin32Error())); return; }
        _ready.SetResult(pump);
        try { Dispatcher.Run(); }
        finally { UnhookWindowsHookEx(hook); }
    }
    private nint OnKey(int code, nint message, nint data)
    {
        if (code == 0 && !_stopped && Marshal.ReadIntPtr(data, 16) != Native.LumaInput)
        {
            int key = Marshal.ReadInt32(data);
            var result = _chords.Route(key, message is 0x100 or 0x104,
                GetAsyncKeyState(0x11) < 0, GetAsyncKeyState(0x10) < 0, GetAsyncKeyState(0x12) < 0,
                GetAsyncKeyState(0x5B) < 0 || GetAsyncKeyState(0x5C) < 0);
            bool masked = result.MaskStart && Native.ReleaseWithoutStart((ushort)key);
            if (result.Open != Destination.None)
                _ui.InvokeAsync(() => { if (!_stopped && App.Immersive) App.Route(result.Open); }, DispatcherPriority.Input);
            if (masked || result.Block) return 1;
        }
        return CallNextHookEx(0, code, message, data);
    }
    public void Dispose()
    {
        _stopped = true;
        _ready.Task.Result.BeginInvokeShutdown(DispatcherPriority.Send);
        _thread.Join(1200);
    }
}
