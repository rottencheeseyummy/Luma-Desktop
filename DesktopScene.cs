using System.Windows.Shapes;

namespace Luma;

// The desktop layer belongs to Luma. Moving it above the icon view does not change Explorer settings.
internal sealed class DesktopScene : IDisposable
{
    private HwndSource? _surface;
    private nint _parent;
    private int _width, _height;
    private SceneView? _view;
    private long _retryAt = long.MaxValue;
    public string Status { get; private set; } = "Nonaktif";
    public bool Attached => _surface is { IsDisposed: false } && Native.IsWindowVisible(_surface.Handle) && _view is { ActualWidth: > 0, ActualHeight: > 0 };

    private static (nint parent, nint after) Layer()
    {
        var progman = Native.FindWindowEx(0, 0, "Progman", null);
        if (progman == 0) return default;
        var icons = Native.FindWindowEx(progman, 0, "SHELLDLL_DefView", null);
        // Raised desktop on Windows 11: SHELLDLL_DefView is a layered child of Progman.
        if (icons != 0 && (Native.GetWindowLongW(progman, -20) & 0x00200000) != 0 && (Native.GetWindowLongW(icons, -20) & 0x80000) != 0)
            return (progman, icons);
        nint worker = 0;
        while ((worker = Native.FindWindowEx(0, worker, "WorkerW", null)) != 0)
        {
            if (Native.FindWindowEx(worker, 0, "SHELLDLL_DefView", null) == 0) continue;
            var behind = Native.FindWindowEx(0, worker, "WorkerW", null);
            if (behind != 0 && Native.IsWindowVisible(behind) && Native.FindWindowEx(behind, 0, "SHELLDLL_DefView", null) == 0) return (behind, 0);
        }
        return default;
    }
    public void Update()
    {
        Dispose();
        if (App.Paused || !App.Prefs.Wallpaper) { Status = App.Paused ? "Dijeda" : "Wallpaper Windows"; return; }
        var (parent, after) = Layer();
        _retryAt = Environment.TickCount64 + 5000;
        if (parent == 0 || !Native.GetClientRect(parent, out var rect) || rect.Width < 640 || rect.Height < 400)
        { Status = "Menunggu desktop Windows"; return; }
        Attach(parent, after, rect, App.Permanent && App.Prefs.CleanDesktop);
    }
    internal void Attach(nint parent, nint after, Native.Box rect, bool clean)
    {
        // Only the raised desktop has an icon view in the same parent as our surface.
        bool cover = clean && after != 0;
        try
        {
            _width = rect.Width;
            _height = rect.Height;
            _parent = parent;
            _surface = new HwndSource(new HwndSourceParameters("Luma backdrop", _width, _height)
            {
                ParentWindow = parent,
                WindowStyle = 0x40000000 | 0x04000000 | 0x02000000,
                ExtendedWindowStyle = Native.NoActivate | Native.ToolWindow | (cover ? 0 : 0x20),
                UsesPerPixelTransparency = after != 0,
                TreatAsInputRoot = cover
            });
            _view = new SceneView();
            _surface.RootVisual = cover ? CleanSurface(_view) : _view;
            if (!Native.SetWindowPos(_surface.Handle, cover ? 0 : after, 0, 0, _width, _height, 0x10 | 0x40))
            { Dispose(); Status = "Tidak bisa memasang wallpaper"; return; }
            Status = cover ? "Desktop bersih • klik kanan untuk menu" : clean ? "Mode bersih tidak didukung desktop ini" : "Di belakang ikon desktop";
        }
        catch (Exception e) when (e is InvalidOperationException or Win32Exception or ArgumentException or COMException)
        { App.Log(e); Dispose(); Status = "Desktop ini tidak mendukung lapisan aktif"; }
    }
    private static Border CleanSurface(SceneView scene)
    {
        void Desktop() => App.Files(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
        var surface = new Border { Background = Brushes.Transparent, Child = scene };
        surface.MouseLeftButtonDown += (_, e) =>
        {
            App.Dismiss();
            if (e.ClickCount == 2) Desktop();
        };
        surface.ContextMenu = Menu(
            Cmd("\uE8B7", "Buka folder Desktop", Desktop),
            Cmd("\uE7B3", "Tampilkan ikon desktop", () =>
            {
                App.Prefs.CleanDesktop = false;
                Application.Current.Dispatcher.InvokeAsync(() => App.Apply());
            }),
            Cmd("\uE790", "Personalisasi Luma", () => App.Show(Page.Settings)),
            Cmd("\uE769", "Jeda Luma", () => Application.Current.Dispatcher.InvokeAsync(App.Pause)));
        return surface;
    }
    public void Tick(bool covered, bool full)
    {
        if (!App.Prefs.Wallpaper || App.Paused) return;
        // At login Explorer can publish its taskbar before the desktop host is ready.
        // A game that changes the resolution must not make Luma rebuild a wallpaper nobody can see.
        if (_surface == null ? Environment.TickCount64 >= _retryAt :
            _surface.IsDisposed || !Native.GetClientRect(_parent, out var bounds) || (!full && (bounds.Width != _width || bounds.Height != _height))) Update();
        if (_view == null) return;
        _view.Time();
        _view.Play(!covered && Motion && (!Native.GetSystemPowerStatus(out var p) || p.Saver == 0));
    }
    public void Dispose()
    {
        _view?.Stop();
        _view = null;
        if (_surface is { IsDisposed: false }) _surface.Dispose();
        _surface = null;
    }
}

internal sealed class SceneView : Grid
{
    private readonly TextBlock _clock = Txt("", 87);
    private readonly TextBlock _date = Txt("", 17, "Ink", true);
    private readonly Canvas _sky = new() { Width = 1600, Height = 900, ClipToBounds = true };
    private readonly Storyboard _motion = new() { RepeatBehavior = RepeatBehavior.Forever };
    private bool _playing, _begun;
    public SceneView()
    {
        ClipToBounds = true;
        IsHitTestVisible = false;
        Children.Add(new Image { Source = Asset(Theme + ".jpg"), Stretch = Stretch.UniformToFill });
        Children.Add(new Viewbox { Child = _sky, Stretch = Stretch.UniformToFill });
        Timeline.SetDesiredFrameRate(_motion, 24);
        var rng = new Random(17);
        var accent = ((SolidColorBrush)Ink("Accent")).Color;
        for (int i = 0; i < 3; i++)
        {
            var light = new Ellipse
            {
                Width = 700, Height = 220,
                Fill = new RadialGradientBrush(Color.FromArgb(80, accent.R, accent.G, accent.B), Color.FromArgb(0, accent.R, accent.G, accent.B)),
                Opacity = .08
            };
            Canvas.SetLeft(light, -160 + i * 510);
            Canvas.SetTop(light, 105 + 64 * i);
            var wind = new TranslateTransform();
            light.RenderTransform = new TransformGroup { Children = { new RotateTransform(-14), wind } };
            _sky.Children.Add(light);
            Animate(light, OpacityProperty, .03, .56, 5 + i * 2);
            Animate(wind, TranslateTransform.XProperty, -120, 184, 11 + i * 3);
        }
        for (int i = 0; i < 66; i++)
        {
            double size = 1.2 + rng.NextDouble() * 2.8;
            var star = new Ellipse { Fill = Brushes.White, Height = size, Width = size, Opacity = .24 };
            Canvas.SetLeft(star, rng.Next(1600));
            Canvas.SetTop(star, rng.Next(398));
            _sky.Children.Add(star);
            Animate(star, OpacityProperty, .04, rng.NextDouble() * .7 + .24, 1.3 + rng.NextDouble() * 4);
            var drift = new TranslateTransform();
            star.RenderTransform = drift;
            Animate(drift, TranslateTransform.YProperty, 0, -rng.Next(14, 77), rng.Next(7, 17));
        }
        for (int i = 0; i < 3; i++)
        {
            var trail = new Rectangle { Width = 135, Height = 1.5, Opacity = 0, Fill = new LinearGradientBrush(Colors.White, Colors.Transparent, 0) };
            var glide = new TranslateTransform();
            trail.RenderTransform = new TransformGroup { Children = { new RotateTransform(-24), glide } };
            Canvas.SetLeft(trail, 560 + i * 493);
            Canvas.SetTop(trail, 34 + 46 * i);
            _sky.Children.Add(trail);
            var loop = new Storyboard { Duration = TimeSpan.FromSeconds(13 + i * 4), BeginTime = TimeSpan.FromSeconds(1 + 3 * i), RepeatBehavior = RepeatBehavior.Forever };
            _motion.Children.Add(loop);
            Animate(glide, TranslateTransform.XProperty, 0, -682, 1.7, loop);
            Animate(glide, TranslateTransform.YProperty, 0, 303, 1.7, loop);
            Animate(trail, OpacityProperty, 0, .88, .85, loop, true);
        }
        if (App.Prefs.Clock)
        {
            _clock.FontWeight = FontWeights.Light;
            _clock.TextAlignment = _date.TextAlignment = TextAlignment.Center;
            var clock = V(_clock, _date.Space(0, -4));
            clock.Width = 510;
            Canvas.SetLeft(clock, 545);
            Canvas.SetTop(clock, 106);
            _sky.Children.Add(clock);
            Time();
        }
        Play(Motion);
    }
    public void Time()
    {
        var now = DateTime.Now;
        _clock.Text = now.ToString("HH:mm");
        _date.Text = now.ToString("dddd, d MMMM yyyy", Locale);
    }
    private void Animate(DependencyObject target, DependencyProperty property, double from, double to, double seconds, Storyboard? loop = null, bool reverse = false)
    {
        var animation = new DoubleAnimation(from, to, TimeSpan.FromSeconds(seconds))
        {
            AutoReverse = loop == null || reverse,
            RepeatBehavior = loop == null ? RepeatBehavior.Forever : new RepeatBehavior(1)
        };
        Storyboard.SetTarget(animation, target);
        Storyboard.SetTargetProperty(animation, new PropertyPath(property));
        (loop ?? _motion).Children.Add(animation);
    }
    public void Play(bool active)
    {
        if (active == _playing) return;
        _playing = active;
        // Pausing keeps the sky where it was; removing the storyboard made it jump back.
        if (!active) _motion.Pause(this);
        else if (_begun) _motion.Resume(this);
        else { _begun = true; _motion.Begin(this, true); }
    }
    public void Stop()
    {
        if (_begun) _motion.Remove(this);
        _begun = _playing = false;
    }
}
