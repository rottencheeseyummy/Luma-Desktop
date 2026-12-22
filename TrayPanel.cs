namespace Luma;

internal sealed class TrayPanel : Grid
{
    private readonly UniformGrid _tiles = new() { Columns = 5, VerticalAlignment = VerticalAlignment.Top };
    private readonly TextBlock _hidden = Txt("Tersembunyi", 12, "Accent", true);
    private readonly TextBlock _pinned = Txt("Di taskbar", 12, "Sub", true);
    private readonly TextBlock _name = Txt("Membaca ikon aplikasi…", 13, "Ink", true);
    private readonly TextBlock _detail = Txt("", 11.5, "Sub");
    private readonly Button _hiddenTab, _pinnedTab;
    private readonly ScrollViewer _scroll;
    private readonly TextBlock _empty = Txt("", 13, "Sub").Center();
    private DispatcherTimer? _timer;
    private List<TrayIcon> _icons = [];
    private bool _promoted, _loading, _opening, _menu;

    internal TrayPanel()
    {
        _name.TextTrimming = _detail.TextTrimming = TextTrimming.CharacterEllipsis;
        _hiddenTab = Btn(_hidden, "Ikon tersembunyi", () => Select(false), h: 33);
        _pinnedTab = Btn(_pinned, "Ikon yang disematkan di taskbar", () => Select(true), h: 33);
        var refresh = Tool("\uE72C", "Muat ulang ikon", () => Refresh(true), 33, 15);
        var tabs = Cols("* * 39", _hiddenTab, _pinnedTab, refresh.Space(6));
        _scroll = Scroll(_tiles);
        _scroll.VerticalContentAlignment = VerticalAlignment.Top;
        var info = Card(Cols("34 *", Glyph("\uE8A9", 17, "Accent").Space(0, 0, 10), V(_name, _detail.Space(0, 3))), "Card", 11);
        Children.Add(Rows("a * a", tabs, new Grid { Children = { _empty, _scroll } }.Space(0, 10, 0, 10), info));
        Loaded += (_, _) =>
        {
            _timer = Every(5000, () => { if (!_menu) Refresh(false); });
            Refresh(true);
        };
        Unloaded += (_, _) => { _timer?.Stop(); _timer = null; };
    }
    private void Select(bool promoted)
    {
        _promoted = promoted;
        Draw();
        _scroll.ScrollToTop();
    }
    private async void Refresh(bool force)
    {
        if (_loading || _opening) return;
        _loading = true;
        try
        {
            var icons = await TrayCatalog.ReadAsync().WaitAsync(TimeSpan.FromSeconds(4));
            if (!IsLoaded || _menu) return;
            if (!force && _icons.Count != 0 && icons.Count == _icons.Count && _icons.Zip(icons).All(pair =>
                pair.First.Key == pair.Second.Key && pair.First.Name == pair.Second.Name && pair.First.Tooltip == pair.Second.Tooltip &&
                pair.First.Id.Window == pair.Second.Id.Window && pair.First.OwnerPid == pair.Second.OwnerPid &&
                pair.First.Promoted == pair.Second.Promoted &&
                (pair.First.RuntimeId ?? []).SequenceEqual(pair.Second.RuntimeId ?? []))) return;
            _icons = icons;
            Draw();
        }
        catch (Exception e) when (TrayCatalog.ShellError(e))
        {
            App.Log(e);
            Status("Ikon belum tersedia", "Klik muat ulang untuk mencoba lagi.");
        }
        finally { _loading = false; }
    }
    private void Draw()
    {
        int pinned = _icons.Count(t => t.Promoted);
        _hidden.Text = $"Tersembunyi  ·  {_icons.Count - pinned}";
        _pinned.Text = $"Di taskbar  ·  {pinned}";
        _hiddenTab.Background = _promoted ? Brushes.Transparent : Ink("Tint");
        _pinnedTab.Background = _promoted ? Ink("Tint") : Brushes.Transparent;
        _hidden.Foreground = Ink(_promoted ? "Sub" : "Accent");
        _pinned.Foreground = Ink(_promoted ? "Accent" : "Sub");
        _tiles.Children.Clear();
        foreach (var entry in _icons.Where(i => i.Promoted == _promoted).OrderByDescending(i => App.Prefs.TrayFavorites.Contains(i.Key)))
            _tiles.Children.Add(Tile(entry));
        _empty.Text = _tiles.Children.Count == 0 ? "Tidak ada ikon di bagian ini" : "";
        Summary();
        Arrive(_tiles, 7, 195);
    }
    private Button Tile(TrayIcon entry)
    {
        bool favorite = App.Prefs.TrayFavorites.Contains(entry.Key);
        FrameworkElement icon = entry.Image != null ? Pic(entry.Image, 26) : Glyph("\uE737", 23, "Accent");
        var star = Glyph("\uE735", 9, "Accent");
        star.HorizontalAlignment = HorizontalAlignment.Right;
        star.VerticalAlignment = VerticalAlignment.Top;
        star.Visibility = favorite ? Visibility.Visible : Visibility.Hidden;
        var content = new Grid { Children = { icon.Center(), star.Space(0, 4, 4) } };
        var tile = Btn(content, entry.Tooltip.Length == 0 ? entry.Name : entry.Tooltip, () => Open(entry), h: 53, filled: true).Space(3, 3, 3, 3);
        tile.Padding = new Thickness(0);
        tile.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        tile.VerticalContentAlignment = VerticalAlignment.Stretch;
        tile.BorderBrush = Ink("Line");
        void Describe() => Status(entry.Name, entry.ProcessName + "  •  Klik kanan untuk opsi");
        tile.MouseEnter += (_, _) => { ScaleTo(icon, 1.18, 165); Describe(); };
        tile.MouseLeave += (_, _) => { ScaleTo(icon, 1, 155); if (!_opening) Summary(); };
        tile.GotKeyboardFocus += (_, _) => Describe();
        var menu = Menu(Cmd("\uE8A7", "Buka", () => Open(entry)), Cmd("\uE734", favorite ? "Lepas dari favorit" : "Utamakan di baki", () =>
        {
            if (favorite) App.Prefs.TrayFavorites.Remove(entry.Key); else App.Prefs.TrayFavorites.Add(entry.Key);
            App.Save();
            Dispatcher.InvokeAsync(Draw);
        }));
        if (entry.IsLuma)
        {
            menu.Items.Add(Cmd("\uE790", "Personalisasi", () => App.Show(Page.Settings)));
            if (App.Permanent) menu.Items.Add(Cmd("\uE769", "Nonaktifkan mode permanen", () => App.SetPermanent(false)));
            menu.Items.Add(Cmd("\uE7E8", "Keluar dari Luma", App.Quit));
        }
        menu.Opened += (_, _) => _menu = true;
        menu.Closed += (_, _) => _menu = false;
        tile.ContextMenu = menu;
        return tile;
    }
    private void Summary() => Status($"{_icons.Count} ikon aktif", "Klik ikon untuk membuka  •  Klik kanan untuk opsi");
    private void Status(string name, string detail) { _name.Text = name; _detail.Text = detail; }
    private async void Open(TrayIcon entry)
    {
        if (_opening) return;
        if (entry.IsLuma) { App.Show(Page.Home); return; }
        _opening = true;
        try
        {
            bool opened = await Task.Run(() => TrayCatalog.Activate(entry)).WaitAsync(TimeSpan.FromSeconds(3));
            if (!IsLoaded) return;
            if (opened) App.Dismiss();
            else Status("Aksi ikon belum tersedia", "Coba muat ulang atau buka lewat pencarian Luma.");
        }
        catch (Exception e) when (TrayCatalog.ShellError(e))
        {
            App.Log(e);
            Status("Ikon tidak merespons", "Muat ulang untuk memperbarui daftar.");
        }
        finally { _opening = false; }
    }
}
