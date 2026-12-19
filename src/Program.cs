// Ram Cleaner: a harmless prank. A fake cleaner runs first, then a song loops while dancing
// guys multiply over the desktop and fake Windows warnings pop up. Esc closes it.
// It touches nothing: no files, no registry writes, no startup entry.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Media;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

[assembly: AssemblyTitle("Ram Cleaner")]
[assembly: AssemblyProduct("Ram Cleaner")]
[assembly: AssemblyVersion("1.2.0.0")]

static class Native
{
    public const int VkEscape = 0x1B;
    public const int WmHotkey = 0x0312;
    public const int WmSetIcon = 0x0080;
    public const int GwlExStyle = -20;
    public const int WsExDlgModalFrame = 0x1;
    public const int WsExTransparent = 0x20;
    public const uint SwpFrameChangedOnly = 0x0001 | 0x0002 | 0x0004 | 0x0010 | 0x0020; // NOSIZE NOMOVE NOZORDER NOACTIVATE FRAMECHANGED
    public const uint LoadAsImageResource = 0x22;
    public const uint ImageIcon = 1;

    [StructLayout(LayoutKind.Sequential)]
    public struct CursorPoint { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    public struct MemoryStatus
    {
        public uint Length, MemoryLoad;
        public ulong TotalPhys, AvailPhys, TotalPageFile, AvailPageFile, TotalVirtual, AvailVirtual, AvailExtendedVirtual;
    }

    [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint vk);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr hwnd, int id);
    [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int vk);
    [DllImport("user32.dll")] public static extern bool GetCursorPos(out CursorPoint point);
    [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr hwnd, int index);
    [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr hwnd, int index, int value);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] public static extern IntPtr LoadImage(IntPtr module, IntPtr name, uint type, int cx, int cy, uint flags);
    [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr icon);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] public static extern uint ExtractIconEx(string file, int index, IntPtr[] large, IntPtr[] small, uint count);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr LoadLibraryEx(string file, IntPtr reserved, uint flags);
    [DllImport("kernel32.dll")] public static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);
}

// The real Windows icons, read straight from the system so the fakes match this PC.
static class Icons
{
    public static readonly ImageSource ShieldWarning = FromImageres(107);
    public static readonly ImageSource Error = FromImageres(98);
    public static readonly ImageSource Defender = FromSystemFile("SecurityHealthSystray.exe");

    static ImageSource FromHandle(IntPtr icon)
    {
        if (icon == IntPtr.Zero) return null;
        BitmapSource image = Imaging.CreateBitmapSourceFromHIcon(icon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
        image.Freeze();
        Native.DestroyIcon(icon);
        return image;
    }

    static ImageSource FromImageres(int id)
    {
        IntPtr library = Native.LoadLibraryEx("imageres.dll", IntPtr.Zero, Native.LoadAsImageResource);
        return FromHandle(Native.LoadImage(library, (IntPtr)id, Native.ImageIcon, 64, 64, 0));
    }

    static ImageSource FromSystemFile(string name)
    {
        var large = new IntPtr[1];
        Native.ExtractIconEx(Path.Combine(Environment.SystemDirectory, name), 0, large, null, 1);
        return FromHandle(large[0]);
    }
}

static class Monitors
{
    // The usable area (no taskbar) of one monitor picked at random, in WPF units.
    public static Rect RandomWorkArea(Random rng)
    {
        var screens = System.Windows.Forms.Screen.AllScreens;
        System.Drawing.Rectangle area = screens[rng.Next(screens.Length)].WorkingArea;
        // Screen reports pixels; WPF wants its own units.
        double scale = SystemParameters.PrimaryScreenWidth / System.Windows.Forms.Screen.PrimaryScreen.Bounds.Width;
        return new Rect(area.Left * scale, area.Top * scale, area.Width * scale, area.Height * scale);
    }
}

// Global Esc: closes the window even when it does not have the keyboard.
static class EscHotkey
{
    const int Id = 1;

    // Call from OnSourceInitialized, once the window has a handle.
    public static void Attach(Window window)
    {
        IntPtr hwnd = new WindowInteropHelper(window).Handle;
        Native.RegisterHotKey(hwnd, Id, 0, Native.VkEscape);
        HwndSource.FromHwnd(hwnd).AddHook(delegate(IntPtr h, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == Native.WmHotkey && wParam.ToInt32() == Id)
            {
                handled = true;
                window.Close();
            }
            return IntPtr.Zero;
        });
        // Release Esc while the handle is still alive, so the next window can claim it.
        window.Closing += delegate { Native.UnregisterHotKey(hwnd, Id); };
    }
}

// The opening act: a believable cleaner that "cleans" for a few seconds, then finds the guys.
sealed class Cleaner : Window
{
    static readonly string[] Steps =
    {
        "Scanning memory blocks\u2026",
        "Compressing unused pages\u2026",
        "Trimming working sets\u2026",
        "Releasing standby list\u2026",
        "Defragmenting heap\u2026",
    };

    public bool Finished;   // false when the user closed the window before the reveal

    readonly ProgressBar bar = new ProgressBar { Height = 20, Margin = new Thickness(0, 8, 0, 0) };
    readonly TextBlock status = new TextBlock { FontSize = 14, Margin = new Thickness(0, 20, 0, 0) };
    readonly TextBlock step = new TextBlock { Foreground = Brushes.Gray, Margin = new Thickness(0, 8, 0, 0) };
    readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
    readonly Random rng = new Random();
    double progress;

    public Cleaner()
    {
        Title = "Ram Cleaner";
        Width = 440;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.CanMinimize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        FontFamily = new FontFamily("Segoe UI");
        FontSize = 12;
        UseLayoutRounding = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);

        var panel = new StackPanel { Margin = new Thickness(24, 20, 24, 24) };
        panel.Children.Add(new TextBlock { Text = "Ram Cleaner", FontSize = 22, FontWeight = FontWeights.SemiBold });
        panel.Children.Add(new TextBlock { Text = MemoryInUse(), Foreground = Brushes.Gray, Margin = new Thickness(0, 4, 0, 0) });
        panel.Children.Add(status);
        panel.Children.Add(bar);
        panel.Children.Add(step);
        Content = panel;

        // Backup for the hotkey, in case another program already owns Esc.
        KeyDown += (sender, e) => { if (e.Key == Key.Escape) Close(); };
        Closed += delegate { timer.Stop(); };
        timer.Tick += Advance;
        Advance(null, null);
        timer.Start();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        EscHotkey.Attach(this);
    }

    static string MemoryInUse()
    {
        var memory = new Native.MemoryStatus { Length = 64 };
        Native.GlobalMemoryStatusEx(ref memory);
        const double Gb = 1024.0 * 1024 * 1024;
        return string.Format(CultureInfo.InvariantCulture, "Memory in use: {0:0.0} GB of {1:0.0} GB ({2}%)",
            (memory.TotalPhys - memory.AvailPhys) / Gb, memory.TotalPhys / Gb, memory.MemoryLoad);
    }

    void Advance(object sender, EventArgs e)
    {
        if (progress >= 100)
        {
            if (Finished) { Close(); return; }
            // The reveal. Hold it on screen for a moment, then let the party start.
            Finished = true;
            status.Text = "Found 4,096 dancing guys in memory";
            status.FontWeight = FontWeights.SemiBold;
            step.Text = "Releasing them now\u2026";
            timer.Interval = TimeSpan.FromSeconds(1.8);
            return;
        }

        progress = Math.Min(progress + rng.NextDouble() * 1.4, 100);   // about 6 seconds in total
        bar.Value = progress;
        status.Text = "Cleaning RAM\u2026 " + (int)progress + "%";
        step.Text = Steps[Math.Min((int)(progress / 100 * Steps.Length), Steps.Length - 1)];
    }
}

// Shared by every fake Windows popup: stays on top, never takes the keyboard, plays a system sound.
abstract class FakeWindow : Window
{
    readonly MediaPlayer sound = new MediaPlayer();

    protected FakeWindow(string soundFile)
    {
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.Height;
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;   // never steals the keyboard from whatever the user is doing
        Background = Brushes.White;
        FontFamily = new FontFamily("Segoe UI");
        FontSize = 12;
        UseLayoutRounding = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
        WindowStartupLocation = WindowStartupLocation.Manual;

        Loaded += delegate
        {
            string media = Environment.GetFolderPath(Environment.SpecialFolder.Windows) + @"\Media\" + soundFile;
            sound.Open(new Uri(media));
            sound.Volume = 1;
            sound.Play();
        };
    }

    protected static Brush Rgb(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    protected static Image IconImage(ImageSource source, double size)
    {
        var image = new Image { Source = source, Width = size, Height = size, VerticalAlignment = VerticalAlignment.Top };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
        return image;
    }

    protected void PlaceRandomly(Random rng, double width, double height)
    {
        Rect area = Monitors.RandomWorkArea(rng);
        Left = area.Left + rng.NextDouble() * Math.Max(area.Width - width, 0);
        Top = area.Top + rng.NextDouble() * Math.Max(area.Height - height, 0);
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        if (WindowStyle == WindowStyle.None) return;
        // Real system dialogs have no icon in the title bar.
        IntPtr hwnd = new WindowInteropHelper(this).Handle;
        Native.SetWindowLong(hwnd, Native.GwlExStyle, Native.GetWindowLong(hwnd, Native.GwlExStyle) | Native.WsExDlgModalFrame);
        Native.SendMessage(hwnd, Native.WmSetIcon, IntPtr.Zero, IntPtr.Zero);
        Native.SendMessage(hwnd, Native.WmSetIcon, (IntPtr)1, IntPtr.Zero);
        Native.SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0, Native.SwpFrameChangedOnly);
    }
}

// The yellow "Windows Security" warning. Every button just closes it,
// and "Show details" admits it is fake.
sealed class SecurityAlert : FakeWindow
{
    const double OuterWidth = 366;   // measured from the real dialog at 100% scaling
    const double TextLeft = 50;      // heading and body text share this left edge

    readonly TextBlock details = new TextBlock();
    readonly TextBlock detailsLabel = new TextBlock();
    readonly ScaleTransform chevronFlip = new ScaleTransform(1, 1, 4, 2.5);

    public SecurityAlert(Random rng) : base("Windows Background.wav")
    {
        Title = "Windows Security";
        Width = OuterWidth;
        PlaceRandomly(rng, OuterWidth, 260);
        Content = BuildContent();
    }

    UIElement BuildContent()
    {
        Image shield = IconImage(Icons.ShieldWarning, 32);
        shield.Margin = new Thickness(10, 12, 8, 12);
        var heading = new TextBlock
        {
            Text = "These files might be harmful to your computer",
            FontSize = 16,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 9, 10, 11),
        };
        var band = new DockPanel { Background = Rgb(0xF9, 0xB7, 0x2A) };
        DockPanel.SetDock(shield, Dock.Left);
        band.Children.Add(shield);
        band.Children.Add(heading);

        var message = new TextBlock
        {
            Text = "Your Internet security settings suggest that one or more files may be harmful. Do you want to use it anyway?",
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(TextLeft, 10, 10, 0),
        };
        details.Text = "Just kidding. This warning is fake and your files are fine. Press Esc to close everything.";
        details.TextWrapping = TextWrapping.Wrap;
        details.Margin = new Thickness(TextLeft, 10, 10, 0);
        details.Visibility = Visibility.Collapsed;

        // "Show details" expander: a chevron in a circle, then the label.
        var chevron = new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse("M 0,0 L 4,4 L 8,0"),
            Stroke = Rgb(0x40, 0x40, 0x40),
            StrokeThickness = 1.2,
            Width = 8,
            Height = 5,
            RenderTransform = chevronFlip,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var circle = new Grid { Width = 19, Height = 19 };
        circle.Children.Add(new System.Windows.Shapes.Ellipse { Stroke = Rgb(0x8A, 0x8A, 0x8A), StrokeThickness = 1 });
        circle.Children.Add(chevron);
        detailsLabel.Text = "Show details";
        detailsLabel.Margin = new Thickness(8, 0, 0, 0);
        detailsLabel.VerticalAlignment = VerticalAlignment.Center;
        var expander = new StackPanel { Orientation = Orientation.Horizontal, Background = Brushes.Transparent, VerticalAlignment = VerticalAlignment.Center };
        expander.Children.Add(circle);
        expander.Children.Add(detailsLabel);
        expander.MouseLeftButtonUp += delegate { ToggleDetails(); };

        var ok = new Button { Content = "OK", Width = 76, Height = 25, Margin = new Thickness(0, 0, 7, 0) };
        var cancel = new Button { Content = "Cancel", Width = 76, Height = 25, IsDefault = true };
        ok.Click += delegate { Close(); };
        cancel.Click += delegate { Close(); };
        var buttons = new DockPanel { LastChildFill = false, Margin = new Thickness(10, 28, 10, 10) };
        DockPanel.SetDock(expander, Dock.Left);
        DockPanel.SetDock(cancel, Dock.Right);
        DockPanel.SetDock(ok, Dock.Right);
        buttons.Children.Add(expander);
        buttons.Children.Add(cancel);
        buttons.Children.Add(ok);

        var link = new TextBlock
        {
            Text = "How do I decide whether to unblock these files?",
            Foreground = Rgb(0x00, 0x66, 0xCC),
            TextDecorations = TextDecorations.Underline,
            Cursor = Cursors.Hand,
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(10, 11, 10, 12),
        };
        link.MouseLeftButtonUp += delegate { ToggleDetails(); };

        var root = new StackPanel();
        root.Children.Add(band);
        root.Children.Add(message);
        root.Children.Add(details);
        root.Children.Add(buttons);
        root.Children.Add(new Border { Height = 1, Background = Rgb(0xDF, 0xDF, 0xDF) });
        root.Children.Add(link);
        return root;
    }

    void ToggleDetails()
    {
        bool show = details.Visibility != Visibility.Visible;
        details.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        detailsLabel.Text = show ? "Hide details" : "Show details";
        chevronFlip.ScaleY = show ? -1 : 1;
    }
}

// A classic red-X message box, with error messages that give the joke away.
sealed class ErrorBox : FakeWindow
{
    // { title, message }
    static readonly string[][] Errors =
    {
        new[] { "Ram Cleaner", "Not enough RAM to clean the RAM." },
        new[] { "Ram Cleaner.exe - System Error", "The guy cannot be removed from memory because he is dancing." },
        new[] { "Windows", "guy.dll was not found. Reinstalling the guy may fix this problem." },
        new[] { "Microsoft Windows", "Too many guys are open. Close some guys and try again." },
        new[] { "Ram Cleaner.exe - Application Error", "The instruction at 0x00007FF6B0BB1E50 referenced memory at 0x0000000000000000. The memory could not be cleaned." },
    };

    public ErrorBox(Random rng) : base("Windows Foreground.wav")
    {
        string[] error = Errors[rng.Next(Errors.Length)];
        Title = error[0];
        SizeToContent = SizeToContent.WidthAndHeight;
        PlaceRandomly(rng, 460, 180);

        Image icon = IconImage(Icons.Error, 32);
        icon.Margin = new Thickness(25, 26, 10, 26);
        var message = new TextBlock
        {
            Text = error[1],
            TextWrapping = TextWrapping.Wrap,
            MaxWidth = 340,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 38, 0),
        };
        var body = new DockPanel();
        DockPanel.SetDock(icon, Dock.Left);
        body.Children.Add(icon);
        body.Children.Add(message);

        var ok = new Button { Content = "OK", Width = 88, Height = 26, IsDefault = true, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 11, 12, 12) };
        ok.Click += delegate { Close(); };

        var root = new StackPanel { MinWidth = 280 };
        root.Children.Add(body);
        root.Children.Add(new Border { Background = Rgb(0xF0, 0xF0, 0xF0), Child = ok });
        Content = root;
    }
}

// A fake Microsoft Defender notification in the corner, styled after the Windows 11 toast.
sealed class DefenderToast : FakeWindow
{
    const double CardWidth = 364;
    const double Shadow = 16;        // transparent margin around the card, room for its shadow
    const double SlideDistance = 40;
    const double SecondsOnScreen = 8;

    static readonly string[] Threats =
    {
        "Trojan:Win32/DancingGuy",
        "Trojan:Win32/DancingGuy.B!ml",
        "PUA:Win32/BaldSinger",
        "Behavior:Win32/Multiplying.gen",
    };

    readonly DispatcherTimer timeout = new DispatcherTimer { Interval = TimeSpan.FromSeconds(SecondsOnScreen) };

    public DefenderToast(Random rng) : base("Windows Notify System Generic.wav")
    {
        Title = "Windows Security";
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Width = CardWidth + Shadow * 2;

        // Windows toasts follow the system light or dark mode.
        object light = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "SystemUsesLightTheme", 1);
        bool dark = light is int && (int)light == 0;
        Brush primary = dark ? Brushes.White : Rgb(0x1A, 0x1A, 0x1A);
        Brush secondary = dark ? Rgb(0xC5, 0xC5, 0xC5) : Rgb(0x5F, 0x5F, 0x5F);

        var close = new TextBlock
        {
            Text = "\uE711",
            FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
            FontSize = 10,
            Foreground = secondary,
            Background = Brushes.Transparent,
            Padding = new Thickness(8, 4, 0, 4),
            VerticalAlignment = VerticalAlignment.Center,
        };
        close.MouseLeftButtonUp += (sender, e) => { e.Handled = true; Close(); };
        Image appIcon = IconImage(Icons.Defender, 16);
        appIcon.VerticalAlignment = VerticalAlignment.Center;
        var header = new DockPanel();
        DockPanel.SetDock(appIcon, Dock.Left);
        DockPanel.SetDock(close, Dock.Right);
        header.Children.Add(appIcon);
        header.Children.Add(close);
        header.Children.Add(new TextBlock { Text = "Windows Security", Foreground = secondary, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });

        var body = new TextBlock
        {
            Text = "Microsoft Defender Antivirus found threats. Get details.",
            FontSize = 14,
            Foreground = primary,
            TextWrapping = TextWrapping.Wrap,
            Height = 40,   // two lines, so the reveal below does not resize the toast
            Margin = new Thickness(0, 2, 0, 0),
        };
        var panel = new StackPanel();
        panel.Children.Add(header);
        panel.Children.Add(new TextBlock { Text = "Threats found", FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = primary, Margin = new Thickness(0, 12, 0, 0) });
        panel.Children.Add(body);
        panel.Children.Add(new TextBlock { Text = Threats[rng.Next(Threats.Length)], Foreground = secondary, Margin = new Thickness(0, 4, 0, 0) });

        var card = new Border
        {
            Child = panel,
            Margin = new Thickness(Shadow),
            Padding = new Thickness(16, 14, 16, 16),
            CornerRadius = new CornerRadius(8),
            Background = dark ? Rgb(0x2C, 0x2C, 0x2C) : Rgb(0xF3, 0xF3, 0xF3),
            BorderBrush = dark ? Rgb(0x45, 0x45, 0x45) : Rgb(0xD0, 0xD0, 0xD0),
            BorderThickness = new Thickness(1),
            Cursor = Cursors.Hand,
            Effect = new DropShadowEffect { BlurRadius = 16, ShadowDepth = 4, Direction = 270, Opacity = 0.35 },
        };
        // Clicking "Get details" gives the joke away.
        card.MouseLeftButtonUp += delegate { body.Text = "Just kidding. It is only a dancing guy. Press Esc to close everything."; };
        Content = card;

        // Slide in at the bottom-right corner of a monitor, like a real notification.
        Rect area = Monitors.RandomWorkArea(rng);
        double restLeft = area.Right - Width;
        Left = restLeft + SlideDistance;
        Top = area.Bottom - 200;
        Opacity = 0;
        Loaded += delegate
        {
            Top = area.Bottom - ActualHeight;
            var slide = new DoubleAnimation(restLeft + SlideDistance, restLeft, TimeSpan.FromMilliseconds(250)) { EasingFunction = new CubicEase() };
            BeginAnimation(LeftProperty, slide);
            BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200)));
            timeout.Start();
        };
        timeout.Tick += delegate { Close(); };
        Closed += delegate { timeout.Stop(); };
    }
}

// The finale: a fake blue screen on the main monitor, black on the others.
// It "collects error info" for a few seconds, then admits the joke. Esc closes it at any time.
sealed class BlueScreen : Canvas
{
    const double CollectSeconds = 10;
    const int QrModules = 29;

    readonly TextBlock face = new TextBlock { Text = ":(", FontSize = 170, FontWeight = FontWeights.Light, Margin = new Thickness(-8, 0, 0, 18) };
    readonly TextBlock message = new TextBlock
    {
        Text = "Your PC ran into a problem and needs to restart. We're just collecting some error info, and then we'll restart for you.",
        FontSize = 31,
        FontWeight = FontWeights.Light,
        TextWrapping = TextWrapping.Wrap,
        Width = 1280,
        HorizontalAlignment = HorizontalAlignment.Left,
    };
    readonly TextBlock percent = new TextBlock { FontSize = 31, FontWeight = FontWeights.Light, Margin = new Thickness(0, 34, 0, 0) };
    bool revealed;

    public BlueScreen()
    {
        Color blue = Color.FromRgb(0x00, 0x78, 0xD7);
        Background = Brushes.Black;
        Cursor = Cursors.None;   // a real blue screen has no mouse pointer

        var qr = new Image { Source = FakeQr(blue), Width = 118, Height = 118, VerticalAlignment = VerticalAlignment.Top };
        RenderOptions.SetEdgeMode(qr, EdgeMode.Aliased);
        var info = new StackPanel { Margin = new Thickness(22, -4, 0, 0) };
        info.Children.Add(new TextBlock { Text = "For more information about this issue and possible fixes, visit https://www.windows.com/stopcode", FontSize = 15 });
        info.Children.Add(new TextBlock { Text = "If you call a support person, give them this info:", FontSize = 15, Margin = new Thickness(0, 26, 0, 0) });
        info.Children.Add(new TextBlock { Text = "Stop code: TOO_MANY_DANCING_GUYS", FontSize = 15, Margin = new Thickness(0, 4, 0, 0) });
        info.Children.Add(new TextBlock { Text = "What failed: guy.sys", FontSize = 15, Margin = new Thickness(0, 4, 0, 0) });
        var details = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 42, 0, 0) };
        details.Children.Add(qr);
        details.Children.Add(info);

        var column = new StackPanel { Margin = new Thickness(190, 120, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        System.Windows.Documents.TextElement.SetForeground(column, Brushes.White);
        System.Windows.Documents.TextElement.SetFontFamily(column, new FontFamily("Segoe UI"));
        column.Children.Add(face);
        column.Children.Add(message);
        column.Children.Add(percent);
        column.Children.Add(details);

        // Laid out for 1920x1080, then scaled to whatever the main monitor is.
        var page = new Grid { Width = 1920, Height = 1080 };
        page.Children.Add(column);
        var screen = new Grid { Background = new SolidColorBrush(blue), Width = SystemParameters.PrimaryScreenWidth, Height = SystemParameters.PrimaryScreenHeight };
        screen.Children.Add(new Viewbox { Child = page });

        // This canvas covers every monitor; the main one starts at 0,0 in screen coordinates.
        SetLeft(screen, -SystemParameters.VirtualScreenLeft);
        SetTop(screen, -SystemParameters.VirtualScreenTop);
        Children.Add(screen);
        Update(0);
    }

    public void Update(double seconds)
    {
        if (revealed) return;
        if (seconds < CollectSeconds)
        {
            // Real blue screens count up in jumps.
            percent.Text = (int)(seconds / CollectSeconds * 10) * 10 + "% complete";
            return;
        }
        revealed = true;
        face.Text = ":)";
        message.Text = "Just kidding. Your PC is fine, it only ran into a guy. Press Esc to close.";
        percent.Text = "100% complete";
        Cursor = null;
    }

    // Looks like a QR code, encodes nothing: three finder squares and random modules.
    static ImageSource FakeQr(Color dark)
    {
        var rng = new Random(4096);
        var modules = new GeometryGroup { FillRule = FillRule.Nonzero };
        for (int y = 0; y < QrModules; y++)
            for (int x = 0; x < QrModules; x++)
            {
                bool? finder = FinderModule(x, y);
                bool random = rng.Next(2) == 0;
                if (finder ?? random) modules.Children.Add(new RectangleGeometry(new Rect(x, y, 1, 1)));
            }

        var drawing = new DrawingGroup();
        drawing.Children.Add(new GeometryDrawing(Brushes.White, null, new RectangleGeometry(new Rect(-2, -2, QrModules + 4, QrModules + 4))));
        drawing.Children.Add(new GeometryDrawing(new SolidColorBrush(dark), null, modules));
        var image = new DrawingImage(drawing);
        image.Freeze();
        return image;
    }

    // true/false inside a corner finder pattern (and its white border), null elsewhere.
    static bool? FinderModule(int x, int y)
    {
        int[][] corners = { new[] { 0, 0 }, new[] { QrModules - 7, 0 }, new[] { 0, QrModules - 7 } };
        foreach (int[] corner in corners)
        {
            int lx = x - corner[0], ly = y - corner[1];
            if (lx < -1 || lx > 7 || ly < -1 || ly > 7) continue;
            bool inside = lx >= 0 && lx <= 6 && ly >= 0 && ly <= 6;
            bool ring = lx == 0 || lx == 6 || ly == 0 || ly == 6;
            bool core = lx >= 2 && lx <= 4 && ly >= 2 && ly <= 4;
            return inside && (ring || core);
        }
        return null;
    }
}

sealed class Guy
{
    public Image Image;
    public TranslateTransform Move;
    public RotateTransform Tilt;
    public double X, Y, Vx, Vy, Size, Phase;
    public bool FollowsCursor;
}

sealed class Party : Window
{
    const double Fps = 15;                 // must match tools/make_frames.py
    const int MaxGuys = 120;               // keeps the prank from eating the machine
    const double DoubleEverySeconds = 2;   // 1 guy -> MaxGuys in about one loop of the song
    const double CursorGuySize = 300;
    const double CursorGuyPull = 12;       // higher = sticks to the cursor more tightly
    const int MaxAlerts = 25;              // fake warnings open at once
    const double FirstAlertSeconds = 3;
    const double MinAlertGapSeconds = 0.4; // a new fake warning every 0.4 to 2 seconds
    const double MaxAlertGapSeconds = 2;
    const double ToastChance = 0.15;       // share of warnings that are a Defender toast
    const double ErrorBoxChance = 0.4;     // share that are a red-X error box; the rest are yellow
    const double FinaleSeconds = 60;       // party time before the fake blue screen

    readonly BitmapSource[] frames;
    readonly SoundPlayer music;
    readonly Canvas canvas = new Canvas();
    readonly List<Guy> guys = new List<Guy>();
    readonly Random rng = new Random();
    readonly Stopwatch clock = new Stopwatch();
    double lastTime;
    double nextDoubling = DoubleEverySeconds;
    double nextAlert = FirstAlertSeconds;
    readonly List<FakeWindow> alerts = new List<FakeWindow>();
    bool toastOpen;
    BlueScreen finale;   // null until the finale starts
    int shownFrame = -1;

    public Party()
    {
        frames = LoadFrames();
        music = new SoundPlayer(Resource("music.wav"));

        Title = "Ram Cleaner";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        Left = SystemParameters.VirtualScreenLeft;
        Top = SystemParameters.VirtualScreenTop;
        Width = SystemParameters.VirtualScreenWidth;
        Height = SystemParameters.VirtualScreenHeight;
        Content = canvas;

        Loaded += delegate
        {
            Point cursor = CursorPosition();
            Guy cursorGuy = Spawn(cursor.X, cursor.Y, CursorGuySize);
            cursorGuy.FollowsCursor = true;
            Panel.SetZIndex(cursorGuy.Image, 1);

            Spawn(Width / 2, Height / 2, RandomSize());
            music.PlayLooping();
            clock.Start();
            CompositionTarget.Rendering += Tick;
        };
    }

    static Stream Resource(string name)
    {
        return Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
    }

    // frames.bin: int32 count, then (int32 length, PNG bytes) per frame.
    static BitmapSource[] LoadFrames()
    {
        using (var reader = new BinaryReader(Resource("frames.bin")))
        {
            var result = new BitmapSource[reader.ReadInt32()];
            for (int i = 0; i < result.Length; i++)
            {
                var png = new MemoryStream(reader.ReadBytes(reader.ReadInt32()));
                var frame = new PngBitmapDecoder(png, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames[0];
                frame.Freeze();
                result[i] = frame;
            }
            return result;
        }
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        IntPtr hwnd = new WindowInteropHelper(this).Handle;

        // Click-through: the desktop underneath stays fully usable.
        Native.SetWindowLong(hwnd, Native.GwlExStyle, Native.GetWindowLong(hwnd, Native.GwlExStyle) | Native.WsExTransparent);

        // This window never takes focus, so Esc has to be global.
        EscHotkey.Attach(this);
    }

    protected override void OnClosed(EventArgs e)
    {
        CompositionTarget.Rendering -= Tick;
        music.Stop();
        base.OnClosed(e);
    }

    // Where the mouse is, in this window's coordinates.
    Point CursorPosition()
    {
        Native.CursorPoint point;
        Native.GetCursorPos(out point);
        return PointFromScreen(new Point(point.X, point.Y));
    }

    double RandomSize()
    {
        return 260 + rng.NextDouble() * 340;
    }

    Guy Spawn(double centerX, double centerY, double size)
    {
        var guy = new Guy();
        guy.Size = size;
        guy.X = centerX - guy.Size / 2;
        guy.Y = centerY - guy.Size / 2;
        double angle = rng.NextDouble() * Math.PI * 2;
        double speed = 120 + rng.NextDouble() * 260;
        guy.Vx = Math.Cos(angle) * speed;
        guy.Vy = Math.Sin(angle) * speed;
        guy.Phase = rng.NextDouble() * Math.PI * 2;

        guy.Tilt = new RotateTransform(0, guy.Size / 2, guy.Size / 2);
        guy.Move = new TranslateTransform(guy.X, guy.Y);
        var transform = new TransformGroup();
        transform.Children.Add(guy.Tilt);
        transform.Children.Add(guy.Move);

        guy.Image = new Image();
        guy.Image.Width = guy.Size;
        guy.Image.Height = guy.Size;
        guy.Image.RenderTransform = transform;
        guy.Image.Source = frames[Math.Max(shownFrame, 0)];

        guys.Add(guy);
        canvas.Children.Add(guy.Image);
        return guy;
    }

    void ShowAlert()
    {
        FakeWindow alert;
        double roll = rng.NextDouble();
        if (roll < ToastChance && !toastOpen)
        {
            // Only one toast at a time, in its corner, like the real thing.
            alert = new DefenderToast(rng);
            toastOpen = true;
            alert.Closed += delegate { toastOpen = false; };
        }
        else if (roll < ToastChance + ErrorBoxChance)
        {
            alert = new ErrorBox(rng);
        }
        else
        {
            alert = new SecurityAlert(rng);
        }
        alert.Closed += delegate { alerts.Remove(alert); };
        alerts.Add(alert);
        alert.Show();
    }

    // Music cuts out, guys and warnings vanish, and the whole screen goes blue.
    void StartFinale()
    {
        music.Stop();
        foreach (FakeWindow alert in alerts.ToArray()) alert.Close();

        // Solid now, so it must stop being click-through.
        IntPtr hwnd = new WindowInteropHelper(this).Handle;
        Native.SetWindowLong(hwnd, Native.GwlExStyle, Native.GetWindowLong(hwnd, Native.GwlExStyle) & ~Native.WsExTransparent);

        finale = new BlueScreen();
        Content = finale;
        Activate();
    }

    void Tick(object sender, EventArgs e)
    {
        // Backup for the hotkey, in case another program already owns Esc.
        if ((Native.GetAsyncKeyState(Native.VkEscape) & 0x8000) != 0)
        {
            Close();
            return;
        }

        double now = clock.Elapsed.TotalSeconds;
        double dt = Math.Min(now - lastTime, 0.1);
        lastTime = now;

        if (finale == null && now >= FinaleSeconds) StartFinale();
        if (finale != null)
        {
            finale.Update(now - FinaleSeconds);
            return;
        }

        if (now >= nextAlert)
        {
            nextAlert = now + MinAlertGapSeconds + rng.NextDouble() * (MaxAlertGapSeconds - MinAlertGapSeconds);
            if (alerts.Count < MaxAlerts) ShowAlert();
        }

        if (now >= nextDoubling)
        {
            nextDoubling += DoubleEverySeconds;
            for (int i = guys.Count - 1; i >= 0 && guys.Count < MaxGuys; i--)
                Spawn(guys[i].X + guys[i].Size / 2, guys[i].Y + guys[i].Size / 2, RandomSize());
        }

        // The audio is trimmed to exactly frames.Length / Fps seconds, so this stays on the beat.
        int frame = (int)(now * Fps) % frames.Length;
        bool newFrame = frame != shownFrame;
        shownFrame = frame;
        Point cursor = CursorPosition();

        foreach (Guy guy in guys)
        {
            if (guy.FollowsCursor)
            {
                // Ease toward the cursor instead of snapping, so he trails it a little.
                double pull = Math.Min(dt * CursorGuyPull, 1);
                guy.X += (cursor.X - guy.Size / 2 - guy.X) * pull;
                guy.Y += (cursor.Y - guy.Size / 2 - guy.Y) * pull;
            }
            else
            {
                // The guy sits in the middle of his frame, so let the frame overhang the screen a bit.
                double overhang = guy.Size * 0.25;
                guy.X += guy.Vx * dt;
                guy.Y += guy.Vy * dt;
                if (guy.X < -overhang) { guy.X = -overhang; guy.Vx = Math.Abs(guy.Vx); }
                if (guy.Y < -overhang) { guy.Y = -overhang; guy.Vy = Math.Abs(guy.Vy); }
                double maxX = Width - guy.Size + overhang;
                double maxY = Height - guy.Size + overhang;
                if (guy.X > maxX) { guy.X = maxX; guy.Vx = -Math.Abs(guy.Vx); }
                if (guy.Y > maxY) { guy.Y = maxY; guy.Vy = -Math.Abs(guy.Vy); }
            }

            guy.Move.X = guy.X;
            guy.Move.Y = guy.Y;
            guy.Tilt.Angle = 14 * Math.Sin(now * 6 + guy.Phase);
            if (newFrame) guy.Image.Source = frames[frame];
        }
    }
}

static class Program
{
    [STAThread]
    static void Main()
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        var party = new Party();   // decodes the frames now, so the party starts the instant the cleaner ends
        party.Closed += delegate { app.Shutdown(); };

        var cleaner = new Cleaner();
        cleaner.Closed += delegate
        {
            // Closed early (X or Esc) means the user wants out: no party.
            if (cleaner.Finished) party.Show(); else app.Shutdown();
        };
        cleaner.Show();
        app.Run();
    }
}
