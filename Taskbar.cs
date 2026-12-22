using Forms = System.Windows.Forms;
using System.Net.NetworkInformation;

namespace Luma;

internal sealed class Taskbar : Window
{
    private sealed record TaskItem(nint Hwnd, uint Pid, Button Button, TextBlock Fallback, Image Image, Border Light)
    {
        public string Title { get; set; } = "";
        public bool Active { get; set; }
        public int Order { get; init; }
    }
    private readonly Dictionary<nint, TaskItem> _tasks = [];
    private readonly StackPanel _dock = H();
    private readonly StackPanel _fixed = H();
    private readonly StackPanel _running = H();
    private readonly TextBlock _time = Txt("", 12.5, "Ink", true);
    private readonly TextBlock _date = Txt("", 10.5, "Sub");
    private readonly TextBlock _volume = Glyph("\uE767", 15);
    private readonly TextBlock _network = Glyph("\uE701", 15);
    private readonly TextBlock _battery = Txt("", 11, "Sub");
    private readonly TextBlock _batteryIcon = Glyph("\uE858", 17);
    private readonly TextBlock _searchLabel = Txt("Cari apa saja", 12.5, "Sub");
    private readonly StackPanel _left = H();
    private readonly StackPanel _right = H();
    private readonly Button _more;
    private readonly Button _search;
    private readonly Button _files;
    private readonly Grid _layout;
    private readonly DispatcherTimer _previewDelay;
    private readonly DispatcherTimer _settle;
    private ForegroundWatch? _watch;
    private DispatcherTimer? _pulse;
    private TaskPreview? _preview;
    private TaskItem? _pending;
    private long _revealUntil;
    private int _ticks;
    private int _capacity;
    private bool _autoHide;
    private bool _busy;
    private bool _started;
    private bool _small;
    private double _lastWidth;
    private Native.Box _position;
    private bool _trayOpen;
    private Native.Box _monitor;
    private long _settleUntil;
    private bool _full, _queued;
    private int _created;
    private const int Slot = 46;
    public Taskbar()
    {
        Title = "Luma Taskbar";
        ShowActivated = false;
        ShowInTaskbar = false;
        Topmost = true;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.Manual;
        UseLayoutRounding = true;
        SetResourceReference(BackgroundProperty, "Base");
        SourceInitialized += (_, _) => Native.NonActivating(this);
        _previewDelay = Every(390, OpenPreview);
        _previewDelay.Stop();
        _settle = Every(30, Settle);
        _settle.Stop();
        _layout = new Grid().Set(Panel.BackgroundProperty, "BarWash");
        var edge = Line().Set(Border.BackgroundProperty, "BarLight");
        edge.VerticalAlignment = VerticalAlignment.Top;
        _layout.Children.Add(edge);
        var mark = Btn(Mark(25), "Luma", () => App.Toggle(App.Immersive ? Page.Search : Page.Home), 43, 39);
        mark.Padding = new Thickness(0);
        mark.MouseEnter += (_, _) => ScaleTo(mark, 1.13, 200);
        _search = Btn(H(Glyph("\uE721", 15), _searchLabel.Space(9)), "Pencarian • Ctrl + Alt + F", () => App.Toggle(Page.Search), 158, 32, true);
        _search.HorizontalContentAlignment = HorizontalAlignment.Left;
        _search.BorderBrush = Ink("Line");
        mark.SetResourceReference(BackgroundProperty, "Tint");
        mark.Height = 34;
        _left.Children.Add(mark);
        _left.Children.Add(_search.Space(5));
        _left.Children.Add(Tool("\uF246", "Tampilan tugas • Win + Tab", () => { if (App.Immersive) App.Toggle(Page.Tasks); else Key(9); }, 36, 17).Space(5));
        _left.HorizontalAlignment = HorizontalAlignment.Left;
        _layout.Children.Add(_left.Space(8));

        _files = DockButton(FileMark(), "Luma Files • Ctrl + Alt + E", () => App.Files());
        _more = Tool("\uE712", "Jendela lain", More, 39, 19);
        _dock.Children.Add(_fixed);
        _dock.Children.Add(_running);
        _dock.Children.Add(_more);
        _dock.HorizontalAlignment = HorizontalAlignment.Center;
        var island = Card(_dock, "Card", radius: 13, outline: true);
        island.HorizontalAlignment = HorizontalAlignment.Center;
        island.VerticalAlignment = VerticalAlignment.Center;
        island.Padding = new Thickness(5, 0, 5, 0);
        _layout.Children.Add(island);

        var hidden = Tool("\uE70E", "Baki sistem", () => App.Toggle(Page.Tray), 31, 13);
        hidden.ToolTipOpening += (_, _) => hidden.ToolTip = App.Immersive ? "Baki sistem" : "Baki sistem • Klik kanan untuk ikon Windows";
        hidden.MouseRightButtonUp += (_, e) =>
        {
            e.Handled = true;
            if (App.Immersive) App.Toggle(Page.Tray); else HiddenIcons();
        };
        _right.Children.Add(hidden);
        var toggles = Btn(H(_network, _volume.Space(9), _batteryIcon.Space(9), _battery.Space(4)), "Kontrol cepat • Win + A", () => App.Toggle(Page.Quick), h: 34, filled: true);
        toggles.MouseRightButtonUp += (_, e) => { e.Handled = true; if (App.Immersive) App.Toggle(Page.Quick); else Key('A'); };
        toggles.PreviewMouseWheel += (_, e) =>
        {
            var audio = Sound.Read();
            if (audio.HasValue) Sound.Read(audio.Value.Level + Math.Sign(e.Delta) * 2, false);
            UpdateStatus();
        };
        _right.Children.Add(toggles);
        _right.Children.Add(Tool("\uE713", "Personalisasi Luma", () => App.Toggle(Page.Settings), 32, 16));
        _time.TextAlignment = _date.TextAlignment = TextAlignment.Center;
        var clock = Btn(V(_time, _date), "Kalender • Win + N", () => App.Toggle(Page.Calendar), h: 42);
        clock.Padding = new Thickness(8, 0, 8, 0);
        clock.MouseRightButtonUp += (_, e) => { e.Handled = true; if (App.Immersive) App.Toggle(Page.Calendar); else Key('N'); };
        _right.Children.Add(clock);
        _right.Children.Add(Btn(Line(true).Space(0, 7, 0, 7), "Tampilkan desktop", () => Key('D'), 12, 38));
        _right.HorizontalAlignment = HorizontalAlignment.Right;
        _layout.Children.Add(_right.Space(0, 0, 5));
        Content = Card(_layout, "Base", 0, 0);
        ContextMenu = Menu(Cmd("\uE790", "Personalisasi Luma", () => App.Show(Page.Settings)),
            Cmd("\uE8B7", "Luma Files", () => App.Files(), hint: "Ctrl+Alt+E"),
            Cmd("\uE8A9", "Baki sistem", () => App.Show(Page.Tray)),
            Cmd("\uE7C4", "Jendela aktif", () => App.Show(Page.Tasks)),
            Cmd("\uE769", "Jeda tampilan", App.Pause, hint: "Ctrl+Alt+L"),
            Cmd("\uE7E8", "Keluar dari Luma", App.Quit, hint: "Ctrl+Alt+Q"));
        Closed += (_, _) => { _pulse?.Stop(); _settle.Stop(); _watch?.Dispose(); ClosePreview(); Library.Changed -= Rebuild; };
    }
    public static Grid FileMark()
    {
        var g = new Grid { Height = 28, Width = 29 };
        g.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse("M1 5 Q1 3 4 3 H11 L15 7 H25 Q28 7 28 10 V22 Q28 25 25 25 H4 Q1 25 1 22Z"), Fill = ColorOf("#F9B94D") });
        g.Children.Add(new Border { Background = ColorOf("#FFF3C6"), CornerRadius = new CornerRadius(2), Margin = new Thickness(3, 9, 3, 6) });
        g.Children.Add(new Border { Background = new LinearGradientBrush(Color.FromRgb(255, 228, 133), Color.FromRgb(253, 175, 61), 90), CornerRadius = new CornerRadius(3), Margin = new Thickness(1, 11, 1, 3) });
        g.Children.Add(new Border { Background = ColorOf("#9771FF"), CornerRadius = new CornerRadius(3), Margin = new Thickness(14, 18, 4, 6) });
        return g;
    }
    public void Start()
    {
        _started = true;
        _ = new WindowInteropHelper(this).EnsureHandle();
        Library.Changed += Rebuild;
        Refresh();
        _pulse = Every(240, Refresh);
        _watch = new ForegroundWatch(() => Queue(true), box => { if (box.Covers(_monitor) != _full) Queue(false); });
    }
    private void Queue(bool focus)
    {
        if (focus) Settling();
        if (_queued) return;
        _queued = true;
        Dispatcher.InvokeAsync(() => { _queued = false; Refresh(); }, DispatcherPriority.Send);
    }
    // Explorer raises its own taskbar a moment after focus changes or a full-screen app exits.
    private void Settling() { _settleUntil = Environment.TickCount64 + 900; _settle.Start(); }
    private void Settle()
    {
        if (Environment.TickCount64 > _settleUntil) _settle.Stop();
        else if (IsVisible) Raise(Native.Tray);
    }
    // A context menu holds the mouse while it is open and must stay above the bar.
    private bool Interacting => App.Popup != null || _preview != null || ContextMenu.IsOpen || Mouse.Captured != null;
    private void Raise(nint tray, bool force = false)
    {
        var h = Native.Handle(this);
        if (force || (!Interacting && Native.IsAbove(tray, h)))
            Native.SetWindowPos(h, -1, _position.Left, _position.Top, _position.Width, _position.Height, 0x10 | 0x4000);
    }
    private void Conceal()
    {
        ClosePreview();
        ContextMenu.IsOpen = false;
        if (IsVisible) Hide();
    }
    private static void Key(ushort key) { App.Dismiss(); Native.WindowsKey(key); }
    public void Reveal()
    {
        if (App.Immersive) { App.Show(Page.Tray); return; }
        App.Dismiss();
        _revealUntil = Environment.TickCount64 + 10000;
        ClosePreview();
        Hide();
    }
    private async void HiddenIcons()
    {
        if (_trayOpen) return;
        App.Dismiss();
        _trayOpen = true;
        try
        {
            if (!await Task.Run(() => Native.OverflowButton(true)).WaitAsync(TimeSpan.FromSeconds(2))) Reveal();
        }
        catch (TimeoutException e) { App.Log(e); Reveal(); }
        finally { _trayOpen = false; }
    }
    public void Refresh()
    {
        _ticks++;
        if (App.Paused || Environment.TickCount64 < _revealUntil) { Conceal(); return; }
        var tray = Native.Tray;
        if (tray == 0 || !Native.GetWindowRect(tray, out var rect) || rect.Height < 2) { Conceal(); return; }
        var screen = Forms.Screen.FromHandle(tray);
        var b = screen.Bounds;
        var work = screen.WorkingArea;
        bool check = _ticks % 4 == 1;
        if (check) _autoHide = Native.AutoHide();
        _monitor = new Native.Box(b.X, b.Y, b.Width, b.Height);
        var state = ScreenState.Scan(_monitor, new Native.Box(work.X, work.Y, work.Width, work.Height), _autoHide);
        _full = state.Full;
        if (check) App.Scene.Tick(state.Covered, _full);
        if (_autoHide)
        {
            var p = Forms.Cursor.Position;
            if (App.Popup == null && !(IsVisible && Interacting) && (p.Y < b.Bottom - (IsVisible ? rect.Height + 3 : 3) || !b.Contains(p))) { Conceal(); return; }
            rect.Top = b.Bottom - rect.Height;
            rect.Bottom = b.Bottom;
        }
        if ((_full && App.Popup == null) || rect.Height > b.Height / 4 || rect.Width < b.Width / 2) { Conceal(); return; }
        bool shown = !IsVisible, moved = !_position.Equals(rect);
        // Rebuilding only after a size change keeps the icons from blinking each time the bar returns.
        if (moved)
        {
            _position = rect;
            double dpi = Math.Max(1, Native.GetDpiForWindow(tray) / 96d);
            Left = rect.Left / dpi; Top = rect.Top / dpi; Width = rect.Width / dpi; Height = rect.Height / dpi;
            _layout.LayoutTransform = new ScaleTransform(Math.Min(1, Height / 45), Math.Min(1, Height / 45));
            _lastWidth = Width / Math.Min(1, Height / 45);
            Rebuild();
        }
        if (_ticks % 2 == 0 || moved || shown) SyncTasks(Native.GetForegroundWindow());
        if (_ticks % 4 == 0 || shown || App.Prefs.Seconds) UpdateClock();
        if (_ticks % 12 == 0 || shown) UpdateStatus();
        if (shown) { Show(); Settling(); }
        // Explorer can raise Shell_TrayWnd again after the Start menu or Win+D.
        Raise(tray, moved || shown);
    }
    private void UpdateStatus()
    {
        _network.Text = NetworkInterface.GetIsNetworkAvailable() ? "\uE701" : "\uF384";
        var audio = Sound.Read();
        _volume.Text = audio is { Muted: false, Level: > 0 } ? "\uE767" : "\uE74F";
        bool power = Native.GetSystemPowerStatus(out var p) && p.Percent <= 100;
        _batteryIcon.Visibility = _battery.Visibility = power && !_small ? Visibility.Visible : Visibility.Collapsed;
        _battery.Text = $"{p.Percent}%";
        if (power) _batteryIcon.Text = ((char)((p.Line == 1 ? 0xE85A : 0xE850) + Math.Clamp((int)Math.Round(p.Percent / 10d), 0, 10))).ToString();
    }
    private void UpdateClock()
    {
        var now = DateTime.Now;
        _time.Text = now.ToString(App.Prefs.Seconds ? "HH:mm:ss" : "HH:mm");
        _date.Text = now.ToString("dd MMM yyyy", Locale);
    }
    private static Button DockButton(UIElement icon, string title, Action action)
    {
        var b = Btn(icon, title, action, Slot - 2, 41).Space(1, 0, 1);
        b.Padding = new Thickness(0);
        b.MouseEnter += (_, _) => ScaleTo(icon, 1.16, 175);
        b.MouseLeave += (_, _) => ScaleTo(icon, 1, 180);
        return b;
    }
    public void Rebuild()
    {
        _small = _lastWidth < 970 || App.Prefs.Compact;
        _searchLabel.Visibility = _small ? Visibility.Collapsed : Visibility.Visible;
        _search.Width = _small ? 37 : 158;
        _fixed.Children.Clear();
        _fixed.Children.Add(_files);
        var pins = App.Prefs.Pins.SelectMany(p => Library.Apps.Where(a => a.Target == p)).Take(5).ToList();
        if (pins.Count == 0) pins = Library.Favorites().Where(e => e.Type == Kind.App).Take(2).ToList();
        foreach (var app in pins.Take(Math.Clamp((int)((_lastWidth - 750) / Slot), 0, 5)))
        {
            var b = DockButton(app.Image(27), app.Name, app.Open);
            b.ContextMenu = Menu(Cmd("\uE8A7", "Buka aplikasi", app.Open), PinCommand(app));
            _fixed.Children.Add(b);
        }
        var separator = Line(true).Space(7, 0, 7);
        separator.Height = 22;
        _fixed.Children.Add(separator);
        _capacity = Math.Max(1, (int)((_lastWidth - (_small ? 462 : 588) - 16) / Slot) - _fixed.Children.Count + 1);
        UpdateClock();
        UpdateStatus();
        LayoutTasks();
    }
    public static MenuItem PinCommand(Entry entry)
    {
        bool pinned = App.Prefs.Pins.Contains(entry.Target);
        return Cmd("\uE718", pinned ? "Lepas dari taskbar" : "Sematkan ke taskbar", () =>
        {
            App.Prefs.Pins.Remove(entry.Target);
            if (!pinned) App.Prefs.Pins.Insert(0, entry.Target);
            if (App.Prefs.Pins.Count > 5) App.Prefs.Pins.RemoveRange(5, App.Prefs.Pins.Count - 5);
            App.Apply(false);
        });
    }
    private void SyncTasks(nint foreground)
    {
        if (_busy) return;
        _busy = true;
        try
        {
            HashSet<nint> live = [];
            bool dirty = false;
            Native.EnumWindows((h, _) =>
            {
                if (!Native.InTaskList(h)) return true;
                var title = Native.Caption(h);
                if (string.IsNullOrWhiteSpace(title)) return true;
                live.Add(h);
                Native.GetWindowThreadProcessId(h, out var pid);
                if (!_tasks.TryGetValue(h, out var item) || item.Pid != pid)
                {
                    item = CreateTask(h, pid);
                    _tasks[h] = item;
                    LoadIcon(item);
                    dirty = true;
                }
                item.Title = title;
                bool active = foreground == h;
                if (active != item.Active)
                {
                    item.Active = active;
                    item.Light.SetResourceReference(Border.BackgroundProperty, active ? "Accent" : "Sub");
                    item.Light.BeginAnimation(FrameworkElement.WidthProperty, Tween(null, active ? 21 : 5, 220));
                    if (active) item.Button.SetResourceReference(BackgroundProperty, "Tint");
                    else item.Button.Background = Brushes.Transparent;
                }
                return true;
            }, 0);
            foreach (var h in _tasks.Keys.Where(h => !live.Contains(h)).ToList())
            {
                if (h == _pending?.Hwnd) ClosePreview();
                _tasks.Remove(h);
                dirty = true;
            }
            if (dirty) LayoutTasks();
        }
        finally { _busy = false; }
    }
    private TaskItem CreateTask(nint hwnd, uint pid)
    {
        var fallback = Glyph("\uE737", 23, "Sub");
        var icon = Pic(null, 26);
        var light = Card(null, "Sub", radius: 2);
        light.Height = 3; light.Width = 5;
        light.VerticalAlignment = VerticalAlignment.Bottom;
        var body = new Grid { Children = { fallback, icon } };
        var button = DockButton(body, "", () => { ClosePreview(); App.Dismiss(); Native.Switch(hwnd); });
        button.Content = null; // Detach the icon from the button before it moves into the grid.
        button.Content = new Grid { Height = 37, Children = { body.Space(0, 0, 0, 2), light } };
        button.ContextMenu = Menu(Cmd("\uE737", "Buka / minimalkan", () => Native.Switch(hwnd)), Cmd("\uE711", "Tutup jendela", () => Native.PostMessageW(hwnd, 0x10, 0, 0)));
        var item = new TaskItem(hwnd, pid, button, fallback, icon, light) { Order = _created++ };
        button.MouseEnter += (_, _) => { ClosePreview(); _pending = item; _previewDelay.Start(); };
        button.MouseLeave += (_, _) => { _previewDelay.Stop(); _ = DelayedClose(item); };
        button.ContextMenuOpening += (_, _) => ClosePreview();
        button.MouseUp += (_, e) => { if (e.ChangedButton == MouseButton.Middle) Native.PostMessageW(hwnd, 0x10, 0, 0); };
        return item;
    }
    private static async void LoadIcon(TaskItem task)
    {
        BitmapSource? src = task.Pid == Environment.ProcessId ? Asset("mark.png") : null;
        // Many programs set their icon only after the window appears.
        for (int i = 0; src == null && i < 4; i++)
        {
            if (i > 0) await Task.Delay(i * 900);
            src = await Task.Run(() => Shell.WindowIcon(task.Hwnd));
        }
        if (src == null) return;
        task.Image.Source = src;
        task.Fallback.Visibility = Visibility.Collapsed;
    }
    // Dictionary slots are reused after a window closes, so its own order would shuffle the icons.
    private IEnumerable<TaskItem> Ordered => _tasks.Values.OrderBy(t => t.Order);
    private void LayoutTasks()
    {
        bool overflow = _tasks.Count > _capacity;
        int visible = overflow ? _capacity - 1 : _capacity;
        _running.Children.Clear();
        foreach (var item in Ordered.Take(visible)) _running.Children.Add(item.Button);
        _more.Visibility = overflow ? Visibility.Visible : Visibility.Collapsed;
        if (_fixed.Children.Count > 0) _fixed.Children[^1].Visibility = _tasks.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }
    internal UIElement TaskList()
    {
        var stack = V();
        foreach (var item in Ordered.OrderByDescending(t => t.Active))
        {
            UIElement icon = item.Image.Source is { } src ? Pic(src, 26) : Glyph("\uE737", 20, "Accent");
            stack.Children.Add(RowButton(icon, item.Title, Native.IsIconic(item.Hwnd) ? "Diminimalkan" : "Terbuka",
                () => { App.Dismiss(); Native.Activate(item.Hwnd); }, Glyph("\uE76C", 13, "Sub")));
        }
        if (stack.Children.Count == 0) stack.Children.Add(Txt("Tidak ada jendela terbuka", 14, "Sub").Center());
        return Scroll(stack);
    }
    private void More()
    {
        var list = Menu(Ordered.Select(t => Cmd(t.Active ? "\uE73E" : "\uE737", t.Title, () => Native.Activate(t.Hwnd))).ToArray());
        Pop(list, _more);
    }
    private void OpenPreview()
    {
        _previewDelay.Stop();
        var item = _pending;
        if (item == null || !item.Button.IsMouseOver || !_started || App.Popup != null || item.Button.ContextMenu.IsOpen) return;
        var point = item.Button.PointToScreen(new Point(item.Button.ActualWidth / 2, 0));
        _preview = new TaskPreview(item.Hwnd, item.Title, point, ClosePreview);
        _preview.MouseLeave += (_, _) => _ = DelayedClose(item);
        _preview.Show();
    }
    private async Task DelayedClose(TaskItem item)
    {
        await Task.Delay(210);
        if (_pending == item && _preview?.IsMouseOver != true && !item.Button.IsMouseOver) ClosePreview();
    }
    private void ClosePreview()
    {
        _previewDelay.Stop();
        _preview?.Close();
        _preview = null;
        _pending = null;
    }
    internal FrameworkElement CheckLayout()
    {
        _lastWidth = 1500;
        Rebuild();
        return (FrameworkElement)Content;
    }
}

internal sealed class TaskPreview : Window
{
    private nint _thumb;
    public TaskPreview(nint source, string title, Point center, Action close)
    {
        ShowActivated = ShowInTaskbar = false;
        Topmost = true;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        Width = 267; Height = 185;
        Background = Ink("Panel");
        var head = Cols("* 30", Txt(title, 12, "Ink", true), Tool("\uE711", "Tutup jendela", () => { close(); Native.PostMessageW(source, 0x10, 0, 0); }, 28, 12));
        var go = Btn(Glyph("\uE737", 26, "Sub"), "", () => { close(); Native.Activate(source); });
        Content = Rows("30 *", head, go).Space(10, 4, 9, 9);
        SourceInitialized += (_, _) =>
        {
            Native.NonActivating(this);
            Native.Round(this);
            double scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
            Left = center.X / scale - Width / 2;
            Top = center.Y / scale - Height - 9;
            if (Native.DwmRegisterThumbnail(Native.Handle(this), source, out _thumb) != 0 || Native.DwmQueryThumbnailSourceSize(_thumb, out var size) != 0 || size.IsEmpty) return;
            double k = Math.Min(247d / size.Width, 139d / size.Height) * scale;
            int w = (int)(size.Width * k), h = (int)(size.Height * k);
            var props = new Native.Thumbnail { Flags = 1 | 8, Visible = 1, Destination = new Native.Box((int)(Width * scale - w) / 2, (int)(105 * scale - h / 2), w, h) };
            Native.DwmUpdateThumbnailProperties(_thumb, ref props);
        };
        Closed += (_, _) => { if (_thumb != 0) Native.DwmUnregisterThumbnail(_thumb); };
    }
}
