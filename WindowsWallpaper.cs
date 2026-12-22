namespace Luma;

internal static class WindowsWallpaper
{
    private const uint SetDesktopWallpaper = 0x0014, UpdateProfile = 1, NotifyWindows = 2;

    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    private static extern bool SystemParametersInfoW(uint action, uint param, string path, uint flags);

    internal static string Export(string directory)
    {
        string file = Theme + ".jpg";
        using var image = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/" + file)).Stream;
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, file);
        string temp = path + ".tmp";
        try
        {
            using (var output = File.Create(temp)) image.CopyTo(output);
            File.Move(temp, path, true);
            return path;
        }
        finally { File.Delete(temp); }
    }

    internal static void Apply()
    {
        string path = Export(Path.Combine(App.AppDir, "Wallpapers"));
        if (!SystemParametersInfoW(SetDesktopWallpaper, 0, path, UpdateProfile | NotifyWindows))
            throw new Win32Exception(Marshal.GetLastWin32Error());
    }
}
