# Zombie Survival

A first-person, wave-based zombie survival shooter written from scratch in **C# and MonoGame**.

Hold out against waves of zombies that tear through window barricades. Spend points on doors, wall weapons and mystery boxes, repair planks, climb to the upper floor to power up the generator, then fight your way to the roof and escape by helicopter.

There are **no asset files**: every texture, 3D model, sound effect and the HUD font is generated in code when the game starts.

> **Status:** hobby project. The map, weapons and numbers are all easy to tweak (see [Tuning](#tuning)).

---

## Contents

- [Features](#features)
- [Requirements](#requirements)
- [How to launch it in Visual Studio](#how-to-launch-it-in-visual-studio)
- [Other ways to run it](#other-ways-to-run-it)
- [Controls](#controls)
- [How to play](#how-to-play)
- [Weapons](#weapons)
- [The map](#the-map)
- [Settings](#settings)
- [Tuning](#tuning)
- [Project structure](#project-structure)
- [How it works](#how-it-works)
- [Troubleshooting](#troubleshooting)
- [License](#license)

---

## Features

**Combat**
- Headshots kill any zombie instantly; body shots do weapon damage
- Aim down sights with the right mouse button (zoom, tighter spread, slower movement, scope overlay on the sniper)
- Recoil: the view kicks up and sideways with every shot, settles back, but part of the climb stays so you have to pull down
- Movement inaccuracy: you are accurate standing still and sloppy while running or jumping. Acceleration-based movement means **counter-strafing** (tapping the opposite key) stops you faster so you can shoot accurately sooner
- The crosshair gap shows your real current spread
- Knife with a forward stab and a flashy inspect animation

**Zombies**
- Spawn in the yard and tear down barricades plank by plank (slowly)
- Flow-field pathfinding across three levels (ground floor, upper floor, roof) with proper stair climbing
- They route around obstacles, through doorways and through the windows you leave open
- Verlet-physics ragdolls when they die
- Blood splatter on the walls behind them and on the floor

**World**
- A two-floor building plus a roof, with buyable doors, electric doors, a generator, weapon boxes, wall weapons and barricades
- The generator spawns in a **random upper-floor room each game**
- Stairs to the roof and a helicopter to escape in

**Presentation**
- Procedural textures with baked bump shading: brick, plaster, concrete, wood floors, tiles, diamond-plate, rusty containers, crates, carpet and more
- Fully synthesized sound: gunshots per weapon, footsteps, groans, doors, generator hum, helicopter, ambience (with positional audio)
- Weapon sway, view bobbing, landing dip, muzzle flash, detailed box-built weapon models
- Menu screen, pause menu, settings (FPS limiter, VSync, volume, fullscreen), borderless fullscreen by default

---

## Requirements

| What | Version |
| --- | --- |
| Operating system | Windows 10 / 11 (MonoGame DesktopGL also supports Linux and macOS, but this project is set up for Visual Studio on Windows) |
| IDE | **Visual Studio 2022** with the **".NET desktop development"** workload |
| SDK | **.NET 8 SDK** (installed with that workload on current Visual Studio 2022 versions) |
| Internet | Needed **once**, so NuGet can download MonoGame on the first build |
| Graphics | Any GPU with OpenGL 3.x support |

---

## How to launch it in Visual Studio

### 1. Install the tools (once)

1. Download **Visual Studio 2022** (the free *Community* edition is fine) from the Visual Studio website.
2. In the installer, tick the **".NET desktop development"** workload and install.
3. If you are unsure you have .NET 8, open a terminal and run `dotnet --list-sdks`. You need a line starting with `8.`. If not, install the **.NET 8 SDK** from Microsoft.

### 2. Get the code

Clone the repo or download it as a ZIP and extract it:

```
git clone https://github.com/<your-name>/<your-repo>.git
```

### 3. Open the project

1. Start Visual Studio.
2. Choose **File → Open → Project/Solution…**
3. Select **`ZombieSurvival/ZombieSurvival.csproj`** and click **Open**.

*(Visual Studio opens a `.csproj` directly. If you want a solution file, use **File → Save All** and it will offer to create `ZombieSurvival.sln`.)*

### 4. Restore and build

Visual Studio restores the NuGet package **MonoGame.Framework.DesktopGL** automatically when the project loads. If it does not:

- **Right-click the project in Solution Explorer → Restore NuGet Packages**, or
- **Build → Rebuild Solution**

Make sure the toolbar shows **Debug** (or **Release**) and **Any CPU**.

### 5. Run it

- Press **F5** to start with the debugger, or
- Press **Ctrl + F5** to start without the debugger (slightly faster and smoother)

The game opens in **borderless fullscreen** on the main menu. Click **START GAME**.

> **Tip:** for the best frame rate, switch the toolbar from **Debug** to **Release** before pressing Ctrl + F5. Debug builds with the debugger attached run noticeably slower.

> **Tip:** press **Esc** in game to pause, which also releases the mouse so you can get back to Visual Studio. **F11** toggles between borderless fullscreen and a 1280x720 window.

---

## Other ways to run it

**From a terminal** (from the repo root):

```
dotnet run --project ZombieSurvival -c Release
```

**Build a standalone copy** you can hand to a friend (no .NET install required on their PC):

```
dotnet publish ZombieSurvival -c Release -r win-x64 --self-contained -o publish
```

Then run `publish/ZombieSurvival.exe`.

---

## Controls

| Key / button | Action |
| --- | --- |
| **W A S D** | Move |
| **Mouse** | Look |
| **Shift** | Sprint (very inaccurate while sprinting) |
| **Space** | Jump |
| **Left click** | Fire / stab |
| **Right click (hold)** | Aim down sights |
| **R** | Reload |
| **1 / 2 / 3** or **mouse wheel** | Switch weapon (1 and 2 are guns, 3 is the knife) |
| **Y** | Inspect the knife (with the knife equipped) |
| **F** | Interact: open doors, weapon box, wall weapons, take a weapon |
| **F (hold)** | Repair a barricade, switch on the generator, board the helicopter |
| **Esc** | Pause |
| **F11** | Toggle borderless fullscreen / window |
| **Enter** | Restart after game over or after escaping |

---

## How to play

**Goal:** survive, buy your way to the stairs, find and switch on the generator, then get to the roof and board the helicopter.

1. **You start with just a Glock** and 300 points in the south start hall. Zombies arrive through the barricaded openings in the outer wall.
2. **Earn points** by shooting and killing zombies and by repairing barricades:

   | Action | Points |
   | --- | --- |
   | Hit a zombie | 2 |
   | Body kill | 20 |
   | Headshot kill | 40 |
   | Knife kill | 50 |
   | Repair a plank | 5 |

3. **Spend points** (press **F** while looking at the thing):
   - **Doors** open new areas (500 – 1500 points each)
   - **Wall weapons** sell guns, or refill ammo for half price if you already own that gun
   - **Weapon boxes** (950 points) give a random gun. Press **F** again within about 12 seconds to take it
4. **Hold F at a broken window** to put planks back. Zombies will have to tear them down again, which buys you time.
5. **Find the stairs** up to the upper floor (in the west offices).
6. **Find the generator.** It is in a different upper-floor room every game. **Hold F** next to it for 3 seconds to switch it on. All electric doors open, including the one in front of the stairs to the roof.
7. **Reach the roof** (stairs in the north reactor room), walk to the helicopter and **hold F** to board. You escape.

Dying ends the run, and **Enter** starts a new one.

**Tips**
- Stand still, counter-strafe or aim before you shoot; running makes shots spread out
- Aim for the head. Every headshot is an instant kill
- Weapon ammo is topped up by one magazine at the start of each wave
- Keep a barricade repaired near where you are fighting. Zombies spend several seconds on each plank
- Zombies follow you up and down stairs, so stairs are a good place to retreat but not to hide

---

## Weapons

| Slot / source | Weapon | Notes |
| --- | --- | --- |
| Start | **Glock** | Semi-auto pistol, 17 rounds |
| Weapon box | **Magnum** | Revolver, 6 rounds, heavy hits and heavy recoil |
| Wall, 1000 | **SMG** | Fast fire, 32 rounds |
| Wall, 1800 | **Rifle** | Full-auto, 30 rounds, balanced |
| Wall, 1200 | **Shotgun** | 8 pellets per shot, pump action |
| Wall, 2500 | **LMG** | 100 rounds, long reload, big recoil |
| Weapon box | **Sniper** | Bolt action, 5 rounds, scope overlay when aiming |
| Slot 3 | **Knife** | Stab and inspect animations |

You can carry **two guns plus the knife**. Buying or taking a third gun replaces the one in your hands. Taking a gun you already own refills it.

---

## The map

```
   north
   NW depot     |  Reactor        |  NE hangar
   West offices |  Centre         |  East labs
   SW storage   |  START HALL     |  SE garage
   south
```

- **Ground floor:** nine rooms joined by buyable doors and electric doors. 13 barricaded openings in the outer wall are where zombies come in.
- **Upper floor:** the same layout with open doorways. The generator is in one of seven rooms, chosen at random every game.
- **Roof:** reached by stairs behind an electric door in the reactor room. The helipad and helicopter are here.
- Weapon boxes are in four rooms, and wall weapons are on four walls.

---

## Settings

Open **SETTINGS** from the main menu or pause menu. Click an entry or use **A / D** (or the left/right arrows) to change it.

| Setting | Notes |
| --- | --- |
| **FPS limit** | 30, 60, 90, **120 (default)**, 144, 165, 240 or unlimited |
| **VSync** | Off by default. A limit above your monitor's refresh rate only works with VSync **off** |
| **Show FPS** | On-screen frame counter |
| **Fullscreen** | Borderless fullscreen on / off |
| **Volume** | Master volume in 10% steps |

Settings are saved to **`settings.cfg`** next to the game executable.

---

## Tuning

Almost everything is a number in the code:

| What | Where |
| --- | --- |
| Weapon damage, magazine size, spread, recoil, fire rate, prices | `Defs` array in `Weapons.cs` |
| Points per kill, hit, repair and starting points | `Pts...` constants at the top of `ZombieGame.cs` |
| Door prices | the `AddDoor(...)` lines in `BuildWorld` in `Map.cs` |
| Number of zombies per wave and spawn rate | `StartWave` and `UpdateWaves` in `Zombies.cs` |
| Zombie health, speed, plank tearing time | `SpawnZombie`, `UpdateBarricadeZombie` in `Zombies.cs` |
| Health regeneration | the end of `UpdatePlaying` in `ZombieGame.cs` |
| Map layout, props, barricades | `BuildWorld` in `Map.cs` |
| Weapon models | `DrawWeaponModel` in `Weapons.cs` |

---

## Project structure

```
ZombieSurvival/
  ZombieSurvival.csproj   project file (net8.0, MonoGame.Framework.DesktopGL)
  Program.cs              entry point
  ZombieGame.cs           game class: settings, frame limiter, state machine, player movement, drawing
  Map.cs                  the building: rooms, stairs, roof, doors, barricades, generator, boxes, interactions
  Navigation.cs           flow-field pathfinding, collision, line of sight, floor heights
  Zombies.cs              waves, zombie AI, barricades, stairs, ragdolls
  Weapons.cs              weapon stats, shooting, recoil, aiming, knife, all weapon models
  Blood.cs                blood decals on walls and floors
  Audio.cs                sound synthesizer and playback
  Hud.cs                  HUD, menus, settings screen
  TextureFactory.cs       all procedural textures
  MeshBuilder.cs          box and cylinder mesh generation
  PixelFont.cs            built-in 5x7 bitmap font
  Types.cs                shared data types
```

---

## How it works

- **Rendering:** MonoGame `BasicEffect` with directional lighting, per-pixel lighting and fog. The static map is baked into a few vertex buffers (one per texture); characters and weapons are built from textured boxes.
- **Textures:** generated at startup from layered value noise, with a fake bump-lighting pass baked into each texture and a full mip chain.
- **Movement:** acceleration-based, with a separate vertical pass that finds the highest floor or stair surface under you. Walls and props are axis-aligned boxes with height ranges.
- **Pathfinding:** a Dijkstra flow field per level, centred on the player, refreshed a few times a second. Zombies walk downhill on it. Stairs are handled as portals between the levels.
- **Ragdolls:** 13 point masses joined by distance constraints, integrated with Verlet steps.
- **Shooting:** hit-scan rays against zombie hit boxes and map boxes. Head boxes kill instantly.
- **Audio:** sounds are synthesized into PCM buffers at startup (filtered noise, sine thumps, formant "voices") and played as MonoGame `SoundEffect`s with simple distance and pan.

---

## Troubleshooting

| Problem | Fix |
| --- | --- |
| **NuGet package not found / build errors about `Microsoft.Xna.Framework`** | You are offline or the package did not restore. Connect to the internet and use **Build → Rebuild Solution** or right-click the project → **Restore NuGet Packages** |
| **"The framework 'Microsoft.NETCore.App' version 8 was not found"** | Install the **.NET 8 SDK / runtime** |
| **The project does not open or says a workload is missing** | Re-run the Visual Studio installer and add **".NET desktop development"** |
| **Black screen or crash on start** | Update your graphics drivers (OpenGL 3.x is required) |
| **Low frame rate** | Build in **Release** and run with **Ctrl + F5**. Turn VSync off, or lower the FPS limit |
| **Frame rate stuck at your monitor's refresh rate** | Turn **VSync** off in Settings |
| **No sound** | The game continues silently when no audio device is found. Check your default playback device and the Volume setting |
| **Mouse is stuck inside the game window** | Press **Esc** to pause, which releases the mouse |
| **Window is the wrong size** | Press **F11** to toggle between borderless fullscreen and a window |

## Working on

The game is still in BETA and we are currently working on fixing all the bugs and improve your experience. We are happy to hear your feedback.

---

## License
All textures, models and sounds are generated by the game's own code; there are no third-party assets. The game depends on [MonoGame](https://monogame.net), which has its own license.
