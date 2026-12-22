using System.Windows.Shell;

namespace Luma;

public sealed class DiskImage : ContentControl
{
    public DiskImage()
    {
        VerticalContentAlignment = VerticalAlignment.Center;
        HorizontalContentAlignment = HorizontalAlignment.Center;
        void Refresh()
        {
            if (DataContext is not DiskItem file) { Content = null; return; }
            bool preview = Width >= 48 && file.Local && file.Type is "JPG" or "JPEG" or "PNG" or "WEBP" or "BMP" or "GIF";
            Content = file.Folder ? new Viewbox { Child = Taskbar.FileMark(), Width = Width, Height = Height } : Shell.ItemImage(file.FullPath, Width, file.Symbol, preview);
        }
        // WPF can propagate DataContext before the template's Width has been applied.
        Loaded += (_, _) => Refresh();
        DataContextChanged += (_, _) => { if (IsLoaded) Refresh(); };
        MouseEnter += (_, _) => ScaleTo(this, 1.10, 150);
        MouseLeave += (_, _) => ScaleTo(this, 1, 150);
    }
}

internal sealed partial class FilesWindow : Window
{
    private sealed class Tab(string path)
    {
        public string Path = path;
        public Stack<string> Past = new();
        public Stack<string> Future = new();
        public string Filter = "";
        public string DisplayName => NameOf(Path);
    }
    private static string NameOf(string path) => path.Length == 0 ? "Beranda" : Path.GetFileName(path) is { Length: > 0 } name ? name : path;
    private readonly List<Tab> _tabs = [];
    private Tab _tab = null!;
    private readonly StackPanel _strip = H();
    private readonly StackPanel _nav = V();
    private readonly Border _main = new();
    private readonly Border _addressArea = new();
    private readonly Border _inspector = new();
    private readonly Border _side;
    private readonly Border _listing;
    private readonly TextBox _filter = new();
    private readonly Border _searchField;
    private readonly TextBlock _status = Txt("", 12, "Sub");
    private readonly Button _back, _next, _up, _maximize;
    private readonly Button _cut, _copy, _rename, _delete, _layout, _details, _paste, _newFolder, _extras;
    private readonly ListBox _list = new() { SelectionMode = SelectionMode.Extended, AllowDrop = true };
    private readonly Border _header = new();
    private readonly TextBlock _empty = Txt("", 14, "Sub", true).Center();
    private List<DiskItem> _items = [];
    private readonly DispatcherTimer _debounce, _filterDelay;
    private FileSystemWatcher? _watch;
    private CancellationTokenSource? _read;
    private int _sort;
    private bool _descending, _changing, _hidden, _busy, _inspecting, _dragging;
    private bool _sideVisible = true;
    private Point? _down;
    private string Current => _tab.Path;
    private bool AtHome => Current.Length == 0;
    private IEnumerable<DiskItem> Selection => _list.SelectedItems.Cast<DiskItem>();
    public FilesWindow(string? start)
    {
        Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/FileViews.xaml") });
        Title = "Luma Files";
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Width = Math.Min(1190, SystemParameters.WorkArea.Width - 38);
        Height = Math.Min(760, SystemParameters.WorkArea.Height - 42);
        MinWidth = 828; MinHeight = 490;
        UseLayoutRounding = true;
        SetResourceReference(BackgroundProperty, "Base");
        WindowChrome.SetWindowChrome(this, new WindowChrome
        {
            CaptionHeight = 48, ResizeBorderThickness = new Thickness(6), CornerRadius = new CornerRadius(10),
            // Zero would clip the window with a GDI region, which flickers when it is maximized or resized.
            GlassFrameThickness = new Thickness(0, 0, 0, 1), UseAeroCaptionButtons = false
        });
        SourceInitialized += (_, _) => Native.Round(this);
        _maximize = Tool("\uE922", "Maksimalkan", Maximize, 34, 13);
        var controls = H(Tool("\uE921", "Minimalkan", () => WindowState = WindowState.Minimized, 34, 13), _maximize, Tool("\uE711", "Tutup", Close, 34, 13));
        var add = Tool("\uE710", "Tab baru • Ctrl + T", () => NewTab(""), 32, 15);
        var tabs = Cols("a a", _strip, add.Space(4));
        tabs.HorizontalAlignment = HorizontalAlignment.Left;
        WindowChrome.SetIsHitTestVisibleInChrome(controls, true);
        WindowChrome.SetIsHitTestVisibleInChrome(tabs, true);
        var title = Cols("198 * a", H(Mark(23), Txt("Luma Files", 16, "Ink", true).Space(10)).Space(20), tabs, controls.Space(0, 0, 10));
        _back = Tool("\uE72B", "Kembali • Alt + Kiri", () => History(false));
        _next = Tool("\uE72A", "Maju • Alt + Kanan", () => History(true));
        _up = Tool("\uE74A", "Folder induk • Alt + Atas", Up);
        var history = H(Tool("\uE700", "Panel navigasi", ToggleSidebar).Space(0, 0, 5), _back, _next, _up, Tool("\uE72C", "Muat ulang • F5", () => Reload()));
        _searchField = Input(_filter, "Cari di folder ini", height: 37);
        var pathbar = Cols("a * 239", history, _addressArea.Space(10, 0, 12), _searchField).Space(12, 7, 16, 8);
        _side = Card(Scroll(_nav), "Base", 0, 0);
        _side.Width = 198;
        _side.Child.SetValue(MarginProperty, new Thickness(9, 4, 7, 4));
        _cut = Tool("\uE8C6", "Potong • Ctrl + X", () => Copy(true));
        _copy = Tool("\uE8C8", "Salin • Ctrl + C", () => Copy(false));
        _paste = Tool("\uE77F", "Tempel • Ctrl + V", Paste);
        _rename = Tool("\uE70F", "Ganti nama • F2", Rename);
        _delete = Tool("\uE74D", "Hapus • Del", Delete);
        _newFolder = Chip("\uE8F4", "Folder baru", CreateFolder, true);
        _layout = Tool("\uE8A9", "Daftar / kisi", ToggleLayout);
        _details = Tool("\uE946", "Panel detail • Alt + P", ToggleDetails);
        _extras = Tool("\uE712", "Menu folder", Extras);
        var edit = H(_newFolder.Space(0, 0, 8), _cut, _copy, _paste, _rename, _delete);
        var view = H(Tool("\uE8CB", "Urutkan", SortMenu), _layout, _details, _extras);
        var commands = Cols("* a", edit, view).Space(13, 7, 12, 7);
        _inspector.Width = 222;
        _inspector.Visibility = Visibility.Collapsed;
        _inspector.BorderBrush = Ink("Line");
        _inspector.BorderThickness = new Thickness(1, 0, 0, 0);
        var items = Rows("a *", _header, new Grid { Children = { _list, _empty } }).Space(10, 0, 10, 4);
        var status = Cols("* a", _status, H(Glyph("\uE8A7", 12, "Sub"), Btn(Txt("Buka di Explorer", 11.5, "Sub"), "Buka folder di File Explorer Windows", NativeFolder)));
        _listing = new Border { Child = Rows("a a * a a", commands, Line(), Cols("* a", items, _inspector), Line(), status.Space(17, 1, 6, 1)) };
        var panel = Card(_main, "Panel", 0, 16, true).Space(0, 0, 12, 12);
        var frame = Rows("49 54 *", title, pathbar, Cols("a *", _side, panel));
        frame.SetResourceReference(Panel.BackgroundProperty, "Base");
        Content = frame;
        StateChanged += (_, _) =>
        {
            bool max = WindowState == WindowState.Maximized;
            frame.Margin = new Thickness(max ? 7 : 0);
            _maximize.Content = Glyph(max ? "\uE923" : "\uE922", 13);
        };
        SizeChanged += (_, _) => { if (_tab != null) { RenderTabs(); if (!EditingAddress) Crumbs(); FitSidebar(); } };
        _debounce = Every(260, WatchedChange); _debounce.Stop();
        _filterDelay = Every(110, Filtered); _filterDelay.Stop();
        _filter.TextChanged += (_, _) => { if (!_changing && _tab != null) { _tab.Filter = _filter.Text; _filterDelay.Stop(); _filterDelay.Start(); } };
        _filter.KeyDown += (_, e) => { if (e.Key == Key.Enter) { Filtered(); _list.SelectedIndex = _list.Items.Count == 0 ? -1 : 0; _list.Focus(); e.Handled = true; } };
        _list.SelectionChanged += (_, _) => { if (!_changing) { SelectionState(); UpdateDetails(); } };
        BindCommands();
        Closed += (_, _) => { _watch?.Dispose(); _read?.Cancel(); _debounce.Stop(); _filterDelay.Stop(); };
        NewTab(start ?? "");
    }
    private void Maximize() => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    private void ToggleSidebar() { _sideVisible = !_sideVisible; FitSidebar(); }
    // Hidden temporarily while the detail panel needs the room, and back when there is space again.
    private void FitSidebar() => _side.Visibility = _sideVisible && !(_inspecting && !AtHome && ActualWidth < 1010) ? Visibility.Visible : Visibility.Collapsed;
    private bool EditingAddress => Keyboard.FocusedElement is TextBox box && _addressArea.IsAncestorOf(box);
    private void ToggleDetails() { _inspecting = !_inspecting; UpdateDetails(); }
    private void ToggleLayout() { App.Prefs.ListView = !App.Prefs.ListView; App.Save(); ShowItems(true); }
    private void NativeFolder() { if (AtHome) Shell.Run("explorer.exe"); else Shell.Run("explorer.exe", "\"" + Current + "\""); }
    public void NewTab(string path)
    {
        var existing = _tabs.FirstOrDefault(t => path.Length > 0 && string.Equals(t.Path, path, StringComparison.OrdinalIgnoreCase));
        if (existing != null) { ActivateTab(existing); return; }
        var tab = new Tab(path);
        _tabs.Add(tab);
        ActivateTab(tab);
    }
    private void CloseTab(Tab tab)
    {
        int index = _tabs.IndexOf(tab);
        _tabs.Remove(tab);
        if (_tabs.Count == 0) Close();
        else if (_tab == tab) ActivateTab(_tabs[Math.Min(index, _tabs.Count - 1)]);
        else RenderTabs();
    }
    private void ActivateTab(Tab tab) { _tab = tab; Reload(); }
    private void RenderTabs()
    {
        _strip.Children.Clear();
        double available = (ActualWidth == 0 ? Width : ActualWidth) - 436;
        int limit = Math.Max(2, (int)(available / 128));
        double width = Math.Clamp(available / Math.Min(limit, _tabs.Count), 111, 190);
        var visible = _tabs.Take(limit).ToList();
        if (!visible.Contains(_tab)) visible[^1] = _tab;
        foreach (var tab in visible)
        {
            var icon = Glyph(tab.Path == "" ? "\uE80F" : "\uE8B7", 14, tab == _tab ? "Accent" : "Sub");
            var activate = Btn(Cols("22 *", icon.Space(0, 0, 7), Txt(tab.DisplayName, 12.5, tab == _tab ? "Ink" : "Sub", true)), tab.Path, () => ActivateTab(tab), h: 33);
            activate.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            var row = Cols("* 29", activate, Tool("\uE711", "Tutup tab • Ctrl + W", () => CloseTab(tab), 25, 10));
            var shell = Card(row, tab == _tab ? "Tint" : "Card", radius: 10);
            shell.Width = width - 6; shell.Height = 34;
            shell.MouseUp += (_, e) => { if (e.ChangedButton == MouseButton.Middle) CloseTab(tab); };
            _strip.Children.Add(shell.Space(0, 0, 6));
        }
        if (_tabs.Count > limit)
        {
            var more = Tool("\uE70D", "Semua tab", () => Pop(Menu(_tabs.Select(t => Cmd("\uE8B7", t.DisplayName, () => ActivateTab(t))).ToArray()), _strip), 28, 12);
            _strip.Children.Add(more);
        }
    }
    internal void Go(string path)
    {
        if (path == Current) return;
        _tab.Past.Push(Current);
        _tab.Future.Clear();
        ChangeFolder(path);
    }
    private void History(bool forward)
    {
        var from = forward ? _tab.Future : _tab.Past;
        if (!from.TryPop(out var path)) return;
        (forward ? _tab.Past : _tab.Future).Push(Current);
        ChangeFolder(path);
    }
    private void Up() { if (!AtHome) Go(Directory.GetParent(Current)?.FullName ?? ""); }
    private void ChangeFolder(string path) { _tab.Path = path; _tab.Filter = ""; Reload(); }
    private void Crumbs()
    {
        var trail = H();
        trail.Children.Add(Tool("\uE80F", "Beranda", () => Go(""), 30, 15));
        var paths = new List<DirectoryInfo>();
        if (!AtHome) for (DirectoryInfo? d = new(Current); d != null; d = d.Parent) paths.Add(d);
        paths.Reverse();
        double space = Math.Max(140, ActualWidth - 564);
        int count = Math.Clamp((int)(space / 119), 1, 6);
        if (paths.Count > count)
        {
            var more = Tool("\uE712", "Folder induk", () => Pop(Menu(paths.SkipLast(count).Select(d => Cmd("\uE8B7", d.Name, () => Go(d.FullName))).ToArray()), trail), 27, 13);
            trail.Children.Add(more);
        }
        foreach (var dir in paths.TakeLast(count))
        {
            trail.Children.Add(Glyph("\uE76C", 10, "Sub"));
            var bit = Btn(Txt(dir.Name, 12.5, "Ink", true), dir.FullName, () => Go(dir.FullName), h: 30);
            bit.MaxWidth = space / Math.Min(paths.Count, count) - 18;
            trail.Children.Add(bit);
        }
        if (AtHome) trail.Children.Add(Txt("Beranda", 13, "Ink", true).Space(6));
        var box = Card(Cols("a * a", trail, Btn(new Border(), "Masukkan alamat • Ctrl + L", Address), Tool("\uE70F", "Masukkan alamat • Ctrl + L", Address, 30, 13)), "Card", 3, 10, true);
        _addressArea.Child = box;
    }
    private void Address()
    {
        var field = new TextBox();
        var frame = Input(field, "Masukkan alamat folder", "\uE8B7", 37);
        _addressArea.Child = frame;
        field.Text = Current;
        field.Focus(); field.SelectAll();
        field.LostKeyboardFocus += (_, _) => { if (_addressArea.Child == frame) Crumbs(); };
        field.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) { Crumbs(); e.Handled = true; return; }
            if (e.Key != Key.Enter) return;
            e.Handled = true;
            try
            {
                var text = Environment.ExpandEnvironmentVariables(field.Text.Trim().Trim('"'));
                var path = Path.GetFullPath(text, AtHome ? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) : Current);
                if (!Directory.Exists(path)) { App.Warn("Alamat folder tidak ditemukan."); return; }
                Crumbs();
                Go(Path.TrimEndingDirectorySeparator(path));
            }
            catch (Exception ex) when (Library.DiskError(ex)) { App.Warn(ex.Message); }
        };
    }
    private void Sidebar()
    {
        _nav.Children.Clear();
        void Add(string label, string path, string glyph, bool pinned = false)
        {
            var row = RowButton(Glyph(glyph, 16, path == Current ? "Accent" : "Sub"), label, null, () => Go(path));
            row.Height = 36; row.ToolTip = path.Length > 0 ? path : "Beranda";
            if (string.Equals(path, Current, StringComparison.OrdinalIgnoreCase)) row.SetResourceReference(BackgroundProperty, "Tint");
            if (path.Length > 0)
                row.ContextMenu = Menu(Cmd("\uE710", "Buka di tab baru", () => NewTab(path)), Cmd("\uE718", pinned ? "Lepas sematan" : "Sematkan folder", () => Pin(path)));
            _nav.Children.Add(row.Space(0, 1, 0, 1));
        }
        Add("Beranda", "", "\uE80F");
        _nav.Children.Add(Txt("AKSES CEPAT", 10.5, "Sub", true).Space(15, 16, 0, 7));
        foreach (var folder in Library.Places.Where(f => f.Target.Length > 0)) Add(folder.Name, folder.Target, folder.Symbol);
        foreach (var pin in App.Prefs.Folders.Where(Path.IsPathFullyQualified)) Add(NameOf(pin), pin, "\uE718", true);
        _nav.Children.Add(Txt("PERANGKAT", 10.5, "Sub", true).Space(15, 16, 0, 7));
        foreach (var d in DriveInfo.GetDrives()) Add("Drive " + d.Name[..2], d.Name, "\uE7F1");
        _nav.Children.Add(Line().Space(13, 13, 13, 9));
        _nav.Children.Add(RowButton(Glyph("\uE74D", 16, "Sub"), "Recycle Bin", null, () => Shell.Run("shell:RecycleBinFolder")));
        _nav.Children.Add(RowButton(Glyph("\uE790", 16, "Accent"), "Personalisasi", null, () => App.Show(Page.Settings)));
    }
    private void Pin(string path)
    {
        if (!App.Prefs.Folders.Remove(path)) App.Prefs.Folders.Insert(0, path);
        App.Save(); Sidebar();
    }
    private UIElement Home()
    {
        var text = V(H(Mark(20), Txt("Luma Files", 13, "Ink", true).Space(10)), Txt("Beranda", 30, "Ink", true).Space(0, 14),
            Txt(DateTime.Today.ToString("dddd, d MMMM yyyy", Locale), 13, "Ink").Space(0, 4)).Space(27, 26);
        var shortcuts = new UniformGrid { Columns = 4, Rows = 1 };
        foreach (var folder in Library.Places.Take(4))
        {
            var art = Glyph(folder.Symbol, 24, shortcuts.Children.Count % 2 == 0 ? "Accent" : "Mint");
            var b = Btn(V(art, Txt(folder.Name, 13, "Ink", true).Center().Space(0, 10)), folder.Target, () => Go(folder.Target), h: 95, filled: true);
            b.MouseEnter += (_, _) => ScaleTo(art, 1.15, 155);
            b.MouseLeave += (_, _) => ScaleTo(art, 1, 190);
            shortcuts.Children.Add(b.Space(5, 0, 5));
        }
        var disks = new UniformGrid { Columns = 2 };
        foreach (var drive in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed))
        {
            try
            {
                if (!drive.IsReady || drive.TotalSize <= 0) continue;
                var usage = new Grid { Height = 5 };
                double ratio = 1 - drive.AvailableFreeSpace / (double)drive.TotalSize;
                usage.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(ratio, GridUnitType.Star) });
                usage.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1 - ratio, GridUnitType.Star) });
                usage.Children.Add(Card(null, ratio > .9 ? "Danger" : "Accent", radius: 4));
                var label = string.IsNullOrEmpty(drive.VolumeLabel) ? "Disk Lokal" : drive.VolumeLabel;
                var stats = V(Txt($"{label} ({drive.Name[..2]})", 13, "Ink", true), Card(usage, "Line", radius: 4).Space(0, 8, 0, 6),
                    Txt($"{Bytes(drive.AvailableFreeSpace)} tersedia dari {Bytes(drive.TotalSize)}", 11.5, "Sub"));
                var b = Btn(Cols("52 *", Glyph("\uE7F1", 27, "Accent").Space(0, 0, 10), stats), drive.Name, () => Go(drive.Name), h: 86, filled: true);
                b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                disks.Children.Add(b.Space(5, 0, 5, 9));
            }
            catch (Exception ex) when (Library.DiskError(ex)) { App.Log(ex); }
        }
        var recents = V();
        foreach (var entry in Library.Recent.Take(8)) recents.Children.Add(RowButton(entry.Image(24), entry.Name, null, entry.Open, Glyph("\uE8A7", 13, "Sub")));
        var stack = V(Banner(text, 155), Txt("Akses cepat", 16, "Ink", true).Space(1, 20, 0, 12), shortcuts.Space(-5, 0, -5),
            Txt("Penyimpanan", 16, "Ink", true).Space(1, 19, 0, 12), disks.Space(-5, 0, -5));
        if (recents.Children.Count > 0)
        {
            stack.Children.Add(Txt("Terakhir dibuka", 16, "Ink", true).Space(1, 10, 0, 7));
            stack.Children.Add(recents);
        }
        return Scroll(stack.Space(20, 20, 20, 20));
    }
}
