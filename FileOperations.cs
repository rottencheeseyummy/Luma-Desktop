using System.Collections.Specialized;

namespace Luma;

internal sealed record DiskItem(string Name, string FullPath, bool Folder, long Length, DateTime Modified, string Type, bool Local)
{
    public string DisplaySize => Folder ? "—" : UI.Bytes(Length);
    public string Date => Modified.ToString("dd MMM yyyy, HH:mm", UI.Locale);
    public string Symbol => Folder ? "\uE8B7" : "\uE8A5";
    public static List<DiskItem> ReadFolder(string path, bool hidden, CancellationToken token)
    {
        var options = new EnumerationOptions
        {
            IgnoreInaccessible = false,
            AttributesToSkip = hidden ? 0 : FileAttributes.System | FileAttributes.Hidden
        };
        var items = new List<DiskItem>();
        foreach (var info in new DirectoryInfo(path).EnumerateFileSystemInfos("*", options))
        {
            token.ThrowIfCancellationRequested();
            bool folder = info is DirectoryInfo;
            string type = folder ? "Folder" : info.Extension.Length > 1 ? info.Extension[1..].ToUpperInvariant() : "File";
            bool local = (info.Attributes & (FileAttributes.Offline | FileAttributes.ReparsePoint)) == 0 && !info.FullName.StartsWith(@"\\", StringComparison.Ordinal);
            items.Add(new DiskItem(info.Name, info.FullName, folder, info is FileInfo f ? f.Length : 0, info.LastWriteTime, type, local));
        }
        return items;
    }
}

internal static class FileOperations
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct FileOp
    {
        public nint Owner;
        public uint Operation;
        public nint Sources, Target;
        public ushort Flags;
        [MarshalAs(UnmanagedType.Bool)] public bool Aborted;
        public nint Mappings, Title;
    }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern int SHFileOperationW(ref FileOp op);

    internal static void Copy(IEnumerable<string> paths, bool cut)
    {
        var names = new StringCollection();
        names.AddRange(paths.ToArray());
        if (names.Count == 0) return;
        var data = new DataObject();
        data.SetFileDropList(names);
        using var mode = new MemoryStream(BitConverter.GetBytes(cut ? 2 : 1));
        data.SetData("Preferred DropEffect", mode);
        Clipboard.SetDataObject(data, true);
    }
    internal static (string[] files, bool cut) ClipboardFiles()
    {
        var data = Clipboard.GetDataObject();
        if (data?.GetData(DataFormats.FileDrop) is not string[] files) return ([], false);
        bool cut = data.GetData("Preferred DropEffect") is MemoryStream ms && ms.Length >= 4 && BitConverter.ToInt32(ms.ToArray(), 0) == 2;
        return (files, cut);
    }
    internal static bool Transfer(nint owner, string[] sources, string? target, bool move)
    {
        if (sources.Length == 0) return false;
        if (target != null && !Directory.Exists(target)) throw new DirectoryNotFoundException("Folder tujuan tidak ditemukan.");
        foreach (var path in sources)
        {
            if (!Path.IsPathFullyQualified(path) || (Path.GetPathRoot(path) ?? "").Equals(path, StringComparison.OrdinalIgnoreCase))
                throw new IOException("Operasi ini tidak berlaku untuk akar drive.");
            if (target == null) continue;
            if (move && string.Equals(Path.GetDirectoryName(path), Path.TrimEndingDirectorySeparator(target), StringComparison.OrdinalIgnoreCase))
                throw new IOException("Item sudah berada di folder tersebut.");
            if (Directory.Exists(path) && (Path.TrimEndingDirectorySeparator(target) + "\\").StartsWith(Path.TrimEndingDirectorySeparator(path) + "\\", StringComparison.OrdinalIgnoreCase))
                throw new IOException("Folder tujuan tidak boleh berada di dalam sumber.");
        }
        // The shell expects two NUL-terminated lists and owns progress, conflicts and undo.
        var op = new FileOp { Owner = owner, Operation = target == null ? 3u : move ? 1u : 2u, Flags = 0x4040 };
        if (!move && target != null && sources.All(p => string.Equals(Path.GetDirectoryName(p), Path.TrimEndingDirectorySeparator(target), StringComparison.OrdinalIgnoreCase))) op.Flags |= 0x8;
        try
        {
            op.Sources = Marshal.StringToHGlobalUni(string.Join('\0', sources) + "\0");
            if (target != null) op.Target = Marshal.StringToHGlobalUni(target + "\0");
            int code = SHFileOperationW(ref op);
            if (op.Aborted || code is 0x75 or 1223) return false; // Cancelled by the user.
            if (code != 0) throw new IOException($"Operasi file Windows gagal (0x{code:X}).");
            return true;
        }
        finally { Marshal.FreeHGlobal(op.Sources); Marshal.FreeHGlobal(op.Target); }
    }
    public static string Destination(string folder, string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim() != name || name.EndsWith('.') || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name.Length > 255)
            throw new ArgumentException("Nama tidak valid. Gunakan nama tanpa garis miring atau titik di akhir.");
        if (System.Text.RegularExpressions.Regex.IsMatch(name, @"^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])(\.|$)", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
            throw new ArgumentException("Nama tersebut dicadangkan oleh Windows.");
        return Path.Combine(folder, name);
    }
    public static string? AskName(Window owner, string title, string starting, bool selectExtension)
    {
        var box = new TextBox();
        var input = Input(box, "Nama", "\uE70F");
        box.Text = starting;
        var dialog = new Window
        {
            Owner = owner, WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false,
            WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, Background = Ink("Panel"),
            Width = 414, Height = 184, Title = title
        };
        dialog.SourceInitialized += (_, _) => Native.Round(dialog);
        var ok = Chip("\uE73E", "Simpan", () => dialog.DialogResult = true, true);
        ok.IsDefault = true;
        var cancel = Chip("\uE711", "Batal", () => dialog.DialogResult = false);
        cancel.IsCancel = true;
        dialog.Content = V(Txt(title, 18, "Ink", true), input.Space(0, 16, 0, 20), Cols("* a a", new Border(), cancel.Space(0, 0, 8), ok)).Space(23, 20, 23);
        dialog.Loaded += (_, _) => { box.Focus(); box.Select(0, selectExtension ? starting.Length : Path.GetFileNameWithoutExtension(starting).Length); };
        return dialog.ShowDialog() == true ? box.Text : null;
    }
}
