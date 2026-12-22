using System.Collections;

namespace Luma;

internal enum Kind { App, Folder, File, Recent, Luma, System }
internal sealed record Entry(string Name, string Target, Kind Type, string Symbol = "\uE8A9")
{
    public string Info => Type switch
    {
        Kind.App => "Aplikasi", Kind.Folder => "Folder", Kind.File => Path.GetDirectoryName(Target) ?? "File",
        Kind.Recent => "Baru dibuka", Kind.Luma => "Luma Desktop", _ => "Windows"
    };
    public FrameworkElement Image(double size) => Type switch
    {
        Kind.Luma or Kind.System or Kind.Folder => Glyph(Symbol, size * .78, "Accent").Center(),
        _ => Shell.ItemImage(Target, size, Symbol)
    };
    public void Open()
    {
        App.Dismiss();
        if (App.Immersive && Library.NativeLauncher(this))
        {
            if (Library.IsExplorer(this)) App.Files(); else App.Show(Page.Search);
            return;
        }
        switch (Type)
        {
            case Kind.Folder: App.Files(Target); break;
            case Kind.Luma:
                if (Target == "files") App.Files(); else App.Show(Page.Settings);
                break;
            default: Shell.Run(Target); break;
        }
    }
}

internal static class Library
{
    private static Entry Folder(string name, Environment.SpecialFolder sf, string glyph) => new(name, Environment.GetFolderPath(sf), Kind.Folder, glyph);
    public static readonly Entry[] Places =
    [
        Folder("Desktop", Environment.SpecialFolder.DesktopDirectory, "\uE770"),
        new("Unduhan", Shell.Downloads, Kind.Folder, "\uE896"),
        Folder("Dokumen", Environment.SpecialFolder.MyDocuments, "\uE8A5"),
        Folder("Gambar", Environment.SpecialFolder.MyPictures, "\uE91B"),
        Folder("Musik", Environment.SpecialFolder.MyMusic, "\uE8D6"),
        Folder("Video", Environment.SpecialFolder.MyVideos, "\uE714"),
        Folder("Profil", Environment.SpecialFolder.UserProfile, "\uE77B")
    ];
    public static bool IsExplorer(Entry entry) => entry == Explorer || entry.Target.Equals(@"shell:AppsFolder\Microsoft.Windows.Explorer", StringComparison.OrdinalIgnoreCase);
    public static bool NativeLauncher(Entry entry) => IsExplorer(entry) || (entry.Type == Kind.App &&
        (entry.Target.StartsWith(@"shell:AppsFolder\Microsoft.Windows.Search_", StringComparison.OrdinalIgnoreCase)
        || entry.Target.StartsWith(@"shell:AppsFolder\Microsoft.Windows.StartMenuExperienceHost_", StringComparison.OrdinalIgnoreCase)
        || entry.Name is "Windows Search" or "Search" or "Pencarian Windows"));
    public static readonly Entry Files = new("Luma Files", "files", Kind.Luma, "\uE8B7");
    public static readonly Entry Settings = new("Personalisasi", "settings", Kind.Luma, "\uE790");
    public static readonly Entry WindowsSettings = new("Pengaturan", "ms-settings:", Kind.System, "\uE713");
    public static readonly Entry Explorer = new("File Explorer", "explorer.exe", Kind.System, "\uEC50");
    public static readonly Entry[] BuiltIn = [Files, Settings, WindowsSettings, Explorer, new("Recycle Bin", "shell:RecycleBinFolder", Kind.System, "\uE74D")];
    public static Entry[] Apps { get; private set; } = [];
    public static Entry[] Recent { get; private set; } = [];
    public static event Action? Changed;
    private static bool _loading;
    private static long _loadedAt = -1;
    // Luma can run for weeks, so new programs and recent files must appear without a restart.
    public static async void Refresh()
    {
        if (!App.Testing && !_loading && _loadedAt >= 0 && Environment.TickCount64 - _loadedAt > 30000) await Load();
    }
    public static async Task Load()
    {
        if (_loading) return;
        _loading = true;
        try
        {
            Entry[] apps = [];
            try { apps = await Shell.Sta(Installed); }
            catch (Exception ex) when (ex is COMException or InvalidCastException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException) { App.Log(ex); }
            if (apps.Length == 0) apps = Apps.Length > 0 ? Apps : await Task.Run(Shortcuts);
            Entry[] recent = App.Testing ? [] : await Task.Run(RecentFiles);
            bool changed = _loadedAt < 0 || !apps.SequenceEqual(Apps) || !recent.SequenceEqual(Recent);
            Apps = apps;
            Recent = recent;
            _loadedAt = Environment.TickCount64;
            if (changed) Changed?.Invoke();
        }
        finally { _loading = false; }
    }
    private static Entry[] Installed()
    {
        dynamic shell = Shell.CreateAutomation();
        List<Entry> list = [];
        try
        {
            dynamic folder = shell.NameSpace("shell:AppsFolder");
            if (folder == null) return [];
            try
            {
                dynamic items = folder.Items();
                try
                {
                    foreach (dynamic app in (IEnumerable)items)
                    {
                        try
                        {
                            string name = app.Name;
                            string id = app.Path;
                            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(id) || id.Contains('"')) continue;
                            string path = Path.IsPathFullyQualified(id) ? id : "shell:AppsFolder\\" + id;
                            list.Add(new Entry(name, path, Kind.App));
                        }
                        catch (COMException e) { App.Log(e); }
                        finally { Shell.Release(app); }
                    }
                }
                finally { Shell.Release(items); }
            }
            finally { Shell.Release(folder); }
        }
        finally { Shell.Release(shell); }
        return list.DistinctBy(i => i.Target, StringComparer.OrdinalIgnoreCase).OrderBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
    }
    private static Entry[] Shortcuts() => new[] { Environment.SpecialFolder.Programs, Environment.SpecialFolder.CommonPrograms }
        .Select(Environment.GetFolderPath).Where(Directory.Exists)
        .SelectMany(path => Directory.EnumerateFiles(path, "*.lnk", new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 8, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint }))
        .Select(p => new Entry(Path.GetFileNameWithoutExtension(p), p, Kind.App)).DistinctBy(e => e.Name).OrderBy(e => e.Name).ToArray();
    private static Entry[] RecentFiles()
    {
        try
        {
            var dir = new DirectoryInfo(Environment.GetFolderPath(Environment.SpecialFolder.Recent));
            return dir.EnumerateFiles("*.lnk").OrderByDescending(f => f.LastWriteTimeUtc).Take(40)
                .Select(f => new Entry(Path.GetFileNameWithoutExtension(f.Name), f.FullName, Kind.Recent, "\uE8A5")).ToArray();
        }
        catch (Exception e) when (DiskError(e)) { App.Log(e); return []; }
    }
    public static IEnumerable<Entry> Favorites()
    {
        yield return Files;
        IEnumerable<Entry> custom = App.Prefs.Pins.SelectMany(p => Apps.Where(a => a.Target == p));
        string[] names = ["Microsoft Edge", "Google Chrome", "Firefox", "Visual Studio Code", "Spotify", "Notepad", "Calculator", "Paint", "Terminal", "Photos"];
        var defaults = names.SelectMany(n => Apps.Where(a => a.Name.Equals(n, StringComparison.OrdinalIgnoreCase)));
        foreach (var entry in custom.Concat(defaults).Concat(Apps).DistinctBy(i => i.Target).Take(4)) yield return entry;
        yield return WindowsSettings;
    }
    public static bool DiskError(Exception ex) => ex is UnauthorizedAccessException or IOException or ArgumentException or NotSupportedException or System.Security.SecurityException;
    public static IEnumerable<Entry> Search(string text)
    {
        var words = text.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return BuiltIn.Concat(Apps).Concat(Places).Concat(Recent).Where(e => !string.IsNullOrEmpty(e.Target) && words.All(w => e.Name.Contains(w, StringComparison.OrdinalIgnoreCase)))
            .OrderByDescending(e => e.Name.StartsWith(text, StringComparison.OrdinalIgnoreCase)).ThenBy(e => e.Type == Kind.Recent).ThenBy(e => e.Name.Length);
    }
    public static List<Entry> SearchDisk(string query, CancellationToken token)
    {
        List<Entry> results = [];
        var queue = new Queue<(string Path, int Depth)>();
        foreach (var place in Places.Take(6)) if (place.Target.Length != 0) queue.Enqueue((place.Target, 0));
        var timer = Stopwatch.StartNew();
        int visited = 0;
        var options = new EnumerationOptions { AttributesToSkip = FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint | FileAttributes.Offline, IgnoreInaccessible = true };
        while (queue.TryDequeue(out var node))
        {
            try
            {
                foreach (var f in new DirectoryInfo(node.Path).EnumerateFileSystemInfos("*", options))
                {
                    token.ThrowIfCancellationRequested();
                    if (++visited > 30000 || results.Count >= 36 || timer.ElapsedMilliseconds > 1300) return results;
                    bool folder = f is DirectoryInfo;
                    if (folder && node.Depth < 5 && f.Name is not ("node_modules" or "obj" or "bin")) queue.Enqueue((f.FullName, node.Depth + 1));
                    if (f.Name.Contains(query, StringComparison.OrdinalIgnoreCase)) results.Add(new Entry(f.Name, f.FullName, folder ? Kind.Folder : Kind.File, folder ? "\uE8B7" : "\uE8A5"));
                }
            }
            catch (Exception e) when (DiskError(e)) { continue; }
        }
        return results;
    }
}
