# BetterFlyCamExtra

This MelonLoader mod adds a uGUI settings panel for the game's `FlyCamPlayer` camera. It disables itself when Unity reports an active XR device or the local player uses the game's VR controller, including if VR activates after mod startup. When the original `BetterFlyCam.dll` is loaded, its input loop remains active and this mod remaps its existing controls. If the original is absent, this mod supplies the same controls itself.

## Controls

- Press `]` to open or close the settings panel.
- Press the controller's Start/Pause button to open or close the settings panel.
- Controller-focused buttons and sliders are highlighted in blue; the menu focuses a control when opened or switched to another tab.
- Click a binding row and press a key to rebind it. Escape cancels rebinding.
- Defaults preserve the original flycam actions: Left Alt toggles cursor lock, C toggles cinematic movement, and `=` / `-` adjust sensitivity.
- The mouse wheel adjusts movement speed when enabled by the BetterFlyCam tab; Page Up / Page Down remain available as speed controls.

The panel lets you disable camera movement, set movement speed (2–100), set sensitivity (5–1024), toggle cinematic movement and scroll-wheel speed control, change the binds above, and restore defaults. The movement-speed setting controls both horizontal and ascent/descent speed. Settings are saved through MelonPreferences. Directional movement uses the game's flycam input, except in FPV Drone mode, which suppresses normal locomotion.

The BetterFlyCam tab is shown only when the original `BetterFlyCam.dll` is detected. Without it, the panel opens on Native Controls.

## Installation

1. Download `BetterFlyCamExtra.dll` from the latest GitHub release.
2. Copy it into the game's `Mods` folder.
3. Restart the game.

The original `BetterFlyCam.dll` is optional and is not included in this release. The BetterFlyCamExtra tab appears only when that original mod is installed; the Native Controls tab works without it. BetterFlyCamExtra disables itself while a VR player controller or active XR device is detected.

## Native Controls tab

The separate tab rebinds the native flycam actions shown in the game: WASD movement, E/Q elevation, movement speed modifiers, meta information, invisibility, mute, area mute, light mode, names, screenshots, sparks, the mod death cloud, aggro mode, and quit game. The local FlyCam's Grab Assist trail follows the active camera's forward direction while the assist is in use. Quit game defaults to Ctrl+Q and retains the game's native hold-to-quit behavior; both key and modifier can be rebound. Area mute and mod death cloud each have their own modifier key, which can be rebound or cleared without changing movement modifiers. The mod death cloud key is independent from Spark. The screenshot action can request a very large image and may freeze the client.

Native bindings are applied to the game's Input System actions and controller-action sources, not to keyboard input globally. Click a key or modifier button and press a replacement key. Use Clear next to a modifier to remove it.

## Extras tab

The Extras tab adds Cinematic, Normal, and Fast presets; adjustable camera FOV; independent acceleration/deceleration smoothing that is time-normalized across frame rates; a screen reticle, an Info HUD listing Position, Chunk, FPS, Ping, Player count, and Speed in that order, non-functional dark translucent hand-shaped indicators at the local hand targets with similarly tinted palm inlays that hide while the real hand is interacting, a clean-HUD photo mode, and an `Alternate Ascend/Descend` toggle for world-vertical movement. The Info HUD initializes when the local FlyCam is ready, without requiring the settings panel to be opened. The Chunk row shows the chunk name and index without repeating the grid coordinates. The Info HUD FPS counter is rendered in uGUI and does not use the game's native Android text display; ping and player count use the game's network values but are also rendered in the uGUI HUD. When the Info HUD is enabled, use the Copy button or its default `Z` key to copy the position. Photo mode defaults to F12 and can be exited with the same key. The `Alternate Ascend/Descend` button switches vertical movement between camera-relative and world-up directions.

The Third Person Camera toggle in Extras follows the FlyCam position from an offset with independent mouse-controlled yaw and pitch, so its view does not inherit FlyCam rotation. Regular FlyCam yaw and Ground Drone movement follow the third-person camera's horizontal heading.

The reticle is optional for player targeting. Aim the screen center at another player and press the configurable Orbit lock key (Enter by default) to lock or unlock. The camera locks to that player's `PersonalSpace` transform and follows its facing rotation; mouse movement orbits relative to that facing (vertical input is inverted), Q/E shifts the focus point along their body, and the scroll wheel adjusts the capped 0.5–20 m distance. Target tracking continues while the uGUI panel is open, but orbit inputs pause until it closes.

The flight recorder captures up to ten minutes of flycam movement and can replay the path locally. Use Save/Load to store a CSV at `UserData\BetterFlyCamControls_FlightPath.csv`. Recording and playback close the panel so the camera can move.

FPV Drone mode adds inertia-based flight with world-down gravity and a swept box collider that slides along or gently rebounds from surfaces. Ground recovery only corrects small floor overlaps, and the collider is narrower than it is tall to fit through doorways. FPV Drone and Ground Drone ignore player colliders while retaining collisions with world geometry. The collision-size slider supports 0.05–2x FlyCam scale. Acceleration ranges from 0.5–120 m/s², gravity from 0–100 m/s², and turn rate from 30–720°/s. Set the pitch/roll limit to 360° for continuous flips and raise turn rate for faster tricks. The Attitude HUD shows yaw, pitch, and roll; the optional Jet Helmet HUD adds a heading tape, pitch ladder, flight marker, speed, altitude, and vertical speed. Both HUD overlays are shown only while FPV Drone Mode is on. The classic controller layout uses the left stick for throttle/yaw and the right stick for pitch/roll; gamepad shoulders or Q/E add vertical thrust. It reads standard Unity Input System gamepads (including Steam Input gamepads), with a generic joystick fallback. Keyboard fallback uses W/S for throttle, A/D for yaw, and arrow keys for pitch/roll. With FPV mode off, non-VR gamepad/joystick bindings in the FlyCam Playing map are suppressed; VR bindings and uGUI controls remain available. FPV mode restores controller bindings and uses gamepad input directly. The mode toggle is session-only and resets to off when the game restarts; its tuning settings remain saved.

## Ground Drone tab

Ground Drone is a low-to-ground rover mode with terrain following, collision recovery, step-up traversal, and a small hop. Its clearance follows the collision-box size, and overlapping walkable ground is corrected to prevent sinking. It can climb walkable slopes and stairs while walls and ceilings remain blocking. Keyboard: W/S drive, A/D steer, mouse to look, Space to hop. Controller: left stick drives/steers, right stick looks, and the south face button hops. Drive speed, steering/look rate, and jump strength are adjustable. The mode toggle is session-only.

## Build

From this directory, build with the .NET Framework MSBuild installed with Windows:

```powershell
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\MSBuild.exe" .\BetterFlyCamControls.csproj /p:Configuration=Release
```

The build writes `BetterFlyCamExtra.dll` to the parent `Mods` directory.

## License

No open-source license is provided. All rights are reserved; contact the author for permission to use, modify, or redistribute this source.
