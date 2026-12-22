using Microsoft.Win32;
using System.Text.Json;

namespace Luma;

// Optional, separate from Luma's own motion. The animation APIs never set SPIF_UPDATEINIFILE.
internal static class WindowsEffects
{
    private const string Personalize = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private static readonly Dictionary<string, int> Colors = new()
    {
        ["AppsUseLightTheme"] = 0, ["SystemUsesLightTheme"] = 0, ["EnableTransparency"] = 1
    };
    private static readonly uint[] Effects = [0x0048, 0x1002, 0x1004, 0x1006, 0x1016, 0x1042];
    private static readonly HashSet<uint> Altered = [];
    private static string Journal => Path.Combine(App.AppDir, "restore-colors.json");
    public static bool Enabled { get; private set; }
    public static bool Active { get; private set; }

    [StructLayout(LayoutKind.Sequential)]
    private struct AnimationInfo { public uint Size; public int Minimize; }
    [DllImport("user32.dll", SetLastError = true)] private static extern bool SystemParametersInfoW(uint action, uint param, out int value, uint flags);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool SystemParametersInfoW(uint action, uint param, nint value, uint flags);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool SystemParametersInfoW(uint action, uint param, ref AnimationInfo value, uint flags);
    private static void InvalidateColors()
    {
        // A pointer to a string must remain valid for the entire synchronous broadcast.
        nint p = Marshal.StringToHGlobalUni("ImmersiveColorSet");
        try { Native.SendMessageTimeoutW(0xFFFF, 0x001A, 0, p, 2, 80, out _); }
        finally { Marshal.FreeHGlobal(p); }
    }
    private static bool? GetEffect(uint code)
    {
        if (code == 0x0048)
        {
            var animation = new AnimationInfo { Size = (uint)Marshal.SizeOf<AnimationInfo>() };
            return SystemParametersInfoW(code, animation.Size, ref animation, 0) ? animation.Minimize != 0 : null;
        }
        return SystemParametersInfoW(code, 0, out int flag, 0) ? flag != 0 : null;
    }
    private static bool PutEffect(uint code, bool value)
    {
        if (code == 0x0048)
        {
            var animation = new AnimationInfo { Size = (uint)Marshal.SizeOf<AnimationInfo>(), Minimize = value ? 1 : 0 };
            return SystemParametersInfoW(code + 1, animation.Size, ref animation, 2);
        }
        return SystemParametersInfoW(code + 1, 0, (nint)(value ? 1 : 0), 2);
    }
    public static int Available => Effects.Count(e => GetEffect(e).HasValue);
    public static void Set(bool enabled)
    {
        Enabled = enabled;
        if (!enabled || App.Paused) { Restore(); return; }
        if (Active || App.Testing) return;
        try
        {
            if (File.Exists(Journal)) throw new IOException("Cadangan warna sesi sebelumnya belum dipulihkan.");
            using var key = Registry.CurrentUser.OpenSubKey(Personalize, true) ?? throw new IOException("Personalisasi tidak dapat dibuka.");
            Dictionary<string, int> original = [];
            foreach (var (name, desired) in Colors)
                if (key.GetValue(name) is int v && v is 0 or 1 && v != desired) original[name] = v;
            if (original.Count != 0)
            {
                Directory.CreateDirectory(App.AppDir);
                File.WriteAllText(Journal + ".tmp", JsonSerializer.Serialize(original));
                File.Move(Journal + ".tmp", Journal);
                foreach (var name in original.Keys) key.SetValue(name, Colors[name], RegistryValueKind.DWord);
                InvalidateColors();
            }
            foreach (uint code in Effects)
                if (GetEffect(code) == false && PutEffect(code, true)) Altered.Add(code);
            Active = true;
        }
        catch (Exception e) when (Library.DiskError(e))
        {
            Enabled = false;
            Restore();
            App.Warn("Efek Windows tidak diterapkan.\n" + e.Message);
        }
    }
    public static void Restore()
    {
        if (App.Testing) return;
        Active = false;
        foreach (uint code in Altered.ToArray())
            if (GetEffect(code) == false || PutEffect(code, false)) Altered.Remove(code);
        if (!File.Exists(Journal)) return;
        try
        {
            Dictionary<string, int> values = [];
            // An unreadable backup can never be restored. Keeping it would block this option forever.
            try { values = JsonSerializer.Deserialize<Dictionary<string, int>>(File.ReadAllText(Journal)) ?? []; }
            catch (JsonException e) { App.Log(e); }
            using var key = Registry.CurrentUser.OpenSubKey(Personalize, true) ?? throw new IOException("Personalisasi tidak dapat dibuka.");
            foreach (var (name, desired) in Colors)
            {
                // Preserve manual changes made in Settings while Luma was running.
                if (values.TryGetValue(name, out int original) && original is 0 or 1 && key.GetValue(name) is int v && v == desired)
                    key.SetValue(name, original, RegistryValueKind.DWord);
            }
            File.Delete(Journal);
            InvalidateColors();
        }
        catch (Exception e) when (Library.DiskError(e)) { App.Log(e); }
    }
}
