namespace Luma;

// Runs without registering shortcuts, installing the taskbar, or touching the desktop.
internal static class Checks
{
    private static readonly string Output = Path.Combine(Environment.CurrentDirectory, "obj", "check");
    private static readonly List<string> Report = [];
    private static void Verify(bool ok, string name)
    {
        if (!ok) throw new InvalidOperationException(name);
        Report.Add("OK  " + name);
    }
    public static async Task<int> Live(Taskbar bar)
    {
        Directory.CreateDirectory(Output);
        try
        {
            App.Show(Page.Home);
            await Library.Load();
            await Task.Delay(1250);
            Report.Add($"Shortcuts: {App.Hotkeys.Count}/4");
            Report.Add("Desktop: " + App.Scene.Status);
            Native.GetWindowRect(Native.Tray, out var original);
            Native.GetWindowRect(Native.Handle(bar), out var overlay);
            Verify(bar.IsVisible && overlay.Equals(original), $"Taskbar aligned at {overlay.Left},{overlay.Top}, {overlay.Width}x{overlay.Height} px");
            Verify(App.Scene.Attached, "Wallpaper connected");
            Render((FrameworkElement)bar.Content, (int)bar.ActualWidth, (int)bar.ActualHeight, "LiveBar");
            App.Pause();
            Verify(!App.Scene.Attached && !bar.IsVisible && Native.IsWindowVisible(Native.Tray), "Pause and native taskbar");
            return 0;
        }
        catch (Exception ex) { Report.Add("FAILED " + ex); return 1; }
        finally { File.WriteAllLines(Path.Combine(Output, "live.txt"), Report); }
    }
    public static async Task<int> Run()
    {
        Directory.CreateDirectory(Output);
        try
        {
            App.Prefs.Motion = false;
            CheckChords();
            await Library.Load();
            Verify(Library.Apps.Length > 0, $"App catalog: {Library.Apps.Length}");
            Verify(Library.Search("luma files").Any(x => x == Library.Files), "Launcher search");
            Verify(await Shell.Icon(Environment.ProcessPath!, 64) != null, "Windows shell icon");
            Verify(FileOperations.Destination(Output, "Foto 1") == Path.Combine(Output, "Foto 1"), "Name validation");
            foreach (string invalid in new[] { "..", "CON.txt", "a/b", "trailing.", "c:\\temp" })
            {
                bool rejected = false;
                try { FileOperations.Destination(Output, invalid); } catch (ArgumentException) { rejected = true; }
                Verify(rejected, "Rejected " + invalid);
            }
            string sample = Path.Combine(Output, "operations", Guid.NewGuid().ToString("N"));
            var startup = Directory.CreateDirectory(Path.Combine(sample, "Startup uji")).FullName;
            var login = new LoginShortcut(startup, Environment.ProcessPath!);
            App.LoadMode(login);
            Verify(!App.Permanent, "Permanent mode defaults to off");
            var copied = Directory.CreateDirectory(Path.Combine(sample, "copy")).FullName;
            var moved = Directory.CreateDirectory(Path.Combine(sample, "move")).FullName;
            const string filename = "Uji spasi • Luma.txt";
            var source = Path.Combine(sample, filename);
            File.WriteAllText(source, "Luma");
            Verify(FileOperations.Transfer(0, [source], copied, false) && File.Exists(source), "Shell copy");
            var copy = Path.Combine(copied, filename);
            Verify(FileOperations.Transfer(0, [copy], moved, true) && !File.Exists(copy) && File.ReadAllText(Path.Combine(moved, filename)) == "Luma", "Shell move and Unicode paths");
            var records = DiskItem.ReadFolder(Environment.CurrentDirectory, false, CancellationToken.None);
            Verify(records.Count > 0, $"Directory read: {records.Count} items");
            Report.Add("Tray InvokePattern: " + await Task.Run(() => Native.OverflowButton(false)).WaitAsync(TimeSpan.FromSeconds(5)));
            Report.Add("Volume API: " + (Sound.Read() != null));
            Report.Add("Readable Windows animation settings: " + WindowsEffects.Available);
            foreach (var page in Enum.GetValues<Page>())
            {
                var panel = new Flyout(page);
                await Capture(panel, page.ToString());
                if (page == Page.Home)
                {
                    var field = Descendants<TextBox>(panel).First();
                    field.Text = "Luma";
                    await Task.Delay(50);
                    Verify(Descendants<ListBox>(panel).Any(b => b.Items.Count > 0), "Live search field");
                    field.Clear();
                }
                if (page == Page.Settings)
                {
                    Button Switch() => Descendants<Button>(panel).Single(b => System.Windows.Automation.AutomationProperties.GetName(b) == "Mode permanen");
                    Switch().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    await Task.Delay(150);
                    Verify(App.Permanent && !App.Paused && login.Registered, "Settings switch creates verified shortcut in test folder");
                    App.LoadMode(new LoginShortcut(startup, Environment.ProcessPath!));
                    Verify(App.Immersive, "Mode survives reload");
                    Verify(!Descendants<TextBlock>(panel).Any(t => t.Text is "Start Windows" or "Taskbar asli"), "Native Start removed in permanent mode");
                    Render((FrameworkElement)panel.Content, (int)panel.ActualWidth, (int)panel.ActualHeight, "Permanen");
                    await CheckDesktop(panel);
                    App.Pause();
                    Verify(App.Paused && login.Registered, "Temporary pause preserves login");
                    App.Pause();
                    Switch().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Verify(!App.Permanent && App.Paused && !Directory.EnumerateFiles(startup).Any(), "Disable removes shortcut and pauses the overlay");
                    App.Pause();
                    string foreign = Path.Combine(startup, "Luma Desktop.lnk");
                    File.WriteAllText(foreign, "unrelated");
                    bool rejected = false;
                    try { login.Set(true); } catch (Exception ex) when (LoginShortcut.IsError(ex)) { rejected = true; }
                    Verify(rejected && File.ReadAllText(foreign) == "unrelated", "Foreign shortcut is not replaced");
                }
                panel.Close();
            }
            await CheckFullScreen();
            var bar = new Taskbar();
            Render(bar.CheckLayout(), 1500, 48, "Taskbar");
            bar.Close();
            var files = new FilesWindow(null);
            await Capture(files, "Files");
            files.Go(Environment.CurrentDirectory);
            await Task.Delay(450);
            var listing = Descendants<ListBox>(files).Single();
            Verify(listing.Items.Count == records.Count, "Folder view populates");
            listing.SelectedIndex = 0;
            Render((FrameworkElement)files.Content, (int)files.ActualWidth, (int)files.ActualHeight, "List");
            App.Prefs.ListView = false;
            files.NewTab(Output);
            await Task.Delay(350);
            Verify(listing.Items.Count > 0, "Second tab and tile mode");
            Render((FrameworkElement)files.Content, (int)files.ActualWidth, (int)files.ActualHeight, "Grid");
            files.Close();
            App.Prefs.Motion = true;
            foreach (int index in Enumerable.Range(0, Themes.Length))
            {
                App.Prefs.Theme = index; Palette();
                string exported = WindowsWallpaper.Export(Path.Combine(Output, "Wallpapers"));
                var wallpaper = new BitmapImage(new Uri(exported));
                Verify(Path.GetFileNameWithoutExtension(exported) == Themes[index] &&
                    wallpaper.PixelWidth == Asset(Themes[index] + ".jpg").PixelWidth &&
                    wallpaper.PixelWidth > Asset(Themes[index] + "-small.jpg").PixelWidth,
                    $"Full-size Windows wallpaper: {Themes[index]}");
                var scene = new SceneView();
                Render(scene, 1280, 720, Themes[index]);
                scene.Stop();
            }
            Report.Add("OK  All surfaces rendered");
            return 0;
        }
        catch (Exception ex) { Report.Add("FAILED " + ex); return 1; }
        finally { File.WriteAllLines(Path.Combine(Output, "report.txt"), Report); }
    }
    private static void CheckChords()
    {
        var state = new WinChords();
        WinChords.Result Key(int key, bool down = true, bool shift = false) => state.Route(key, down, false, shift, false);
        foreach (var win in new[] { 0x5B, 0x5C })
        {
            Key(win); Key(win);
            Verify(Key(win, false) is { MaskStart: true, Open: Destination.Search }, $"Win {win} tap opens Luma");
            foreach (var (key, dest) in new (int, Destination)[] { ('S', Destination.Search), ('Q', Destination.Search), ('E', Destination.Files), ('A', Destination.Quick), ('I', Destination.Settings), ('N', Destination.Calendar), (9, Destination.Apps) })
            {
                Key(win);
                Verify(Key(key) == new WinChords.Result(true, false, dest) && Key(key).Block && Key(key).Open == Destination.None
                    && Key(win, false) is { MaskStart: true, Open: Destination.None } && Key(key, false).Block, $"Win {win} + {key} mapped once");
            }
            Key(win); Key(0xA0);
            Verify(!Key('S', shift: true).Block && Key(win, false) == default, "Win+Shift+S unchanged");
            Key(win);
            Verify(Key('D') == default && Key(win, false) == default && Key('S') == default, "Desktop shortcut and plain typing unchanged");
        }
        Key(0x5B); Key('L');
        Verify(state.Route('S', true, false, false, false, false) == default, "Typing works after Win+L hides the key release");
        Key(0x5B);
        Verify(Key(0x5B, false) is { MaskStart: true, Open: Destination.Search }, "Win tap still opens Luma after unlocking");
        Verify(state.Route(27, true, true, false, false) is { Block: true, Open: Destination.Search }, "Ctrl+Escape opens Luma");
    }
    private static async Task CheckFullScreen()
    {
        // A pretend monitor far outside the real ones. Nothing here is visible to the user.
        var monitor = new Native.Box(-31000, -31000, 900, 600);
        var work = new Native.Box(-31000, -31000, 900, 560);
        List<Window> windows = [];
        async Task<Window> Open(Native.Box box, Window? owner = null)
        {
            var w = new Window { WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, ShowActivated = false, WindowStartupLocation = WindowStartupLocation.Manual, Left = -31000, Top = -31000, Width = 200, Height = 100 };
            if (owner != null) w.Owner = owner;
            w.Show();
            windows.Add(w);
            Native.SetWindowPos(Native.Handle(w), 0, box.Left, box.Top, box.Width, box.Height, 0x10);
            await Task.Delay(60);
            return w;
        }
        try
        {
            Verify(ScreenState.Scan(monitor, work, false) == default, "Empty monitor is not full screen");
            var app = await Open(work);
            Verify(ScreenState.Scan(monitor, work, false) == new ScreenState.Result(false, true), "Maximized app covers the desktop without being full screen");
            app.Close();
            app = await Open(monitor);
            Verify(ScreenState.Scan(monitor, work, false) == new ScreenState.Result(true, true), "Full-screen app detected without focus");
            var dialog = await Open(new Native.Box(-30800, -30800, 300, 200), app);
            Verify(ScreenState.Scan(monitor, work, false).Full, "Dialog of a full-screen app keeps the taskbar hidden");
            dialog.Close();
            await Open(new Native.Box(-30800, -30800, 300, 200));
            Verify(ScreenState.Scan(monitor, work, false) == new ScreenState.Result(false, true), "Another window in front brings the taskbar back");
        }
        finally { foreach (var w in windows) w.Close(); }
    }
    private static async Task CheckDesktop(Window host)
    {
        // A sibling child emulates the icon view. No real desktop window is modified.
        nint parent = Native.Handle(host);
        Native.GetClientRect(parent, out var rect);
        using var icons = new HwndSource(new HwndSourceParameters("Luma test icons", 60, 60)
        {
            ParentWindow = parent, WindowStyle = 0x50000000
        });
        using var scene = new DesktopScene();
        scene.Attach(parent, icons.Handle, rect, true);
        await Task.Delay(120);
        Verify(scene.Attached && Native.GetWindow(icons.Handle, 3) != 0, "Clean desktop covers test icon view");
        scene.Dispose();
        Verify(Native.GetWindow(icons.Handle, 3) == 0 && Native.IsWindowVisible(icons.Handle), "Native icons revealed after teardown");
    }
    private static IEnumerable<T> Descendants<T>(DependencyObject parent) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T target) yield return target;
            foreach (var nested in Descendants<T>(child)) yield return nested;
        }
    }
    private static async Task Capture(Window window, string name)
    {
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.Left = window.Top = -30000;
        window.ShowActivated = window.ShowInTaskbar = window.Topmost = false;
        window.Show();
        await Task.Delay(330);
        Render((FrameworkElement)window.Content, (int)window.ActualWidth, (int)window.ActualHeight, name);
    }
    private static void Render(FrameworkElement view, int width, int height, string name)
    {
        var size = new Size(width, height);
        view.Measure(size);
        view.Arrange(new Rect(size));
        view.UpdateLayout();
        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(view);
        PngBitmapEncoder png = new();
        png.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(Path.Combine(Output, name + ".png"));
        png.Save(stream);
    }
}
