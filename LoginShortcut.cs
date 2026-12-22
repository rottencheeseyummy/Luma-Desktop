using Microsoft.CSharp.RuntimeBinder;

namespace Luma;

// The visible per-user Startup shortcut is the source of truth, not a separate autorun flag.
internal sealed class LoginShortcut(string directory, string executable)
{
    public const string Argument = "--login";
    private const string Description = "Luma Desktop · Mode permanen";
    private string Link => Path.Combine(directory, "Luma Desktop.lnk");
    public static LoginShortcut ForUser() => new(
        Environment.GetFolderPath(Environment.SpecialFolder.Startup),
        Environment.ProcessPath ?? throw new InvalidOperationException("Lokasi Luma tidak tersedia."));

    public static bool IsError(Exception e) => Library.DiskError(e) || e is COMException or RuntimeBinderException or InvalidOperationException;

    private bool Shortcut(string path, bool create)
    {
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true)!)!;
        try
        {
            dynamic link = shell.CreateShortcut(path);
            try
            {
                if (create)
                {
                    link.TargetPath = executable;
                    link.Arguments = Argument;
                    link.WorkingDirectory = Path.GetDirectoryName(executable);
                    link.Description = Description;
                    link.Save();
                }
                return string.Equals((string)link.TargetPath, executable, StringComparison.OrdinalIgnoreCase)
                    && (string)link.Arguments == Argument && (string)link.Description == Description;
            }
            finally { Shell.Release(link); }
        }
        finally { Shell.Release(shell); }
    }

    public bool Registered => Path.IsPathFullyQualified(directory) && File.Exists(Link) && Shortcut(Link, false);

    public void Set(bool enabled)
    {
        if (!Path.IsPathFullyQualified(directory) || !Directory.Exists(directory))
            throw new DirectoryNotFoundException("Folder Startup pengguna tidak tersedia.");
        if (File.Exists(Link))
        {
            if (!Registered) throw new IOException("Pintasan Luma Desktop.lnk sudah dipakai salinan lain. Periksa folder shell:startup.");
            if (!enabled) File.Delete(Link);
            return;
        }
        if (!enabled) return;
        if (!File.Exists(executable) || string.Equals(Path.GetFileName(executable), "dotnet.exe", StringComparison.OrdinalIgnoreCase))
            throw new IOException("Aktifkan dari aplikasi Luma.exe yang sudah dipublikasikan.");
        var temporary = Path.Combine(directory, $"Luma-{Guid.NewGuid():N}.lnk");
        try
        {
            Shortcut(temporary, true);
            if (!Shortcut(temporary, false)) throw new IOException("Pintasan Luma tidak dapat diverifikasi.");
            File.Move(temporary, Link);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
}
