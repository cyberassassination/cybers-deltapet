# Desktop Party

Kris, Susie and Ralsei walk around your desktop. Pick a companion, drag them somewhere comfortable, or gather the party around a campfire.

**[Install for Windows or Mac](https://rlaope.github.io/desktop-party/)** · [Releases and checksums](https://github.com/rlaope/desktop-party/releases)

- **Windows 10/11 x64** — Run the installer, then double-click Desktop Party on your desktop. Launching it again brings back a hidden party.
- **macOS 13+** — Open the disk image, drag Desktop Party to Applications, then open it. Click the winged heart in the menu bar to hide, show, restart or quit the app. To launch it after quitting, open Desktop Party in Applications.

The Windows installer is unsigned. The Mac build is ad hoc signed and has no Apple notarization. Your system may warn about an unknown publisher or block launch.

## Controls

Click Kris to swing, Susie to charge and cast Rude Buster toward your pointer, or Ralsei to blush and heal. Hold and drag to move a character. Right-click for portraits and party checkboxes. Click the flame to gather or leave camp, and the speaker to toggle just the fire sound. Drag a seated character to move the group.

## Development

Game assets are distributed inside the application. For local builds, copy the authorized app's Resources folder into this directory (on Mac, use Desktop Party.app/Contents/Resources). The packaging script verifies the sprite and sound hashes before staging them.

- On macOS with the Apple command line tools and Python 3, run `./build.sh` or `./packaging/mac.sh` for the universal disk image. Run `./test.sh` in a desktop session. With FFmpeg and screen capture access, `./qa/check-live.sh regression` compares the app's own window captures.
- On Windows with .NET 8 SDK, Python 3 and Inno Setup 6, run `dotnet publish Windows/DesktopParty.csproj -c Release -r win-x64 --self-contained true -o build/win`, then `python packaging/resources.py build/win/Resources`. Compile `packaging/windows.iss`. Run `DesktopParty.exe --self-test --output checks` for the rendering checks.

Unofficial fan app. DELTARUNE © Toby Fox and respective creators. Game materials remain the property of their respective owners. [Fireplace sound loop by PagDev](https://opengameart.org/content/fireplace-sound-loop) (CC0).
