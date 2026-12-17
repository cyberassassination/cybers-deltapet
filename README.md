# DeltaPet

Kris, Susie and Ralsei walk around your desktop. Pick a companion, drag them somewhere comfortable, or gather the party around a campfire.

- **Windows 10/11 x64** — Run the installer, then double-click DeltaPet on your desktop.

The Windows installer is unsigned. Your system may warn about an unknown publisher.

## Controls

- **Left-click a character:** Kris swings, with a 40% chance to use his alternate act2 animation (first frame for one second, second frame for three seconds); Susie charges and casts Rude Buster toward the pointer, and Ralsei heals. During an action, the character faces the pointer until the action ends. Actions are cancelled when a character starts climbing; clicking a climber makes them jump away from the wall.
- **Ralsei and Kris:** When they collide instead of passing each other, Ralsei pauses on the first blush frame for one second, then resumes normal behavior.
- **Susie's projectile:** On impact with an eligible visible app window, it briefly shakes that window and sends a left-click at the impact point. DeltaPet moves the cursor there for the click, then restores its previous position. Desktop and taskbar impacts do not trigger a click or window shake.
- **Move characters:** Hold and drag a character. Releasing them plays the grab/fall sounds and lets gravity take over. Characters can land on exposed window tops and the taskbar, climb stationary window edges and jump onto the top, and climb screen edges before wall-jumping inward. If the window being climbed moves, the climb stops. Screen edges are kept within the character's reach. When an app window fully covers a display, the floor moves from the taskbar to the bottom of that display.
- **Right-click a character:** Open the companion panel to show/hide companions, adjust SFX volume, mute SFX and campfire audio, rest at the campfire with its button, or toggle campfire audio with its speaker button. Susie faces inward toward the fire while resting. Drag a seated character to move the camp group.
- **Tray icon:** Gather friends, show/hide the party, pause/resume walking, toggle sound, change character size, or quit.

## Development

Game assets are distributed with the application. For local builds, place the authorized app's `Resources/` folder in the repository root. The packaging script verifies the sprite and sound hashes before staging the files in the publish directory.

- On Windows, install the .NET 8 SDK and Python 3. Publish and stage resources from the repository root:
  ```powershell
  dotnet publish Windows/DesktopParty.csproj -c Release -r win-x64 --self-contained true -o build/win
  python packaging/resources.py build/win/Resources
  ```
- Run the packaged app's checks with `build/win/DeltaPet.exe --self-test --output checks`. To build the installer, also install Inno Setup 6 and compile `packaging/windows.iss` with `ISCC.exe packaging/windows.iss`.

The site uses the Chapter 5 Garden scenery and in-game bitmap lettering. Its campfire scene comes from the app, using Kris’s couch pose, the Dark World adaptation of Susie’s wind poses and Ralsei’s Dark Sanctuary pose. Windows packaging verifies all camp frames against the approved Dark World set to avoid switching outfits while resting.

Unofficial fan app. DELTARUNE © Toby Fox and respective creators. Game materials remain the property of their respective owners. [Fireplace sound loop by PagDev](https://opengameart.org/content/fireplace-sound-loop) (CC0).
