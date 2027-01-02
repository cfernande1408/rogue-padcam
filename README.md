![Rogue PadCam](docs/banner.png)

# Rogue PadCam

A third-person camera for Warhammer 40,000: Rogue Trader, made for the gamepad. Click the
right stick to drop behind your character, click it again to go back to the isometric view.

It needs no keyboard, no WASD mod and no ToyBox. It also keeps its own camera distance instead
of changing the game's zoom, so dialogues, cutscenes, maps and combat look exactly as the game
intends. When they end, the third-person view comes back on its own.

Every setting can be changed while you play, from a menu that you control with the right stick.

> **Testing branch (0.5).** `main` has the version to use. Made on and for a ROG Ally. The menu is in English and Spanish.

![Third-person view of a shrine](docs/screenshots/shrine.jpg)

| | |
| --- | --- |
| ![Dialogue with Cinematic Camera Controls](docs/screenshots/dialogue.jpg) | ![Settings menu](docs/screenshots/menu.jpg) |
| ![Talking distance](docs/screenshots/confessor.jpg) | ![Looking down at an altar](docs/screenshots/altar.jpg) |

## Controls

| Input | Action |
| --- | --- |
| Click **R3** | Next view: isometric, third person, over the shoulder |
| **Right stick** | Look around |
| Hold **R3** + stick up / down | Camera distance |
| Hold **R3** + stick left / right | Centre the camera behind the character |
| Hold **R3** without moving the stick | Settings menu (click again to save and close) |

The button can be changed to L3, View, RB or LB. While exploring, R3 replaces the game's own
rotate / pan toggle; in combat it works as usual.

## Settings

- **Camera**: distance, shoulder height, side offset, starting angle, field of view
- **Stick**: speeds, invert X / Y, deadzone, response curve, smoothing
- **Follow while walking**: the camera turns with you, so you can play almost one-handed
- **Wall collision**: the camera moves in instead of going through walls
- **Solid walls**: stops the game from dissolving scenery close to the camera
- **Party portraits**: they step aside when they cover a floating text, or stay always visible or hidden
- **R3 + up/down in dialogues** and **Dialogue camera angle**: tilt Cinematic Camera Controls' view while talking
- **Language**: English or Spanish

## Installation

1. Download `RoguePadCam-0.6.0.zip` from [Releases](https://github.com/cfernande1408/rogue-padcam/releases).
2. Install it with Vortex, or unzip it into
   `%USERPROFILE%\AppData\LocalLow\Owlcat Games\Warhammer 40000 Rogue Trader\UnityModManager\`
3. Start the game and choose to play with a controller.

Rogue Trader already includes Unity Mod Manager, so there is nothing else to install. Do not
use it together with any other camera mod.

## Works with

- [Cinematic Camera Controls](https://www.nexusmods.com/warhammer40kroguetrader/mods/981) by
  nublet088 (0.1.7 or 0.2.0): its camera handles dialogues and scenes, and Rogue PadCam handles third person. It is found
  automatically. Click R3 during a scene to switch between its close view, over the shoulder and isometric. The menu can also extend it to the isometric view and combat, or turn it off.
- [Living Faces](https://www.nexusmods.com/warhammer40kroguetrader/mods/982), by the same author,
  brings those close-ups to life. Optional.

## Known issues

- Levels are built to be seen from above. Looking up shows black where there is no roof.
- If the camera sits too close indoors, turn off wall collision in the menu.
- If something fails to load, the mod's options in Unity Mod Manager (Ctrl+F10) list the error.

## Building

.NET SDK and the game installed:

```powershell
dotnet build -c Release -p:GameDir="C:\Program Files (x86)\Steam\steamapps\common\Warhammer 40,000 Rogue Trader"
```

## Credits

- [SolemnScribe](https://github.com/SolemnScribe/ServoSkullArcaneEyeCameraControls) for Servo-Skull
  Camera Controls (MIT), whose source was the reference for how the game's camera works.
- wackyphill for [WrathCam](https://www.nexusmods.com/pathfinderwrathoftherighteous/mods/1331),
  the Wrath of the Righteous mod where this one started.
- nublet088 for Cinematic Camera Controls, and for agreeing to make both mods work together.
- The Unity Mod Manager and Harmony teams.

## Licence

MIT. See [LICENSE](LICENSE). Unofficial fan mod, not affiliated with Owlcat Games or Games Workshop.
