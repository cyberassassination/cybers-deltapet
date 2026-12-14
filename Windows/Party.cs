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

namespace DesktopParty;

internal sealed class Party : IDisposable
{
    readonly bool testing;
    internal readonly Assets Assets;
    internal readonly Audio Audio;
    internal readonly List<Pet> Pets = new();
    internal readonly List<Bolt> Bolts = new();
    readonly Random random = new();
    readonly DispatcherTimer timer;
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
            Text = "Desktop Party",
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
            "Sound on / off",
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
        PositionBodies();
    }

    void CreateBody(Pet pet)
    {
        var w = Native.Window(60, 90);
        pet.Body = w;
        w.Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0));
        w.SourceInitialized += (_, _) => Native.Style(w, false);
        Point start = new(),
            original = new();
        bool moving = false,
            pressed = false;
        DateTime down = default;
        w.MouseLeftButtonDown += (_, e) =>
        {
            CloseChooser();
            start = Native.Cursor();
            original = pet.Feet;
            moving = false;
            pressed = true;
            down = DateTime.UtcNow;
            w.CaptureMouse();
            e.Handled = true;
        };
        w.MouseMove += (_, e) =>
        {
            if (!pressed)
                return;
            var delta = Native.Cursor() - start;
            if (delta.Length > 4)
                moving = true;
            if (moving)
            {
                if (Rest)
                {
                    var desired = FireCenter + (original + delta - pet.Feet);
                    var change = Clamp(desired) - FireCenter;
                    FireCenter += change;
                    foreach (var p in Pets)
                        p.Feet += change;
                }
                else
                    pet.Feet = Clamp(original + delta);
                pet.Home = pet.Feet;
                PositionBodies();
                stage.InvalidateVisual();
            }
        };
        w.MouseLeftButtonUp += (_, e) =>
        {
            if (!pressed)
                return;
            pressed = false;
            w.ReleaseMouseCapture();
            if (!moving && (DateTime.UtcNow - down).TotalSeconds < .33)
                Attack(pet);
            Save();
            e.Handled = true;
        };
        w.LostMouseCapture += (_, _) => pressed = false;
        w.MouseRightButtonUp += (_, e) =>
        {
            OpenChooser(pet);
            e.Handled = true;
        };
        w.Show();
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
            Math.Clamp(p.X, s.Left + 35 * Scale, s.Right - 35 * Scale),
            Math.Clamp(p.Y, s.Top + 70 * Scale, s.Bottom - 8)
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
        {
            p.Body.Width = (p.Id == "susie" ? 30 : 24) * Scale;
            p.Body.Height = (p.Id == "susie" ? 43 : 41) * Scale;
            p.Body.Left = p.Feet.X - p.Body.Width / 2;
            p.Body.Top = p.Feet.Y - p.Body.Height;
            if (p.Enabled && !Hidden)
                p.Body.Show();
            else
                p.Body.Hide();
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
            }
        }
        PositionBodies();
        Save();
    }

    internal void Attack(Pet p)
    {
        if (Rest)
        {
            Audio.Play("move");
            return;
        }
        if (p.Action >= 0)
            return;
        p.Action = 0;
        p.WalkLeft = 0;
        p.Direction = "down";
        Audio.Play(
            p.Id == "susie" ? "charge"
            : p.Id == "ralsei" ? "voice"
            : "select"
        );
    }

    internal void Step()
    {
        clock++;
        if (clock % 90 == 0)
        {
            ResizeOverlay();
            foreach (var p in Pets)
                p.Feet = Clamp(p.Feet);
        }
        if (Hidden || chooser != null)
            return;
        foreach (var p in Pets.Where(p => p.Enabled))
        {
            p.Tick++;
            if (p.Action >= 0)
            {
                p.Action++;
                int t = p.Action;
                if (p.Id == "kris")
                {
                    if (t == 3)
                        Audio.Play("sword");
                    if (t >= 20)
                        p.Action = -1;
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
                    if (t >= 63 && !Bolts.Any(b => b.Age < b.Arrival))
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
            else if (!Rest && !Paused)
            {
                if (p.Wait-- > 0)
                    continue;
                if (p.WalkLeft <= 0)
                {
                    p.Direction = new[] { "left", "right", "up", "down" }[random.Next(4)];
                    p.WalkLeft = random.Next(36, 112) * Scale;
                }
                var d = p.Direction switch
                {
                    "left" => new Vector(-1, 0),
                    "right" => new Vector(1, 0),
                    "up" => new Vector(0, -1),
                    _ => new Vector(0, 1),
                };
                var next = Clamp(p.Feet + d * .83 * Scale);
                if (
                    Math.Abs(next.X - p.Home.X) > 200 * Scale
                    || Math.Abs(next.Y - p.Home.Y) > 85 * Scale
                    || Pets.Any(other =>
                        other != p
                        && other.Enabled
                        && Math.Abs(other.Feet.X - next.X) < 23 * Scale
                        && Math.Abs(other.Feet.Y - next.Y) < 16 * Scale
                    )
                )
                    p.WalkLeft = 0;
                else
                {
                    p.Feet = next;
                    p.WalkLeft -= .83 * Scale;
                }
                if (p.WalkLeft <= 0)
                {
                    p.Wait = random.Next(42, 142);
                    p.Direction = "down";
                }
            }
        }
        foreach (var b in Bolts)
        {
            b.Age++;
            if (b.Age == b.Arrival)
                Audio.Play("hit");
        }
        Bolts.RemoveAll(b => b.Finished);
        PositionBodies();
        stage.InvalidateVisual();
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
        string key = p.Id + "_" + p.Direction;
        int f = p.WalkLeft > 0 ? p.Tick / 5 % 4 : 0;
        bool flip = false;
        int t = p.Action;
        if (Rest)
        {
            key = p.Id + "_sit";
            double time = clock / 30.0;
            f = (int)(time * 2) % 3;
            flip = p.Feet.X > FireCenter.X;
            if (p.Id == "ralsei")
                f =
                    time % 16 is >= 4.6 and < 6.2 ? 1
                    : time % 16 is >= 9.5 and < 10.1 ? 2
                    : time % 16 is >= 10.1 and < 11.7 ? 3
                    : 0;
            else if ((time + (p.Id == "kris" ? 3 : 7)) % (p.Id == "kris" ? 15.4 : 12.8) < 1)
            {
                key = p.Id + "_glance";
            }
        }
        else if (t >= 0)
        {
            if (p.Id == "kris")
            {
                key = t < 3 ? "kris_ready" : "kris_swing";
                f = t < 3 ? 0 : Math.Min(6, (t - 3) / 2);
            }
            else if (p.Id == "susie")
            {
                key = t < 35 || t >= 63 ? "susie_ready" : "susie_cast";
                f =
                    t < 35 ? t / 5 % 4
                    : t >= 63 ? 0
                    : (t - 35) / 2;
                flip = p.Side < 0;
            }
            else
            {
                key =
                    t < 28 ? "ralsei_blush"
                    : t < 36 ? "ralsei_ready"
                    : "ralsei_cast";
                f =
                    t < 28 ? 0
                    : t < 36 ? (t - 28) / 2
                    : Math.Min(10, (t - 36) / 2);
            }
        }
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

    internal void ToggleRest()
    {
        Rest = !Rest;
        Bolts.Clear();
        foreach (var p in Pets)
            p.Action = -1;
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

    void Seat()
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
    }

    internal void DrawFire(DrawingContext dc)
    {
        var c = Bolt.Local(FireCenter, offset);
        dc.PushTransform(new TranslateTransform(c.X, c.Y));
        dc.PushTransform(new ScaleTransform(Scale, Scale));
        dc.DrawEllipse(
            new SolidColorBrush(Color.FromArgb(30, 255, 124, 22)),
            null,
            new Point(0, -6),
            30,
            16
        );
        for (int i = 0; i < 5; i++)
            dc.DrawRectangle(
                new SolidColorBrush(Color.FromRgb(96, 53, 39)),
                null,
                new Rect(-17 + i * 6, 1 + (i % 2) * 2, 10, 4)
            );
        for (int x = -11; x <= 11; x += 3)
        {
            int h =
                7 + (int)(8 * (1 + Math.Sin(clock * .33 + x * 1.7)) / 2) + (11 - Math.Abs(x)) / 2;
            dc.DrawRectangle(Brushes.OrangeRed, null, new Rect(x, -h, 3, h + 2));
            dc.DrawRectangle(Brushes.Orange, null, new Rect(x, -h * .65, 3, h * .65));
            if (Math.Abs(x) < 7)
                dc.DrawRectangle(
                    Brushes.LightGoldenrodYellow,
                    null,
                    new Rect(x, -h * .35, 3, h * .35)
                );
        }
        dc.Pop();
        dc.Pop();
    }

    void OpenChooser(Pet pet)
    {
        CloseChooser();
        Audio.Pause(true);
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
                    Assets.Draw(dc, p.Id + "_face", 0, new Point(39, 66), 2);
                    Assets.Draw(dc, p.Id + "_name", 0, new Point(39, 84), 1);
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
                Audio.Play("select");
                if (Rest)
                    Seat();
                PositionBodies();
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
        chooser = Native.Window(300, 178);
        chooser.Content = border;
        var screen = screens.FirstOrDefault(s => s.Contains(pet.Feet));
        if (screen.Width == 0)
            screen = screens[0];
        chooser.Left = Math.Clamp(pet.Feet.X + 30 * Scale, screen.Left, screen.Right - 300);
        chooser.Top = Math.Clamp(pet.Feet.Y - 180, screen.Top, screen.Bottom - 178);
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

    void CloseChooser()
    {
        var old = chooser;
        chooser = null;
        old?.Close();
        Audio.Pause(false);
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
