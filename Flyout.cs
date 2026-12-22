using System.Net.NetworkInformation;

namespace Luma;

internal sealed partial class Flyout : Window
{
    private readonly Border _body = new();
    private readonly TextBlock _title = Txt("Luma", 19, "Ink", true);
    private readonly TextBlock _tag = Txt("", 12, "Sub");
    private readonly Button _back;
    private readonly DispatcherTimer _timer;
    private TextBox? _box;
    private TextBlock? _clock;
    private ListBox? _results;
    private CancellationTokenSource? _search;
    private List<Entry> _entries = [];
    private DateTime _month = new(DateTime.Today.Year, DateTime.Today.Month, 1);
    private bool _isClosed;
    public Page CurrentPage { get; private set; }
    public bool Wide { get; }
    public static bool IsWide(Page page) => page is Page.Home or Page.Search or Page.Apps or Page.Settings or Page.Tasks;

    public Flyout(Page page)
    {
        Wide = IsWide(page);
        Title = "Luma Desktop";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        UseLayoutRounding = true;
        WindowStartupLocation = WindowStartupLocation.Manual;
        _back = Tool("\uE72B", "Kembali", () => Navigate(Page.Home), 30, 15);
        var settings = Tool("\uE790", "Personalisasi", () => App.Show(Page.Settings), 32, 16);
        var close = Tool("\uE711", "Tutup • Esc", Close, 32, 13);
        var header = Cols("a * a", H(_back.Space(0, 0, 6), Mark(22), _title.Space(10), _tag.Space(11, 3)), new Border(), H(settings, close));
        var inner = Rows("53 * a", header.Space(21, 2, 13), _body.Space(20, 0, 20, Wide ? 12 : 17), _footer);
        var surface = Surface(inner).Space(15, 13, 15, 17);
        Content = surface;
        _timer = Every(250, Tick); // A 1-second timer drifts and skips seconds.
        Library.Changed += LoadedApps;
        Loaded += (_, _) => { Arrive(surface, 22, 315); _box?.Focus(); };
        Deactivated += (_, _) => Dispatcher.InvokeAsync(() => { if (!IsActive && !_isClosed && IsVisible) Close(); });
        Closed += (_, _) =>
        {
            _isClosed = true;
            _timer.Stop();
            _search?.Cancel();
            Library.Changed -= LoadedApps;
        };
        PreviewKeyDown += KeyHandler;
        Navigate(page);
    }
    private void LoadedApps()
    {
        if (CurrentPage == Page.Home && _box?.Text.Length == 0) Navigate(Page.Home);
        else if (CurrentPage is Page.Search or Page.Apps) UpdateResults();
    }
    private void Tick()
    {
        if (_clock != null) _clock.Text = DateTime.Now.ToString(CurrentPage == Page.Calendar ? "HH:mm:ss" : "HH:mm");
    }
    private readonly Border _footer = new();
    private UIElement Footer()
    {
        var user = Txt(Environment.UserName, 12, "Sub", true);
        user.MaxWidth = 161;
        return Rows("a 52", Line(), Cols("* a", H(Glyph("\uE77B", 16, "Accent"), user.Space(9)),
            H(App.Immersive ? Chip("\uE80F", "Beranda Luma", () => Navigate(Page.Home)) : Chip("\uE8A9", "Start Windows", () => SystemKey(0)),
            Tool("\uE72E", "Kunci Windows", () => { Close(); Native.LockWorkStation(); }, 34, 15).Space(7),
            Tool("\uE7E8", "Keluar dari Luma", App.Quit, 34, 16))).Space(22, 0, 14));
    }
    private void SystemKey(ushort key) { Close(); Native.WindowsKey(key); }
    private void Launch(string target) { Close(); Shell.Run(target); }
    public void Navigate(Page page)
    {
        if (_isClosed) return;
        _search?.Cancel();
        _clock = null; _box = null; _results = null;
        // Settings rebuilds itself after a switch. Stay at the same place instead of jumping to the top.
        double offset = page == Page.Settings && CurrentPage == page && _body.Child is ScrollViewer old ? old.VerticalOffset : 0;
        var work = SystemParameters.WorkArea;
        double height = page switch { Page.Calendar => 509, Page.Quick => 478, Page.Tray => 453, Page.Settings => 754, _ => 733 };
        Width = Math.Min(work.Width, Wide ? 608 : 402);
        Height = Math.Min(work.Height, height);
        Left = Wide ? work.Left + 1 : work.Right - Width - 1;
        Top = work.Bottom - Height + 4;
        CurrentPage = page;
        _footer.Child = Wide ? Footer() : null;
        _title.Text = page switch
        {
            Page.Settings => "Personalisasi", Page.Quick => "Kontrol cepat", Page.Tray => "Baki sistem",
            Page.Tasks => "Jendela aktif", Page.Calendar => "Kalender", Page.Apps => "Semua aplikasi", Page.Search => "Pencarian", _ => "Luma"
        };
        _tag.Text = page == Page.Home ? "Desktop" : "";
        _back.Visibility = Wide && page != Page.Home ? Visibility.Visible : Visibility.Collapsed;
        _body.Child = page switch
        {
            Page.Settings => Settings(), Page.Quick => Scroll(Quick()), Page.Calendar => Scroll(Calendar()), Page.Tray => Tray(),
            Page.Tasks => App.Bar?.TaskList() ?? Txt("Tidak ada jendela"),
            _ => SearchView(page)
        };
        Tick();
        if (offset > 0) ((ScrollViewer)_body.Child).ScrollToVerticalOffset(offset);
        if (IsLoaded)
        {
            if (offset == 0) Arrive(_body.Child, 9);
            _box?.Focus();
        }
    }
    private void KeyHandler(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            if (_box?.Text.Length > 0) _box.Clear(); else if (CurrentPage is Page.Settings or Page.Apps) Navigate(Page.Home); else Close();
            e.Handled = true;
            return;
        }
        if (_box == null || _results == null) return;
        if (e.Key is Key.Up or Key.Down && _entries.Count > 0)
        {
            int i = Math.Clamp(_results.SelectedIndex + (e.Key == Key.Up ? -1 : 1), 0, _entries.Count - 1);
            _results.SelectedIndex = i;
            _results.ScrollIntoView(_results.SelectedItem);
            e.Handled = true;
        }
        // Enter on a focused button belongs to that button, not to the first search result.
        if (e.Key == Key.Enter && Keyboard.FocusedElement is not Button && _results.SelectedIndex >= 0 && _results.SelectedIndex < _entries.Count)
        {
            e.Handled = true;
            _entries[_results.SelectedIndex].Open();
        }
    }
    private Grid SearchView(Page page)
    {
        _box = new TextBox { FontSize = 14.5 };
        var field = Input(_box, page == Page.Apps ? "Cari aplikasi terpasang" : "Cari aplikasi, folder, dan file", height: 45);
        _results = new ListBox();
        _entries = [];
        var space = new Border();
        UIElement? home = page == Page.Home ? Scroll(Home()) : null;
        void SearchChanged()
        {
            if (home != null && string.IsNullOrWhiteSpace(_box.Text))
            {
                _search?.Cancel();
                _entries.Clear();
                _results.SelectedIndex = -1;
                space.Child = home;
                _tag.Text = "Desktop";
            }
            else
            {
                if (space.Child != _results) { space.Child = _results; Arrive(_results, 7); }
                UpdateResults();
            }
        }
        _box.TextChanged += (_, _) => SearchChanged();
        _box.LostFocus += (_, _) => { if (page == Page.Home && _box?.Text.Length == 0) _tag.Text = "Desktop"; };
        SearchChanged();
        return Rows("a *", field, space.Space(0, 13));
    }
    private StackPanel Home()
    {
        _clock = Txt("", 37, "Ink", true);
        var banner = Banner(V(_clock, Txt(DateTime.Now.ToString("dddd, d MMMM yyyy", Locale), 13, "Ink", true)).Space(21, 15), 110);
        var apps = new UniformGrid { Columns = 6, Rows = 1 };
        foreach (var entry in Library.Favorites())
        {
            var graphic = entry == Library.Files ? (UIElement)Taskbar.FileMark() : entry.Image(29);
            var text = Txt(entry.Name, 11.5);
            text.TextAlignment = TextAlignment.Center;
            var b = Btn(V(graphic, text.Space(0, 8)), entry.Name, entry.Open, h: 76);
            b.Padding = new Thickness(3, 5, 3, 5);
            b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            b.MouseEnter += (_, _) => ScaleTo(graphic, 1.15, 160);
            b.MouseLeave += (_, _) => ScaleTo(graphic, 1, 180);
            if (entry.Type == Kind.App) LiveMenu(b, () => [Taskbar.PinCommand(entry)]);
            apps.Children.Add(b);
        }
        var folders = new UniformGrid { Columns = 4, Rows = 1 };
        foreach (var folder in Library.Places.Take(4))
        {
            int i = folders.Children.Count;
            var item = Btn(H(Glyph(folder.Symbol, 16, i % 2 == 0 ? "Accent" : "Mint"), Txt(folder.Name, 12, "Ink", true).Space(8)), folder.Target, folder.Open, h: 51, filled: true);
            folders.Children.Add(item.Space(i == 0 ? 0 : 4, 0, i == 3 ? 0 : 4));
        }
        var recent = V();
        foreach (var entry in Library.Recent.Take(3))
        {
            var row = RowButton(entry.Image(23), entry.Name, null, entry.Open, Glyph("\uE8A7", 13, "Sub"));
            row.ToolTip = entry.Name;
            recent.Children.Add(row);
        }
        if (recent.Children.Count == 0)
        {
            recent.Children.Add(RowButton(Glyph("\uE790", 19, "Accent"), "Pilih tema desktop", "Orbit, Laguna, atau Senja", () => Navigate(Page.Settings)));
            recent.Children.Add(RowButton(Glyph("\uE721", 19, "Accent"), "Pencarian cepat", "Ctrl + Alt + F", () => Navigate(Page.Search)));
        }
        return V(banner,
            Cols("* a", Txt("Aplikasi", 15.5, "Ink", true), Chip("\uE8A9", "Semua aplikasi", () => Navigate(Page.Apps))).Space(1, 14, 0, 3),
            apps, Txt("Akses cepat", 15.5, "Ink", true).Space(1, 10, 0, 10), folders,
            Cols("* a", Txt(Library.Recent.Length > 0 ? "Terakhir dibuka" : "Mulai di sini", 15.5, "Ink", true), Chip("\uE8B7", "Luma Files", () => App.Files(), true)).Space(1, 18, 0, 3), recent);
    }
    private async void UpdateResults()
    {
        if (_box == null || _results == null) return;
        _search?.Cancel();
        _search = new CancellationTokenSource();
        var token = _search.Token;
        string query = _box.Text.Trim();
        bool apps = CurrentPage == Page.Apps;
        var data = apps ? Library.Apps.Where(x => x.Name.Contains(query, StringComparison.OrdinalIgnoreCase)) :
            query.Length > 0 ? Library.Search(query) : Library.Favorites().Concat(Library.Places).Concat(Library.Recent);
        _entries = data.Where(entry => !App.Immersive || !Library.NativeLauncher(entry)).ToList();
        _results.Items.Clear();
        foreach (var entry in _entries) AddResult(entry);
        if (_entries.Count != 0) { _results.SelectedIndex = 0; _results.ScrollIntoView(_results.Items[0]); }
        _tag.Text = apps ? $"{_entries.Count} aplikasi" : query.Length > 0 ? $"{_entries.Count} hasil" : "Saran";
        if (!apps && query.Length >= 2)
        {
            try
            {
                await Task.Delay(180, token);
                var files = await Task.Run(() => Library.SearchDisk(query, token), token);
                if (token.IsCancellationRequested || _isClosed) return;
                foreach (var entry in files)
                {
                    if (_entries.Any(e => e.Target == entry.Target)) continue;
                    _entries.Add(entry);
                    AddResult(entry);
                }
                if (_results.SelectedIndex < 0 && _entries.Count > 0) _results.SelectedIndex = 0;
                _tag.Text = $"{_entries.Count} hasil";
            }
            catch (OperationCanceledException) { return; }
        }
        if (_entries.Count == 0)
        {
            _results.Items.Add(V(Glyph("\uE721", 34, "Sub"), Txt("Tidak ada hasil", 17, "Ink", true).Center().Space(0, 13),
                Txt("Coba nama lain atau telusuri semua aplikasi.", 13, "Sub").Center().Space(0, 5),
                Chip("\uE8A9", "Semua aplikasi", () => Navigate(Page.Apps)).Center().Space(0, 16)).Center().Space(0, 80));
        }
    }
    private void AddResult(Entry entry)
    {
        var row = RowButton(entry.Image(30), entry.Name, entry.Info, entry.Open, Glyph("\uE76C", 12, "Sub"));
        row.ToolTip = entry.Name;
        if (entry.Type == Kind.App) LiveMenu(row, () => [Taskbar.PinCommand(entry)]);
        if (entry.Type is Kind.Folder or Kind.File) row.ContextMenu = Menu(Cmd("\uE8B7", "Buka lokasi di Luma Files", () => App.Files(Path.GetDirectoryName(entry.Target) ?? entry.Target)));
        _results!.Items.Add(row);
    }
    private UIElement Tray() => Rows("* a", new TrayPanel(),
        Cols("* *", (App.Immersive
            ? Chip("\uE7C4", "Jendela aktif", () => App.Show(Page.Tasks))
            : Chip("\uE7C4", "Taskbar asli", () => App.Bar.Reveal())).Space(0, 0, 4),
            Chip("\uE713", "Atur ikon", () => Launch("ms-settings:taskbar")).Space(4)).Space(0, 10));

    private StackPanel Calendar()
    {
        _clock = Txt("", 28, "Ink", true);
        var grid = new UniformGrid { Columns = 7, Rows = 7 };
        foreach (var name in new[] { "Sen", "Sel", "Rab", "Kam", "Jum", "Sab", "Min" }) grid.Children.Add(Txt(name, 11, "Sub", true).Center());
        int offset = ((int)_month.DayOfWeek + 6) % 7;
        for (int i = 0; i < 42; i++)
        {
            var day = _month.AddDays(i - offset);
            bool today = day == DateTime.Today;
            var cell = Txt(day.Day.ToString(), 13, today ? "Base" : "Ink", today).Center();
            if (day.Month != _month.Month) cell.Opacity = .32;
            if (today) grid.Children.Add(Card(cell, "Accent", 0, 15).Space(7, 2, 7, 2)); else grid.Children.Add(cell);
        }
        grid.Height = 237;
        void Month(int delta)
        {
            if (delta == 0) _month = new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1);
            else if (_month.Year is > 1 and < 9999) _month = _month.AddMonths(delta);
            Navigate(Page.Calendar);
        }
        return V(Cols("* a", V(_clock, Txt(DateTime.Now.ToString("dddd, d MMMM", Locale), 13, "Accent")), Chip("\uE787", "Hari ini", () => Month(0))),
            Line().Space(0, 14, 0, 8), Cols("* a", Txt(_month.ToString("MMMM yyyy", Locale), 14, "Ink", true), H(Tool("\uE76B", "Bulan lalu", () => Month(-1), 29, 13), Tool("\uE76C", "Bulan depan", () => Month(1), 29, 13))),
            grid.Space(0, 7, 0, 12), App.Immersive ? Chip("\uE779", "Kontrol cepat", () => App.Show(Page.Quick), true) : Chip("\uEA8F", "Pusat notifikasi Windows", () => SystemKey('N'), true));
    }
    private StackPanel Quick()
    {
        bool network = NetworkInterface.GetIsNetworkAvailable();
        string power = Native.GetSystemPowerStatus(out var p) && p.Percent <= 100 ? $"{p.Percent}%  •  " + (p.Line == 1 ? "Daya tersambung" : "Baterai") : "Daya & baterai";
        var cards = new UniformGrid { Columns = 3, Rows = 2 };
        void Tile(string glyph, string name, string path)
        {
            cards.Children.Add(Btn(V(Glyph(glyph, 21, "Accent"), Txt(name, 11.5, "Ink", true).Center().Space(0, 9)), name, () => Launch(path), h: 74, filled: true).Space(3, 3, 3, 3));
        }
        Tile("\uE701", "Wi-Fi", "ms-settings:network-wifi");
        Tile("\uE702", "Bluetooth", "ms-settings:bluetooth");
        Tile("\uE706", "Layar", "ms-settings:display");
        Tile("\uE708", "Cahaya malam", "ms-settings:nightlight");
        Tile("\uE709", "Pesawat", "ms-settings:network-airplanemode");
        Tile("\uE767", "Audio", "ms-settings:sound");
        var state = Sound.Read();
        var level = Txt(state.HasValue ? $"{state.Value.Level}%" : "—", 12, "Sub", true);
        var slider = new Slider { Minimum = 0, Maximum = 100, Value = state?.Level ?? 0, IsMoveToPointEnabled = true, VerticalAlignment = VerticalAlignment.Center, IsEnabled = state.HasValue };
        var mute = Tool(state is { Muted: true } ? "\uE74F" : "\uE767", "Bisukan / nyalakan", () =>
        {
            if (Sound.Read() is { } current) Sound.Read(mute: !current.Muted);
            Navigate(Page.Quick);
        });
        slider.ValueChanged += (_, _) =>
        {
            int n = (int)Math.Round(slider.Value);
            if (Sound.Read(n, false) == null) { level.Text = "—"; return; }
            level.Text = n + "%";
            mute.Content = Glyph(n == 0 ? "\uE74F" : "\uE767");
        };
        return V(Cols("* a", H(Glyph("\uE915", 10, network ? "Mint" : "Sub"), Txt(network ? "Jaringan aktif" : "Offline", 12, "Sub").Space(7)),
            Chip("\uE713", "Pengaturan", () => Launch("ms-settings:"))).Space(2, 2, 2, 11), cards,
            Card(Cols("38 * 43", mute, slider.Space(6, 0, 9), level.Center()), "Card", 6).Space(3, 13, 3, 7),
            RowButton(Glyph("\uE858", 19, "Mint"), power, null, () => Launch("ms-settings:powersleep"), Glyph("\uE76C", 12, "Sub")),
            Line().Space(0, 6, 0, 12), Cols("* *", (App.Immersive ? Chip("\uE790", "Personalisasi", () => App.Show(Page.Settings), true) : Chip("\uE779", "Panel Windows", () => SystemKey('A'), true)).Space(0, 0, 4), Chip("\uE8A9", "Baki sistem", () => App.Show(Page.Tray)).Space(4)));
    }
}
