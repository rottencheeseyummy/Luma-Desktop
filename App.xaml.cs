using System.Text.Json;
using Forms = System.Windows.Forms;

namespace Luma;

internal enum Page { Home, Search, Apps, Settings, Quick, Calendar, Tray, Tasks }

internal sealed class Preferences
{
    public int Theme { get; set; }
    public bool Motion { get; set; } = true;
    public bool Wallpaper { get; set; } = true;
    public bool Clock { get; set; } = true;
    public bool CleanDesktop { get; set; } = true;
    public bool RememberEffects { get; set; }
    public bool Seconds { get; set; }
    public bool Compact { get; set; }
    public bool ListView { get; set; } = true;
    public HashSet<string> TrayFavorites { get; set; } = [];
    public List<string> Pins { get; set; } = [];
    public List<string> Folders { get; set; } = [];
}

public partial class App : Application
{
    internal static readonly string AppDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LumaDesktop");
    internal static Preferences Prefs { get; private set; } = new();
    internal static bool Paused { get; private set; }
    internal static bool Permanent { get; private set; }
    private static LoginShortcut? _login;
    private static LumaKeys? _keys;
    internal static bool Immersive => Permanent && !Paused;
    internal static bool Testing { get; private set; }
    internal static Taskbar Bar { get; private set; } = null!;
    internal static DesktopScene Scene { get; } = new();
    internal static Flyout? Popup { get; private set; }
    internal static readonly HashSet<int> Hotkeys = [];
    private static FilesWindow? _files;
    private HwndSource? _messages;
    private Forms.NotifyIcon? _notify;
    private System.Drawing.Icon? _icon;
    private EventWaitHandle? _activation;
    private RegisteredWaitHandle? _wait;
    private static int _logged;
    private bool _ownsSession;
    private string? _failure;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        Testing = e.Args.Contains("--check");
        if (Testing)
        {
            Palette();
            Shutdown(await Checks.Run());
            return;
        }
        bool smoke = e.Args.Contains("--check-live");
        bool atLogin = !smoke && e.Args.Contains(LoginShortcut.Argument);
        _activation = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\LumaDesktop.Show.1", out bool first);
        if (!first) { if (!smoke && !atLogin) _activation.Set(); Shutdown(smoke ? 2 : 0); return; }
        _ownsSession = true;
        Testing = smoke;
        _wait = ThreadPool.RegisterWaitForSingleObject(_activation, (_, _) => Dispatcher.InvokeAsync(ActivateLuma), null, Timeout.Infinite, false);
        DispatcherUnhandledException += (_, args) =>
        {
            args.Handled = true;
            if (_failure != null) return;
            _failure = args.Exception.Message;
            Log(args.Exception);
            Shutdown(1);
        };
        if (!smoke)
        {
            WindowsEffects.Restore();
            LoadSettings();
            try { LoadMode(LoginShortcut.ForUser()); }
            catch (Exception ex) when (LoginShortcut.IsError(ex)) { Log(ex); }
            if (atLogin && !Permanent) { Shutdown(); return; }
            if (Permanent && Prefs.RememberEffects) WindowsEffects.Set(true);
        }
        Palette();
        InstallControls();
        Bar = new Taskbar();
        Bar.Start();
        Scene.Update();
        UpdateShortcuts();
        if (smoke) { Shutdown(await Checks.Live(Bar)); return; }
        var loading = Library.Load();
        if (!atLogin) Show(Page.Home);
        await loading;
    }

    private void InstallControls()
    {
        _messages = new HwndSource(new HwndSourceParameters("Luma controls") { ParentWindow = -3, Width = 0, Height = 0, WindowStyle = 0 });
        _messages.AddHook((nint h, int msg, nint id, nint param, ref bool handled) =>
        {
            if (msg != 0x0312) return 0;
            handled = true;
            switch ((int)id)
            {
                case 1: Toggle(Page.Search); break;
                case 2: OpenActiveFolder(); break;
                case 3: Pause(); break;
                case 4: Dispatcher.InvokeAsync(Quit); break;
            }
            return 0;
        });
        foreach (var (id, key) in new (int, uint)[] { (1, 'F'), (2, 'E'), (3, 'L'), (4, 'Q') })
            if (Native.RegisterHotKey(_messages.Handle, id, 0x4003, key)) Hotkeys.Add(id);
        using var stream = GetResourceStream(new Uri("pack://application:,,,/Assets/Luma.ico")).Stream;
        _icon = new System.Drawing.Icon(stream, 32, 32);
        _notify = new Forms.NotifyIcon { Text = "Luma Desktop", Icon = _icon, Visible = true };
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Buka Luma", null, (_, _) => ActivateLuma());
        menu.Items.Add("Luma Files", null, (_, _) => Files());
        menu.Items.Add("Personalisasi", null, (_, _) => Show(Page.Settings));
        var toggle = menu.Items.Add("Jeda tampilan", null, (_, _) => Pause());
        var disable = menu.Items.Add("Nonaktifkan mode permanen", null, (_, _) => SetPermanent(false));
        menu.Opening += (_, _) =>
        {
            toggle.Text = Paused ? "Lanjutkan tampilan" : "Jeda tampilan";
            disable.Visible = Permanent;
        };
        menu.Items.Add("Keluar dari Luma", null, (_, _) => Quit());
        _notify.ContextMenuStrip = menu;
        _notify.MouseClick += (_, a) => { if (a.Button == Forms.MouseButtons.Left) ActivateLuma(); };
    }
    private static void ActivateLuma()
    {
        if (Paused) Pause();
        Show(Page.Home);
    }
    private static async void OpenActiveFolder()
    {
        nint hwnd = Native.GetForegroundWindow();
        string? path = null;
        if (Native.Class(hwnd) == "CabinetWClass")
        {
            try { path = await Shell.Sta(() => Shell.ExplorerPath(hwnd)).WaitAsync(TimeSpan.FromSeconds(2)); }
            catch (Exception e) when (e is COMException or TimeoutException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException) { Log(e); }
        }
        Files(path);
    }
    internal static void Files(string? folder = null)
    {
        Dismiss();
        if (_files == null)
        {
            _files = new FilesWindow(folder);
            _files.Closed += (_, _) => _files = null;
            _files.Show();
        }
        else if (!string.IsNullOrWhiteSpace(folder)) _files.NewTab(folder);
        if (_files.WindowState == WindowState.Minimized) _files.WindowState = WindowState.Normal;
        _files.Activate();
    }
    private static void UpdateShortcuts()
    {
        if (Testing) return;
        if (!Immersive) { _keys?.Dispose(); _keys = null; return; }
        try { _keys ??= new LumaKeys(); }
        catch (Win32Exception e) { Log(e); Warn("Tombol Win tidak tersedia. Gunakan Ctrl + Alt + F untuk mencari di Luma."); }
    }
    internal static void Route(Destination dest)
    {
        switch (dest)
        {
            case Destination.Search: Toggle(Page.Search); break;
            case Destination.Files: Files(); break;
            case Destination.Quick: Toggle(Page.Quick); break;
            case Destination.Calendar: Toggle(Page.Calendar); break;
            case Destination.Settings: Toggle(Page.Settings); break;
            case Destination.Apps: Toggle(Page.Tasks); break;
        }
    }
    internal static void Dismiss()
    {
        var old = Popup;
        Popup = null;
        old?.Close();
    }
    internal static void Toggle(Page page)
    {
        if (Popup?.CurrentPage == page) Dismiss(); else Show(page);
    }
    internal static void Show(Page page)
    {
        Library.Refresh();
        if (Popup != null && Popup.Wide == Flyout.IsWide(page)) { Popup.Navigate(page); Popup.Activate(); return; }
        Dismiss();
        var fly = new Flyout(page);
        Popup = fly;
        fly.Closed += (_, _) => { if (Popup == fly) Popup = null; };
        fly.Show();
        fly.Activate();
    }
    internal static void LoadMode(LoginShortcut shortcut)
    {
        _login = shortcut;
        Permanent = shortcut.Registered;
    }
    internal static void SetPermanent(bool enabled)
    {
        if (_login == null) return;
        try { _login.Set(enabled); }
        catch (Exception ex) when (LoginShortcut.IsError(ex))
        {
            Log(ex);
            Warn("Mode permanen tidak berubah.\n" + ex.Message);
            return;
        }
        Permanent = enabled;
        if (enabled) Prefs.Wallpaper = true;
        else WindowsEffects.Set(false);
        Save();
        SetPaused(!enabled);
    }
    internal static void Pause() => SetPaused(!Paused);
    private static void SetPaused(bool paused)
    {
        Paused = paused;
        UpdateShortcuts();
        if (paused) Dismiss();
        if (WindowsEffects.Enabled) WindowsEffects.Set(true);
        // The open panel would otherwise keep its "Lanjutkan" button and pause again.
        if (Popup?.CurrentPage == Page.Settings) Popup.Navigate(Page.Settings);
        if (Testing && Bar == null) return;
        Bar.Refresh();
        Scene.Update();
    }
    internal static void Apply(bool scene = true)
    {
        Save();
        Palette();
        if (Testing) return;
        Bar.Rebuild();
        if (scene) Scene.Update();
    }
    internal static void Quit() => Current.Shutdown();
    private static void LoadSettings()
    {
        var path = Path.Combine(AppDir, "preferences.json");
        if (!File.Exists(path)) return;
        try
        {
            Prefs = JsonSerializer.Deserialize<Preferences>(File.ReadAllText(path)) ?? new();
            Prefs.Theme = Math.Clamp(Prefs.Theme, 0, Themes.Length - 1);
            Prefs.TrayFavorites ??= [];
            Prefs.Pins ??= [];
            Prefs.Folders ??= [];
        }
        catch (Exception e) when (e is JsonException || Library.DiskError(e)) { Log(e); }
    }
    internal static void Save()
    {
        if (Testing) return;
        Prefs.RememberEffects = Permanent && WindowsEffects.Enabled;
        try
        {
            Directory.CreateDirectory(AppDir);
            var path = Path.Combine(AppDir, "preferences.json");
            File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(Prefs));
            File.Move(path + ".tmp", path, true);
        }
        catch (Exception e) when (Library.DiskError(e)) { Log(e); Warn("Pengaturan hanya berlaku untuk sesi ini."); }
    }
    internal static void Log(Exception e)
    {
        Trace.WriteLine(e);
        if (Testing || Interlocked.Increment(ref _logged) > 24) return;
        try
        {
            Directory.CreateDirectory(AppDir);
            var path = Path.Combine(AppDir, "luma.log");
            if (File.Exists(path) && new FileInfo(path).Length > 512000) File.Move(path, path + ".old", true);
            File.AppendAllText(path, $"{DateTime.Now:s} {e}\n");
        }
        catch (Exception ex) when (Library.DiskError(ex)) { Trace.WriteLine(ex); }
    }
    internal static void Warn(string text)
    {
        if (Testing) throw new InvalidOperationException(text);
        MessageBox.Show(text, "Luma Desktop", MessageBoxButton.OK, MessageBoxImage.Information);
    }
    protected override void OnExit(ExitEventArgs e)
    {
        _keys?.Dispose();
        if (_ownsSession) WindowsEffects.Restore();
        _wait?.Unregister(null);
        _activation?.Dispose();
        if (_messages != null)
        {
            foreach (int id in Hotkeys) Native.UnregisterHotKey(_messages.Handle, id);
            _messages.Dispose();
        }
        Scene.Dispose();
        if (_notify != null) { _notify.Visible = false; _notify.ContextMenuStrip?.Dispose(); _notify.Dispose(); }
        _icon?.Dispose();
        base.OnExit(e);
        if (_failure != null && !Testing) MessageBox.Show("Luma berhenti karena kesalahan.\n" + _failure, "Luma Desktop", MessageBoxButton.OK, MessageBoxImage.Information);
    }
}
