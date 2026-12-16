# DeltaPet

Kris, Susie and Ralsei walk around your desktop. Pick a companion, drag them somewhere comfortable, or gather the party around a campfire.

**[Install for Windows](https://rlaope.github.io/deltapet/)** · [Releases and checksums](https://github.com/rlaope/deltapet/releases)

- **Windows 10/11 x64** — Run the installer, then double-click DeltaPet on your desktop. Launching it again brings back a hidden party.

The Windows installer is unsigned. Your system may warn about an unknown publisher.

## Controls

Click Kris to swing, Susie to charge and cast Rude Buster toward your pointer, or Ralsei to blush and heal. During an action, the character keeps facing the mouse until the action ends. Hold and drag to move a character; on Windows, picking one up and letting go plays grab and fall sounds, characters jump from platform edges, climb window sides and jump onto their tops, and climb screen sides while facing the wall before wall-jumping inward. Characters can approach screen edges without their sprites going offscreen. A fully fullscreen window replaces the taskbar as a floor, so characters can walk along the display's bottom edge. Right-click for portraits, party checkboxes, SFX volume, and master mute. Click the flame to gather or leave camp, and the campfire speaker to toggle just the fire sound. Drag a seated character to move the group.

## Development

Game assets are distributed inside the application. For local builds, copy the authorized app's Resources folder into this directory. The packaging script verifies the sprite and sound hashes before staging them.

- On Windows with .NET 8 SDK, Python 3 and Inno Setup 6, run `dotnet publish Windows/DesktopParty.csproj -c Release -r win-x64 --self-contained true -o build/win`, then `python packaging/resources.py build/win/Resources`. Compile `packaging/windows.iss`. Run `DeltaPet.exe --self-test --output checks` for the rendering checks.

The site uses the Chapter 5 Garden scenery and in-game bitmap lettering. Its campfire scene comes from the app, using Kris’s couch pose, the Dark World adaptation of Susie’s wind poses and Ralsei’s Dark Sanctuary pose. Windows packaging verifies all camp frames against the approved Dark World set to avoid switching outfits while resting.

Unofficial fan app. DELTARUNE © Toby Fox and respective creators. Game materials remain the property of their respective owners. [Fireplace sound loop by PagDev](https://opengameart.org/content/fireplace-sound-loop) (CC0).
