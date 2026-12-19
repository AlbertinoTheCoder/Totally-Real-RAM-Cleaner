// Ram Cleaner: a harmless prank. Plays a looping song while dancing guys multiply
// over the desktop. Esc closes it. It touches nothing: no files, no registry, no startup entry.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Media;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

[assembly: AssemblyTitle("Ram Cleaner")]
[assembly: AssemblyProduct("Ram Cleaner")]
[assembly: AssemblyVersion("1.0.0.0")]

sealed class Guy
{
    public Image Image;
    public TranslateTransform Move;
    public RotateTransform Tilt;
    public double X, Y, Vx, Vy, Size, Phase;
}

sealed class Party : Window
{
    const double Fps = 15;                 // must match tools/make_frames.py
    const int MaxGuys = 120;               // keeps the prank from eating the machine
    const double DoubleEverySeconds = 2;   // 1 guy -> MaxGuys in about one loop of the song

    const int VkEscape = 0x1B;
    const int WmHotkey = 0x0312;
    const int HotkeyId = 1;
    const int GwlExStyle = -20;
    const int WsExTransparent = 0x20;

    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint vk);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd, int id);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hwnd, int index);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr hwnd, int index, int value);

    readonly BitmapSource[] frames;
    readonly SoundPlayer music;
    readonly Canvas canvas = new Canvas();
    readonly List<Guy> guys = new List<Guy>();
    readonly Random rng = new Random();
    readonly Stopwatch clock = new Stopwatch();
    double lastTime;
    double nextDoubling = DoubleEverySeconds;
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
            Spawn(Width / 2, Height / 2);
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
        SetWindowLong(hwnd, GwlExStyle, GetWindowLong(hwnd, GwlExStyle) | WsExTransparent);

        // Global Esc, so it closes even though the window never takes focus.
        RegisterHotKey(hwnd, HotkeyId, 0, VkEscape);
        HwndSource.FromHwnd(hwnd).AddHook(OnMessage);
    }

    IntPtr OnMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmHotkey && wParam.ToInt32() == HotkeyId)
        {
            handled = true;
            Close();
        }
        return IntPtr.Zero;
    }

    protected override void OnClosed(EventArgs e)
    {
        CompositionTarget.Rendering -= Tick;
        music.Stop();
        UnregisterHotKey(new WindowInteropHelper(this).Handle, HotkeyId);
        base.OnClosed(e);
    }

    void Spawn(double centerX, double centerY)
    {
        var guy = new Guy();
        guy.Size = 260 + rng.NextDouble() * 340;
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
    }

    void Tick(object sender, EventArgs e)
    {
        // Backup for the hotkey, in case another program already owns Esc.
        if ((GetAsyncKeyState(VkEscape) & 0x8000) != 0)
        {
            Close();
            return;
        }

        double now = clock.Elapsed.TotalSeconds;
        double dt = Math.Min(now - lastTime, 0.1);
        lastTime = now;

        if (now >= nextDoubling)
        {
            nextDoubling += DoubleEverySeconds;
            for (int i = guys.Count - 1; i >= 0 && guys.Count < MaxGuys; i--)
                Spawn(guys[i].X + guys[i].Size / 2, guys[i].Y + guys[i].Size / 2);
        }

        // The audio is trimmed to exactly frames.Length / Fps seconds, so this stays on the beat.
        int frame = (int)(now * Fps) % frames.Length;
        bool newFrame = frame != shownFrame;
        shownFrame = frame;

        foreach (Guy guy in guys)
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
        new Application().Run(new Party());
    }
}
