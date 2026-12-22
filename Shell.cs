using System.Collections.Concurrent;
using System.Collections;

namespace Luma;

internal static class Shell
{
    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IImageFactory
    {
        [PreserveSig] int GetImage(System.Drawing.Size size, int flags, out nint bitmap);
    }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHCreateItemFromParsingName(string path, nint context, in Guid id, out IImageFactory factory);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(nint bitmap);
    [DllImport("shell32.dll")] private static extern int SHGetKnownFolderPath(in Guid id, int flags, nint token, out nint path);

    private static readonly ConcurrentDictionary<(string, int), BitmapSource> Icons = new();
    private static readonly SemaphoreSlim Gate = new(4);
    internal static readonly string Downloads = GetDownloads();
    private static string GetDownloads()
    {
        if (SHGetKnownFolderPath(new Guid("374DE290-123F-4565-9164-39C4925E467B"), 0, 0, out nint path) != 0) return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        try { return Marshal.PtrToStringUni(path)!; }
        finally { Marshal.FreeCoTaskMem(path); }
    }
    public static void Run(string target, string arguments = "")
    {
        try
        {
            if (target.StartsWith("shell:AppsFolder\\", StringComparison.Ordinal))
            {
                arguments = "\"" + target + "\"";
                target = "explorer.exe";
            }
            Process.Start(new ProcessStartInfo(target, arguments) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception e) when (e is Win32Exception or InvalidOperationException or IOException or UnauthorizedAccessException)
        { App.Warn("Tidak bisa membuka item.\n" + e.Message); }
    }
    public static void Reveal(string path) => Run("explorer.exe", "/select,\"" + path + "\"");
    public static void Release(object? obj)
    {
        if (obj != null && Marshal.IsComObject(obj)) Marshal.ReleaseComObject(obj);
    }
    public static object CreateAutomation() => Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application", true)!)!;
    public static Task<T> Sta<T>(Func<T> work)
    {
        var source = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        Thread worker = new(() =>
        {
            try { source.SetResult(work()); }
            catch (Exception ex) { source.SetException(ex); }
        }) { IsBackground = true, Name = "Luma Shell" };
        worker.SetApartmentState(ApartmentState.STA);
        worker.Start();
        return source.Task;
    }
    public static string? ExplorerPath(nint hwnd)
    {
        dynamic shell = CreateAutomation();
        try
        {
            dynamic windows = shell.Windows();
            try
            {
                foreach (dynamic window in (IEnumerable)windows)
                {
                    try
                    {
                        if ((nint)(int)window.HWND != hwnd) continue;
                        string url = window.LocationURL;
                        if (Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) && uri.IsFile) return uri.LocalPath;
                    }
                    catch (COMException e) { App.Log(e); }
                    finally { Release(window); }
                }
            }
            finally { Release(windows); }
        }
        finally { Release(shell); }
        return null;
    }
    private static BitmapSource? ReadIcon(string path, int size)
    {
        if (SHCreateItemFromParsingName(path, 0, typeof(IImageFactory).GUID, out var factory) < 0) return null;
        try
        {
            // Only explicitly requested previews can load thumbnails of real files.
            int mode = size > 96 ? 0 : 4;
            if (factory.GetImage(new System.Drawing.Size(size, size), mode, out nint bmp) < 0 || bmp == 0) return null;
            try
            {
                var result = Imaging.CreateBitmapSourceFromHBitmap(bmp, 0, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                result.Freeze();
                return result;
            }
            finally { DeleteObject(bmp); }
        }
        finally { Release(factory); }
    }
    public static async Task<BitmapSource?> Icon(string path, int size = 64)
    {
        if (Icons.TryGetValue((path, size), out var cached)) return cached;
        await Gate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (Icons.TryGetValue((path, size), out cached)) return cached;
            var bitmap = await Task.Run(() => ReadIcon(path, size)).ConfigureAwait(false);
            if (bitmap != null && size <= 96)
            {
                if (Icons.Count > 800) Icons.Clear();
                Icons[(path, size)] = bitmap;
            }
            return bitmap;
        }
        catch (Exception e) when (e is ArgumentException or COMException or IOException or InvalidOperationException or NotSupportedException) { App.Log(e); return null; }
        finally { Gate.Release(); }
    }
    public static Grid ItemImage(string path, double size, string fallback = "\uE8A5", bool preview = false)
    {
        var icon = Pic(null, size);
        var glyph = Glyph(fallback, size * .81, "Accent").Center();
        Grid host = new() { Width = size, Height = size, Children = { glyph, icon } };
        host.Loaded += async (_, _) =>
        {
            if (icon.Source != null) return;
            var bitmap = await Icon(path, preview ? (size >= 100 ? 320 : 112) : size <= 22 ? 32 : 64);
            if (bitmap == null) return;
            glyph.Visibility = Visibility.Hidden;
            icon.Source = bitmap;
        };
        return host;
    }
    public static BitmapSource? WindowIcon(nint handle)
    {
        Native.GetWindowThreadProcessId(handle, out uint pid);
        if (pid == Environment.ProcessId) return null;
        Native.SendMessageTimeoutW(handle, 0x7F, 1, 0, 2, 60, out nint icon);
        if (icon == 0) icon = Native.GetClassLongPtrW(handle, -14);
        if (icon == 0) Native.SendMessageTimeoutW(handle, 0x7F, 2, 0, 2, 60, out icon);
        if (icon == 0) icon = Native.GetClassLongPtrW(handle, -34);
        if (icon == 0) return null;
        try
        {
            var source = Imaging.CreateBitmapSourceFromHIcon(icon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            source.Freeze();
            return source;
        }
        catch (Exception e) when (e is ArgumentException or Win32Exception or COMException or InvalidOperationException) { return null; }
    }
}

internal static class Sound
{
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] private class DeviceEnumerator { }
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDevices
    {
        void EnumEndpoints(int flow, int mask, out nint list);
        void GetDefaultAudioEndpoint(int flow, int role, out IDevice device);
    }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDevice { void Activate(in Guid id, uint context, nint activation, out IVolume vol); }
    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IVolume
    {
        void RegisterControlChangeNotify(nint cb);
        void UnregisterControlChangeNotify(nint cb);
        void GetChannelCount(out uint count);
        void SetMasterVolumeLevel(float db, nint context);
        void SetMasterVolumeLevelScalar(float scalar, nint context);
        void GetMasterVolumeLevel(out float db);
        void GetMasterVolumeLevelScalar(out float scalar);
        void SetChannelVolumeLevel(uint channel, float db, nint context);
        void SetChannelVolumeLevelScalar(uint channel, float scalar, nint context);
        void GetChannelVolumeLevel(uint channel, out float db);
        void GetChannelVolumeLevelScalar(uint channel, out float scalar);
        void SetMute(int mute, nint context);
        void GetMute(out int mute);
    }
    public static (int Level, bool Muted)? Read(int? level = null, bool? mute = null)
    {
        IDevices? devices = null;
        IDevice? device = null;
        IVolume? volume = null;
        try
        {
            devices = (IDevices)new DeviceEnumerator();
            devices.GetDefaultAudioEndpoint(0, 1, out device);
            device.Activate(typeof(IVolume).GUID, 23, 0, out volume);
            if (level.HasValue) volume.SetMasterVolumeLevelScalar(Math.Clamp(level.Value / 100f, 0, 1), 0);
            if (mute.HasValue) volume.SetMute(mute.Value ? 1 : 0, 0);
            volume.GetMasterVolumeLevelScalar(out float value);
            volume.GetMute(out int state);
            return ((int)Math.Round(value * 100), state != 0);
        }
        // Unplugging a device can surface as several exception types. This also runs on the taskbar timer.
        catch (Exception e) when (e is COMException or InvalidCastException || Library.DiskError(e)) { return null; }
        finally { Shell.Release(volume); Shell.Release(device); Shell.Release(devices); }
    }
}
