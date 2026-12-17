# MODERN DRONE

**A single-player FPV strike-drone simulator for PC, built in Unity 6 (URP).**

You fly a first-person-view attack drone through an analog video feed, past electronic warfare, interceptor
drones and ground fire, and hit armoured vehicles where it hurts. The flight model follows a real FPV quad
running Betaflight; the link model tracks range, terrain and jamming; damage is resolved module by module
inside each vehicle. Every characteristic is either taken from public sources or explicitly marked as an
abstract gameplay value — see [PROCESS.md](PROCESS.md).

## Features

- **Physics-based quad flight** at 250 Hz: per-motor thrust and lag, Betaflight Actual Rates, rate PIDs,
  Acro / Angle modes, airmode mixer, battery voltage sag, payload mass and inertia.
- **Three drones:** a 7" long-range FPV, a heavy 10" (lifts the 4.5 kg PG-7VR tandem) and the **Hornet**
  fixed-wing one-way attack drone with a satellite link and an aircraft HUD.
- **Hangar:** swap batteries, cameras (analog, thermal 256 / 384 / 640), propellers, video transmitters
  (5.8 / 3.3 / 1.2 GHz) or fiber-optic spools (5 / 10 / 20 km); mass, thrust-to-weight, hover time and video
  range update live.
- **Link and EW:** analog video degrades with distance, terrain and foliage; EW stations jam video and control;
  failsafe on link loss; fiber drones ignore jamming but run out of cable.
- **Modular damage:** shaped-charge jet through armour layers, ERA, slat cages and nets, spall, fragments,
  internal modules (engine, ammo, fuel, crew stations), fires, ammo cook-off and turret toss.
- **Threats:** interceptor-drone teams, mobile fire groups with ZU-23-2 and DShK, convoys with smoke screens,
  inflatable decoys.
- **Nine missions** plus a proving ground, a recon-drone killcam replay with an x-ray view of the hit,
  a Betaflight-style OSD laid out by hand and a thermal night mission.
- **Main menu:** the pilot's workbench seen from above — the drone opens the hangar, the map the campaign,
  the goggles the proving ground, the transmitter the controls and the wrench the settings; every object on the
  table is outlined.
- **Controls:** RC transmitter over USB (with a calibration wizard), gamepad, keyboard + mouse; every action
  is rebindable.

## Missions

| # | Mission | Task |
|---|---|---|
| 1 | Tanks at the tree line | Three tanks, four sorties |
| 2 | EW cover | Silence the EW station; radio or fiber drones |
| 3 | Firing positions | Artillery and its tractors |
| 4 | Convoy | Stop a moving column under anti-drone nets |
| 5 | SAM site | Radar, launchers, SPAAG behind interceptor cover |
| 6 | Decoys | Find three real vehicles among inflatables |
| 7 | Night hunt | Thermal camera at night |
| 8 | Helicopter hunt | A Mi-28 between firing points |
| 9 | AD battery | An S-400 battery with Hornet fixed-wing drones |

## Requirements

- **Unity 6000.6.2f1** (Unity 6, Universal Render Pipeline)
- Windows PC; a recent GPU (development and benchmarks on an RTX 4070 SUPER at 1080p)
- **Git LFS** (models, textures and audio are stored in LFS)

## Getting started

```bash
git lfs install
git clone https://github.com/Bekzat-sudo/MODERN-DRONE.git
```

1. Open the folder in Unity Hub with Unity 6000.6.2f1.
2. On the first open the terrain assets are generated automatically (they are not in Git):
   `Editor/TerrainBootstrap` runs **Modern Drone ▸ Setup ▸ Rebuild Everything** once. This takes a few minutes.
3. Open `Assets/_Project/Scenes/MainMenu.unity` and press **Play**.

## Default controls

| Action | Keyboard + mouse | Gamepad (Mode 2) |
|---|---|---|
| Pitch / roll | Mouse (virtual stick) | Right stick |
| Throttle | W / S | Left stick |
| Yaw | A / D | Left stick |
| Arm / disarm | Space | RB / R1 |
| Flight mode (Acro / Angle) | M | LB / L1 |
| Camera tilt | ] / [ | D-pad up / down |
| Reset drone | R | View / Select |
| Restart mission | F5 | Y / △ |
| Pause | Esc | Menu / Options |

An RC transmitter (EdgeTX / OpenTX in joystick mode) is set up in the settings menu with the
calibration wizard. Rates, RC smoothing and camera angle are in the same menu. The OSD has its own editor:
elements are dragged across the 30 x 16 character grid (as in the OSD tab of Betaflight Configurator), each with
its own colour, size and blink, in three switchable profiles.

## Project layout

```
Assets/_Project/
  Scripts/          game code, one assembly per folder (namespace ModernDrone.<Assembly>)
    Core/           constants, layers, wind, sound propagation, shared utilities
    Drone/          drone controller, Flight/ (flight controller, mixer, battery, fixed-wing), input
    Damage/         armour penetration, damage solver, vehicle modules, combustion
    Video/          link model, jammers, video feed, graphics settings
    Vehicles/       vehicle effects, fires, hatches, helicopter flight, convoys
    Missions/       mission controller, drone link, warheads, interceptors, AA guns, killcam
    UI/             menus, hangar, OSD, HUD, settings
  Editor/           builders that generate prefabs and scenes (VehicleCatalog, MissionSceneBuilder, ...)
  Data/             ScriptableObjects: drones, parts, warheads, armour, substances, effects, sounds
  Tests/            EditMode and PlayMode tests
Tools/              Python and Blender scripts for the asset pipeline
```

Scenes and prefabs are **generated** by the editor builders — change the builder, not the scene.
Useful menus:

| Menu | Purpose |
|---|---|
| Modern Drone ▸ Setup ▸ Rebuild Everything | Regenerate all prefabs and scenes |
| Modern Drone ▸ Setup ▸ Apply Project Settings | Re-apply physics (250 Hz) and layer settings |
| Modern Drone ▸ Tools ▸ FX Polygon | Test bench for fires and detonations |
| Modern Drone ▸ Build ▸ Benchmark Player | Player build with frame-timing stats (`-benchmark`) |

## Tests

Open **Window ▸ General ▸ Test Runner** and run the EditMode (~109 tests: flight maths, link model, damage,
effects, settings) and PlayMode suites (closed-loop flight of the quad and the Hornet, effects freeze).

## Documentation

- [PROCESS.md](PROCESS.md) — illustrated explanation: how the drone flies, how the radio link works, which
  numbers are real and which are invented, and how AI was used.
- [docs/PROCESS-technical.md](docs/PROCESS-technical.md) — the same in full detail: formulas, every value with its
  source, the AI usage log.
- [CREDITS.md](CREDITS.md) — authors and licences of all third-party models, textures, sounds and fonts.
- [CLAUDE.md](CLAUDE.md) — conventions for contributors (and the AI agent).

## How it was made

Developed with **Claude Code** (Anthropic) as an AI pair-programmer: nearly every commit is co-authored by
Claude. Details, tools and limitations are in the [AI usage section](PROCESS.md#4-how-ai-was-used).

## Licensing and disclaimer

There is no licence file for the project code yet. Third-party assets keep their own licences
(see [CREDITS.md](CREDITS.md)); several 3D models are **CC BY-NC**, so the project as a whole may not be used
commercially.

This is a game. All technical data comes from openly published sources and is simplified; many values are
deliberately abstract. It is not a training tool and contains no non-public information.
