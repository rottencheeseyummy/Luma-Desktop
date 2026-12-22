namespace Luma;

internal sealed partial class FilesWindow
{
    private async void Reload(bool preserve = false)
    {
        _read?.Cancel();
        _read = new CancellationTokenSource();
        var token = _read.Token;
        _debounce.Stop();
        _watch?.Dispose();
        _watch = null;
        // A change on disk only refreshes the list. It must not close an address being typed.
        if (preserve && !AtHome) { await ReadItems(true, token); return; }
        _filterDelay.Stop();
        _changing = true;
        _filter.Text = _tab.Filter;
        _changing = false;
        Title = _tab.DisplayName + " — Luma Files";
        _back.IsEnabled = _tab.Past.Count > 0;
        _next.IsEnabled = _tab.Future.Count > 0;
        _up.IsEnabled = !AtHome;
        _searchField.Visibility = AtHome ? Visibility.Hidden : Visibility.Visible;
        RenderTabs(); Sidebar(); Crumbs();
        if (AtHome)
        {
            _items.Clear();
            _list.ItemsSource = null;
            _main.Child = Home();
            Arrive(_main.Child, 11);
            return;
        }
        _main.Child = _listing;
        _items = [];
        _list.ItemsSource = null;
        _empty.Text = "Memuat…";
        _empty.Visibility = Visibility.Visible;
        _inspector.Visibility = Visibility.Collapsed;
        SelectionState();
        _status.Text = "Memuat folder…";
        await ReadItems(false, token);
    }
    private async Task ReadItems(bool preserve, CancellationToken token)
    {
        try
        {
            string folder = Current;
            // Watch first, so a change made while the folder is being read is not missed.
            Watch(folder);
            var files = await Task.Run(() => DiskItem.ReadFolder(folder, _hidden, token), token);
            if (token.IsCancellationRequested) return;
            if (preserve && _list.ItemsSource != null && files.SequenceEqual(_items)) return;
            _items = files;
            ShowItems(!preserve);
        }
        catch (OperationCanceledException) { /* A newer tab or navigation owns the list. */ }
        catch (Exception ex) when (Library.DiskError(ex))
        {
            if (token.IsCancellationRequested) return;
            _items = [];
            _list.ItemsSource = null;
            _empty.Text = "Folder tidak dapat dibuka";
            _empty.Visibility = Visibility.Visible;
            _status.Text = ex.Message;
        }
    }
    private void Watch(string folder)
    {
        if (App.Testing || !Directory.Exists(folder)) return;
        try
        {
            _watch = new FileSystemWatcher(folder) { NotifyFilter = NotifyFilters.Size | NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.DirectoryName };
            _watch.Created += OnDiskChange; _watch.Deleted += OnDiskChange;
            _watch.Renamed += OnDiskChange; _watch.Changed += OnDiskChange;
            // Raised when too many changes arrive at once or the folder disappears: read it again.
            _watch.Error += (sender, e) => { App.Log(e.GetException()); Changed(sender); };
            _watch.EnableRaisingEvents = true;
        }
        catch (Exception ex) when (Library.DiskError(ex) || ex is Win32Exception) { App.Log(ex); }
    }
    private void OnDiskChange(object sender, FileSystemEventArgs e) => Changed(sender);
    private void Changed(object sender) => Dispatcher.InvokeAsync(() =>
    {
        if (_watch != sender || _busy) return;
        _debounce.Stop(); _debounce.Start();
    });
    private void WatchedChange() { _debounce.Stop(); if (!AtHome && !_busy) Reload(true); }
    private void Filtered() { _filterDelay.Stop(); if (!AtHome) ShowItems(false); }
    private void ShowItems(bool animate)
    {
        if (AtHome) return;
        var viewer = animate ? null : Viewer(_list);
        double offset = viewer?.VerticalOffset ?? 0;
        var selected = Selection.Select(x => x.FullPath).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var data = _items.Where(e => e.Name.Contains(_tab.Filter.Trim(), StringComparison.OrdinalIgnoreCase));
        var sorted = data.OrderByDescending(e => e.Folder);
        Func<DiskItem, IComparable> by = _sort switch { 1 => f => f.Type, 2 => f => f.Modified, 3 => f => f.Length, _ => f => f.Name };
        var visible = (_descending ? sorted.ThenByDescending(by) : sorted.ThenBy(by)).ThenBy(f => f.Name).ToList();
        bool rows = App.Prefs.ListView || visible.Count > 600;
        _layout.Content = Glyph(rows ? "\uE8A9" : "\uE8FD");
        _layout.IsEnabled = visible.Count <= 600;
        _layout.ToolTip = _layout.IsEnabled ? "Daftar / kisi" : "Folder besar menggunakan daftar virtual";
        _header.Visibility = rows ? Visibility.Visible : Visibility.Collapsed;
        if (rows)
        {
            Button SortBy(int i, string title)
            {
                var b = Btn(Txt(title + (i == _sort ? (_descending ? "  ↓" : "  ↑") : ""), 11.5, _sort == i ? "Accent" : "Sub", true), "", () => Sort(i), h: 30);
                b.Padding = new Thickness(0);
                b.HorizontalContentAlignment = i == 3 ? HorizontalAlignment.Right : HorizontalAlignment.Left;
                return b;
            }
            _header.Child = Cols("* 86 146 84", SortBy(0, "Nama"), SortBy(1, "Jenis"), SortBy(2, "Diubah"), SortBy(3, "Ukuran")).Space(14, 4, 19, 1);
        }
        _changing = true;
        _list.ItemTemplate = (DataTemplate)FindResource(rows ? "FileRow" : "FileTile");
        _list.ItemsPanel = (ItemsPanelTemplate)FindResource(rows ? "Rows" : "Tiles");
        _list.ItemsSource = visible;
        if (selected.Count != 0)
            foreach (var f in visible.Where(f => selected.Contains(f.FullPath))) _list.SelectedItems.Add(f);
        _changing = false;
        _empty.Visibility = visible.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        _empty.Text = _items.Count == 0 ? "Folder kosong" : "Tidak ada hasil";
        SelectionState();
        UpdateDetails();
        if (offset > 0) { _list.UpdateLayout(); viewer!.ScrollToVerticalOffset(offset); }
        if (animate)
        {
            if (visible.Count > 0) _list.ScrollIntoView(visible[0]);
            Arrive(_list, 13);
        }
    }
    private static ScrollViewer? Viewer(DependencyObject parent)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if ((child as ScrollViewer ?? Viewer(child)) is { } found) return found;
        }
        return null;
    }
    private void SelectionState()
    {
        int count = _list.SelectedItems.Count;
        _cut.IsEnabled = _copy.IsEnabled = _delete.IsEnabled = count > 0;
        _rename.IsEnabled = count == 1;
        _paste.IsEnabled = _newFolder.IsEnabled = !AtHome;
        _status.Text = $"{_list.Items.Count:N0} item" + (count > 0 ? $"    •    {count:N0} dipilih    •    {Bytes(Selection.Sum(x => x.Length))}" : "");
    }
    private void UpdateDetails()
    {
        bool visible = _inspecting && !AtHome;
        _inspector.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        if (visible) _details.SetResourceReference(BackgroundProperty, "Tint"); else _details.Background = Brushes.Transparent;
        FitSidebar();
        if (!visible) { _inspector.Child = null; return; }
        var view = V(Cols("* a", Txt("Detail", 14, "Ink", true), Tool("\uE711", "Tutup panel", ToggleDetails, 26, 12)));
        if (_list.SelectedItem is DiskItem item && _list.SelectedItems.Count == 1)
        {
            var title = Txt(item.Name, 14, "Ink", true);
            title.TextWrapping = TextWrapping.Wrap;
            var art = Shell.ItemImage(item.FullPath, 146, item.Symbol, item.Local && !item.Folder);
            view.Children.Add(Card(art, "Card", 9).Space(0, 13, 0, 15));
            view.Children.Add(title);
            void Field(string label, string value)
            {
                view.Children.Add(Txt(label, 11.5, "Sub").Space(0, 14));
                view.Children.Add(Txt(value, 12.5, "Ink", true).Space(0, 3));
            }
            Field("Jenis", item.Type);
            if (!item.Folder) Field("Ukuran", item.DisplaySize);
            Field("Diubah", item.Date);
            view.Children.Add(Chip("\uE8A7", "Buka", () => Open(item), true).Space(0, 19));
            view.Children.Add(Chip("\uE8C8", "Salin alamat", () => Guard(() => Clipboard.SetText(item.FullPath))).Space(0, 8));
        }
        else
        {
            view.Children.Add(Glyph("\uE8B7", 47, "Accent").Space(0, 55));
            view.Children.Add(Txt(_list.SelectedItems.Count == 0 ? "Pilih item untuk pratinjau" : $"{_list.SelectedItems.Count} item dipilih", 12, "Sub").Center().Space(0, 16));
        }
        _inspector.Child = Scroll(view.Space(15, 10, 15, 18));
        Arrive(view, 8, 200);
    }
    private void Sort(int column) { _descending = _sort == column ? !_descending : column == 2; _sort = column; ShowItems(true); }
    private void SortMenu() => Pop(Menu(Cmd("\uE8FD", "Nama", () => Sort(0)), Cmd("\uE8A5", "Jenis", () => Sort(1)),
        Cmd("\uE917", "Tanggal diubah", () => Sort(2)), Cmd("\uE8CB", "Ukuran", () => Sort(3))), _layout);
    private void Extras() => Pop(Menu(Cmd("\uE7B3", _hidden ? "Sembunyikan file tersembunyi" : "Lihat file tersembunyi", () => { _hidden = !_hidden; Reload(); }),
        Cmd("\uE718", App.Prefs.Folders.Contains(Current) ? "Lepas sematan" : "Sematkan folder ini", () => Pin(Current)),
        Cmd("\uE8C8", "Salin alamat folder", () => Guard(() => Clipboard.SetText(Current))), Cmd("\uEC50", "Buka di Explorer", NativeFolder)), _extras);
    private void Open(DiskItem item) { if (item.Folder) Go(item.FullPath); else Shell.Run(item.FullPath); }
    private void Guard(Action action)
    {
        try { action(); }
        catch (Exception e) when (Library.DiskError(e) || e is ExternalException or InvalidOperationException) { App.Warn(e.Message); }
    }
    private void CreateFolder()
    {
        if (AtHome) return;
        var name = FileOperations.AskName(this, "Folder baru", "Folder baru", true);
        if (name == null) return;
        Guard(() =>
        {
            var path = FileOperations.Destination(Current, name);
            if (Directory.Exists(path) || File.Exists(path)) throw new IOException("Nama sudah digunakan.");
            Directory.CreateDirectory(path);
            Reload(true);
        });
    }
    private void Rename()
    {
        if (_list.SelectedItems.Count != 1 || _list.SelectedItem is not DiskItem item) return;
        string? name = FileOperations.AskName(this, "Ganti nama", item.Name, item.Folder);
        if (name == null || name == item.Name) return;
        Guard(() =>
        {
            var target = FileOperations.Destination(Current, name);
            if (item.Folder) Directory.Move(item.FullPath, target); else File.Move(item.FullPath, target, false);
            Reload(true);
        });
    }
    private void Copy(bool cut) => Guard(() => FileOperations.Copy(Selection.Select(f => f.FullPath), cut));
    private void Paste()
    {
        if (AtHome) return;
        Guard(() =>
        {
            var (paths, move) = FileOperations.ClipboardFiles();
            if (paths.Length == 0) { _status.Text = "Clipboard tidak berisi file atau folder."; return; }
            if (Operate(paths, Current, move) && move)
            {
                var now = FileOperations.ClipboardFiles();
                if (now.cut && now.files.SequenceEqual(paths)) Clipboard.Clear();
            }
        });
    }
    private bool Operate(string[] paths, string? target, bool move)
    {
        if (_busy) return false;
        _busy = true;
        try { return FileOperations.Transfer(Native.Handle(this), paths, target, move); }
        finally { _busy = false; Reload(true); }
    }
    private void Delete()
    {
        var paths = Selection.Select(x => x.FullPath).ToArray();
        if (paths.Length == 0) return;
        string subject = paths.Length == 1 ? Path.GetFileName(paths[0]) : $"{paths.Length} item";
        if (MessageBox.Show(this, $"Hapus {subject}?\nWindows akan menggunakan Recycle Bin jika tersedia.", "Luma Files", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes)
            Guard(() => Operate(paths, null, false));
    }
    private DiskItem? Hit(object source) => source is DependencyObject child && ItemsControl.ContainerFromElement(_list, child) is ListBoxItem row ? row.Content as DiskItem : null;
    private void BindCommands()
    {
        _list.MouseDoubleClick += (_, e) => { if (e.ChangedButton == MouseButton.Left && Hit(e.OriginalSource) is { } item) Open(item); };
        _list.PreviewMouseRightButtonDown += (_, e) =>
        {
            if (Hit(e.OriginalSource) is DiskItem item)
            {
                if (!_list.SelectedItems.Contains(item)) _list.SelectedItem = item;
                _list.ContextMenu = Menu(Cmd("\uE8A7", "Buka", () => Open(item)), Cmd("\uE710", "Buka di tab baru", () => NewTab(item.FullPath), item.Folder),
                    Cmd("\uE8C6", "Potong", () => Copy(true), hint: "Ctrl+X"), Cmd("\uE8C8", "Salin", () => Copy(false), hint: "Ctrl+C"),
                    Cmd("\uE70F", "Ganti nama", Rename, _list.SelectedItems.Count == 1, "F2"), Cmd("\uE71B", "Salin alamat", () => Guard(() => Clipboard.SetText(item.FullPath))),
                    Cmd("\uEC50", "Tampilkan di Explorer", () => Shell.Reveal(item.FullPath)), Cmd("\uE74D", "Hapus", Delete, hint: "Del"));
            }
            else
            {
                _list.UnselectAll();
                _list.ContextMenu = Menu(Cmd("\uE8F4", "Folder baru", CreateFolder), Cmd("\uE77F", "Tempel", Paste), Cmd("\uE72C", "Muat ulang", () => Reload()));
            }
        };
        _list.PreviewMouseLeftButtonDown += (_, e) => _down = Hit(e.OriginalSource) != null ? e.GetPosition(_list) : null;
        _list.PreviewMouseMove += (_, e) =>
        {
            if (!AtHome && _down is { } start && e.LeftButton == MouseButtonState.Pressed && (start - e.GetPosition(_list)).Length > 8 && _list.SelectedItems.Count > 0)
            {
                _down = null;
                var data = new DataObject(DataFormats.FileDrop, Selection.Select(i => i.FullPath).ToArray());
                _dragging = true;
                try { Guard(() => DragDrop.DoDragDrop(_list, data, DragDropEffects.Copy)); }
                finally { _dragging = false; }
            }
        };
        _list.DragOver += (_, e) => { e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true; };
        _list.Drop += (_, e) =>
        {
            if (e.Data.GetData(DataFormats.FileDrop) is not string[] files) return;
            string target = Hit(e.OriginalSource) is { Folder: true } dest ? dest.FullPath : Current;
            e.Handled = true;
            // A short, accidental drag inside the same folder must not duplicate the files.
            if (_dragging && (files.Contains(target) || files.All(f => string.Equals(Path.GetDirectoryName(f), target, StringComparison.OrdinalIgnoreCase)))) return;
            Guard(() => Operate(files, target, false));
        };
        PreviewMouseDown += (_, e) =>
        {
            if (e.ChangedButton == MouseButton.XButton1) History(false);
            if (e.ChangedButton == MouseButton.XButton2) History(true);
        };
        PreviewKeyDown += (_, e) =>
        {
            var key = e.Key == Key.System ? e.SystemKey : e.Key;
            var mods = Keyboard.Modifiers;
            bool input = Keyboard.FocusedElement is TextBox;
            Action? action = (mods, key) switch
            {
                (ModifierKeys.Control, Key.T) => () => NewTab(""),
                (ModifierKeys.Control, Key.W) => () => CloseTab(_tab),
                (ModifierKeys.Control, Key.Tab) => () => ActivateTab(_tabs[(_tabs.IndexOf(_tab) + 1) % _tabs.Count]),
                (ModifierKeys.Control, Key.L) => Address,
                (ModifierKeys.Control, Key.F) when !AtHome => () => { _filter.Focus(); _filter.SelectAll(); },
                (ModifierKeys.Alt, Key.Left) => () => History(false), (ModifierKeys.Alt, Key.Right) => () => History(true),
                (ModifierKeys.Alt, Key.Up) => Up, (ModifierKeys.Alt, Key.P) => ToggleDetails,
                (ModifierKeys.None, Key.F5) => () => Reload(),
                (ModifierKeys.None, Key.Escape) when _filter.IsKeyboardFocused => () => { _filter.Clear(); _list.Focus(); },
                _ when input || AtHome => null,
                (ModifierKeys.Control | ModifierKeys.Shift, Key.N) => CreateFolder,
                (ModifierKeys.Control, Key.C) => () => Copy(false), (ModifierKeys.Control, Key.X) => () => Copy(true),
                (ModifierKeys.Control, Key.V) => Paste, (ModifierKeys.Control, Key.A) => _list.SelectAll,
                (ModifierKeys.None, Key.F2) => Rename, (ModifierKeys.None, Key.Delete) => Delete,
                (ModifierKeys.None, Key.Back) => () => History(false),
                (ModifierKeys.None, Key.Enter) when _list.IsKeyboardFocusWithin && _list.SelectedItem is DiskItem item => () => Open(item),
                _ => null
            };
            if (action != null) { e.Handled = true; action(); }
        };
    }
}
