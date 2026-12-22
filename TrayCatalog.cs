using Microsoft.Win32;
using System.Windows.Automation;

namespace Luma;

internal sealed record TrayIcon(TrayCatalog.Identifier Id, string Key, string Name, string Tooltip,
    bool Promoted, BitmapSource? Image, int[]? RuntimeId, uint OwnerPid, string ProcessName)
{
    public bool IsLuma => OwnerPid == Environment.ProcessId;
}

internal static class TrayCatalog
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct Identifier
    {
        public uint Size;
        public nint Window;
        public uint Number;
        public Guid Guid;
    }
    [DllImport("shell32.dll", ExactSpelling = true)]
    private static extern int Shell_NotifyIconGetRect(in Identifier identifier, out Native.Box bounds);

    private static readonly SemaphoreSlim Gate = new(1);
    private sealed record ButtonInfo(AutomationElement Element, int[] RuntimeId, string Name);
    internal static bool ShellError(Exception e) => Library.DiskError(e) || e is COMException or InvalidOperationException
        or ElementNotAvailableException or ElementNotEnabledException or Win32Exception or TimeoutException;

    internal static async Task<List<TrayIcon>> ReadAsync()
    {
        if (!await Gate.WaitAsync(1200).ConfigureAwait(false)) throw new TimeoutException();
        try { return await Task.Run(Read).ConfigureAwait(false); }
        finally { Gate.Release(); }
    }

    // Registration history also contains uninstalled programs. Only shell-confirmed live
    // (window, ID) or GUID pairs may become tiles. Never launch a path from the cache.
    private static List<TrayIcon> Read()
    {
        using var root = Registry.CurrentUser.OpenSubKey(@"Control Panel\NotifyIconSettings");
        if (root?.GetValue("UIOrderList") is not byte[] order || order.Length % 8 != 0)
            throw new NotSupportedException("Daftar ikon tidak tersedia pada versi Windows ini.");
        var windows = OwnerWindows();
        var seen = new HashSet<(nint, uint, Guid)>();
        List<TrayIcon> icons = [];
        for (int i = 0; i < Math.Min(order.Length, 8 * 4096); i += 8)
        {
            try
            {
                using var node = root.OpenSubKey(BitConverter.ToUInt64(order, i).ToString(CultureInfo.InvariantCulture));
                if (node == null || node.GetValue("ExecutablePath", null, RegistryValueOptions.DoNotExpandEnvironmentNames) is not string path) continue;
                string exe = Path.GetFileNameWithoutExtension(path);
                var identifier = new Identifier { Size = (uint)Marshal.SizeOf<Identifier>() };
                identifier.Guid = node.GetValue("IconGuid") switch
                {
                    byte[] { Length: 16 } data => new Guid(data),
                    string s when Guid.TryParse(s, out var guid) => guid,
                    _ => Guid.Empty
                };
                uint pid = 0;
                if (identifier.Guid != Guid.Empty)
                {
                    if (Shell_NotifyIconGetRect(in identifier, out _) < 0) continue;
                }
                else
                {
                    if (node.GetValue("UID") is not int uid || !windows.TryGetValue(exe, out var candidates)) continue;
                    identifier.Number = unchecked((uint)uid);
                    foreach (var h in candidates)
                    {
                        identifier.Window = h;
                        if (Shell_NotifyIconGetRect(in identifier, out _) < 0) continue;
                        Native.GetWindowThreadProcessId(h, out pid);
                        break;
                    }
                    if (pid == 0) continue;
                }
                if (!seen.Add((identifier.Window, identifier.Number, identifier.Guid))) continue;
                var tip = (node.GetValue("InitialTooltip") as string ?? "").Trim();
                var key = identifier.Guid == Guid.Empty ? $"{exe}:{identifier.Number}" : identifier.Guid.ToString();
                var image = pid == Environment.ProcessId ? Asset("mark.png") : Snapshot(node.GetValue("IconSnapshot") as byte[]);
                if (image == null && identifier.Window != 0) image = Shell.WindowIcon(identifier.Window);
                icons.Add(new TrayIcon(identifier, key, DisplayName(tip, exe), tip, node.GetValue("IsPromoted") is 1, image, null, pid, exe));
            }
            catch (Exception e) when (ShellError(e)) { App.Log(e); }
        }
        AttachButtons(icons, false);
        AttachButtons(icons, true);
        return icons;
    }

    private static Dictionary<string, List<nint>> OwnerWindows()
    {
        Dictionary<uint, string> names = [];
        foreach (var process in Process.GetProcesses())
        {
            using (process)
            {
                try { names[(uint)process.Id] = process.ProcessName; }
                catch (Exception e) when (e is Win32Exception or InvalidOperationException) { continue; }
            }
        }
        var windows = new Dictionary<string, List<nint>>(StringComparer.OrdinalIgnoreCase);
        // HWND_MESSAGE includes tray-only programs which never create a main window.
        foreach (nint parent in new nint[] { 0, -3 })
        {
            nint h = 0;
            for (int i = 0; i < 16384; i++)
            {
                h = Native.FindWindowEx(parent, h, null, null);
                if (h == 0) break;
                Native.GetWindowThreadProcessId(h, out var pid);
                if (!names.TryGetValue(pid, out var name)) continue;
                if (!windows.TryGetValue(name, out var list)) windows[name] = list = [];
                list.Add(h);
            }
        }
        return windows;
    }

    private static BitmapSource? Snapshot(byte[]? data)
    {
        if (data is not { Length: >= 24 and <= 524288 } || !data.AsSpan(0, 8).SequenceEqual(new byte[] {137,80,78,71,13,10,26,10})) return null;
        try
        {
            using var stream = new MemoryStream(data, false);
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.StreamSource = stream;
            image.DecodePixelWidth = 48;
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception e) when (ShellError(e) || e is FormatException) { return null; }
    }

    private static string DisplayName(string tip, string fallback)
    {
        string first = tip.Split(['\r', '\n'], 2)[0].Trim();
        return first.Length > 0 ? first : fallback;
    }
    // On Windows 11 the collapsed popup's top-level UIA tree is empty. Its composition
    // bridge still exposes the individual buttons without opening the Windows flyout.
    private static List<ButtonInfo> Buttons(bool promoted)
    {
        nint host = Native.Tray;
        if (!promoted)
        {
            host = Native.FindWindowEx(0, 0, "TopLevelWindowForOverflowXamlIsland", null);
            if (host == 0) return [];
            host = Native.FindWindowEx(host, 0, "Windows.UI.Composition.DesktopWindowContentBridge", null);
        }
        if (host == 0) return [];
        var elements = AutomationElement.FromHandle(host).FindAll(TreeScope.Descendants,
            new PropertyCondition(AutomationElement.ClassNameProperty, "SystemTray.NormalButton"));
        List<ButtonInfo> result = [];
        foreach (AutomationElement el in elements)
        {
            var properties = el.Current;
            string name = properties.Name.Trim();
            if (!promoted && properties.AutomationId != "NotifyItemIcon") continue;
            if (promoted && (name.Length == 0 || name.ToLowerInvariant() is "show hidden icons" or "tampilkan ikon tersembunyi" or "tampilkan ikon yang tersembunyi")) continue;
            result.Add(new ButtonInfo(el, el.GetRuntimeId(), name));
        }
        return result;
    }
    private static string Normal(string value) => string.Concat(value.Where(char.IsLetterOrDigit)).ToLowerInvariant();
    private static bool Matches(TrayIcon entry, string name)
    {
        if (name.Length == 0) return false;
        if (string.Equals(entry.Tooltip, name, StringComparison.OrdinalIgnoreCase)) return true;
        var exe = Normal(entry.ProcessName);
        var title = Normal(name);
        return title.Length >= 4 && exe.Length >= 4 && (title.Contains(exe) || exe.StartsWith(title));
    }
    private static void AttachButtons(List<TrayIcon> items, bool promoted)
    {
        try
        {
            var group = items.Where(x => x.Promoted == promoted).ToList();
            if (group.Count == 0) return;
            var buttons = Buttons(promoted);
            // Require several independent anchors before using UIOrderList for icons
            // whose live tooltip is just a connection status or is entirely blank.
            bool aligned = !promoted && buttons.Count == group.Count && group.Count >= 3;
            int anchors = 0;
            if (aligned)
            {
                for (int i = 0; i < group.Count; i++)
                {
                    if (Matches(group[i], buttons[i].Name)) anchors++;
                    else if (buttons.Any(b => Matches(group[i], b.Name))) { aligned = false; break; }
                }
            }
            for (int i = 0; i < group.Count; i++)
            {
                var entry = group[i];
                var button = aligned && anchors >= 3 ? buttons[i] : buttons.Where(b => Matches(entry, b.Name)).Take(2).ToArray() switch
                {
                    [var match] when group.Count(e => Matches(e, match.Name)) == 1 => match,
                    _ => null
                };
                if (button == null) continue;
                items[items.IndexOf(entry)] = entry with { RuntimeId = button.RuntimeId, Tooltip = button.Name, Name = DisplayName(button.Name, entry.ProcessName) };
            }
        }
        catch (Exception e) when (ShellError(e)) { App.Log(e); }
    }

    internal static bool Activate(TrayIcon entry)
    {
        if (Shell_NotifyIconGetRect(entry.Id, out _) < 0) return false;
        if (entry.OwnerPid != 0)
        {
            Native.GetWindowThreadProcessId(entry.Id.Window, out uint pid);
            if (entry.OwnerPid != pid) return false;
        }
        if (entry.RuntimeId != null)
        {
            try
            {
                var button = Buttons(entry.Promoted).FirstOrDefault(b => entry.RuntimeId.SequenceEqual(b.RuntimeId));
                if (button != null && button.Element.TryGetCurrentPattern(InvokePattern.Pattern, out var pattern))
                {
                    ((InvokePattern)pattern).Invoke();
                    return true;
                }
            }
            catch (Exception e) when (ShellError(e)) { App.Log(e); }
        }
        if (entry.OwnerPid == 0) return false;
        nint target = 0;
        Native.EnumWindows((h, _) =>
        {
            Native.GetWindowThreadProcessId(h, out uint pid);
            if (pid != entry.OwnerPid || !Native.InTaskList(h)) return true;
            target = h;
            return false;
        }, 0);
        if (target == 0) return false;
        if (Native.GetForegroundWindow() != target) Native.Switch(target);
        return true;
    }
}
