using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace DeltaPet;

internal sealed class Party : IDisposable
{
    const int BumpBlushDurationTicks = 30;
    const double WalkSpeedMultiplier = 1.3;
    const int KrisAct2FirstFrameTicks = 30;
    const int KrisAct2DurationTicks = 120;

    sealed class WindowShake
    {
        internal readonly IntPtr Handle;
        internal int Frame,
            OffsetX,
            OffsetY;

        internal WindowShake(IntPtr handle) => Handle = handle;
    }

    static readonly (int X, int Y)[] WindowShakeOffsets =
    {
        (4, 0),
        (-4, 3),
        (3, -3),
        (-2, 2),
        (1, -1),
        (0, 0),
    };

    readonly bool testing;
    internal readonly Assets Assets;
    internal readonly Audio Audio;
    internal readonly List<Pet> Pets = new();
    internal readonly List<Bolt> Bolts = new();
    readonly Random random = new();
    readonly DispatcherTimer timer;
    readonly DispatcherTimer gravityTimer;
    readonly DispatcherTimer shakeTimer;
    readonly List<WindowShake> windowShakes = new();
    readonly Window overlay;
    readonly Stage stage;
    readonly Forms.NotifyIcon tray;
    Window? chooser;
    Point offset;
    internal Point FireCenter;
    internal bool Rest,
        Hidden,
        Paused;
    internal double Scale = 2;
    int clock;
    Rect[] screens = Native.Screens();
    Rect[] platforms = Native.Platforms();

    // Keep the established settings location so upgrades preserve user preferences.
    readonly string preferences = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "DesktopParty",
        "preferences.json"
    );

    internal Party(Assets a, bool testing = false)
    {
        this.testing = testing;
        Assets = a;
        Audio = new(a);
        var s = screens[0];
        int i = 0;
        foreach (string id in new[] { "kris", "susie", "ralsei" })
            Pets.Add(new(id, new Point(s.Left + s.Width / 2 + (i++ - 1) * 90, s.Bottom - 80)));
        if (!testing)
            Load();
        foreach (var pet in Pets)
            CreateBody(pet);
        overlay = Native.Window(1, 1);
        stage = new Stage { Paint = Draw };
        overlay.Content = stage;
        overlay.SourceInitialized += (_, _) => Native.Style(overlay, true);
        ResizeOverlay();
        overlay.Show();
        tray = new Forms.NotifyIcon
        {
            Icon =
                System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!)
                ?? System.Drawing.SystemIcons.Application,
            Text = "DeltaPet",
            Visible = true,
        };
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Gather friends", null, (_, _) => Gather());
        menu.Items.Add("Show / hide", null, (_, _) => ToggleVisible());
        menu.Items.Add(
            "Pause / resume walking",
            null,
            (_, _) =>
            {
                Paused = !Paused;
                Save();
            }
        );
        menu.Items.Add(
            "Sound effects and campfire on / off",
            null,
            (_, _) =>
            {
                Audio.Muted = !Audio.Muted;
                Audio.Fire(Rest && !Hidden);
                Save();
            }
        );
        foreach (int scale in new[] { 1, 2, 3 })
            menu.Items.Add(
                $"Size ×{scale}",
                null,
                (_, _) =>
                {
                    Scale = scale;
                    if (Rest)
                        Seat();
                    PositionBodies();
                    Save();
                }
            );
        menu.Items.Add("Quit", null, (_, _) => Application.Current.Shutdown());
        tray.ContextMenuStrip = menu;
        tray.DoubleClick += (_, _) => Application.Current.Dispatcher.Invoke(ToggleVisible);
        timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.0 / 30) };
        timer.Tick += (_, _) => Step();
        timer.Start();
        gravityTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.0 / 60) };
        gravityTimer.Tick += (_, _) => GravityStep();
        gravityTimer.Start();
        shakeTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.0 / 60) };
        shakeTimer.Tick += (_, _) => UpdateWindowShakes();
        PositionBodies();
    }

    internal void BeginDrag(Pet pet)
    {
        Audio.PlayOptional("snd_grab");
        if (Rest)
            return;
        pet.Action = -1;
        pet.WalkLeft = 0;
        pet.FallSpeed = 0;
        pet.AirSpeedX = 0;
        pet.WindowClimbTargetX = null;
        pet.WindowClimbTargetY = null;
        pet.WindowClimbBounds = null;
        pet.ClimbingWindow = false;
        pet.ClimbingScreen = false;
        pet.Airborne = false;
        pet.FallSoundPlayed = false;
        pet.AirTick = 0;
        pet.Wait = 90;
    }

    void CreateBody(Pet pet)
    {
        var w = Native.Window(60, 90);
        pet.Body = w;
        w.Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0));
        w.SourceInitialized += (_, _) => Native.Style(w, false);
        w.MouseLeftButtonDown += (_, e) =>
        {
            CloseChooser();
            pet.DragStart = pet.DragCursor = Native.Cursor();
            pet.DragOriginal = pet.Feet;
            pet.DragMoving = false;
            pet.DragPressed = true;
            pet.Held = true;
            stage.InvalidateVisual();
            pet.DragDown = DateTime.UtcNow;
            w.CaptureMouse();
            e.Handled = true;
        };
        w.MouseMove += (_, _) =>
        {
            if (pet.DragPressed)
                pet.DragCursor = Native.Cursor();
        };
        w.MouseLeftButtonUp += (_, e) =>
        {
            if (!pet.DragPressed)
                return;
            pet.DragCursor = Native.Cursor();
            UpdateDrag(pet);
            pet.DragPressed = false;
            pet.Held = false;
            bool moving = pet.DragMoving;
            pet.DragMoving = false;
            if (moving)
            {
                pet.Airborne = true;
                PlayFall(pet);
            }
            w.ReleaseMouseCapture();
            stage.InvalidateVisual();
            if (!moving && (DateTime.UtcNow - pet.DragDown).TotalSeconds < .33)
                Attack(pet);
            Save();
            e.Handled = true;
        };
        w.LostMouseCapture += (_, _) =>
        {
            if (!pet.DragPressed)
                return;
            pet.DragCursor = Native.Cursor();
            UpdateDrag(pet);
            pet.DragPressed = false;
            pet.Held = false;
            bool moving = pet.DragMoving;
            pet.DragMoving = false;
            if (moving)
            {
                pet.Airborne = true;
                PlayFall(pet);
            }
            stage.InvalidateVisual();
        };
        w.MouseRightButtonUp += (_, e) =>
        {
            OpenChooser(pet);
            e.Handled = true;
        };
        w.Show();
    }

    void UpdateDrag(Pet pet)
    {
        if (!pet.DragPressed)
            return;

        var delta = pet.DragCursor - pet.DragStart;
        if (!pet.DragMoving && delta.Length >= 4)
        {
            BeginDrag(pet);
            pet.DragMoving = true;
        }
        if (!pet.DragMoving)
            return;

        if (delta.X != 0)
            pet.FacingRight = delta.X > 0;
        if (Rest)
        {
            var desired = FireCenter + (pet.DragOriginal + delta - pet.Feet);
            FireCenter = desired;
            Seat();
            PositionBodies();
        }
        else
        {
            pet.Feet = Clamp(pet.DragOriginal + delta);
            PositionBody(pet);
        }
        pet.Home = pet.Feet;
        stage.InvalidateVisual();
    }

    internal Point Clamp(Point p)
    {
        var s = screens.FirstOrDefault(r => r.Contains(p));
        if (s.IsEmpty || s.Width == 0)
            s = screens
                .OrderBy(r =>
                    Math.Pow(r.X + r.Width / 2 - p.X, 2) + Math.Pow(r.Y + r.Height / 2 - p.Y, 2)
                )
                .First();
        return new Point(
            Math.Clamp(p.X, s.Left + 15 * Scale, s.Right - 15 * Scale),
            Math.Clamp(p.Y, s.Top + 43 * Scale, s.Bottom)
        );
    }

    void ResizeOverlay()
    {
        screens = Native.Screens();
        double left = screens.Min(s => s.Left),
            top = screens.Min(s => s.Top),
            right = screens.Max(s => s.Right),
            bottom = screens.Max(s => s.Bottom);
        offset = new Point(left, top);
        overlay.Left = left;
        overlay.Top = top;
        overlay.Width = right - left;
        overlay.Height = bottom - top;
    }

    internal void PositionBodies()
    {
        foreach (var p in Pets)
            PositionBody(p);
    }

    void PositionBody(Pet pet)
    {
        double width = (pet.Id == "susie" ? 30 : 24) * Scale;
        double height = (pet.Id == "susie" ? 43 : 41) * Scale;
        double left = pet.Feet.X - width / 2;
        double top = pet.Feet.Y - height;
        if (pet.Body.Width != width)
            pet.Body.Width = width;
        if (pet.Body.Height != height)
            pet.Body.Height = height;
        if (pet.Body.Left != left)
            pet.Body.Left = left;
        if (pet.Body.Top != top)
            pet.Body.Top = top;

        bool shouldShow = pet.Enabled && !Hidden;
        if (pet.Body.IsVisible != shouldShow)
        {
            if (shouldShow)
                pet.Body.Show();
            else
                pet.Body.Hide();
        }
    }

    internal void Show()
    {
        Hidden = false;
        overlay.Show();
        PositionBodies();
        Audio.Fire(Rest);
    }

    void ToggleVisible()
    {
        Hidden = !Hidden;
        if (Hidden)
        {
            CloseChooser();
            overlay.Hide();
            foreach (var p in Pets)
                p.Body.Hide();
            Audio.Fire(false);
        }
        else
            Show();
    }

    void Gather()
    {
        Show();
        var cursor = Clamp(Native.Cursor());
        if (Rest)
        {
            FireCenter = cursor;
            Seat();
        }
        else
        {
            int i = 0;
            foreach (var p in Pets)
            {
                p.Feet = p.Home = Clamp(cursor + new Vector((i++ - 1) * 45 * Scale, 0));
                p.Action = -1;
                p.FallSpeed = 0;
                p.AirSpeedX = 0;
                p.WindowClimbTargetX = null;
                p.WindowClimbTargetY = null;
                p.WindowClimbBounds = null;
                p.ClimbingWindow = false;
                p.ClimbingScreen = false;
                p.Airborne = true;
            }
        }
        PositionBodies();
        Save();
    }

    internal void Attack(Pet p)
    {
        if (p.ClimbingWindow || p.ClimbingScreen)
        {
            WallJump(p, Scale);
            return;
        }
        if (p.BumpBlushTicks > 0)
            return;
        if (Rest)
        {
            Audio.Play("move");
            return;
        }
        if (p.Action >= 0)
            return;
        p.KrisAct2 = p.Id == "kris" && random.Next(10) < 4;
        p.Action = 0;
        UpdateActionFacing(p, Native.Cursor());
        p.WalkLeft = 0;
        Audio.Play(
            p.Id == "susie" ? "charge"
            : p.Id == "ralsei" ? "voice"
            : "select"
        );
    }

    internal static bool FacesRight(Point character, Point target) => target.X >= character.X;

    internal static void UpdateActionFacing(Pet pet, Point target)
    {
        if (pet.Action >= 0)
            pet.FacingRight = FacesRight(pet.Feet, target);
    }

    internal void Step()
    {
        clock++;
        if (clock % 6 == 0 || Pets.Any(p => p.ClimbingWindow))
            platforms = Native.Platforms();
        if (clock % 90 == 0)
        {
            ResizeOverlay();
            if (Rest)
                Seat();
            else
                foreach (var p in Pets.Where(p => !p.Held))
                    p.Feet = Clamp(p.Feet);
        }
        if (Hidden || chooser != null)
            return;
        foreach (var pet in Pets.Where(p => p.BumpBlushTicks > 0))
            pet.BumpBlushTicks--;
        foreach (var pet in Pets.Where(p => p.DragPressed))
            UpdateDrag(pet);
        foreach (var p in Pets.Where(p => p.Enabled && !p.Held))
        {
            p.Tick++;
            if (p.FallSpeed != 0 || p.AirSpeedX != 0)
                p.AirTick = p.AirTick == int.MaxValue ? 0 : p.AirTick + 1;
            if (p.BumpBlushTicks > 0)
                continue;
            if (p.Action >= 0)
            {
                UpdateActionFacing(p, Native.Cursor());
                p.Action++;
                int t = p.Action;
                if (p.Id == "kris")
                {
                    if (p.KrisAct2)
                    {
                        if (t >= KrisAct2DurationTicks)
                        {
                            p.Action = -1;
                            p.KrisAct2 = false;
                        }
                    }
                    else
                    {
                        if (t == 3)
                            Audio.Play("sword");
                        if (t >= 20)
                            p.Action = -1;
                    }
                }
                else if (p.Id == "susie")
                {
                    if (t < 45)
                        p.Side = Native.Cursor().X >= p.Feet.X ? 1 : -1;
                    if (t == 45)
                    {
                        Bolts.Add(
                            new Bolt(
                                p.Feet + new Vector(3 * p.Side * Scale, -29 * Scale),
                                Native.Cursor(),
                                Scale,
                                p.Side
                            )
                        );
                        Audio.Play("swing");
                    }
                    if (t >= 63)
                        p.Action = -1;
                }
                else
                {
                    if (new[] { 2, 4, 6, 10, 12, 14 }.Contains(t))
                        Audio.Play("voice");
                    if (t == 28)
                        Audio.Play("cast");
                    if (t == 44)
                        Audio.Play("heal");
                    if (t >= 65)
                        p.Action = -1;
                }
            }
            else if (!Rest && !Paused && !p.Airborne)
            {
                if (p.Wait-- > 0)
                    continue;
                if (p.WalkLeft <= 0)
                {
                    p.FacingRight = random.Next(2) != 0;
                    p.WalkLeft = random.Next(36, 112) * Scale;
                }
                var d = p.FacingRight ? new Vector(1, 0) : new Vector(-1, 0);
                var next = Clamp(p.Feet + d * .83 * WalkSpeedMultiplier * Scale);
                if (p.FallSpeed >= 0)
                {
                    double walkLanding = LandingY(p, p.Feet, next, platforms, Scale);
                    if (double.IsFinite(walkLanding))
                    {
                        next.Y = walkLanding;
                        p.FallSpeed = 0;
                    }
                }
                if (
                    Math.Abs(next.X - p.Home.X) > 200 * Scale
                    || Math.Abs(next.Y - p.Home.Y) > 85 * Scale
                    || BlockedByPet(p, next, Pets, Scale, random)
                )
                    p.WalkLeft = 0;
                else
                {
                    bool climbed = TryStartWindowClimb(p, p.Feet, next, platforms, Scale);
                    if (!climbed)
                        climbed = TryStartScreenClimb(p, p.Feet, next, d.X, screens, Scale);
                    if (climbed)
                        p.WalkLeft = 0;
                    else
                    {
                        StartEdgeJump(p, next, d.X, platforms, Scale);
                        p.Feet = next;
                        p.WalkLeft -= .83 * Scale;
                    }
                }
                if (p.WalkLeft <= 0)
                {
                    p.Wait = random.Next(42, 142);
                }
            }
        }
        foreach (var b in Bolts)
        {
            b.Age++;
            if (b.Age == b.Arrival)
            {
                Audio.Play("hit");
                var impact = b.Path[^1].P;
                var target = Native.WindowAt(impact);
                if (target != IntPtr.Zero)
                {
                    StartWindowShake(target);
                    Native.SimulateClick(impact);
                }
            }
        }
        Bolts.RemoveAll(b => b.Finished);
        PositionBodies();
        stage.InvalidateVisual();
    }

    void StartWindowShake(IntPtr handle)
    {
        var shake = windowShakes.FirstOrDefault(s => s.Handle == handle);
        if (shake == null)
        {
            shake = new WindowShake(handle);
            windowShakes.Add(shake);
        }
        shake.Frame = 0;
        if (!shakeTimer.IsEnabled)
            shakeTimer.Start();
    }

    void UpdateWindowShakes()
    {
        for (int i = windowShakes.Count - 1; i >= 0; i--)
        {
            var shake = windowShakes[i];
            var next = WindowShakeOffsets[shake.Frame++];
            if (
                !Native.OffsetWindow(
                    shake.Handle,
                    next.X - shake.OffsetX,
                    next.Y - shake.OffsetY
                )
            )
            {
                if (shake.OffsetX != 0 || shake.OffsetY != 0)
                    Native.OffsetWindow(shake.Handle, -shake.OffsetX, -shake.OffsetY);
                windowShakes.RemoveAt(i);
                continue;
            }

            shake.OffsetX = next.X;
            shake.OffsetY = next.Y;
            if (shake.Frame == WindowShakeOffsets.Length)
                windowShakes.RemoveAt(i);
        }
        if (windowShakes.Count == 0)
            shakeTimer.Stop();
    }

    void GravityStep()
    {
        if (Hidden || chooser != null || Rest)
            return;

        bool moved = false;
        foreach (var pet in Pets)
        {
            if (!pet.Enabled || pet.Held)
                continue;
            Point previousPosition = pet.Feet;
            double previousFallSpeed = pet.FallSpeed;
            bool wasClimbing = pet.ClimbingWindow;
            var next = new Point(
                pet.Feet.X + pet.AirSpeedX,
                pet.Feet.Y + pet.FallSpeed + .1375 * Scale
            );
            if (
                !pet.ClimbingWindow
                && !pet.ClimbingScreen
                && !TryStartWindowClimb(pet, pet.Feet, next, platforms, Scale)
            )
                TryStartScreenClimb(
                    pet,
                    pet.Feet,
                    next,
                    Math.Sign(pet.AirSpeedX),
                    screens,
                    Scale
                );
            ApplyGravity(pet, platforms, Scale);
            if (previousFallSpeed < 0 && pet.FallSpeed > 0)
                pet.AirTick = 0;
            if (
                !wasClimbing
                && !pet.ClimbingWindow
                && (
                    (previousFallSpeed >= 0 && pet.FallSpeed > 0)
                    || (previousFallSpeed < 0 && pet.FallSpeed >= 0)
                )
            )
                PlayFall(pet);
            moved |= pet.Feet != previousPosition;
        }
        if (moved)
        {
            PositionBodies();
            stage.InvalidateVisual();
        }
    }

    void PlayFall(Pet pet)
    {
        if (pet.FallSoundPlayed)
            return;
        Audio.PlayOptional("snd_fall");
        pet.FallSoundPlayed = true;
    }

    internal static void ApplyGravity(Pet pet, IReadOnlyList<Rect> platforms, double scale)
    {
        if (
            pet.ClimbingWindow
            && pet.WindowClimbBounds is Rect climbingBounds
            && !platforms.Contains(climbingBounds)
        )
        {
            pet.ClimbingWindow = false;
            pet.WindowClimbBounds = null;
            pet.WindowClimbTargetX = null;
            pet.WindowClimbTargetY = null;
            pet.FallSpeed = 0;
            pet.AirSpeedX = 0;
            pet.Airborne = true;
        }

        if (pet.ClimbingWindow || pet.ClimbingScreen)
        {
            double climbNextX = pet.Feet.X,
                climbNextY = pet.Feet.Y,
                targetY = pet.WindowClimbTargetY ?? pet.Feet.Y;
            if (pet.Feet.Y > targetY)
            {
                pet.FallSpeed = -scale;
                climbNextY = Math.Max(targetY, pet.Feet.Y - scale);
            }
            else if (pet.ClimbingScreen)
            {
                WallJump(pet, scale);
            }
            else if (pet.ClimbingWindow && pet.WindowClimbTargetX is double climbLandingX)
            {
                double direction = Math.Sign(climbLandingX - pet.Feet.X);
                pet.ClimbingWindow = false;
                pet.WindowClimbBounds = null;
                pet.WindowClimbTargetY = null;
                pet.FallSpeed = -3.2 * scale;
                pet.AirSpeedX = direction * 1.35 * scale;
                pet.Airborne = true;
                pet.FallSoundPlayed = false;
                pet.AirTick = 0;
            }
            pet.Feet = new Point(climbNextX, climbNextY);
            return;
        }

        double halfWidth = (pet.Id == "susie" ? 15 : 12) * scale;
        foreach (var platform in platforms)
            if (
                platform.Width > 0
                && pet.FallSpeed >= 0
                && pet.AirSpeedX == 0
                && Math.Abs(pet.Feet.Y - platform.Top) < .5
                && pet.Feet.X + halfWidth > platform.Left
                && pet.Feet.X - halfWidth < platform.Right
            )
            {
                pet.FallSpeed = 0;
                pet.WindowClimbTargetX = null;
                pet.WindowClimbTargetY = null;
                pet.WindowClimbBounds = null;
                pet.ClimbingWindow = false;
                pet.ClimbingScreen = false;
                pet.Airborne = false;
                pet.FallSoundPlayed = false;
                pet.AirTick = 0;
                return;
            }

        double previousY = pet.Feet.Y;
        pet.Airborne = true;
        pet.FallSpeed = Math.Min(pet.FallSpeed + .1375 * scale, 8 * scale);
        double nextY = previousY + pet.FallSpeed;
        double nextX = pet.Feet.X + pet.AirSpeedX;
        if (pet.WindowClimbTargetX is double targetX)
        {
            bool reachedTarget = pet.AirSpeedX > 0
                ? nextX >= targetX
                : nextX <= targetX;
            if (reachedTarget)
            {
                nextX = targetX;
                pet.AirSpeedX = 0;
                pet.WindowClimbTargetX = null;
            }
        }
        var next = new Point(nextX, nextY);
        double landingY = LandingY(
            pet,
            pet.Feet,
            next,
            platforms,
            scale
        );
        if (double.IsFinite(landingY))
        {
            pet.Feet = new Point(next.X, landingY);
            pet.Home.Y = landingY;
            pet.FallSpeed = 0;
            pet.AirSpeedX = 0;
            pet.WindowClimbTargetX = null;
            pet.WindowClimbTargetY = null;
            pet.WindowClimbBounds = null;
            pet.ClimbingWindow = false;
            pet.Airborne = false;
            pet.FallSoundPlayed = false;
            pet.AirTick = 0;
        }
        else
            pet.Feet = next;
    }

    internal static bool BlockedByPet(
        Pet pet,
        Point next,
        IReadOnlyList<Pet> pets,
        double scale,
        Random random
    )
    {
        foreach (var other in pets)
        {
            if (other == pet || !other.Enabled)
                continue;

            double distanceX = Math.Abs(other.Feet.X - pet.Feet.X),
                distanceY = Math.Abs(other.Feet.Y - pet.Feet.Y);
            if (
                pet.CollisionPartner == other
                && (distanceX >= 40 * scale || distanceY >= 30 * scale)
            )
                ClearCollision(pet);

            if (
                Math.Abs(other.Feet.X - next.X) < 23 * scale
                && Math.Abs(other.Feet.Y - next.Y) < 16 * scale
                && Math.Abs(other.Feet.X - next.X) < distanceX
                && !PassEachOther(pet, other, random)
            )
            {
                StartBumpBlush(pet, other);
                return true;
            }
        }
        return false;
    }

    static void StartBumpBlush(Pet pet, Pet other)
    {
        Pet? ralsei =
            pet.Id == "ralsei" && other.Id == "kris" ? pet
            : other.Id == "ralsei" && pet.Id == "kris" ? other
            : null;
        if (
            ralsei == null
            || ralsei.Held
            || ralsei.ClimbingWindow
            || ralsei.ClimbingScreen
        )
            return;

        ralsei.Action = -1;
        ralsei.WalkLeft = 0;
        ralsei.Wait = 0;
        ralsei.BumpBlushTicks = BumpBlushDurationTicks;
    }

    internal static bool PassEachOther(Pet pet, Pet other, Random random)
    {
        if (pet.CollisionPartner == other && other.CollisionPartner == pet)
            return pet.PassCollision;

        ClearCollision(pet);
        ClearCollision(other);
        bool pass = random.Next(2) == 0;
        pet.CollisionPartner = other;
        other.CollisionPartner = pet;
        pet.PassCollision = other.PassCollision = pass;
        return pass;
    }

    static void ClearCollision(Pet pet)
    {
        var partner = pet.CollisionPartner;
        pet.CollisionPartner = null;
        if (partner?.CollisionPartner == pet)
            partner.CollisionPartner = null;
    }

    internal static bool StartEdgeJump(
        Pet pet,
        Point next,
        double direction,
        IReadOnlyList<Rect> platforms,
        double scale
    )
    {
        if (pet.Airborne || pet.FallSpeed != 0)
            return false;
        double halfWidth = (pet.Id == "susie" ? 15 : 12) * scale,
            margin = 8 * scale;
        foreach (var platform in platforms)
            if (
                platform.Height > 1
                && Math.Abs(pet.Feet.Y - platform.Top) < .5
                && pet.Feet.X + halfWidth > platform.Left
                && pet.Feet.X - halfWidth < platform.Right
                && (
                    direction < 0
                        ? next.X - halfWidth <= platform.Left + margin
                        : next.X + halfWidth >= platform.Right - margin
                )
            )
            {
                pet.AirTick = 0;
                pet.Airborne = true;
                pet.FallSpeed = -3.2 * scale;
                pet.AirSpeedX = direction * 1.35 * scale;
                pet.WalkLeft = 0;
                return true;
            }
        return false;
    }

    internal static bool WallJump(Pet pet, double scale)
    {
        if (!pet.ClimbingWindow && !pet.ClimbingScreen)
            return false;

        pet.Action = -1;
        pet.ClimbingWindow = false;
        pet.ClimbingScreen = false;
        pet.WindowClimbBounds = null;
        pet.WindowClimbTargetX = null;
        pet.WindowClimbTargetY = null;
        pet.FacingRight = !pet.FacingRight;
        pet.FallSpeed = -3.2 * scale;
        pet.AirSpeedX = (pet.FacingRight ? 1 : -1) * 1.35 * scale;
        pet.Airborne = true;
        pet.FallSoundPlayed = false;
        pet.AirTick = 0;
        pet.WalkLeft = 0;
        return true;
    }

    internal static bool TryStartWindowClimb(
        Pet pet,
        Point from,
        Point to,
        IReadOnlyList<Rect> windows,
        double scale
    )
    {
        if (pet.ClimbingWindow || pet.ClimbingScreen || pet.WindowClimbTargetX.HasValue)
            return false;
        double halfWidth = (pet.Id == "susie" ? 15 : 12) * scale,
            height = (pet.Id == "susie" ? 43 : 38) * scale;
        foreach (var window in windows)
        {
            if (window.Width < 64 || window.Height < 40)
                continue;

            double direction;
            if (
                to.X > from.X
                && from.X + halfWidth <= window.Left
                && to.X + halfWidth >= window.Left
            )
                direction = 1;
            else if (
                to.X < from.X
                && from.X - halfWidth >= window.Right
                && to.X - halfWidth <= window.Right
            )
                direction = -1;
            else
                continue;

            if (pet.Feet.Y <= window.Top + .5 || pet.Feet.Y - height >= window.Bottom)
                continue;

            double targetX = direction > 0
                ? window.Left + halfWidth
                : window.Right - halfWidth;

            pet.FallSpeed = 0;
            pet.AirSpeedX = 0;
            pet.WindowClimbTargetX = targetX;
            pet.WindowClimbTargetY = window.Top + 18 * scale;
            pet.WindowClimbBounds = window;
            pet.Feet = new Point(
                direction > 0 ? window.Left - halfWidth : window.Right + halfWidth,
                pet.Feet.Y
            );
            pet.Airborne = true;
            pet.ClimbingWindow = true;
            pet.ClimbingScreen = false;
            pet.Action = -1;
            pet.FallSoundPlayed = false;
            pet.AirTick = 0;
            pet.WalkLeft = 0;
            pet.FacingRight = direction > 0;
            return true;
        }
        return false;
    }

    internal static bool TryStartScreenClimb(
        Pet pet,
        Point from,
        Point to,
        double movementDirection,
        IReadOnlyList<Rect> screens,
        double scale
    )
    {
        var screen = screens.FirstOrDefault(s => s.Contains(from));
        if (screen.IsEmpty || screen.Width == 0)
            screen = screens
                .OrderBy(s =>
                    Math.Pow(s.Left + s.Width / 2 - from.X, 2)
                    + Math.Pow(s.Top + s.Height / 2 - from.Y, 2)
                )
                .FirstOrDefault();
        if (screen.Width == 0)
            return false;

        double boundary = 15 * scale,
            left = screen.Left + boundary,
            right = screen.Right - boundary;
        double direction;
        if (movementDirection < 0 && (from.X <= left || to.X <= left))
            direction = 1;
        else if (movementDirection > 0 && (from.X >= right || to.X >= right))
            direction = -1;
        else
            return false;

        pet.Feet = new Point(Math.Clamp(to.X, left, right), from.Y);
        pet.FallSpeed = 0;
        pet.AirSpeedX = 0;
        pet.WindowClimbTargetX = null;
        pet.WindowClimbTargetY = null;
        pet.WindowClimbBounds = null;
        pet.ClimbingWindow = false;
        pet.ClimbingScreen = true;
        pet.Action = -1;
        pet.WindowClimbTargetY = screen.Top + 43 * scale;
        pet.Airborne = true;
        pet.FallSoundPlayed = false;
        pet.AirTick = 0;
        pet.WalkLeft = 0;
        pet.FacingRight = direction < 0;
        return true;
    }

    static double LandingY(
        Pet pet,
        Point from,
        Point to,
        IReadOnlyList<Rect> platforms,
        double scale
    )
    {
        double halfWidth = (pet.Id == "susie" ? 15 : 12) * scale;
        double landingY = double.PositiveInfinity;
        foreach (var platform in platforms)
            if (
                platform.Width > 0
                && to.X + halfWidth > platform.Left
                && to.X - halfWidth < platform.Right
                && from.Y <= platform.Top
                && to.Y >= platform.Top
                && platform.Top < landingY
            )
                landingY = platform.Top;
        return landingY;
    }

    internal void Draw(DrawingContext dc)
    {
        if (Rest)
            DrawFire(dc);
        foreach (var p in Pets.Where(p => p.Enabled).OrderBy(p => p.Feet.Y))
            DrawPet(dc, p, Bolt.Local(p.Feet, offset));
        foreach (var b in Bolts)
            b.Draw(dc, Assets, offset);
    }

    internal void DrawPet(DrawingContext dc, Pet p, Point feet)
    {
        string key = p.Id + "/neutral";
        int f = p.WalkLeft > 0 ? p.Tick / 5 % 4 : 0;
        int t = p.Action;
        bool actionAnimation = false;
        if (p.WalkLeft > 0)
            key = p.Id + "/walk";
        if (p.Held)
        {
            key = p.Id + "/grabbed";
            f = 0;
        }
        else if (p.BumpBlushTicks > 0)
        {
            key = "ralsei/blush";
            f = 0;
        }
        else if (p.ClimbingWindow || p.ClimbingScreen)
        {
            key = p.Id + "/climb";
            f = MotionFrame(p.AirTick, Assets.Frames(key).Length);
        }
        else if (p.FallSpeed < 0 || (p.FallSpeed == 0 && p.AirSpeedX != 0))
        {
            key = p.Id + "/jump";
            f = MotionFrame(p.AirTick, Assets.Frames(key).Length);
        }
        else if (p.FallSpeed > 0)
        {
            key = p.Id + "/fall";
            f = MotionFrame(p.AirTick, Assets.Frames(key).Length);
        }
        else if (Rest)
        {
            key = p.Id + "/sit";
            f = 0;
            if (p.Id == "susie")
            {
                double time = clock / 30.0;
                var phase = (time + 1.64) % 4.35;
                f = phase < .83 ? 0 : phase < 1.48 ? 1 : phase < 2.41 ? 2 : phase < 3.16 ? 1 : 0;
                if ((time + 7) % 12.8 < 1.14)
                    key = "susie/glance";
            }
        }
        else if (t >= 0)
        {
            actionAnimation = true;
            if (p.Id == "kris")
            {
                if (p.KrisAct2)
                {
                    key = "kris/act2";
                    f = t < KrisAct2FirstFrameTicks ? 0 : 1;
                }
                else
                {
                    key = t < 3 ? "kris/ready" : "kris/swing";
                    f = t < 3 ? 0 : Math.Min(6, (t - 3) / 2);
                }
            }
            else if (p.Id == "susie")
            {
                key = t < 35 || t >= 63 ? "susie/ready" : "susie/cast";
                f =
                    t < 35 ? t / 5 % 4
                    : t >= 63 ? 0
                    : (t - 35) / 2;
            }
            else
            {
                key =
                    t < 28 ? "ralsei/blush"
                    : t < 36 ? "ralsei/ready"
                    : "ralsei/cast";
                f =
                    t < 28 ? 0
                    : t < 36 ? (t - 28) / 2
                    : Math.Min(10, (t - 36) / 2);
            }
        }
        bool flip = ShouldFlipSprite(p, key, actionAnimation, Rest);
        Assets.Draw(dc, key, f, feet, Scale, flip);
        if (p.Id == "susie" && t >= 0 && t < 35)
            for (int i = 0; i < 6; i++)
            {
                int age = (t + 3 * i) % 18;
                if (t + 1 < 3 * i)
                    continue;
                double angle = i * 2.4 + age * .035,
                    r = (18 - age) * 1.12 * Scale;
                Assets.Draw(
                    dc,
                    "star",
                    age / 3,
                    feet
                        + new Vector(
                            19 * p.Side * Scale + Math.Cos(angle) * r,
                            -46 * Scale + Math.Sin(angle) * r
                        ),
                    Scale,
                    false,
                    .85
                );
            }
        if (p.Id == "ralsei" && t >= 44 && t < 64)
            for (int i = 0; i < 10; i++)
            {
                int age = t - 44 - i / 2;
                if (age < 0 || age > 15)
                    continue;
                double x = (i % 2 == 0 ? 1 : -1) * (4 + i * 7 % 13 + age * .55),
                    y = -(2 + i * 13 % 29 + age * (3.5 + i % 3 * .4) - .1 * age * age);
                Assets.Draw(
                    dc,
                    "sparkle",
                    age / 4,
                    feet + new Vector(x * Scale, y * Scale),
                    Scale * .6,
                    false,
                    Math.Min(1, (16 - age) / 9.0),
                    i * 2.4 - Math.Max(0, age - 5) * .175
                );
            }
    }

    internal static int MotionFrame(int ticks, int frameCount) =>
        (ticks / 5) % frameCount;

    internal static bool ShouldFlipSprite(
        Pet pet,
        string key,
        bool actionAnimation,
        bool resting
    )
    {
        if (key == "kris/act2")
            return false;

        if (
            resting
            && pet.Id == "susie"
            && key is "susie/sit" or "susie/glance"
        )
            return true;

        bool jumpAnimation = key == pet.Id + "/jump",
            fallAnimation = key == pet.Id + "/fall";
        return jumpAnimation || fallAnimation
            ? !pet.FacingRight
            : !pet.FacingRight
                && (key == pet.Id + "/walk" || key == pet.Id + "/climb" || actionAnimation);
    }

    internal void ToggleRest()
    {
        Rest = !Rest;
        Bolts.Clear();
        foreach (var p in Pets)
        {
            p.Action = -1;
            p.FallSpeed = 0;
            p.AirSpeedX = 0;
            p.WindowClimbTargetX = null;
            p.WindowClimbTargetY = null;
            p.WindowClimbBounds = null;
            p.ClimbingWindow = false;
            p.ClimbingScreen = false;
            p.Airborne = !Rest;
        }
        if (Rest)
        {
            FireCenter = Clamp(Pets.First(p => p.Enabled).Feet + new Vector(0, 10 * Scale));
            foreach (var p in Pets)
                p.Before = p.Feet;
            Seat();
        }
        else
            foreach (var p in Pets)
                p.Feet = Clamp(p.Before);
        PositionBodies();
        Audio.Fire(Rest && !Hidden);
        Save();
        stage.InvalidateVisual();
    }

    internal void Seat()
    {
        var enabled = Pets.Where(p => p.Enabled)
            .OrderBy(p =>
                p.Id == "kris" ? 0
                : p.Id == "ralsei" ? 1
                : 2
            )
            .ToArray();
        for (int i = 0; i < enabled.Length; i++)
        {
            double x =
                enabled.Length == 1 ? 0
                : enabled.Length == 2 ? (i == 0 ? -33 : 33)
                : i == 0 ? -33
                : i == 1 ? 0
                : 33;
            enabled[i].Feet = FireCenter + new Vector(x * Scale, x == 0 ? -25 * Scale : -8 * Scale);
        }
        // Translate the complete scene once; never clamp individual seated pets.
        var bounds = CampBounds();
        var screen = screens.FirstOrDefault(s => s.Contains(FireCenter));
        if (screen.Width == 0)
            screen = screens
                .OrderBy(s =>
                    (
                        new Point(s.Left + s.Width / 2, s.Top + s.Height / 2) - FireCenter
                    ).LengthSquared
                )
                .First();
        double dx =
            bounds.Width > screen.Width
                ? screen.Left + (screen.Width - bounds.Width) / 2 - bounds.Left
                : Math.Clamp(bounds.Left, screen.Left, screen.Right - bounds.Width) - bounds.Left;
        double dy =
            bounds.Height > screen.Height
                ? screen.Top + (screen.Height - bounds.Height) / 2 - bounds.Top
                : Math.Clamp(bounds.Top, screen.Top, screen.Bottom - bounds.Height) - bounds.Top;
        var shift = new Vector(dx, dy);
        FireCenter += shift;
        foreach (var pet in enabled)
            pet.Feet += shift;
    }

    internal Rect CampBounds()
    {
        var bounds = new Rect(
            FireCenter.X - 55 * Scale,
            FireCenter.Y - 50 * Scale,
            110 * Scale,
            76 * Scale
        );
        foreach (var pet in Pets.Where(p => p.Enabled))
        {
            double halfWidth = (pet.Id == "susie" ? 15 : 12),
                height = pet.Id == "susie" ? 43 : 41;
            foreach (var key in new[] { pet.Id + "/sit", pet.Id + "/glance" })
                if (Assets.Sprites.TryGetValue(key, out var frames))
                    foreach (var frame in frames)
                    {
                        halfWidth = Math.Max(
                            halfWidth,
                            Math.Max(frame.X, frame.Image.PixelWidth - frame.X)
                        );
                        height = Math.Max(height, frame.Y);
                    }
            bounds.Union(
                new Rect(
                    pet.Feet.X - halfWidth * Scale,
                    pet.Feet.Y - height * Scale,
                    halfWidth * 2 * Scale,
                    (height + 2) * Scale
                )
            );
        }
        return bounds;
    }

    internal void DrawFire(DrawingContext dc)
    {
        var c = Bolt.Local(FireCenter, offset);
        dc.PushTransform(new TranslateTransform(c.X, c.Y));
        dc.PushTransform(new ScaleTransform(Scale, Scale));
        double t = clock / 3;
        double heat = .90 + .08 * Math.Sin(t * 1.8) + .06 * Math.Sin(t * .71);
        static Color Ink(int rgb, double alpha = 1) =>
            Color.FromArgb(
                (byte)Math.Clamp(alpha * 255, 0, 255),
                (byte)(rgb >> 16),
                (byte)(rgb >> 8),
                (byte)rgb
            );
        void Box(int x, int y, int w, int h, int rgb, double alpha = 1) =>
            dc.DrawRectangle(new SolidColorBrush(Ink(rgb, alpha)), null, new Rect(x, -y - h, w, h));
        void Glow(double y, double radius, double alpha, double squash = 1)
        {
            var brush = new RadialGradientBrush();
            brush.GradientStops.Add(new GradientStop(Ink(0xff941f, alpha * heat), 0));
            brush.GradientStops.Add(new GradientStop(Ink(0xff400a, alpha * heat * .38), .5));
            brush.GradientStops.Add(new GradientStop(Ink(0xff3b0a, 0), 1));
            dc.DrawEllipse(brush, null, new Point(0, -y), radius, radius * squash);
        }
        foreach (var pet in Pets.Where(p => p.Enabled))
        {
            int x = (int)((pet.Feet.X - FireCenter.X) / Scale);
            int y = (int)((FireCenter.Y - pet.Feet.Y) / Scale);
            Box(x - 12, y - 1, 24, 3, 0x1c1024, .25);
            Box(x - 9, y - 2, 18, 1, 0x1c1024, .16);
        }
        Box(-15, -3, 30, 5, 0x211329, .34);
        Box(-11, -4, 22, 1, 0x211329, .22);
        Glow(9, 55, .17, .46);
        Glow(0, 46, .35, .42);
        Glow(10, 32, .38);
        void Stone(int x, int y, int width)
        {
            Box(x, y, width, 3, 0x27192c);
            Box(x + 1, y + 3, width - 2, 1, 0x27192c);
            Box(x + 1, y + 1, width - 2, 2, 0x685060);
            Box(x + 1, y + 2, width - 3, 1, 0xab7462);
            Box(x + 2, y + 3, width - 4, 1, 0xf29553);
        }
        static int Round(double value) => (int)Math.Round(value, MidpointRounding.AwayFromZero);
        foreach (int x in new[] { -12, -6, 0, 6 })
            Stone(x, 3, 6);
        for (int x = -10; x <= 10; x++)
        {
            int y = 2 + Round(x * .19);
            Box(x, y - 2, 1, 6, 0x361727);
            Box(x, y, 1, 3, 0x934328);
            Box(x, y + 2, 1, 1, 0xff8940);
            Box(x, 2 - y, 1, 5, 0x381623);
            Box(x, 3 - y, 1, 3, 0x713120);
            Box(x, 5 - y, 1, 1, 0xce5a25);
        }
        void Tongue(int x, int height, double width, double phase, int ink)
        {
            for (int row = 0; row < height; row++)
            {
                double u = (double)row / height;
                double drift =
                    (1.8 * Math.Sin(phase + u * 5 - t * .84) + 1.2 * Math.Sin(phase + t * .43)) * u;
                int radius = Round(
                    width * Math.Pow(1 - u, .83) * (.8 + .2 * Math.Sin(u * 7 + phase + t))
                );
                Box(x + Round(drift) - radius, 3 + row, 2 * radius + 1, 1, ink);
            }
        }
        int height = (int)(17 * heat + 2 * Math.Sin(t * .88));
        Tongue(-5, 10 + (int)(3 * Math.Sin(t)), 4, 0, 0xe53d20);
        Tongue(5, 12 + (int)(3 * Math.Cos(t * .65)), 4, 1, 0xf24718);
        Tongue(0, height + 2, 7, 1.7, 0xff5716);
        Tongue(-4, 10 + (int)(2 * Math.Sin(t)), 3, .3, 0xff9e16);
        Tongue(4, 9 + (int)(2 * Math.Cos(t)), 3, 1, 0xffac24);
        Tongue(0, height, 6, 1.7, 0xffa419);
        Tongue(-1, (int)(10 * heat), 5, 1.2, 0xffec55);
        Tongue(2, 6 + (int)(2 * Math.Sin(t)), 3, .4, 0xffec55);
        Tongue(0, (int)(6 * heat), 3, 2, 0xfffed1);
        foreach (
            var (x, y, width) in new[]
            {
                (-16, 0, 6),
                (-12, -3, 7),
                (-6, -5, 6),
                (0, -5, 7),
                (7, -3, 6),
                (11, 0, 5),
            }
        )
            Stone(x, y, width);
        for (int i = 0; i < 5; i++)
        {
            double duration = 19 + i * 7 % 17;
            double progress = (t + i * 7) % duration / duration;
            double y = 10 + progress * (19 + i * 13 % 17);
            double x =
                5 * Math.Sin(i * 13) + Math.Sin(t * .32 + i) * 3 + progress * (i % 2 == 0 ? 8 : -8);
            Box(
                (int)x,
                (int)y,
                1,
                i % 3 == 0 ? 2 : 1,
                i % 2 == 0 ? 0xffde63 : 0xff8430,
                Math.Sin(Math.PI * progress) * .95
            );
        }
        dc.Pop();
        dc.Pop();
    }

    void OpenChooser(Pet pet)
    {
        CloseChooser();
        Audio.Play("open");
        var panel = new StackPanel { Background = Brushes.Black };
        var border = new Border
        {
            BorderBrush = Brushes.White,
            BorderThickness = new Thickness(3),
            Child = panel,
        };
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        panel.Children.Add(row);
        foreach (var p in Pets)
        {
            var col = new StackPanel { Width = 96 };
            var button = new Button
            {
                Background = Brushes.Black,
                BorderThickness = new Thickness(0),
                ToolTip = p.Id,
                Padding = new Thickness(5),
            };
            var art = new Stage
            {
                Width = 78,
                Height = 90,
                Paint = dc =>
                {
                    Assets.Draw(dc, p.Id + "/face", 0, new Point(39, 66), 2);
                    Assets.Draw(dc, p.Id + "/name", 0, new Point(39, 84), 1);
                },
            };
            button.Content = art;
            button.Click += (_, _) =>
            {
                foreach (var other in Pets)
                    other.Enabled = other == p;
                Audio.Play("select");
                if (Rest)
                    Seat();
                PositionBodies();
                Save();
                CloseChooser();
            };
            col.Children.Add(button);
            var check = new CheckBox
            {
                IsChecked = p.Enabled,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 2, 0, 10),
                ToolTip = "Show " + p.Id,
            };
            check.Click += (_, _) =>
            {
                if (check.IsChecked != true && Pets.Count(x => x.Enabled) == 1)
                {
                    check.IsChecked = true;
                    return;
                }
                p.Enabled = check.IsChecked == true;
                if (!p.Enabled)
                {
                    p.Action = -1;
                }
                Audio.Play("select");
                if (Rest)
                    Seat();
                PositionBodies();
                stage.InvalidateVisual();
                Save();
            };
            col.Children.Add(check);
            row.Children.Add(col);
        }
        var footer = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        panel.Children.Add(footer);
        var sfxRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(5, 2, 5, 4),
        };
        panel.Children.Add(sfxRow);
        sfxRow.Children.Add(
            new TextBlock
            {
                Text = "SFX",
                Foreground = Brushes.White,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(2, 0, 7, 0),
            }
        );
        var volume = new Slider
        {
            Minimum = 0,
            Maximum = 100,
            Value = Audio.SfxVolume * 100,
            Width = 145,
            VerticalAlignment = VerticalAlignment.Center,
            IsMoveToPointEnabled = true,
            ToolTip = "Sound effects volume",
        };
        volume.ValueChanged += (_, _) =>
        {
            Audio.SfxVolume = volume.Value / 100;
            Save();
        };
        sfxRow.Children.Add(volume);
        var mute = new Button
        {
            Content = SoundEffectsIcon(),
            Width = 42,
            Height = 34,
            Margin = new Thickness(6, 0, 0, 0),
            Padding = new Thickness(2),
            Background = Brushes.Black,
            Foreground = Brushes.White,
            ToolTip = "Mute sound effects and campfire audio",
        };
        mute.Click += (_, _) =>
        {
            Audio.Muted = !Audio.Muted;
            Audio.Fire(Rest && !Hidden);
            mute.Content = SoundEffectsIcon();
            Save();
        };
        sfxRow.Children.Add(mute);
        var fire = new Button
        {
            Content = Icon(true),
            FontSize = 25,
            Width = 138,
            Height = 45,
            Background = Brushes.Black,
            Foreground = Brushes.White,
            ToolTip = "Campfire",
        };
        fire.Click += (_, _) =>
        {
            ToggleRest();
        };
        footer.Children.Add(fire);
        var sound = new Button
        {
            Content = Icon(false),
            FontSize = 25,
            Width = 138,
            Height = 45,
            Background = Brushes.Black,
            Foreground = Brushes.White,
            ToolTip = "Campfire sound",
        };
        sound.Click += (_, _) =>
        {
            Audio.FireMuted = !Audio.FireMuted;
            sound.Content = Icon(false);
            Audio.Fire(Rest && !Hidden);
            Save();
        };
        footer.Children.Add(sound);
        chooser = Native.Window(300, 218);
        chooser.Content = border;
        var screen = screens.FirstOrDefault(s => s.Contains(pet.Feet));
        if (screen.Width == 0)
            screen = screens[0];
        chooser.Left = Math.Clamp(pet.Feet.X + 30 * Scale, screen.Left, screen.Right - 300);
        chooser.Top = Math.Clamp(pet.Feet.Y - 218, screen.Top, screen.Bottom - 218);
        chooser.Deactivated += (_, _) => CloseChooser();
        chooser.ShowActivated = true;
        chooser.Show();
        chooser.Activate();
    }

    Stage Icon(bool flame)
    {
        return new Stage
        {
            Width = 35,
            Height = 34,
            Paint = dc =>
            {
                if (flame)
                {
                    dc.DrawRectangle(Brushes.SaddleBrown, null, new Rect(5, 27, 26, 4));
                    dc.DrawRectangle(Brushes.OrangeRed, null, new Rect(8, 14, 21, 13));
                    dc.DrawRectangle(Brushes.OrangeRed, null, new Rect(14, 5, 7, 15));
                    dc.DrawRectangle(Brushes.Orange, null, new Rect(12, 17, 13, 10));
                    dc.DrawRectangle(Brushes.LightGoldenrodYellow, null, new Rect(16, 21, 6, 6));
                }
                else
                {
                    dc.DrawRectangle(Brushes.White, null, new Rect(5, 13, 6, 10));
                    dc.DrawRectangle(Brushes.White, null, new Rect(11, 9, 4, 18));
                    dc.DrawRectangle(Brushes.White, null, new Rect(15, 6, 4, 24));
                    if (Audio.FireMuted)
                    {
                        dc.DrawLine(new Pen(Brushes.Red, 3), new Point(23, 12), new Point(32, 23));
                        dc.DrawLine(new Pen(Brushes.Red, 3), new Point(32, 12), new Point(23, 23));
                    }
                    else
                    {
                        dc.DrawRectangle(Brushes.White, null, new Rect(23, 12, 3, 12));
                        dc.DrawRectangle(Brushes.White, null, new Rect(29, 7, 3, 22));
                    }
                }
            },
        };
    }

    Stage SoundEffectsIcon()
    {
        return new Stage
        {
            Width = 35,
            Height = 30,
            Paint = dc =>
            {
                dc.DrawRectangle(Brushes.White, null, new Rect(3, 11, 6, 8));
                dc.DrawRectangle(Brushes.White, null, new Rect(9, 8, 5, 14));
                if (Audio.Muted)
                {
                    dc.DrawLine(new Pen(Brushes.Red, 3), new Point(19, 8), new Point(30, 21));
                    dc.DrawLine(new Pen(Brushes.Red, 3), new Point(30, 8), new Point(19, 21));
                }
                else
                {
                    dc.DrawRectangle(Brushes.White, null, new Rect(18, 8, 3, 14));
                    dc.DrawRectangle(Brushes.White, null, new Rect(25, 4, 3, 22));
                }
            },
        };
    }

    void CloseChooser()
    {
        var old = chooser;
        chooser = null;
        old?.Close();
    }

    internal void Save()
    {
        if (testing)
            return;
        Directory.CreateDirectory(Path.GetDirectoryName(preferences)!);
        var state = new Saved
        {
            Scale = Scale,
            Paused = Paused,
            Muted = Audio.Muted,
            FireMuted = Audio.FireMuted,
            SfxVolume = Audio.SfxVolume,
            Pets = Pets.Select(p => new SavedPet
                {
                    Id = p.Id,
                    X = p.Home.X,
                    Y = p.Home.Y,
                    Enabled = p.Enabled,
                })
                .ToArray(),
        };
        File.WriteAllText(preferences, JsonSerializer.Serialize(state));
    }

    void Load()
    {
        try
        {
            if (!File.Exists(preferences))
                return;
            var state = JsonSerializer.Deserialize<Saved>(File.ReadAllText(preferences));
            if (state == null)
                return;
            Scale = Math.Clamp(state.Scale, 1, 3);
            Paused = state.Paused;
            Audio.Muted = state.Muted;
            Audio.FireMuted = state.FireMuted;
            Audio.SfxVolume = state.SfxVolume;
            foreach (var saved in state.Pets)
            {
                var p = Pets.FirstOrDefault(p => p.Id == saved.Id);
                if (p != null)
                {
                    p.Feet = p.Home = Clamp(new Point(saved.X, saved.Y));
                    p.Enabled = saved.Enabled;
                }
            }
            if (!Pets.Any(p => p.Enabled))
                Pets[0].Enabled = true;
        }
        catch (JsonException) { }
        catch (IOException) { }
    }

    public void Dispose()
    {
        Save();
        timer.Stop();
        gravityTimer.Stop();
        shakeTimer.Stop();
        foreach (var shake in windowShakes)
            if (shake.OffsetX != 0 || shake.OffsetY != 0)
                Native.OffsetWindow(shake.Handle, -shake.OffsetX, -shake.OffsetY);
        windowShakes.Clear();
        Audio.Dispose();
        tray.Dispose();
        CloseChooser();
        foreach (var p in Pets)
            p.Body.Close();
        overlay.Close();
    }

    internal sealed class Saved
    {
        public double Scale { get; set; } = 2;
        public bool Paused { get; set; }
        public bool Muted { get; set; }
        public bool FireMuted { get; set; }
        public double SfxVolume { get; set; } = .65;
        public SavedPet[] Pets { get; set; } = Array.Empty<SavedPet>();
    }

    internal sealed class SavedPet
    {
        public string Id { get; set; } = "";
        public double X { get; set; }
        public double Y { get; set; }
        public bool Enabled { get; set; }
    }
}
