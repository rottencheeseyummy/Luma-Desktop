namespace Luma;

internal sealed partial class Flyout
{
    private UIElement Settings()
    {
        var themes = new UniformGrid { Columns = 3, Rows = 1 };
        for (int i = 0; i < Themes.Length; i++)
        {
            int n = i;
            var photo = new Image { Source = Asset(Themes[n] + "-small.jpg"), Stretch = Stretch.UniformToFill, Height = 79 };
            var swatch = new Border { Width = 10, Height = 10, CornerRadius = new CornerRadius(5), Background = ColorOf(Tones[n]) };
            var name = Cols("a * a", swatch, Txt(Themes[n], 12.5, "Ink", true).Space(8), Glyph(n == App.Prefs.Theme ? "\uE73E" : "", 14, "Accent"));
            var b = Btn(V(photo, name.Space(5, 6, 5, 3)), Themes[n], () =>
            {
                App.Prefs.Theme = n;
                App.Apply();
                Navigate(Page.Settings);
            }, filled: true);
            b.BorderBrush = n == App.Prefs.Theme ? Ink("Accent") : Ink("Line");
            b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            b.Padding = new Thickness(5);
            themes.Children.Add(b.Space(i == 0 ? 0 : 5, 0, i == 2 ? 0 : 5));
        }
        var status = Txt($"{Theme} • Tetap tampil saat Luma ditutup", 11.5, "Sub");
        const string applyLabel = "Jadikan wallpaper Windows";
        var wallpaper = Btn(Cols("40 * a", Glyph("\uE91B", 18, "Accent"),
            V(Txt(applyLabel, 13, "Ink", true), status.Space(0, 2)).Space(6), Glyph("\uE72A", 14, "Accent")),
            applyLabel, () =>
            {
                try
                {
                    WindowsWallpaper.Apply();
                    status.Text = $"{Theme} sudah diterapkan ke Windows";
                }
                catch (Exception ex) when (Library.DiskError(ex) || ex is Win32Exception)
                {
                    App.Log(ex);
                    status.Text = "Gagal menerapkan wallpaper Windows";
                    App.Warn(status.Text + ".\n" + ex.Message);
                }
            }, h: 55);
        wallpaper.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        wallpaper.SetResourceReference(Control.BackgroundProperty, "Tint");
        var toggles = V();
        Button Switch(string glyph, string name, string? detail, Func<bool> get, Action<bool> set, bool scene = false, bool featured = false)
        {
            var thumb = new Border { Width = 15, Height = 15, CornerRadius = new CornerRadius(8), HorizontalAlignment = HorizontalAlignment.Left };
            var track = Card(thumb, "Card", 3, 12);
            track.Width = 40;
            track.Height = 21;
            var slide = new TranslateTransform();
            thumb.RenderTransform = slide;
            void Sync(bool animate)
            {
                track.SetResourceReference(Border.BackgroundProperty, get() ? "Accent" : "Line");
                thumb.SetResourceReference(Border.BackgroundProperty, get() ? "Base" : "Sub");
                slide.BeginAnimation(TranslateTransform.XProperty, Tween(null, get() ? 19 : 0, animate ? 160 : 0));
            }
            Sync(false);
            var row = RowButton(Glyph(glyph, featured ? 21 : 16, featured ? "Accent" : "Sub"), name, detail, () =>
            {
                set(!get());
                if (featured) { Navigate(Page.Settings); return; }
                App.Apply(scene);
                Sync(true);
                if (scene) Navigate(Page.Settings);
            }, track);
            if (!featured) toggles.Children.Add(row);
            return row;
        }
        var permanent = Switch("\uE770", "Mode permanen", App.Permanent
            ? "Win, Win + S, Win + Q → Pencarian Luma   •   Win + E → Luma Files"
            : "Tampilkan Luma otomatis setiap masuk Windows, termasuk setelah restart.",
            () => App.Permanent, App.SetPermanent, featured: true);
        System.Windows.Automation.AutomationProperties.SetName(permanent, "Mode permanen");
        Switch("\uE91B", "Wallpaper Luma", App.Scene.Status, () => App.Prefs.Wallpaper, v => App.Prefs.Wallpaper = v, true);
        if (App.Permanent && App.Prefs.Wallpaper)
            Switch("\uE7B3", "Desktop bersih", "Tutupi ikon Windows tanpa memindahkan file", () => App.Prefs.CleanDesktop, v => App.Prefs.CleanDesktop = v, true);
        Switch("\uE917", "Jam di desktop", null, () => App.Prefs.Clock, v => App.Prefs.Clock = v, true);
        Switch("\uE768", "Animasi Luma", null, () => App.Prefs.Motion, v => App.Prefs.Motion = v, true);
        Switch("\uE7C4", "Efek Windows & File Explorer", App.Permanent ? "Ingat mode gelap, transparansi dan animasi saat masuk" : "Mode gelap, transparansi dan animasi selama sesi ini", () => WindowsEffects.Enabled, WindowsEffects.Set);
        Switch("\uE721", "Taskbar ringkas", null, () => App.Prefs.Compact, v => App.Prefs.Compact = v);
        Switch("\uE823", "Detik di taskbar", null, () => App.Prefs.Seconds, v => App.Prefs.Seconds = v);
        var shortcuts = new UniformGrid { Columns = 2, Rows = 2 };
        string[] keys = ["F", "E", "L", "Q"];
        string[] descriptions = ["Cari", "Luma Files", "Jeda / lanjut", "Keluar"];
        for (int i = 0; i < 4; i++)
        {
            bool active = App.Hotkeys.Contains(i + 1) || App.Testing;
            shortcuts.Children.Add(Cols("* a", Txt(descriptions[i], 12, "Sub"), Txt(active ? "Ctrl + Alt + " + keys[i] : "Sudah dipakai", 12, active ? "Accent" : "Danger", true)).Space(10, 5, 10, 5));
        }
        return Scroll(V(Card(permanent, "Tint", 4, 13, true).Space(0, 2, 4, 13),
            Txt("Tema desktop", 14, "Ink", true).Space(1, 2, 0, 10), themes, wallpaper.Space(0, 9),
            Card(toggles, "Card", 3, 13, true).Space(0, 14), Txt("Pintasan", 14, "Ink", true).Space(1, 13, 0, 6), shortcuts,
            Line().Space(0, 13, 0, 12), Cols("* * *", Chip("\uE790", "Warna Windows", () => Launch("ms-settings:colors")).Space(0, 0, 4),
                (App.Immersive ? Chip("\uE7C4", "Jendela aktif", () => App.Show(Page.Tasks)) : Chip("\uE7C4", "Taskbar asli", () => App.Bar.Reveal())).Space(4, 0, 4), Chip("\uE769", App.Paused ? "Lanjutkan" : "Jeda Luma", App.Pause, true).Space(4))));
    }
}
