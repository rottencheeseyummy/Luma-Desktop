global using System;
global using System.Collections.Generic;
global using System.ComponentModel;
global using System.Diagnostics;
global using System.Globalization;
global using System.IO;
global using System.Linq;
global using System.Runtime.InteropServices;
global using System.Threading;
global using System.Threading.Tasks;
global using System.Windows;
global using System.Windows.Controls;
global using System.Windows.Controls.Primitives;
global using System.Windows.Input;
global using System.Windows.Interop;
global using System.Windows.Media;
global using System.Windows.Media.Animation;
global using System.Windows.Media.Imaging;
global using System.Windows.Threading;
global using static Luma.UI;
using System.Windows.Automation;
using System.Windows.Media.Effects;

namespace Luma;

internal static class UI
{
    public static readonly CultureInfo Locale = CultureInfo.GetCultureInfo("id-ID");
    public static readonly string[] Themes = ["Orbit", "Laguna", "Senja"];
    public static readonly string[] Tones = ["#BDB2FF", "#76EAD8", "#FFB18D"];
    public static string Theme => Themes[App.Prefs.Theme];
    public static bool Motion => App.Prefs.Motion;
    public static readonly FontFamily Symbols = new("Segoe Fluent Icons, Segoe MDL2 Assets");
    public static readonly FontFamily Display = new("Segoe UI Variable Display, Segoe UI");
    public static Brush Ink(string key) => (Brush)Application.Current.FindResource(key);
    public static SolidColorBrush ColorOf(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }

    public static void Palette()
    {
        int t = App.Prefs.Theme;
        var res = Application.Current.Resources;
        res["Base"] = ColorOf(new[] { "#10121C", "#09181D", "#1B131C" }[t]);
        res["Panel"] = ColorOf(new[] { "#191C2B", "#11262D", "#291D27" }[t]);
        res["Accent"] = ColorOf(Tones[t]);
        res["Tint"] = ColorOf("#28" + Tones[t][1..]);
        res["Scene"] = Asset(Theme + "-small.jpg");
        var accent = ((SolidColorBrush)res["Accent"]).Color;
        Color Wash(byte alpha) => Color.FromArgb(alpha, accent.R, accent.G, accent.B);
        res["BarWash"] = new LinearGradientBrush(new GradientStopCollection
        {
            new(Wash(17), 0), new(Wash(2), .26), new(Wash(16), .51), new(Wash(2), .75), new(Wash(15), 1)
        }, 0);
        res["BarLight"] = new LinearGradientBrush(new GradientStopCollection
        {
            new(Wash(35), 0), new(Wash(88), .08), new(Wash(24), .24), new(Wash(116), .5), new(Wash(20), .74), new(Wash(80), .93), new(Wash(35), 1)
        }, 0);
    }

    public static BitmapImage Asset(string name)
    {
        var image = new BitmapImage(new Uri("pack://application:,,,/Assets/" + name));
        image.Freeze();
        return image;
    }
    public static Image Pic(ImageSource? src, double size) => new()
    {
        Source = src, Height = size, Width = size, Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Center
    };
    public static Image Mark(double size) => Pic(Asset("mark.png"), size);
    public static TextBlock Txt(string text, double size = 13, string color = "Ink", bool bold = false)
    {
        var t = new TextBlock { Text = text, FontSize = size, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal };
        t.SetResourceReference(TextBlock.ForegroundProperty, color);
        if (size >= 20) t.FontFamily = Display;
        return t;
    }
    public static TextBlock Glyph(string symbol, double size = 16, string color = "Ink")
    {
        var t = Txt(symbol, size, color);
        t.FontFamily = Symbols;
        t.TextAlignment = TextAlignment.Center;
        return t;
    }
    public static T Space<T>(this T element, double left, double top = 0, double right = 0, double bottom = 0) where T : FrameworkElement
    {
        element.Margin = new Thickness(left, top, right, bottom);
        return element;
    }
    public static T Center<T>(this T element) where T : FrameworkElement
    {
        element.HorizontalAlignment = HorizontalAlignment.Center;
        element.VerticalAlignment = VerticalAlignment.Center;
        return element;
    }
    public static T Set<T>(this T element, DependencyProperty property, string key) where T : FrameworkElement
    {
        element.SetResourceReference(property, key);
        return element;
    }
    public static Grid Cols(string sizes, params UIElement[] items) => GridOf(sizes, items, false);
    public static Grid Rows(string sizes, params UIElement[] items) => GridOf(sizes, items, true);
    private static Grid GridOf(string sizes, UIElement[] items, bool rows)
    {
        Grid grid = new();
        foreach (var s in sizes.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var n = s switch { "*" => new GridLength(1, GridUnitType.Star), "a" => GridLength.Auto, _ => new GridLength(double.Parse(s, CultureInfo.InvariantCulture)) };
            if (rows) grid.RowDefinitions.Add(new RowDefinition { Height = n });
            else grid.ColumnDefinitions.Add(new ColumnDefinition { Width = n });
        }
        for (int i = 0; i < items.Length; i++)
        {
            if (rows) Grid.SetRow(items[i], i); else Grid.SetColumn(items[i], i);
            grid.Children.Add(items[i]);
        }
        return grid;
    }
    public static StackPanel V(params UIElement[] items)
    {
        StackPanel stack = new();
        foreach (var el in items) stack.Children.Add(el);
        return stack;
    }
    public static StackPanel H(params UIElement[] items)
    {
        var stack = V(items);
        stack.Orientation = Orientation.Horizontal;
        stack.VerticalAlignment = VerticalAlignment.Center;
        return stack;
    }
    public static ScrollViewer Scroll(UIElement content) => new()
    {
        Content = content, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        PanningMode = PanningMode.VerticalOnly
    };
    public static Border Card(UIElement? child, string bg = "Card", double padding = 0, double radius = 12, bool outline = false)
    {
        Border b = new() { Child = child, CornerRadius = new CornerRadius(radius), Padding = new Thickness(padding) };
        b.SetResourceReference(Border.BackgroundProperty, bg);
        if (outline) { b.BorderBrush = Ink("Line"); b.BorderThickness = new Thickness(1); }
        return b;
    }
    public static Border Line(bool vertical = false)
    {
        var b = new Border { Background = Ink("Line") };
        if (vertical) b.Width = 1; else b.Height = 1;
        return b;
    }

    public static Button Btn(UIElement content, string tip, Action action, double w = double.NaN, double h = double.NaN, bool filled = false)
    {
        Button b = new() { Content = content, Width = w, Height = h };
        if (filled) b.SetResourceReference(Control.BackgroundProperty, "Card");
        if (tip.Length > 0)
        {
            b.ToolTip = tip;
            AutomationProperties.SetName(b, tip);
        }
        b.Click += (_, _) => action();
        b.PreviewMouseLeftButtonDown += (_, _) => ScaleTo(b, .954, 74);
        b.PreviewMouseLeftButtonUp += (_, _) => ScaleTo(b, 1, 155);
        b.MouseLeave += (_, _) => { if (b.RenderTransform is ScaleTransform) ScaleTo(b, 1, 130); };
        return b;
    }
    public static Button Tool(string glyph, string tip, Action action, double size = 34, double font = 16)
    {
        var b = Btn(Glyph(glyph, font), tip, action, size, size);
        b.Padding = new Thickness(0);
        return b;
    }
    public static Button Chip(string glyph, string label, Action action, bool accent = false)
    {
        var b = Btn(H(Glyph(glyph, 14, accent ? "Accent" : "Sub").Space(1, 0, 7), Txt(label, 12, accent ? "Accent" : "Ink", true)), "", action, h: 32);
        b.SetResourceReference(Control.BackgroundProperty, accent ? "Tint" : "Card");
        return b;
    }
    public static Button RowButton(UIElement icon, string name, string? detail, Action action, UIElement? tail = null)
    {
        var body = V(Txt(name, 13, "Ink", true));
        if (!string.IsNullOrEmpty(detail)) body.Children.Add(Txt(detail, 11.5, "Sub").Space(0, 2));
        body.VerticalAlignment = VerticalAlignment.Center;
        var b = Btn(Cols("40 * a", icon, body.Space(6), tail ?? new Border()), "", action, h: detail == null ? 42 : 55);
        b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        b.Padding = new Thickness(4, 2, 9, 2);
        return b;
    }
    public static Border Input(TextBox box, string hint, string icon = "\uE721", double height = 40)
    {
        var prompt = Txt(hint, box.FontSize, "Sub");
        prompt.IsHitTestVisible = false;
        box.TextChanged += (_, _) => prompt.Visibility = box.Text.Length > 0 ? Visibility.Hidden : Visibility.Visible;
        var clear = Tool("\uE711", "Kosongkan", () => { box.Clear(); box.Focus(); }, 25, 11);
        clear.Visibility = Visibility.Collapsed;
        box.TextChanged += (_, _) => clear.Visibility = box.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        var b = Card(Cols("40 * a", Glyph(icon, 16, "Accent"), new Grid { Children = { prompt, box } }, clear.Space(0, 0, 5)), "Card", 0, 11, true);
        b.Height = height;
        box.GotKeyboardFocus += (_, _) => b.SetResourceReference(Border.BorderBrushProperty, "Accent");
        box.LostKeyboardFocus += (_, _) => b.BorderBrush = Ink("Line");
        AutomationProperties.SetName(box, hint);
        return b;
    }
    public static MenuItem Cmd(string sym, string caption, Action action, bool enabled = true, string? hint = null)
    {
        var label = Txt(caption);
        label.MaxWidth = 340;
        var m = new MenuItem { Header = Cols("25 * a", Glyph(sym, 14, "Sub").Space(0, 0, 9), label, Txt(hint ?? "", 11, "Sub").Space(13)), IsEnabled = enabled };
        m.Click += (_, _) => action();
        return m;
    }
    public static ContextMenu Menu(params MenuItem[] commands)
    {
        var m = new ContextMenu();
        foreach (var row in commands) m.Items.Add(row);
        return m;
    }
    // Rebuilt on every opening, so labels such as pin and unpin match the current state.
    public static void LiveMenu(FrameworkElement owner, Func<MenuItem[]> commands)
    {
        var menu = Menu(commands());
        owner.ContextMenu = menu;
        owner.ContextMenuOpening += (_, _) =>
        {
            menu.Items.Clear();
            foreach (var row in commands()) menu.Items.Add(row);
        };
    }
    public static void Pop(ContextMenu menu, FrameworkElement target)
    {
        menu.PlacementTarget = target;
        menu.Placement = PlacementMode.Top;
        menu.IsOpen = true;
    }
    public static void ScaleTo(UIElement el, double v, int ms)
    {
        if (!Motion) { el.RenderTransform = Transform.Identity; return; }
        if (el.RenderTransform is not ScaleTransform s || s.IsFrozen)
        {
            s = new ScaleTransform();
            el.RenderTransformOrigin = new Point(.5, .5);
            el.RenderTransform = s;
        }
        s.BeginAnimation(ScaleTransform.ScaleXProperty, Tween(null, v, ms));
        s.BeginAnimation(ScaleTransform.ScaleYProperty, Tween(null, v, ms));
    }
    public static DoubleAnimation Tween(double? from, double to, int ms) => new()
    {
        From = from, To = to, Duration = TimeSpan.FromMilliseconds(Motion ? ms : 0), EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
    };
    public static void Arrive(UIElement el, double shift = 14, int ms = 270)
    {
        if (!Motion) return;
        var move = new TranslateTransform();
        el.RenderTransform = move;
        move.BeginAnimation(TranslateTransform.YProperty, Tween(shift, 0, ms));
        el.BeginAnimation(UIElement.OpacityProperty, Tween(0, 1, ms));
    }
    public static Border Surface(UIElement child, double radius = 21)
    {
        var b = Card(child, "Panel", 0, radius, true);
        b.Effect = new DropShadowEffect { Opacity = .40, BlurRadius = 24, ShadowDepth = 5, Direction = 270 };
        b.BorderBrush = ColorOf("#31FFFFFF");
        return b;
    }
    public static Grid Banner(UIElement content, double height, double radius = 14)
    {
        var image = new Image { Stretch = Stretch.Fill };
        image.SetResourceReference(Image.SourceProperty, "Scene");
        var veil = new LinearGradientBrush((Color)ColorConverter.ConvertFromString("#DB090D24"), Colors.Transparent, 0);
        var g = new Grid { Height = height, ClipToBounds = true, Children = { new Canvas { Children = { image } }, new Border { Background = veil }, content } };
        g.SizeChanged += (_, _) =>
        {
            g.Clip = new RectangleGeometry(new Rect(g.RenderSize), radius, radius);
            image.Width = g.ActualWidth;
            image.Height = Math.Max(height, image.Width * 9 / 16);
            Canvas.SetTop(image, -Math.Clamp(image.Height * .415 - height * .44, 0, image.Height - height));
        };
        return g;
    }
    public static DispatcherTimer Every(int ms, Action callback)
    {
        var timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(ms) };
        timer.Tick += (_, _) => callback();
        timer.Start();
        return timer;
    }
    public static string Bytes(long n)
    {
        double size = n;
        int i = 0;
        while (size >= 1024 && i < 4) { i++; size /= 1024; }
        return size.ToString(i == 0 ? "N0" : "0.#", Locale) + " " + new[] { "B", "KB", "MB", "GB", "TB" }[i];
    }
}
