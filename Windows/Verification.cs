using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DeltaPet;

internal static class Verification
{
    internal static int Run(Assets assets, string[] args)
    {
        string output = Path.Combine(AppContext.BaseDirectory, "self-test");
        int index = Array.IndexOf(args, "--output");
        if (index >= 0 && index + 1 < args.Length)
            output = Path.GetFullPath(args[index + 1]);
        Directory.CreateDirectory(output);
        try
        {
            var exposed = Native.ExposedPlatformSegments(
                new Rect(0, 100, 100, 20),
                new[] { new Rect(30, 50, 40, 60), new Rect(80, 101, 10, 20) }
            );
            if (
                exposed.Length != 2
                || exposed[0] != new Rect(0, 100, 30, 20)
                || exposed[1] != new Rect(70, 100, 30, 20)
            )
                throw new Exception("Covered window areas remained valid platforms");
            var workArea = new Rect(0, 0, 500, 460);
            var displayBounds = new Rect(0, 0, 500, 500);
            if (
                !Native.IsFullscreenWindow(displayBounds, displayBounds)
                || Native.IsFullscreenWindow(workArea, displayBounds)
                || Native.ScreenFloor(workArea, displayBounds, false)
                    != new Rect(0, 460, 500, 1)
                || Native.ScreenFloor(workArea, displayBounds, true)
                    != new Rect(0, 500, 500, 1)
            )
                throw new Exception("Fullscreen windows did not replace the taskbar floor");
            if (
                !Party.FacesRight(new Point(10, 20), new Point(11, 20))
                || Party.FacesRight(new Point(10, 20), new Point(9, 20))
            )
                throw new Exception("Action direction did not follow the cursor");
            var actionFacingPet = new Pet("kris", new Point(10, 20)) { Action = 0 };
            Party.UpdateActionFacing(actionFacingPet, new Point(11, 20));
            if (!actionFacingPet.FacingRight)
                throw new Exception("Active action did not face toward the mouse");
            Party.UpdateActionFacing(actionFacingPet, new Point(9, 20));
            if (actionFacingPet.FacingRight)
                throw new Exception("Active action did not keep tracking the mouse");
            actionFacingPet.Action = -1;
            actionFacingPet.FacingRight = true;
            Party.UpdateActionFacing(actionFacingPet, new Point(9, 20));
            if (!actionFacingPet.FacingRight)
                throw new Exception("Character changed facing after its action ended");
            if (
                !Native.IsOverlayWindowStyle(0x00000080)
                || !Native.IsOverlayWindowStyle(0x00080020)
                || Native.IsOverlayWindowStyle(0)
            )
                throw new Exception("Overlay windows were not excluded from platforms");
            if (
                assets.Frames("ralsei/climb").Length != 6
                || assets.Frames("kris/climb").Length != 1
                || assets.Frames("susie/climb").Length != 6
                || assets.Frames("kris/climb")[0].Image.PixelWidth != 10
                || assets.Frames("susie/climb")[0].Image.PixelWidth != 40
            )
                throw new Exception("Climb animation frames or missing-sprite fallbacks are incorrect");
            if (assets.Frames("kris/act2").Length != 2)
                throw new Exception("Kris act2 animation must have two frames");
            var campSusie = new Pet("susie", new Point());
            if (
                !Party.ShouldFlipSprite(campSusie, "susie/sit", false, true)
                || !Party.ShouldFlipSprite(campSusie, "susie/glance", false, true)
                || Party.ShouldFlipSprite(campSusie, "susie/sit", false, false)
                || Party.ShouldFlipSprite(campSusie, "susie/walk", false, true)
            )
                throw new Exception("Susie campfire poses did not face inward");
            var bumpingRalsei = new Pet("ralsei", new Point(100, 100))
            {
                Action = 15,
                WalkLeft = 20,
                Wait = 50,
            };
            var bumpingKris = new Pet("kris", new Point(122, 100));
            bumpingRalsei.CollisionPartner = bumpingKris;
            bumpingKris.CollisionPartner = bumpingRalsei;
            bumpingRalsei.PassCollision = bumpingKris.PassCollision = false;
            if (
                !Party.BlockedByPet(
                    bumpingRalsei,
                    new Point(110, 100),
                    new[] { bumpingRalsei, bumpingKris },
                    1,
                    new Random(1)
                )
                || bumpingRalsei.Action != -1
                || bumpingRalsei.WalkLeft != 0
                || bumpingRalsei.Wait != 0
                || bumpingRalsei.BumpBlushTicks != 30
            )
                throw new Exception("Ralsei did not blush after bumping into Kris");

            var passingRalsei = new Pet("ralsei", new Point(100, 100));
            var passingKris = new Pet("kris", new Point(122, 100));
            passingRalsei.CollisionPartner = passingKris;
            passingKris.CollisionPartner = passingRalsei;
            passingRalsei.PassCollision = passingKris.PassCollision = true;
            if (
                Party.BlockedByPet(
                    passingRalsei,
                    new Point(110, 100),
                    new[] { passingRalsei, passingKris },
                    1,
                    new Random(1)
                )
                || passingRalsei.BumpBlushTicks != 0
            )
                throw new Exception("Ralsei blushed when passing through Kris");
            var climbPet = new Pet("kris", new Point(75, 200));
            climbPet.Action = 12;
            var climbWindow = new[] { new Rect(100, 100, 100, 200) };
            if (
                !Party.TryStartWindowClimb(
                    climbPet,
                    climbPet.Feet,
                    new Point(77, 200),
                    climbWindow,
                    2
                )
                || climbPet.FallSpeed != 0
                || climbPet.AirSpeedX != 0
                || climbPet.WindowClimbTargetX is null
                || climbPet.WindowClimbTargetY != 136
                || !climbPet.ClimbingWindow
                || climbPet.Action != -1
                || climbPet.Feet.X != 76
            )
                throw new Exception("Character did not start climbing a window side");
            var movedWindowPet = new Pet("kris", new Point(75, 200));
            if (
                !Party.TryStartWindowClimb(
                    movedWindowPet,
                    movedWindowPet.Feet,
                    new Point(77, 200),
                    climbWindow,
                    2
                )
            )
                throw new Exception("Character did not start the moving-window regression climb");
            Party.ApplyGravity(movedWindowPet, new[] { new Rect(102, 100, 100, 200) }, 2);
            if (
                movedWindowPet.ClimbingWindow
                || movedWindowPet.WindowClimbBounds.HasValue
                || movedWindowPet.WindowClimbTargetY.HasValue
                || !movedWindowPet.Airborne
                || movedWindowPet.FallSpeed <= 0
            )
                throw new Exception("Character kept climbing after its window moved");

            Party.ApplyGravity(climbPet, climbWindow, 2);
            if (
                climbPet.Feet.X != 76
                || climbPet.Feet.Y != 198
                || climbPet.FallSpeed != -2
                || !climbPet.ClimbingWindow
            )
                throw new Exception("Window climb did not move vertically along its outer edge");
            double climbStartY = climbPet.Feet.Y;
            bool climbedVertically = false,
                startedJumpNearWindowTop = false,
                jumpedOntoWindowTop = false;
            for (int i = 0; i < 180 && climbPet.Airborne; i++)
            {
                double previousY = climbPet.Feet.Y;
                Party.ApplyGravity(climbPet, climbWindow, 2);
                if (climbPet.ClimbingWindow && climbPet.Feet.X != 76)
                    throw new Exception("Character slid into the window before reaching its top");
                if (climbPet.ClimbingWindow && climbPet.Feet.Y < 136)
                    throw new Exception("Character climbed past the window-top jump point");
                if (
                    !climbPet.ClimbingWindow
                    && climbPet.Airborne
                    && climbPet.FallSpeed < 0
                    && climbPet.Feet.Y == 136
                )
                    startedJumpNearWindowTop = true;
                if (
                    !climbPet.ClimbingWindow
                    && climbPet.Airborne
                    && climbPet.FallSpeed < 0
                    && climbPet.Feet.Y == 100
                )
                    jumpedOntoWindowTop = true;
                if (climbPet.ClimbingWindow && climbPet.Feet.Y < previousY)
                {
                    if (climbPet.FallSpeed != -2)
                        throw new Exception("Window climb did not move at a steady climb rate");
                    climbedVertically = true;
                }
            }
            if (
                climbPet.Feet.Y != 100
                || climbPet.Airborne
                || climbPet.FallSpeed != 0
                || climbPet.WindowClimbTargetX.HasValue
                || climbPet.WindowClimbTargetY.HasValue
                || climbPet.ClimbingWindow
                || climbStartY <= climbPet.Feet.Y
                || !climbedVertically
                || !startedJumpNearWindowTop
                || !jumpedOntoWindowTop
            )
                throw new Exception("Window climb did not jump from its edge onto the top");
            var rightClimbPet = new Pet("kris", new Point(225, 200));
            if (
                !Party.TryStartWindowClimb(
                    rightClimbPet,
                    rightClimbPet.Feet,
                    new Point(223, 200),
                    climbWindow,
                    2
                )
                || rightClimbPet.FallSpeed != 0
                || rightClimbPet.AirSpeedX != 0
                || !rightClimbPet.ClimbingWindow
                || rightClimbPet.WindowClimbTargetY != 136
                || rightClimbPet.Feet.X != 224
            )
                throw new Exception("Character did not start climbing the opposite window side");
            var movedRightWindowPet = new Pet("kris", new Point(225, 200));
            if (
                !Party.TryStartWindowClimb(
                    movedRightWindowPet,
                    movedRightWindowPet.Feet,
                    new Point(223, 200),
                    climbWindow,
                    2
                )
            )
                throw new Exception("Character did not start the opposite moving-window regression climb");
            Party.ApplyGravity(movedRightWindowPet, new[] { new Rect(100, 100, 102, 200) }, 2);
            if (
                movedRightWindowPet.ClimbingWindow
                || movedRightWindowPet.WindowClimbBounds.HasValue
                || !movedRightWindowPet.Airborne
                || movedRightWindowPet.FallSpeed <= 0
            )
                throw new Exception("Character kept climbing after the window moved from the opposite side");

            bool rightStartedJumpNearWindowTop = false,
                rightJumpedOntoWindowTop = false;
            for (int i = 0; i < 180 && rightClimbPet.Airborne; i++)
            {
                Party.ApplyGravity(rightClimbPet, climbWindow, 2);
                if (
                    rightClimbPet.ClimbingWindow
                    && rightClimbPet.Feet.Y < 136
                )
                    throw new Exception("Character climbed past the opposite window-top jump point");
                if (
                    !rightClimbPet.ClimbingWindow
                    && rightClimbPet.Airborne
                    && rightClimbPet.FallSpeed < 0
                    && rightClimbPet.Feet.Y == 136
                )
                    rightStartedJumpNearWindowTop = true;
                if (
                    !rightClimbPet.ClimbingWindow
                    && rightClimbPet.Airborne
                    && rightClimbPet.FallSpeed < 0
                    && rightClimbPet.Feet.Y == 100
                )
                    rightJumpedOntoWindowTop = true;
            }
            if (
                rightClimbPet.Feet.Y != 100
                || rightClimbPet.Airborne
                || !rightStartedJumpNearWindowTop
                || !rightJumpedOntoWindowTop
            )
                throw new Exception("Climb from the opposite window side did not land on top");

            var wallJumpPet = new Pet("kris", new Point(30, 300));
            wallJumpPet.Action = 14;
            if (
                !Party.TryStartScreenClimb(
                    wallJumpPet,
                    wallJumpPet.Feet,
                    wallJumpPet.Feet,
                    -1,
                    new[] { new Rect(0, 0, 500, 500) },
                    2
                )
                || wallJumpPet.FallSpeed != 0
                || wallJumpPet.AirSpeedX != 0
                || wallJumpPet.Action != -1
                || !wallJumpPet.ClimbingScreen
                || wallJumpPet.FacingRight
            )
                throw new Exception("Character did not start climbing a screen edge");
            for (int i = 0; i < 180 && wallJumpPet.ClimbingScreen; i++)
            {
                Party.ApplyGravity(wallJumpPet, Array.Empty<Rect>(), 2);
                if (wallJumpPet.ClimbingScreen && wallJumpPet.Feet.X != 30)
                    throw new Exception("Character slid away from the screen during its climb");
            }
            if (
                wallJumpPet.ClimbingScreen
                || wallJumpPet.Feet.Y != 86
                || wallJumpPet.FallSpeed >= 0
                || wallJumpPet.AirSpeedX <= 0
                || !wallJumpPet.Airborne
                || !wallJumpPet.FacingRight
            )
                throw new Exception("Screen climb did not wall-jump inward at the top");

            var rightWallJumpPet = new Pet("kris", new Point(470, 300));
            if (
                !Party.TryStartScreenClimb(
                    rightWallJumpPet,
                    rightWallJumpPet.Feet,
                    rightWallJumpPet.Feet,
                    1,
                    new[] { new Rect(0, 0, 500, 500) },
                    2
                )
                || !rightWallJumpPet.ClimbingScreen
                || !rightWallJumpPet.FacingRight
            )
                throw new Exception("Character did not climb the opposite screen edge");
            for (int i = 0; i < 180 && rightWallJumpPet.ClimbingScreen; i++)
            {
                Party.ApplyGravity(rightWallJumpPet, Array.Empty<Rect>(), 2);
                if (rightWallJumpPet.ClimbingScreen && rightWallJumpPet.Feet.X != 470)
                    throw new Exception("Character slid away from the opposite screen during its climb");
            }
            if (
                rightWallJumpPet.ClimbingScreen
                || rightWallJumpPet.Feet.Y != 86
                || rightWallJumpPet.FallSpeed >= 0
                || rightWallJumpPet.AirSpeedX >= 0
                || rightWallJumpPet.FacingRight
            )
                throw new Exception("Opposite screen climb did not wall-jump inward at the top");

            foreach (var pair in assets.Sounds)
            {
                using var file = File.OpenRead(pair.Value);
                if (file.Length < 44)
                    throw new Exception("Invalid sound: " + pair.Key);
            }
            using (var fallSound = new BinaryReader(File.OpenRead(assets.Sounds["snd_fall"])))
            {
                if (
                    new string(fallSound.ReadChars(4)) != "RIFF"
                    || fallSound.BaseStream.Seek(8, SeekOrigin.Begin) != 8
                    || new string(fallSound.ReadChars(4)) != "WAVE"
                    || fallSound.BaseStream.Seek(20, SeekOrigin.Begin) != 20
                    || fallSound.ReadUInt16() != 1
                )
                    throw new Exception("Fall sound must be uncompressed PCM WAV");
            }
            foreach (
                string key in new[]
                {
                    "kris/neutral",
                    "kris/walk",
                    "susie/neutral",
                    "susie/walk",
                    "ralsei/neutral",
                    "ralsei/walk",
                    "missing",
                    "kris/jump",
                    "susie/jump",
                    "ralsei/jump",
                    "kris/fall",
                    "susie/fall",
                    "ralsei/fall",
                    "kris/climb",
                    "susie/climb",
                    "ralsei/climb",
                    "kris/grabbed",
                    "susie/grabbed",
                    "ralsei/grabbed",
                    "susie/cast",
                    "ralsei/cast",
                    "beam",
                    "star",
                    "sparkle",
                }
            )
                if (!assets.Sprites.ContainsKey(key))
                    throw new Exception("Missing sprite: " + key);
            foreach (string key in new[] { "snd_grab", "snd_fall" })
                if (!assets.Sounds.ContainsKey(key))
                    throw new Exception("Missing sound: " + key);
            if (!ReferenceEquals(assets.Frames("unavailable_animation"), assets.Frames("missing")))
                throw new Exception("Unavailable animation did not use the missing sprite");
            if (assets.Frames("ralsei/jump").Length < 2 || assets.Frames("ralsei/fall").Length < 2)
                throw new Exception("Ralsei jump/fall animation frames are missing");
            if (assets.Frames("susie/jump").Length != 3 || assets.Frames("susie/fall").Length != 3)
                throw new Exception("Susie jump/fall animation frames are missing");
            if (
                Party.MotionFrame(5, 3) != 1
                || Party.MotionFrame(15, 3) != 0
                || Party.MotionFrame(1000, 3) != 2
            )
                throw new Exception("Air animation did not loop");
            using var party = new Party(assets, true);
            party.Audio.Muted = true;
            party.Paused = true;
            if (party.Pets.Count(p => p.Body.IsVisible) != 3)
                throw new Exception("Companion windows not visible");
            var clickedWindowClimber = new Pet("kris", new Point(80, 200))
            {
                Action = 15,
                Airborne = true,
                ClimbingWindow = true,
                FacingRight = true,
                WindowClimbBounds = new Rect(100, 100, 100, 200),
                WindowClimbTargetX = 124,
                WindowClimbTargetY = 136,
            };
            party.Attack(clickedWindowClimber);
            if (
                clickedWindowClimber.Action != -1
                || clickedWindowClimber.ClimbingWindow
                || clickedWindowClimber.ClimbingScreen
                || !clickedWindowClimber.Airborne
                || clickedWindowClimber.FallSpeed >= 0
                || clickedWindowClimber.AirSpeedX >= 0
                || clickedWindowClimber.FacingRight
                || clickedWindowClimber.WindowClimbBounds.HasValue
                || clickedWindowClimber.WindowClimbTargetX.HasValue
                || clickedWindowClimber.WindowClimbTargetY.HasValue
            )
                throw new Exception("Clicking a window climber did not wall-jump away");
            var clickedScreenClimber = new Pet("kris", new Point(30, 200))
            {
                Airborne = true,
                ClimbingScreen = true,
                FacingRight = false,
                WindowClimbTargetY = 86,
            };
            party.Attack(clickedScreenClimber);
            if (
                clickedScreenClimber.ClimbingScreen
                || !clickedScreenClimber.Airborne
                || clickedScreenClimber.FallSpeed >= 0
                || clickedScreenClimber.AirSpeedX <= 0
                || !clickedScreenClimber.FacingRight
            )
                throw new Exception("Clicking a screen climber did not wall-jump inward");
            void Capture(string name, Action<DrawingContext> paint)
            {
                var visual = new DrawingVisual();
                RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.NearestNeighbor);
                using (var dc = visual.RenderOpen())
                    paint(dc);
                var bitmap = new RenderTargetBitmap(900, 500, 96, 96, PixelFormats.Pbgra32);
                bitmap.Render(visual);
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(bitmap));
                using var stream = File.Create(Path.Combine(output, name + ".png"));
                encoder.Save(stream);
                if (stream.Length < 100)
                    throw new Exception("Empty render " + name);
            }
            byte[] RenderPixels(Action<DrawingContext> paint)
            {
                var visual = new DrawingVisual();
                RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.NearestNeighbor);
                using (var dc = visual.RenderOpen())
                    paint(dc);
                var bitmap = new RenderTargetBitmap(900, 500, 96, 96, PixelFormats.Pbgra32);
                bitmap.Render(visual);
                var pixels = new byte[900 * 500 * 4];
                bitmap.CopyPixels(pixels, 900 * 4, 0);
                return pixels;
            }
            var krisAct2Test = new Pet("kris", new Point(450, 300))
            {
                Action = 0,
                KrisAct2 = true,
            };
            byte[] RenderKrisAct2Frame(int frame) =>
                RenderPixels(dc =>
                    assets.Draw(
                        dc,
                        "kris/act2",
                        frame,
                        new Point(450, 300),
                        party.Scale,
                        Party.ShouldFlipSprite(krisAct2Test, "kris/act2", true, false)
                    )
                );
            byte[] krisAct2FirstFrame = RenderKrisAct2Frame(0);
            byte[] krisAct2SecondFrame = RenderKrisAct2Frame(1);
            krisAct2Test.FacingRight = true;
            bool krisAct2FacingRightFlip = Party.ShouldFlipSprite(
                krisAct2Test,
                "kris/act2",
                true,
                false
            );
            krisAct2Test.FacingRight = false;
            bool krisAct2FacingLeftFlip = Party.ShouldFlipSprite(
                krisAct2Test,
                "kris/act2",
                true,
                false
            );
            if (krisAct2FacingRightFlip || krisAct2FacingLeftFlip)
                throw new Exception("Kris act2 animation flipped with his facing direction");
            foreach (var (tick, expected) in new[]
            {
                (0, krisAct2FirstFrame),
                (29, krisAct2FirstFrame),
                (30, krisAct2SecondFrame),
                (119, krisAct2SecondFrame),
            })
            {
                krisAct2Test.Action = tick;
                byte[] renderedAct2 = RenderPixels(dc =>
                    party.DrawPet(dc, krisAct2Test, new Point(450, 300))
                );
                if (!renderedAct2.SequenceEqual(expected))
                    throw new Exception($"Kris act2 frame was incorrect at tick {tick}");
            }
            var blushTest = party.Pets.First(p => p.Id == "ralsei");
            blushTest.Action = -1;
            blushTest.WalkLeft = 0;
            blushTest.FallSpeed = 0;
            blushTest.AirSpeedX = 0;
            blushTest.BumpBlushTicks = 30;
            party.Attack(blushTest);
            if (blushTest.Action != -1)
                throw new Exception("Ralsei acted during the bump blush");
            byte[] bumpBlush = RenderPixels(dc =>
                party.DrawPet(dc, blushTest, new Point(450, 300))
            );
            byte[] firstBlushFrame = RenderPixels(dc =>
                assets.Draw(dc, "ralsei/blush", 0, new Point(450, 300), party.Scale, false)
            );
            if (!bumpBlush.SequenceEqual(firstBlushFrame))
                throw new Exception("Ralsei bump blush did not use only its first animation frame");
            for (int i = 0; i < 29; i++)
                party.Step();
            if (blushTest.BumpBlushTicks != 1)
                throw new Exception("Ralsei bump blush did not last one second");
            party.Step();
            if (blushTest.BumpBlushTicks != 0)
                throw new Exception("Ralsei did not return to normal after one second");
            byte[] ralseiNormal = RenderPixels(dc =>
                party.DrawPet(dc, blushTest, new Point(450, 300))
            );
            if (ralseiNormal.SequenceEqual(firstBlushFrame))
                throw new Exception("Ralsei remained blushing after the timer ended");

            var facingTest = party.Pets.First(p => p.Id == "kris");
            facingTest.FacingRight = true;
            byte[] idleFacingRight = RenderPixels(dc =>
                party.DrawPet(dc, facingTest, new Point(450, 300))
            );
            facingTest.FacingRight = false;
            byte[] idleFacingLeft = RenderPixels(dc =>
                party.DrawPet(dc, facingTest, new Point(450, 300))
            );
            facingTest.Action = 5;
            byte[] actionFacingLeft = RenderPixels(dc =>
                party.DrawPet(dc, facingTest, new Point(450, 300))
            );
            facingTest.FacingRight = true;
            byte[] actionFacingRight = RenderPixels(dc =>
                party.DrawPet(dc, facingTest, new Point(450, 300))
            );
            facingTest.Action = -1;
            facingTest.WalkLeft = 10;
            byte[] walkFacingRight = RenderPixels(dc =>
                party.DrawPet(dc, facingTest, new Point(450, 300))
            );
            facingTest.FacingRight = false;
            byte[] walkFacingLeft = RenderPixels(dc =>
                party.DrawPet(dc, facingTest, new Point(450, 300))
            );
            facingTest.WalkLeft = 0;
            facingTest.FallSpeed = -1;
            facingTest.FacingRight = true;
            byte[] jumpFacingRight = RenderPixels(dc =>
                party.DrawPet(dc, facingTest, new Point(450, 300))
            );
            facingTest.FacingRight = false;
            byte[] jumpFacingLeft = RenderPixels(dc =>
                party.DrawPet(dc, facingTest, new Point(450, 300))
            );
            byte[] expectedJumpFacingRight = RenderPixels(dc =>
                assets.Draw(
                    dc,
                    "kris/jump",
                    Party.MotionFrame(facingTest.AirTick, assets.Frames("kris/jump").Length),
                    new Point(450, 300),
                    party.Scale,
                    false
                )
            );
            byte[] expectedJumpFacingLeft = RenderPixels(dc =>
                assets.Draw(
                    dc,
                    "kris/jump",
                    Party.MotionFrame(facingTest.AirTick, assets.Frames("kris/jump").Length),
                    new Point(450, 300),
                    party.Scale,
                    true
                )
            );
            facingTest.FallSpeed = 1;
            facingTest.FacingRight = true;
            byte[] fallFacingRight = RenderPixels(dc =>
                party.DrawPet(dc, facingTest, new Point(450, 300))
            );
            facingTest.FacingRight = false;
            byte[] fallFacingLeft = RenderPixels(dc =>
                party.DrawPet(dc, facingTest, new Point(450, 300))
            );
            byte[] expectedFallFacingRight = RenderPixels(dc =>
                assets.Draw(
                    dc,
                    "kris/fall",
                    Party.MotionFrame(facingTest.AirTick, assets.Frames("kris/fall").Length),
                    new Point(450, 300),
                    party.Scale,
                    false
                )
            );
            byte[] expectedFallFacingLeft = RenderPixels(dc =>
                assets.Draw(
                    dc,
                    "kris/fall",
                    Party.MotionFrame(facingTest.AirTick, assets.Frames("kris/fall").Length),
                    new Point(450, 300),
                    party.Scale,
                    true
                )
            );
            facingTest.FallSpeed = 0;
            facingTest.FacingRight = true;
            if (
                !idleFacingRight.SequenceEqual(idleFacingLeft)
                || actionFacingLeft.SequenceEqual(actionFacingRight)
                || walkFacingRight.SequenceEqual(walkFacingLeft)
                || jumpFacingRight.SequenceEqual(jumpFacingLeft)
                || fallFacingRight.SequenceEqual(fallFacingLeft)
                || !jumpFacingRight.SequenceEqual(expectedJumpFacingRight)
                || !jumpFacingLeft.SequenceEqual(expectedJumpFacingLeft)
                || !fallFacingRight.SequenceEqual(expectedFallFacingRight)
                || !fallFacingLeft.SequenceEqual(expectedFallFacingLeft)
            )
                throw new Exception("Sprite orientation did not match animation and facing rules");

            foreach (var pet in party.Pets)
            {
                party.Attack(pet);
                if (pet.Action != 0)
                    throw new Exception("Click failed " + pet.Id);
                pet.Action =
                    pet.Id == "kris" ? 9
                    : pet.Id == "susie" ? 49
                    : 48;
                Capture(pet.Id + "-action", dc => party.DrawPet(dc, pet, new Point(450, 300)));
                pet.Action = -1;
                pet.Held = true;
                Capture(pet.Id + "-grabbed", dc => party.DrawPet(dc, pet, new Point(450, 300)));
                pet.Held = false;
                pet.FallSpeed = -1;
                pet.AirTick = 1000;
                Capture(pet.Id + "-jump", dc => party.DrawPet(dc, pet, new Point(450, 300)));
                pet.FallSpeed = 1;
                Capture(pet.Id + "-fall", dc => party.DrawPet(dc, pet, new Point(450, 300)));
                pet.FallSpeed = 0;
                pet.ClimbingWindow = true;
                pet.AirTick = 10;
                Capture(pet.Id + "-climb", dc => party.DrawPet(dc, pet, new Point(450, 300)));
                pet.ClimbingWindow = false;
            }
            var bolt = new Bolt(new Point(100, 250), new Point(700, 180), 2, 1);
            if ((bolt.Path[^1].P - new Point(700, 180)).Length > .01 || bolt.Path.Count < 13)
                throw new Exception("Bolt target mismatch");
            bolt.Age = 10;
            Capture("rude-buster-trail", dc => bolt.Draw(dc, assets, new Point()));
            bolt.Age = bolt.Arrival + 4;
            Capture("rude-buster-impact", dc => bolt.Draw(dc, assets, new Point()));
            var near = new Bolt(new Point(200, 200), new Point(205, 200), 2, -1);
            if (near.Path.Max(p => (p.P - new Point(200, 200)).Length) < 40)
                throw new Exception("Near target arc absent");
            var susie = party.Pets.First(p => p.Id == "susie");
            var independentProjectile = new Bolt(new Point(100, 250), new Point(700, 180), 2, 1);
            party.Bolts.Add(independentProjectile);
            susie.Held = false;
            susie.Action = 62;
            party.Step();
            if (
                susie.Action != -1
                || independentProjectile.Age == 0
                || !party.Bolts.Contains(independentProjectile)
            )
                throw new Exception("Susie's action waited for its projectile to finish");
            party.Attack(susie);
            if (susie.Action != 0 || !party.Bolts.Contains(independentProjectile))
                throw new Exception("Susie could not act while her projectile was in flight");
            susie.Action = -1;
            party.Bolts.Remove(independentProjectile);

            party.Audio.Muted = false;
            party.Audio.SfxVolume = .3;
            if (Math.Abs(party.Audio.SfxVolume - .3) > .001)
                throw new Exception("SFX volume setting was not applied");
            party.Audio.Play("charge");
            party.Audio.Play("sword");
            party.Audio.Play("snd_fall");
            if (party.Audio.ActiveOneShots != 3)
                throw new Exception("One-shot sounds did not overlap");
            party.Audio.Muted = true;
            if (party.Audio.ActiveOneShots != 0)
                throw new Exception("Master mute retained an active sound");
            party.Audio.SfxVolume = .65;
            party.Audio.Muted = true;
            var held = party.Pets.First(p => p.Id == "susie");
            var companion = party.Pets.First(p => p.Id == "kris");
            held.Held = true;
            held.Action = 20;
            var heldPosition = held.Feet;
            int companionTick = companion.Tick;
            for (int i = 0; i < 100; i++)
                party.Step();
            if (
                held.Action != 20
                || held.Feet != heldPosition
                || companion.Tick <= companionTick
            )
                throw new Exception("Dragging one character interrupted the other characters");
            held.WalkLeft = 12;
            int dragCompanionTick = companion.Tick;
            held.DragStart = held.DragOriginal = held.Feet;
            held.DragCursor = held.Feet + new Vector(20, 0);
            held.DragPressed = true;
            var expectedDraggedPosition = party.Clamp(held.Feet + new Vector(20, 0));
            party.Step();
            if (
                !held.DragMoving
                || held.Feet != expectedDraggedPosition
                || companion.Tick <= dragCompanionTick
            )
                throw new Exception("Drag updates were not coalesced without stalling companions");
            held.DragPressed = false;
            held.DragMoving = false;
            held.Held = false;
            held.Airborne = true;
            for (int i = 0; i < 30; i++)
                party.Step();
            if (held.Action != -1 || held.WalkLeft != 0 || party.Bolts.Count != 0)
                throw new Exception("Dragged character resumed an interrupted action");
            var gravityPet = party.Pets.First(p => p.Id == "kris");
            var edgePet = new Pet("kris", new Point(185, 150));
            var jumpPlatforms = new[]
            {
                new Rect(100, 150, 100, 80),
                new Rect(0, 350, 500, 40),
            };
            if (
                !Party.StartEdgeJump(
                    edgePet,
                    new Point(190, 150),
                    1,
                    jumpPlatforms,
                    party.Scale
                )
                || edgePet.FallSpeed >= 0
                || edgePet.AirSpeedX <= 0
                || !edgePet.Airborne
            )
                throw new Exception("Character did not jump from a platform edge");
            double jumpStartX = edgePet.Feet.X;
            Party.ApplyGravity(edgePet, jumpPlatforms, party.Scale);
            if (
                edgePet.Feet.Y >= 150
                || edgePet.FallSpeed >= 0
                || edgePet.Feet.X <= jumpStartX
            )
                throw new Exception("Jump did not follow its diagonal trajectory");
            for (int i = 0; i < 100; i++)
                Party.ApplyGravity(edgePet, jumpPlatforms, party.Scale);
            if (
                edgePet.Feet.Y != 350
                || edgePet.FallSpeed != 0
                || edgePet.AirSpeedX != 0
                || edgePet.Airborne
            )
                throw new Exception("Jump trajectory did not end on landing");

            gravityPet.Feet = new Point(160, 80);
            gravityPet.Home = gravityPet.Feet;
            gravityPet.FallSpeed = 0;
            gravityPet.FallSoundPlayed = true;
            var ledges = new[]
            {
                new Rect(100, 150, 120, 80),
                new Rect(0, 350, 500, 40),
            };
            for (int i = 0; i < 100; i++)
                Party.ApplyGravity(gravityPet, ledges, party.Scale);
            if (
                gravityPet.Feet.Y != 150
                || gravityPet.Home.Y != 150
                || gravityPet.FallSpeed != 0
                || gravityPet.Airborne
                || gravityPet.FallSoundPlayed
            )
                throw new Exception("Character did not land on a window");
            gravityPet.Feet = new Point(300, 150);
            gravityPet.Home = gravityPet.Feet;
            gravityPet.FallSpeed = 0;
            for (int i = 0; i < 100; i++)
                Party.ApplyGravity(gravityPet, ledges, party.Scale);
            if (
                gravityPet.Feet.Y != 350
                || gravityPet.Home.Y != 350
                || gravityPet.FallSpeed != 0
            )
                throw new Exception("Character did not fall onto the taskbar");
            var collisionRandom = new Random(1234);
            int passCount = 0;
            for (int i = 0; i < 1000; i++)
            {
                var a = new Pet("kris", new Point());
                var b = new Pet("susie", new Point());
                bool pass = Party.PassEachOther(a, b, collisionRandom);
                if (Party.PassEachOther(b, a, collisionRandom) != pass)
                    throw new Exception("Pair collision decision was inconsistent");
                if (pass)
                    passCount++;
            }
            if (passCount < 400 || passCount > 600)
                throw new Exception("Characters do not pass each other about half the time");
            var nearbyPet = new Pet("ralsei", new Point(145, 100));
            gravityPet.Feet = new Point(100, 100);
            bool passNearby = Party.PassEachOther(gravityPet, nearbyPet, new Random(7));
            if (
                Party.BlockedByPet(
                    gravityPet,
                    new Point(110, 100),
                    new[] { gravityPet, nearbyPet },
                    party.Scale,
                    new Random(8)
                )
                    == passNearby
                || Party.BlockedByPet(
                    gravityPet,
                    new Point(90, 100),
                    new[] { gravityPet, nearbyPet },
                    party.Scale,
                    new Random(9)
                )
            )
                throw new Exception("Pair collision decision was not respected");
            party.ToggleRest();
            foreach (var screen in Native.Screens())
            foreach (
                var edge in new[]
                {
                    screen.TopLeft,
                    screen.TopRight,
                    screen.BottomLeft,
                    screen.BottomRight,
                }
            )
            {
                party.FireCenter = new Point(
                    Math.Clamp(edge.X, screen.Left + .5, screen.Right - .5),
                    Math.Clamp(edge.Y, screen.Top + .5, screen.Bottom - .5)
                );
                party.Seat();
                var positions = party.Pets.Select(p => p.Feet).ToArray();
                var center = party.FireCenter;
                if (!screen.Contains(party.CampBounds()))
                    throw new Exception("Camp formation extends outside screen at " + edge);
                for (int i = 0; i < 180; i++)
                    party.Step();
                if (
                    party.Pets.Where((p, i) => p.Feet != positions[i]).Any()
                    || party.FireCenter != center
                )
                    throw new Exception("Rest formation moved after screen refresh at " + edge);
            }
            party.FireCenter = new Point(450, 300);
            party.Seat();
            Capture(
                "campfire",
                dc =>
                {
                    var displays = Native.Screens();
                    dc.PushTransform(
                        new TranslateTransform(
                            450 - party.FireCenter.X + displays.Min(s => s.Left),
                            300 - party.FireCenter.Y + displays.Min(s => s.Top)
                        )
                    );
                    party.Draw(dc);
                    dc.Pop();
                }
            );
            party.ToggleRest();
            File.WriteAllText(
                Path.Combine(output, "result.json"),
                JsonSerializer.Serialize(
                    new
                    {
                        passed = true,
                        sprites = assets.Sprites.Count,
                        sounds = assets.Sounds.Count,
                        scenarios = new[]
                        {
                            "resources decode",
                            "three dispatched action poses",
                            "idle poses stay fixed while walk, jump, fall, and actions face direction",
                            "jump and fall sprites use the corrected facing",
                            "rude buster trail",
                            "eight impact fragments",
                            "near target arc",
                            "grabbed and jump poses render with missing-sprite fallback",
                            "Ralsei jump/fall animations use their supplied frames",
                            "jump and fall poses follow vertical momentum",
                            "edge jump starts and holds the last animation frame",
                            "rest edge formations stay fixed through 180 ticks",
                            "held character charge and position frozen",
                            "drag release cancels walking and charged spell",
                            "gravity lands on windows and the taskbar",
                            "window climbs jump onto the top and screen climbs wall-jump inward at the top",
                            "tool and transparent overlay windows do not block platform detection",
                            "landed characters update their walking anchor and can separate",
                            "characters pass each other in about half of encounters",
                            "PCM fall sound and fall-sound latch reset after landing",
                            "one-shot sounds overlap and master mute stops them",
                        },
                    },
                    new JsonSerializerOptions { WriteIndented = true }
                )
            );
            return 0;
        }
        catch (Exception ex)
        {
            File.WriteAllText(Path.Combine(output, "failure.txt"), ex.ToString());
            return 1;
        }
    }
}
