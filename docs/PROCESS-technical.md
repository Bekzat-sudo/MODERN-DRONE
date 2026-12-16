# MODERN DRONE — process document

How the simulation works, where its numbers come from, and how AI was used to build it.
This is the detailed version of [PROCESS.md](../PROCESS.md). Code references point at `Assets/_Project/`. Everything here can be checked against the source and the
commit history (`git log`): the project rule is that every mechanic or characteristic either cites a public
source in a code comment / commit message or is marked as an abstract gameplay value.

- [1. Flight model](#1-flight-model)
- [2. Link model (video / control / EW)](#2-link-model-video--control--ew)
- [3. Where the numbers come from](#3-where-the-numbers-come-from)
- [4. AI usage log](#4-ai-usage-log)

---

## 1. Flight model

### 1.1 Overview

The drone is a single Unity `Rigidbody` stepped at **250 Hz** (`SimConstants.PhysicsHz`; 8 solver iterations).
Each physics tick runs the same chain as a real FPV quad:

```
sticks ──► link (latency, failsafe) ──► flight controller ──► mixer ──► motors ──► forces on the rigid body
             DroneLink / DroneController   FlightController     QuadMixer   DroneController.Step
                                                                              ▲ battery sag (BatteryModel)
```

The maths lives in plain C# classes under `Scripts/Drone/Flight/` (no MonoBehaviour), so it is covered by
EditMode tests (`FlightMathTests`, `FixedWingTests`); closed-loop flight is checked by PlayMode tests
(`DroneFlightTests`, `HornetFlightTests`).

### 1.2 Flight controller (`FlightController.cs`, `RatesProfile.cs`, `PidController.cs`)

Modelled on **Betaflight**, the firmware most FPV strike drones run.

| Stage | What it does |
|---|---|
| RC smoothing | PT1 low-pass on the stick setpoints, default cutoff 12 Hz (Betaflight RC smoothing: ~10 Hz cinematic, ~20 Hz typical). |
| Rates | Betaflight **Actual Rates** (the default since 4.3): `rate = x·center + max(0, max − center)·|x|·(x⁵·expo + x·(1 − expo))`, ported from `betaflight/src/main/fc/rc.c applyActualRates()`. Default profile: centre 100 °/s, max 650 °/s, expo 0.6 (yaw 100 / 500 / 0.5). |
| Acro (default) | Sticks command body rates; no self-levelling. |
| Angle | Sticks command an attitude (max tilt 55°); the error between the commanded and current "up" vector becomes a body rate (gain 8, capped at 400 °/s). |
| Rate PID | One PID per axis on body rate. Output is an **angular acceleration** (rad/s²), multiplied by the inertia tensor to get torque. The I-term only integrates above 5 % throttle (no wind-up on the ground). |
| Arming | Arming rules and arm-block reasons as on Betaflight (throttle low, not crashed, not in failsafe); shown on the OSD. |

### 1.3 Mixer and motors (`QuadMixer.cs`, `DroneController.Step`)

- **Quad-X mixer in thrust space** with airmode-style saturation: if the differential (attitude) part does not
  fit in `0..maxThrust`, it is scaled to fit first and then the collective is shifted, so attitude authority is
  kept at zero and full throttle.
- **Throttle curve:** collective thrust = throttle² × max thrust (thrust ∝ rpm², rpm ∝ command).
- **Motor dynamics:** per-motor first-order lag on rotor speed, separate spool-up / spool-down time constants
  (7": 30 / 45 ms; 10": 40 / 60 ms). Motor command = √(desired thrust fraction).
- **Thrust** of each motor = available thrust × spin² × inflow factor, applied **at the motor position**
  (so the attitude torques come out of the physics, not out of a shortcut).
- **Propeller inflow loss:** thrust × clamp(1 − axial climb speed / prop pitch speed, 0.05, 1). Pitch speed is
  40 m/s on the 7" (35 m/s on the 10").
- **Yaw:** reaction torque = 0.016 m (10": 0.02 m) × thrust, sign by rotor direction.

### 1.4 Battery (`BatteryModel.cs`, `DroneConfig.LoadedThrustFraction`)

- Open-circuit voltage per cell from a state-of-charge curve (3.00 V empty … 4.20 V full, a generic
  Li-ion/LiPo blend), minus **internal-resistance sag** `I·R`.
- Available thrust scales with **(loaded voltage / full voltage)²**.
- Current follows prop power: P = Cₚ·ρ·n³·D⁵ and rpm ∝ V·command, so **I ∝ V²·command³** — a sagging pack draws
  less. The hangar's hover throttle, hover time and thrust-to-weight solve the same relation, so the numbers in
  the loadout screen match what the drone does in flight.
- Used capacity is integrated (mAh), state of charge drives the OSD battery symbol and warnings.

### 1.5 Mass, inertia and drag

- **Mass** = airframe + fitted parts (battery, camera, VTX or fiber spool) + warhead. Motors and props are fixed
  per drone model, so a heavier payload **lowers** thrust-to-weight and raises hover throttle — a 7" cannot lift
  the 4.5 kg tandem warhead, a 10" can (and the hangar says so).
- **Inertia:** principal moments per model, plus the payload as a uniform rod along the frame axis 5–6 cm below
  the centre of mass (parallel-axis theorem).
- **Drag:** quadratic body drag per body axis, F = −½·ρ·(Cd·A)·v·|v|, with ρ = 1.225 kg/m³ (sea level), plus a
  small quadratic angular drag.
- **Crash:** impact above 7 m/s destroys the drone; a warhead's contact fuze fires on impact.

### 1.6 Fixed-wing model — Hornet (`FixedWingAero.cs`)

Used only by the Hornet one-way attack drone (Mission 9). Standard small-UAV relations (Anderson,
*Introduction to Flight*):

- Lift **CL = CL₀ + a·α**, linear up to CLmax = 1.2, then a stall drop to 0.6·CLmax over 0.25 rad.
- Parabolic polar **CD = CD₀ + CL² / (π·e·AR)** (CD₀ 0.05, e 0.8, AR 8.8).
- Side force from sideslip, weathervane moments in pitch and yaw.
- Propeller thrust capped by static thrust at low speed and by shaft power at speed: T = min(T_static, P/V).
- The same rate/angle controller drives the control surfaces; their authority scales with dynamic pressure
  (full at 25 m/s). Launched in the air at cruise speed.
- Tuned so the model reproduces the published speeds: **dash 199 km/h, dive 238–284 km/h at 30–45°, stall
  ~69 km/h** (asserted in `FixedWingTests`).

### 1.7 What is deliberately not modelled

- Wind does not act on the drone (the `Wind` system moves smoke, fire and vegetation only).
- No ground effect, vortex ring state, prop wash, blade flapping or per-prop aerodynamics beyond the inflow loss.
- Constant sea-level air density and temperature.
- No ESC / motor thermal limits; motor current is an estimate scaled from max current per motor.
- The flight-controller loop runs at the physics rate (250 Hz), not at the real 4–8 kHz gyro loop; there are no
  gyro filters or sensor noise.

---

## 2. Link model (video / control / EW)

Pure rules in `Scripts/Video/LinkModel.cs` (tested by `LinkModelTests`); per-frame sampling, latency and
failsafe in `Scripts/Missions/DroneLink.cs` and `DroneController`. Link quality is two numbers, **video**
and **control**, both 0..1, shown on the OSD as VID and LQ.

### 2.1 Link types

| Type | Video / control | Latency | Limits |
|---|---|---|---|
| **Radio** (analog 5.8 GHz video + separate RC link) | Range, line of sight, jammers | 12 ms on a clean link → 180 ms on a poor one | Everything below |
| **Fiber optic** | Perfect until the spool runs out | 10 ms | Cable length; cable paid out along the **flown path** (not straight-line distance), so loops and turns use it up. Spool mass is added to the drone. Cable drawn on the ground behind the drone. |
| **Satellite** (Hornet, Starlink) | Perfect, no range limit, not affected by front-line FPV jammers | 50 ms (Starlink 25–60 ms) | — |

### 2.2 Radio link

For every frame:

1. **Distance falloff.** Video fades with a smoothstep from 1 200 m to 2 400 m; the control link from 3 000 m
   to 6 000 m (control is narrowband and outlasts analog video).
2. **Line of sight.** A ray from the operator antenna (2.5 m above the launch point) to the drone counts what
   it crosses: each **terrain** crossing ×0.3, each **tree / structure / vehicle hull** ×0.8 (max 6 counted),
   floor 0.08. Video takes the full multiplier; control takes its square root.
3. **Jamming.** Each `SignalJammer` jams video, control or both. Its level is full inside 30 % of its radius and
   fades (smoothstep) to zero at the radius. Several jammers combine as 1 − Π(1 − levelᵢ).
   A drone close to its operator has a stronger signal and is harder to jam: the jam level is scaled from 0.55
   at the operator to 1.0 at 600 m.
4. **Analog flicker.** Below 97 % video quality a slow Perlin noise modulates the picture (×0.8–1.05) —
   multipath is never steady.
5. **Latency** grows as control quality falls (12 → 180 ms), applied to stick inputs as a delay queue.

### 2.3 Failsafe

Control quality below **0.1** → the flight controller holds the last received sticks; after **0.5 s** of
loss the drone disarms (Betaflight-style failsafe) and falls.

### 2.4 Video transmitters (hangar parts)

Range scale relative to the stock 5.8 GHz 800 mW VTX = 10^(ΔFSPL/20) × √(P / 0.8 W), from free-space path loss
(107.7 dB at 5.8 GHz vs 94.0 dB at 1.2 GHz over 1 km):

| VTX | Video range × | Foliage multiplier |
|---|---|---|
| 5.8 GHz 800 mW (stock) | 1.0 | 0.80 |
| 5.8 GHz 2.5 W | 1.77 | 0.80 |
| 3.3 GHz 2 W | 2.8 | 0.87 |
| 1.2 GHz 1.5 W | 6.6 | 0.93 |

Fiber spools: 5 / 10 / 20 km, 0.55 / 1.0 / 1.9 kg.

### 2.5 EW station (`SignalJammer`, `JammerStation`)

The EW truck (R-330Zh-style shelter on a Ural-4320) jams both bands at strength 0.92 within 280 m. Its power
scales with the antennas that survive, and it goes silent without its generator — so it can be degraded
module by module, not only destroyed.

### 2.6 Video picture

`Art/Shaders/AnalogVideo.shader` (URP full-screen pass on the FPV camera only) turns the video number into
grain, snow, line jitter, tearing, sync roll, chroma shift and desaturation, and static / black on loss.
The frame is a 4:3 fisheye image with dark corners, like strike footage; thermal cameras have their own
pipeline (resolution, AGC, fixed-pattern noise, periodic shutter calibration).

---

## 3. Where the numbers come from

**Legend:** 🟢 public source · 🟡 derived from a source (calculated or measured) · 🔴 invented / abstract
gameplay value. Sources are also given next to each value in the code.

### 3.1 Flight

| Value | In game | Status | Source / reasoning |
|---|---|---|---|
| Rates formula, default profile | Actual Rates, 100 / 650 / 0.6 | 🟢 | Betaflight `rc.c applyActualRates()`; oscarliang.com/rates |
| RC smoothing cutoff | 12 Hz | 🟢 | Betaflight RC smoothing docs (~10 Hz cinematic, ~20 typical) |
| Physics / control loop rate | 250 Hz | 🔴 | Engine choice; real FCs run 4–8 kHz |
| PID gains, angle gain, max tilt | 18/6/0 etc., 8, 55° | 🔴 | Tuned for feel |
| 7" airframe mass | 0.47 kg | 🟢 | oscarliang.com 7" builds (~0.45–0.5 kg) |
| 7" stock battery | 6S2P 18650, 5 600 mAh, 0.60 kg | 🟢 | oscarliang.com/li-ion-battery-long-range |
| 7" motor KV | 1 300 KV | 🟢 | 2807 motors for 7" on 6S: 1 100–1 500 KV (shop listings) |
| 7" thrust-to-weight (bare) | 6.4 | 🟢 | unmannedtechshop.co.uk TWR/AUW guide, 7" reviews |
| 10" airframe mass | 0.86 kg | 🟢 | GEPRC Mark4 10" frame, T-Motor V3115 (116 g), SkyCraft RMD-10 (865 g) |
| 10" thrust per motor | 4.0 kgf (TWR 9) | 🟢 | T-Motor 3115 900 KV on 10" props: 3.5–4.6 kgf |
| 10" stock battery | 6S2P P45B, 9 000 mAh, 0.9 kg | 🟢 | Molicel P45B datasheet (4 500 mAh, ~70 g/cell) |
| Other batteries | LiPo / Li-ion / semi-solid | 🟢 / 🔴 | Energy densities from oscarliang.com, tattuworld.com; semi-solid mass is an estimate |
| Battery OCV curve | 3.0–4.2 V/cell | 🟡 | Generic Li-ion/LiPo curve |
| Internal resistance | 0.015–0.09 Ω per pack | 🔴 | Estimates per chemistry / configuration |
| Max current per motor | 35 A (7"), 60 A (10") | 🔴 | Estimate for the motor class |
| Motor time constants | 30–60 ms | 🔴 | Tuned |
| Yaw torque coefficient, prop pitch speed | 0.016–0.02 m, 35–40 m/s | 🔴 | Tuned |
| Drag areas, inertia | Cd·A 0.012–0.07 m², 0.009–0.05 kg·m² | 🔴 | Tuned for feel (lower 7" inertia fixed a "heavy" feel) |
| Camera uptilt | 7": 8°, 10": 0° | 🟡 | Measured on the 3D models' lenses |
| Thermal cameras | 256 / 384 / 640 cores, 60–73.5 g, 42–60° FOV | 🟢 / 🟡 | Caddx IRC-256SL, IRC-640CA, Caddx 384 specs; FOV = 2·atan(px·12 µm / 2f) |
| Crash speed | 7 m/s | 🔴 | Gameplay |
| Air density, g | 1.225 kg/m³, 9.81 m/s² | 🟢 | ISA sea level |

### 3.2 Payloads

| Value | In game | Status | Source |
|---|---|---|---|
| Shaped charge (PG-7 on FPV) | 2.2 kg | 🟢 | war-sanctions.gur.gov.ua/en/uav/486 |
| Tandem (PG-7VR) | 4.5 kg | 🟢 | en.wikipedia.org/wiki/RPG-7; 10" carries it — "Piranha 10" (www1.ru, 2024) |
| Fragmentation (OG-7V) | 1.35 kg | 🟢 | vmz.bg |
| Hornet HE-frag | 5 kg | 🟢 | root-nation.com |
| Hornet blast radius | 9 m | 🟡 | OG-7V radius scaled by cube root of mass |
| Penetration, blast damage, fragment penetration | — | 🔴 | Abstract balance values |
| Payload length / rod inertia | 0.2–0.4 m | 🔴 | Estimate |
| Contact fuze geometry | Two whiskers 10–12 cm ahead | 🟢 / 🔴 | Recovered-fuze teardown photos; docs.obriy.airforce (fires above ~7 m/s); exact dimensions illustrative |

### 3.3 Hornet (fixed-wing)

| Value | Status | Source |
|---|---|---|
| Span 2.2 m, length ~1.4 m, ~15 kg with ~5 kg payload, cruise 100–120 km/h, dash ~200, dive 200–300 km/h, 300–500 m altitude, Starlink link | 🟢 | euromaidanpress.com (2026-05-22), root-nation.com, thepage.ua |
| Wing area 0.55 m², polar, CL₀, lift slope, CLmax, static thrust 60 N, power 2.9 kW, inertia | 🔴 / 🟡 | Estimates chosen so the model reproduces the published speeds (checked by `FixedWingTests`); lift slope from 2π/(1 + 2/AR) |
| Battery 12S 30 Ah | 🟡 | Sized for the published ~2 h endurance |
| HUD layout | 🟢 | Published operator-screen footage (x.com/RALee85, April 2026) |
| Rates and rate damping | 🔴 | Autopilot-like abstract values |

### 3.4 Link and EW

| Value | In game | Status | Source / reasoning |
|---|---|---|---|
| Starlink latency | 50 ms | 🟢 | starlink.com (25–60 ms) |
| VTX range scaling | ×1.77 / ×2.8 / ×6.6 | 🟡 | Free-space path loss (oscarliang.com/fpv-frequency) + √power |
| Foliage multipliers by band | 0.80 / 0.87 / 0.93 | 🔴 | Abstract, follows the trend "lower frequency passes foliage better" |
| Fiber mass | 80 g/km + spool → 0.55 / 1.0 / 1.9 kg | 🟢 / 🔴 | store.uniteduav.com UOF10 (0.28 mm fibre); spool housing mass estimated |
| Spool lengths | 5 / 10 / 20 km | 🟢 | Typical fielded spools |
| Video range 1.2–2.4 km, control 3–6 km | — | 🔴 | Gameplay values (sized to the mission maps) |
| Terrain / foliage obstruction 0.3 / 0.8, floor 0.08 | — | 🔴 | Gameplay values |
| Jammer radius 280 m, strength 0.92, 30 % full-power core | — | 🔴 | Gameplay values |
| Near-operator jam resistance 0.55 → 1 over 600 m | — | 🔴 | Abstract, follows signal-to-jamming ratio |
| Latency 12 → 180 ms, failsafe 0.1 / 0.5 s | — | 🔴 | Gameplay values in the Betaflight style |

### 3.5 Threats and targets (summary)

| Value | Status | Source |
|---|---|---|
| Interceptor top speed 80 m/s | 🟢 | ~310 km/h reported for P1-SUN-class interceptors (pravda.com.ua, militarnyi.com, united24media.com) |
| Interceptor detection 350 m, turn rate, acceleration, 55 % kill per pass | 🔴 | Abstract |
| ZU-23-2 / DShK hit chances and ranges | 🔴 | Abstract; ranking from mvs.gov.ua, news.liga.net (shotguns rated above automatic weapons at 80–120 m) |
| Slat armour: ~60 % of RPG hits fail to fire | 🟢 | en.wikipedia.org/wiki/Slat_armor |
| Vehicle dimensions, fuel and ammo capacities (T-72B 705 L, 22+17 rounds; 2S19 1 300 L, 50 rounds; Pantsir 12 missiles…) | 🟢 | ru/en Wikipedia, GlobalSecurity, KMDB |
| Fuel flash points (diesel 52–96 °C, TS-1 28 °C) | 🟢 | DTIC ADA090129, OSTI 6344813, Wikipedia "Jet fuel" |
| Fire / fireball sizes | 🟢 | CCPS fireball, Baker / IATG 01.80, Babrauskas, Heskestad, Kawagoe relations (`FireScaling`) |
| Ammo detonation chances (T-72 50 %), jet → HE 35 %, module damage | 🔴 | Abstract; outcomes chosen from footage |

The full per-commit trail of sources is in `git log`.

---

## 4. AI usage log

### 4.1 Summary

The game was built with **Claude Code** (Anthropic's agentic coding tool), model **Claude Opus 5.5**, working
directly in this repository. **92 of the 94 commits** (all except the initial commit and one merge) carry a
`Co-Authored-By: Claude Opus 5.5` trailer. The development period was **24 Sep – 7 Oct 2026**.

This log is reconstructed from the commit history; it records what the AI did, not every prompt.

### 4.2 Division of work

| Human (project owner) | AI (Claude Code) |
|---|---|
| Game concept, scope and priorities; milestone order | Architecture (asmdefs, data-driven ScriptableObjects, editor builders) |
| Playtesting and feel feedback (e.g. the drone felt heavy, ground fire too strong) | All C# gameplay, physics, UI and editor code; shaders |
| Acceptance of each milestone / feature | EditMode / PlayMode tests (≈109 + 17 at the end) |
| Choice of assets and visual direction | Web research of public sources for every mechanic and number |
| Project rules in `CLAUDE.md` (verify against sources; mark abstract values) | Asset pipeline scripts: Blender (Python, headless), texture / foliage / audio tools |
| | Commit messages with sources and test results |

### 4.3 Tools the AI used

- **Claude Code** with file editing, shell, Unity editor menus and test runner, Git.
- **Web search / page reading** for public sources (specs, manufacturer pages, Wikipedia, defence press, DTIC /
  OSTI reports, Betaflight source). Required by the project rule in `CLAUDE.md`.
- **Blender** driven by Python scripts in `Tools/Blender/` (model import and clean-up, LODs, hatch cutting,
  texture baking, Mantaflow smoke/fire flipbooks).
- **Python tools** in `Tools/` for procedural textures (ground, foliage), GLB texture extraction, audio
  preparation.
- **Sketchfab Download API** for CC-licensed models (all listed in `CREDITS.md`).
- **graphify** — a code knowledge graph the AI consults before and updates after each code change.
- Several **parallel Claude Code sessions** on separate branches (e.g. the VFX rework and the UI redesign), merged
  back into `main`.

### 4.4 Timeline

| Date (2026) | Commits | Work |
|---|---|---|
| 24 Sep | M0–M3 | Project skeleton, 250 Hz physics; flight model, Betaflight-style FC, input, OSD; modular damage system; first playable mission, killcam, menus, control settings |
| 25 Sep | M4–M7 + content | Video link, EW, fiber drones; vehicle catalogue, decoys, cages; interceptor drones, convoys; Missions 2–8; thermal night camera; real 3D models (T-72B3, BMP-3M, Pantsir, S-400, Mi-28…); payload mass and inertia; combustion model |
| 29 Sep | Hangar | Swappable parts (batteries, cameras, props, VTX / fiber) with physics; tactical-tablet UI |
| 30 Sep | Look & feel | Sound physics, explosion VFX, Betaflight OSD, killcam replay, terrain / trees / village, graphics settings, benchmarks and performance work |
| 2 Oct | VFX & data | Data-driven fires and detonations (substances, effect recipes, sound banks), UI redesign, real models for the last placeholders, decoys from real models |
| 5–6 Oct | Accuracy pass | Drone, warhead, spool and camera masses re-checked against sources; motor current vs voltage sag; 10" thrust from motor data; tree hitboxes |
| 7 Oct | Hornet | Fixed-wing model, satellite link, aircraft HUD from footage, Mission 9; texture compression |

### 4.5 Known limitations of the AI-assisted process

- Sources were found and read by the AI and are cited so that they can be re-checked; a citation is only as
  good as the AI's reading of the page. One case was caught
  and corrected in the history: a T-72 track pitch first cited to Wikipedia without checking was replaced
  by the KMDB figure (137 mm) in commit `0bd63cd`.
- Early balance values were sometimes wrong by a large factor and fixed later when re-checked (warheads were
  2–5× too light until `c6c9bf0`; the 10" lacked the thrust to lift a tandem warhead until `2a06061`).
- No generative-AI images, sounds or 3D models are shipped. One model briefly went through an AI 3D tool
  (Tripo) re-export, which lost textures and was replaced by the original Sketchfab file (`e320b36`). Art is
  from CC-licensed libraries (Sketchfab, Poly Haven, Freesound) or generated procedurally by our own scripts.
