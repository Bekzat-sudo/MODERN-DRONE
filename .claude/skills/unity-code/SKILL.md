---
name: unity-code
description: The conventions any code change in the MODERN DRONE Unity project must follow — assembly layout, physics layers, generated scenes and prefabs, ScriptableObject data, control input, FX/substance data, and the graph update afterwards. Load before editing anything under Assets/.
when_to_use: Before writing or editing C# or data assets in this Unity 6 / URP project.
allowed-tools: Read, Edit, Write, Grep, Glob, Bash
---

# Writing code in MODERN DRONE

Unity 6000.6.2f1, URP, PC, single-player. All game content lives in `Assets/_Project/`.

## Assemblies and namespaces

Namespace is `ModernDrone.<Assembly>`. Dependency direction, which asmdefs enforce:

```
Core  <-  Damage, Drone, Video, Vehicles  <-  Missions, UI
```

Never add a reference that points backwards. If a type is needed in both directions, it belongs
in Core.

## Hard rules

- **Physics layers** are declared in `Scripts/Core/GameLayers.cs` and must match TagManager —
  an EditMode test checks this. The `Module` layer is query-only: no physical collisions.
- **Physics runs at 250 Hz** (`SimConstants.PhysicsHz`). Re-apply with the menu item
  `Modern Drone/Setup/Apply Project Settings`.
- **Scenes and prefabs are generated.** `Scenes/ProvingGround.unity` comes from
  `Modern Drone/Setup/Build Proving Ground Scene`; everything from
  `Modern Drone/Setup/Rebuild Everything`. Change the builder in `Assets/_Project/Editor/`,
  never the scene by hand. **Never commit scenes regenerated in a worktree** — the terrain GUIDs
  will not match the main checkout.
- **Terrain data** (`Scenes/*_Terrain.asset`) is generated and untracked.
- **Damage/ballistics math is plain C#** — no MonoBehaviour — so EditMode tests can call it.
- **Tunables are data**, not constants: ScriptableObjects under `Data/` (warheads, armor
  materials, vehicles, drones).
- **Input**: pilot settings live in `ControlSettings` (JSON at
  `Application.persistentDataPath/controls.json`). Use `ControlInput`; never hardcode a key or
  axis in gameplay code. Adding a saved field means bumping `CurrentVersion` and adding a line to
  `Migrate()`.
- **Menus use the Input System** (`Mouse.current`), never legacy `Input`.
- **OSD** is a 30 x 16 character grid (`OsdSettings`, Betaflight-style) in three profiles, drawn
  by `UI/FpvOsd.cs`, edited in `UI/OsdEditor.cs`.
- **Vehicles** are built in `Editor/VehicleCatalog.cs` with `VehicleKit`. When swapping in an
  imported model, keep the plate and module colliders — visuals are separate children.
- **Fires and detonations are data**: substances (`Data/Substances`), effect recipes (`Data/Fx`),
  sound banks (`Data/Sounds`), libraries in `Resources/`. Every vehicle root needs a
  `VehicleFxProfile`; check with `VehicleFxSetup.Validate` (an EditMode test runs it on every
  vehicle prefab).

## Sources

Any changed figure in flight physics, link/EW, damage, or vehicle/drone stats carries its public
source — a URL in a `//` comment on the line, or in the commit message. A number chosen for
balance is marked as deliberately abstract.

## Afterwards, always

```bash
graphify update .
```

from the repo root (`--force` only after deleting or merging classes).

## Scope

Do only the change you were briefed on. Anything else you notice goes in `docs/issues.md` as one
line — do not fix it, do not refactor around it.
