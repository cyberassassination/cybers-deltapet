using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace DeltaPet;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        try
        {
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            var assets = new Assets(Path.Combine(AppContext.BaseDirectory, "Resources"));
            if (args.Contains("--self-test"))
                return Verification.Run(assets, args);
            using var signal = new EventWaitHandle(
                false,
                EventResetMode.AutoReset,
                "Local\\DesktopParty.Show"
            );
            using var mutex = new Mutex(true, "Local\\DesktopParty.Instance", out bool first);
            if (!first)
            {
                signal.Set();
                return 0;
            }
            using var party = new Party(assets);
            var listener = ThreadPool.RegisterWaitForSingleObject(
                signal,
                (_, _) => app.Dispatcher.BeginInvoke(() => party.Show()),
                null,
                -1,
                false
            );
            app.Exit += (_, _) => listener.Unregister(null);
            app.Run();
            return 0;
        }
        catch (Exception ex)
        {
            Directory.CreateDirectory(
                Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "DesktopParty"
                )
            );
            File.WriteAllText(
                Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "DesktopParty",
                    "error.log"
                ),
                ex.ToString()
            );
            return 1;
        }
    }
}

internal sealed class Assets
{
    internal record Frame(BitmapSource Image, double X, double Y);

    internal readonly Dictionary<string, Frame[]> Sprites = new();
    internal readonly Dictionary<string, string> Sounds = new();

    public Assets(string root)
    {
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "manifest.json")));
        foreach (var pair in json.RootElement.GetProperty("sprites").EnumerateObject())
            Sprites[NormalizeSpriteKey(pair.Name)] = pair
                .Value.EnumerateArray()
                .Select(f =>
                {
                    var bitmap = new BitmapImage();
                    bitmap.BeginInit();
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    bitmap.UriSource = new Uri(
                        Path.Combine(root, f.GetProperty("file").GetString()!)
                    );
                    bitmap.EndInit();
                    bitmap.Freeze();
                    return new Frame(
                        bitmap,
                        f.GetProperty("x").GetDouble(),
                        f.GetProperty("y").GetDouble()
                    );
                })
                .ToArray();
        foreach (var pair in json.RootElement.GetProperty("sounds").EnumerateObject())
            Sounds[pair.Name] = Path.Combine(root, pair.Value.GetString()!);
        if (!Sprites.TryGetValue("missing", out var missing) || missing.Length == 0)
        {
            const int width = 30,
                height = 43;
            var bitmap = new WriteableBitmap(width, height, 96, 96, PixelFormats.Pbgra32, null);
            var pixels = new byte[width * height * 4];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                int i = (y * width + x) * 4;
                bool light = (x / 5 + y / 5) % 2 == 0;
                pixels[i] = light ? (byte)210 : (byte)90;
                pixels[i + 1] = 0;
                pixels[i + 2] = light ? (byte)255 : (byte)35;
                pixels[i + 3] = 255;
            }
            bitmap.WritePixels(new Int32Rect(0, 0, width, height), pixels, width * 4, 0);
            bitmap.Freeze();
            Sprites["missing"] = new[] { new Frame(bitmap, width / 2, height) };
        }
    }

    static string NormalizeSpriteKey(string key)
    {
        int separator = key.IndexOf('_');
        if (separator <= 0)
            return key;
        string character = key[..separator];
        if (character is not ("kris" or "susie" or "ralsei"))
            return key;
        string animation = key[(separator + 1)..] switch
        {
            "down" or "up" => "neutral",
            "left" or "right" => "walk",
            var name => name,
        };
        return character + "/" + animation;
    }

    internal Frame[] Frames(string key) =>
        Sprites.TryGetValue(key, out var frames) && frames.Length > 0
            ? frames
            : Sprites["missing"];

    internal void Draw(
        DrawingContext dc,
        string key,
        int frame,
        Point feet,
        double scale,
        bool flip = false,
        double alpha = 1,
        double angle = 0,
        double stretch = 1
    )
    {
        var frames = Frames(key);
        var f = frames[Math.Abs(frame) % frames.Length];
        dc.PushOpacity(Math.Clamp(alpha, 0, 1));
        dc.PushTransform(new TranslateTransform(feet.X, feet.Y));
        dc.PushTransform(new RotateTransform(angle * 180 / Math.PI));
        dc.PushTransform(new ScaleTransform(flip ? -scale : scale, scale * stretch));
        dc.DrawImage(f.Image, new Rect(-f.X, -f.Y, f.Image.PixelWidth, f.Image.PixelHeight));
        dc.Pop();
        dc.Pop();
        dc.Pop();
        dc.Pop();
    }
}

internal sealed class Audio : IDisposable
{
    readonly Assets assets;
    readonly List<MediaPlayer> playing = new();
    MediaPlayer? fire;
    bool muted;
    double sfxVolume = .65;
    internal double SfxVolume
    {
        get => sfxVolume;
        set
        {
            sfxVolume = Math.Clamp(value, 0, 1);
            foreach (var player in playing)
                player.Volume = sfxVolume;
        }
    }

    internal bool Muted
    {
        get => muted;
        set
        {
            muted = value;
            if (value)
            {
                StopOneShots();
                Fire(false);
            }
        }
    }
    internal bool FireMuted;
    internal int ActiveOneShots => playing.Count;

    internal Audio(Assets assets)
    {
        this.assets = assets;
    }

    internal void Play(string name)
    {
        if (Muted)
            return;
        var p = new MediaPlayer();
        p.Open(new Uri(assets.Sounds[name]));
        p.Volume = SfxVolume;
        p.MediaEnded += (_, _) =>
        {
            p.Close();
            playing.Remove(p);
        };
        playing.Add(p);
        p.Play();
    }

    internal void PlayOptional(string name)
    {
        if (assets.Sounds.ContainsKey(name))
            Play(name);
    }

    internal void Fire(bool enabled)
    {
        if (!enabled || Muted || FireMuted)
        {
            fire?.Close();
            fire = null;
            return;
        }
        if (fire != null)
            return;
        fire = new MediaPlayer();
        fire.Open(new Uri(assets.Sounds["fire"]));
        fire.Volume = .45;
        fire.MediaEnded += (_, _) =>
        {
            if (fire != null)
            {
                fire.Position = TimeSpan.Zero;
                fire.Play();
            }
        };
        fire.Play();
    }

    internal void StopOneShots()
    {
        foreach (var player in playing.ToArray())
            player.Close();
        playing.Clear();
    }

    public void Dispose()
    {
        StopOneShots();
        Fire(false);
    }
}

internal sealed class Pet
{
    internal readonly string Id;
    internal Point Feet,
        Home,
        Before;
    internal int Tick,
        Wait = 50,
        Action = -1,
        BumpBlushTicks;
    internal bool KrisAct2;
    internal Point DragStart,
        DragOriginal,
        DragCursor;
    internal DateTime DragDown;
    internal double WalkLeft;
    internal double FallSpeed,
        AirSpeedX;
    internal bool FacingRight;
    internal int Side = 1;
    internal Window Body = null!;
    internal bool Enabled = true;
    internal bool Held,
        Airborne,
        FallSoundPlayed,
        ClimbingWindow,
        ClimbingScreen,
        DragMoving,
        DragPressed;
    internal Rect? WindowClimbBounds;
    internal double? WindowClimbTargetX;
    internal double? WindowClimbTargetY;
    internal int AirTick;
    internal Pet? CollisionPartner;
    internal bool PassCollision;

    internal Pet(string id, Point p)
    {
        Id = id;
        Feet = Home = p;
    }
}

internal sealed class Bolt
{
    internal readonly List<(Point P, double Angle)> Path = new();
    internal int Age;
    internal readonly double Scale;
    internal int Arrival => Path.Count - 1;
    internal bool Finished => Age >= Arrival + 18;

    internal Bolt(Point start, Point end, double scale, int side)
    {
        Scale = scale;
        var delta = end - start;
        double distance = delta.Length;
        int ticks = Math.Clamp(
            (int)((Math.Sqrt(576 + 6 * distance / scale) - 24) / 1.5 + .5),
            12,
            48
        );
        var p = start;
        double angle = Math.Atan2(delta.Y, delta.X) + side * Math.PI / 9,
            total = ticks * (24 + .75 * (ticks - 1));
        for (int i = 0; i < ticks; i++)
        {
            double u = (double)i / ticks;
            if (distance < 45 * scale)
            {
                var c = start + new Vector(side * 119 * scale, -54 * scale);
                p = new Point(
                    (1 - u) * (1 - u) * start.X + 2 * (1 - u) * u * c.X + u * u * end.X,
                    (1 - u) * (1 - u) * start.Y + 2 * (1 - u) * u * c.Y + u * u * end.Y
                );
                var d = (c - start) * (2 * (1 - u)) + (end - c) * (2 * u);
                angle = Math.Atan2(d.Y, d.X);
            }
            else
            {
                if (i > 0)
                {
                    double desired = Math.Atan2(end.Y - p.Y, end.X - p.X);
                    angle += Math.Atan2(Math.Sin(desired - angle), Math.Cos(desired - angle)) / 4;
                }
            }
            Path.Add((p, angle));
            if (distance >= 45 * scale)
                p +=
                    new Vector(Math.Cos(angle), Math.Sin(angle))
                    * ((24 + 1.5 * i) * distance / total);
        }
        if (distance >= 45 * scale)
        {
            var error = end - p;
            for (int i = 0; i < Path.Count; i++)
            {
                double u = (double)i / ticks;
                Path[i] = (Path[i].P + error * u * u, Path[i].Angle);
            }
        }
        Path.Add((end, Path[^1].Angle));
    }

    internal void Draw(DrawingContext dc, Assets a, Point offset)
    {
        int hit = Math.Max(0, Age - Arrival);
        for (int i = Math.Max(0, Age - 17); i <= Math.Min(Age, Arrival); i++)
        {
            int age = Age - i;
            double alpha = Math.Min(1, .25 * (i + 1)) - .2 - .04 * age - .07 * hit,
                height = (1.7 - .1 * age) * Math.Pow(.9, hit);
            if (alpha > 0 && height > 0)
                a.Draw(
                    dc,
                    "beam",
                    4 + age / 2,
                    Local(Path[i].P, offset),
                    Scale,
                    false,
                    alpha,
                    Path[i].Angle,
                    height / 2
                );
        }
        if (Age < Arrival)
            a.Draw(
                dc,
                "beam",
                Age,
                Local(Path[Age].P, offset),
                Scale,
                false,
                Math.Min(1, .25 * (Age + 1)),
                Path[Age].Angle
            );
        else
            foreach (double damping in new[] { .75, .8 })
            {
                double radius = 12.5 * Scale * (1 - Math.Pow(damping, hit)) / (1 - damping);
                for (int i = 0; i < 4; i++)
                {
                    double angle = Math.PI / 4 + Math.PI / 2 * i;
                    var p = Path[^1].P + new Vector(Math.Cos(angle), Math.Sin(angle)) * radius;
                    dc.PushTransform(
                        new TranslateTransform(Local(p, offset).X, Local(p, offset).Y)
                    );
                    dc.PushTransform(new RotateTransform(angle * 180 / Math.PI));
                    dc.PushTransform(new ScaleTransform(Math.Pow(.8, hit), 1));
                    a.Draw(dc, "beam", Arrival + hit / 2, new Point(), Scale, false, 1 - .04 * hit);
                    dc.Pop();
                    dc.Pop();
                    dc.Pop();
                }
            }
    }

    internal static Point Local(Point p, Point offset) => new(p.X - offset.X, p.Y - offset.Y);
}

internal sealed class Stage : FrameworkElement
{
    internal Action<DrawingContext>? Paint;

    internal Stage()
    {
        IsHitTestVisible = false;
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor);
    }

    protected override void OnRender(DrawingContext dc)
    {
        Paint?.Invoke(dc);
    }
}

internal static class Native
{
    internal readonly record struct Display(Rect WorkingArea, Rect Bounds);

    delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    internal static extern bool GetCursorPos(out NativePoint p);

    [DllImport("user32.dll")]
    static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);

    [DllImport("user32.dll")]
    static extern bool IsWindowVisible(IntPtr hwnd);

    [DllImport("user32.dll")]
    static extern bool IsIconic(IntPtr hwnd);

    [DllImport("dwmapi.dll")]
    static extern int DwmGetWindowAttribute(
        IntPtr hwnd,
        int attribute,
        out int value,
        int size
    );

    [DllImport("user32.dll")]
    static extern bool GetLayeredWindowAttributes(
        IntPtr hwnd,
        out uint colorKey,
        out byte alpha,
        out uint flags
    );

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int GetClassName(IntPtr hwnd, StringBuilder className, int maxCount);

    [DllImport("user32.dll")]
    static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);

    [DllImport("user32.dll", SetLastError = true)]
    static extern bool GetWindowRect(IntPtr hwnd, out NativeRect rect);

    [DllImport("user32.dll", SetLastError = true)]
    static extern bool SetCursorPos(int x, int y);

    [DllImport("user32.dll", SetLastError = true)]
    static extern uint SendInput(uint count, Input[] inputs, int size);

    [DllImport("user32.dll", SetLastError = true)]
    static extern bool SetWindowPos(
        IntPtr hwnd,
        IntPtr insertAfter,
        int x,
        int y,
        int width,
        int height,
        uint flags
    );

    [DllImport("user32.dll")]
    internal static extern int GetWindowLong(IntPtr hwnd, int index);

    [DllImport("user32.dll")]
    internal static extern int SetWindowLong(IntPtr hwnd, int index, int value);

    [DllImport("user32.dll")]
    internal static extern uint GetDpiForSystem();

    [StructLayout(LayoutKind.Sequential)]
    internal struct NativePoint
    {
        public int X,
            Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct NativeRect
    {
        public int Left,
            Top,
            Right,
            Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct Input
    {
        public uint Type;
        public InputUnion Data;
    }

    [StructLayout(LayoutKind.Explicit)]
    struct InputUnion
    {
        [FieldOffset(0)]
        public MouseInput Mouse;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct MouseInput
    {
        public int Dx,
            Dy;
        public uint MouseData,
            Flags,
            Time;
        public UIntPtr ExtraInfo;
    }

    internal static double Dpi => GetDpiForSystem() / 96.0;

    internal static Point Cursor()
    {
        GetCursorPos(out var p);
        return new Point(p.X / Dpi, p.Y / Dpi);
    }

    internal static void Style(Window w, bool passive)
    {
        var h = new WindowInteropHelper(w).Handle;
        SetWindowLong(h, -20, GetWindowLong(h, -20) | 0x80 | 0x08000000 | (passive ? 0x20 : 0));
    }

    internal static IntPtr WindowAt(Point point)
    {
        double x = point.X * Dpi,
            y = point.Y * Dpi;
        IntPtr target = IntPtr.Zero;
        EnumWindows(
            (hwnd, _) =>
            {
                if (IsInvisible(hwnd))
                    return true;

                GetWindowThreadProcessId(hwnd, out uint processId);
                if (processId == Environment.ProcessId)
                    return true;

                int extendedStyle = GetWindowLong(hwnd, -20);
                if (IsOverlayWindowStyle(extendedStyle))
                    return true;

                var name = new StringBuilder(128);
                GetClassName(hwnd, name, name.Capacity);
                if (
                    name.ToString()
                    is "Progman"
                        or "WorkerW"
                        or "Windows.UI.Core.CoreWindow"
                        or "Shell_TrayWnd"
                        or "Shell_SecondaryTrayWnd"
                )
                    return true;

                if (
                    GetWindowRect(hwnd, out var rect)
                    && x >= rect.Left
                    && x < rect.Right
                    && y >= rect.Top
                    && y < rect.Bottom
                )
                {
                    target = hwnd;
                    return false;
                }
                return true;
            },
            IntPtr.Zero
        );
        return target;
    }

    internal static bool SimulateClick(Point point)
    {
        if (!GetCursorPos(out var previous))
        {
            Trace.TraceError("Could not read the cursor position before projectile click.");
            return false;
        }

        int x = (int)Math.Round(point.X * Dpi),
            y = (int)Math.Round(point.Y * Dpi);
        if (!SetCursorPos(x, y))
        {
            Trace.TraceError(
                "Could not move the cursor to projectile impact: "
                    + Marshal.GetLastWin32Error()
            );
            return false;
        }

        const uint mouseInput = 0,
            leftDown = 0x0002,
            leftUp = 0x0004;
        var inputs = new[]
        {
            new Input
            {
                Type = mouseInput,
                Data = new InputUnion { Mouse = new MouseInput { Flags = leftDown } },
            },
            new Input
            {
                Type = mouseInput,
                Data = new InputUnion { Mouse = new MouseInput { Flags = leftUp } },
            },
        };
        try
        {
            uint sent = SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<Input>());
            if (sent != inputs.Length)
            {
                int error = Marshal.GetLastWin32Error();
                if (sent == 1)
                {
                    uint released = SendInput(
                        1,
                        new[]
                        {
                            new Input
                            {
                                Type = mouseInput,
                                Data = new InputUnion { Mouse = new MouseInput { Flags = leftUp } },
                            },
                        },
                        Marshal.SizeOf<Input>()
                    );
                    if (released != 1)
                        Trace.TraceError(
                            "Could not release the simulated mouse button: "
                                + Marshal.GetLastWin32Error()
                        );
                }
                Trace.TraceError(
                    "Could not complete projectile click: " + error
                );
                return false;
            }
            return true;
        }
        finally
        {
            if (!SetCursorPos(previous.X, previous.Y))
                Trace.TraceError(
                    "Could not restore the cursor after projectile click: "
                        + Marshal.GetLastWin32Error()
                );
        }
    }

    internal static bool OffsetWindow(IntPtr hwnd, int dx, int dy)
    {
        const uint noSize = 0x0001,
            noZOrder = 0x0004,
            noActivate = 0x0010;
        if (
            !GetWindowRect(hwnd, out var rect)
            || !SetWindowPos(
                hwnd,
                IntPtr.Zero,
                rect.Left + dx,
                rect.Top + dy,
                0,
                0,
                noSize | noZOrder | noActivate
            )
        )
        {
            Trace.TraceError(
                "Could not shake the projectile's target window: "
                    + Marshal.GetLastWin32Error()
            );
            return false;
        }
        return true;
    }

    internal static Display[] Displays() =>
        Forms
            .Screen.AllScreens.Select(s => new Display(
                new Rect(
                    s.WorkingArea.X / Dpi,
                    s.WorkingArea.Y / Dpi,
                    s.WorkingArea.Width / Dpi,
                    s.WorkingArea.Height / Dpi
                ),
                new Rect(
                    s.Bounds.X / Dpi,
                    s.Bounds.Y / Dpi,
                    s.Bounds.Width / Dpi,
                    s.Bounds.Height / Dpi
                )
            ))
            .ToArray();

    internal static Rect[] Screens() => Displays().Select(s => s.WorkingArea).ToArray();

    internal static Rect[] Platforms()
    {
        var displays = Displays();
        var windows = new List<(Rect Bounds, string ClassName)>();
        EnumWindows(
            (hwnd, _) =>
            {
                if (IsInvisible(hwnd))
                    return true;

                var name = new StringBuilder(128);
                GetClassName(hwnd, name, name.Capacity);
                string className = name.ToString();
                bool taskbar =
                    className is "Shell_TrayWnd" or "Shell_SecondaryTrayWnd";
                if (!taskbar)
                {
                    GetWindowThreadProcessId(hwnd, out uint processId);
                    if (
                        processId == Environment.ProcessId
                        || className is "Progman" or "WorkerW" or "Windows.UI.Core.CoreWindow"
                    )
                        return true;
                }

                int extendedStyle = GetWindowLong(hwnd, -20);
                if (IsOverlayWindowStyle(extendedStyle))
                    return true;

                if (!GetWindowRect(hwnd, out var native))
                    return true;
                var rect = new Rect(
                    native.Left / Dpi,
                    native.Top / Dpi,
                    (native.Right - native.Left) / Dpi,
                    (native.Bottom - native.Top) / Dpi
                );
                if (rect.Width <= 0 || rect.Height <= 0)
                    return true;

                windows.Add((rect, className));
                return true;
            },
            IntPtr.Zero
        );

        var fullscreenDisplays = displays
            .Where(display =>
                windows.Any(window =>
                    window.ClassName is not ("Shell_TrayWnd" or "Shell_SecondaryTrayWnd")
                    && IsFullscreenWindow(window.Bounds, display.Bounds)
                )
            )
            .Select(display => display.Bounds)
            .ToArray();
        var platforms = displays
            .Select(display =>
                ScreenFloor(
                    display.WorkingArea,
                    display.Bounds,
                    fullscreenDisplays.Any(bounds => bounds == display.Bounds)
                )
            )
            .ToList();
        var visibleWindows = new List<Rect>();
        foreach (var (rect, className) in windows)
        {
            bool taskbar = className is "Shell_TrayWnd" or "Shell_SecondaryTrayWnd";
            bool taskbarOnFullscreenDisplay =
                taskbar && fullscreenDisplays.Any(bounds => bounds.IntersectsWith(rect));
            if (
                !taskbarOnFullscreenDisplay
                && (taskbar || (rect.Width >= 64 && rect.Height >= 40))
            )
                platforms.AddRange(ExposedPlatformSegments(rect, visibleWindows));
            visibleWindows.Add(rect);
        }
        return platforms.ToArray();
    }

    internal static bool IsFullscreenWindow(Rect window, Rect display)
    {
        const double edgeTolerance = 2;
        return window.Left <= display.Left + edgeTolerance
            && window.Top <= display.Top + edgeTolerance
            && window.Right >= display.Right - edgeTolerance
            && window.Bottom >= display.Bottom - edgeTolerance;
    }

    internal static Rect ScreenFloor(Rect workingArea, Rect display, bool fullscreen) =>
        fullscreen
            ? new Rect(display.Left, display.Bottom, display.Width, 1)
            : new Rect(workingArea.Left, workingArea.Bottom, workingArea.Width, 1);

    static bool IsInvisible(IntPtr hwnd)
    {
        if (!IsWindowVisible(hwnd) || IsIconic(hwnd))
            return true;
        if (DwmGetWindowAttribute(hwnd, 14, out int cloaked, sizeof(int)) == 0 && cloaked != 0)
            return true;

        const int layeredWindow = 0x00080000,
            alphaFlag = 0x00000002;
        if (
            (GetWindowLong(hwnd, -20) & layeredWindow) != 0
            && GetLayeredWindowAttributes(hwnd, out _, out byte alpha, out uint flags)
            && (flags & alphaFlag) != 0
            && alpha == 0
        )
            return true;
        return false;
    }

    internal static bool IsOverlayWindowStyle(int extendedStyle)
    {
        const int toolWindow = 0x00000080,
            layeredWindow = 0x00080000,
            transparentWindow = 0x00000020;
        return (extendedStyle & toolWindow) != 0
            || (extendedStyle & (layeredWindow | transparentWindow))
                == (layeredWindow | transparentWindow);
    }

    internal static Rect[] ExposedPlatformSegments(Rect platform, IReadOnlyList<Rect> windowsAbove)
    {
        var covered = windowsAbove
            .Where(window => platform.Top >= window.Top && platform.Top < window.Bottom)
            .Select(window => (
                Left: Math.Max(platform.Left, window.Left),
                Right: Math.Min(platform.Right, window.Right)
            ))
            .Where(segment => segment.Right > segment.Left)
            .OrderBy(segment => segment.Left)
            .ToArray();

        var exposed = new List<Rect>();
        double cursor = platform.Left;
        foreach (var segment in covered)
        {
            if (segment.Left > cursor)
                exposed.Add(new Rect(cursor, platform.Top, segment.Left - cursor, platform.Height));
            cursor = Math.Max(cursor, segment.Right);
            if (cursor >= platform.Right)
                break;
        }
        if (cursor < platform.Right)
            exposed.Add(new Rect(cursor, platform.Top, platform.Right - cursor, platform.Height));
        return exposed.ToArray();
    }

    internal static Window Window(double w, double h) =>
        new()
        {
            Width = w,
            Height = h,
            WindowStyle = WindowStyle.None,
            AllowsTransparency = true,
            Background = Brushes.Transparent,
            Topmost = true,
            ShowInTaskbar = false,
            ResizeMode = ResizeMode.NoResize,
            ShowActivated = false,
        };
}
