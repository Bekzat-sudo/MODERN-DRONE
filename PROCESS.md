# MODERN DRONE — how it works

A short, illustrated explanation of the simulator: how the drone flies, how its radio link behaves, which
numbers come from real-world sources and which were made up for gameplay, and how AI was used to build it.

Every formula and every source is in the detailed version: **[docs/PROCESS-technical.md](docs/PROCESS-technical.md)**.

**Contents:** [1. Flight](#1-how-the-drone-flies) · [2. Radio link](#2-how-the-radio-link-works) ·
[3. Real vs invented numbers](#3-real-numbers-and-invented-numbers) · [4. AI usage](#4-how-ai-was-used)

---

## 1. How the drone flies

### The short version

The drone is **not animated**: it is a physical object, and it flies because four motors push it up.
The game runs this loop **250 times a second**:

![One physics tick: pilot → radio link → flight controller → mixer → motors → physics](docs/images/flight-pipeline.svg)

1. **The pilot** moves the sticks (on an RC transmitter, a gamepad or mouse and keyboard).
2. **The radio link** delivers the command with a small delay. If the link is lost for half a second the drone
   disarms and falls, the same as a real FPV drone.
3. **The flight controller** works like **Betaflight**, the firmware most real FPV drones run. It turns
   stick positions into "rotate this fast" and keeps correcting with a PID controller, using the gyro reading
   of how fast the drone is actually rotating.
4. **The mixer** splits that into four motor commands: to roll right, the left motors push harder.
5. **The motors** need a moment to spin up, so the drone reacts quickly but not instantly.
6. **Physics** applies each motor's thrust at its own position on the frame, plus weight and air drag.

### The forces

![Forces on the quadcopter: thrust at each motor, weight, air drag, yaw torque, payload](docs/images/drone-forces.svg)

- **Thrust:** each motor pushes along the drone's "up" direction. To fly forward the drone tilts, so part of
  the thrust points forward.
- **Weight:** frame + battery + camera + video transmitter + **warhead**. The warhead also makes the drone slower
  to rotate, so a loaded drone feels heavy.
- **Air drag:** grows with the square of the speed and limits top speed.
- **Battery:** the voltage drops under load and as the pack drains, and the motors lose thrust with it.
  A fresh pack feels punchy; an empty one feels lazy.

### Why it matters in the game: can it lift the warhead?

The motors are fixed for each drone, so every extra kilogram eats into the thrust reserve. The hangar shows
these numbers before take-off:

![Thrust-to-weight of the 7-inch and 10-inch drones with each warhead](docs/images/thrust-to-weight.svg)

The light **7"** drone carries a fragmentation or shaped-charge grenade, but it **cannot lift the 4.5 kg tandem
warhead**. You need the **10"** for that, the same as on the real front line.

### The fixed-wing drone (Hornet)

Mission 9 has the **Hornet**, a fixed-wing strike drone. It has a wing that creates lift, stalls if it flies too
slowly, and a propeller that pushes it forward. We did not have its real design data, so we picked the wing
and motor values so that the model flies at the **publicly reported speeds**:

![Hornet published speeds vs the model](docs/images/hornet-speeds.svg)

### Simplified on purpose

Wind does not push the drone, there is no ground effect, and the flight controller runs at 250 Hz instead of
the 4–8 kHz of real hardware. Air density is fixed at sea level.

---

## 2. How the radio link works

Each drone uses one of three links. You choose it in the hangar:

| | 📡 Radio (analog video) | 🧵 Fiber optic | 🛰️ Satellite (Hornet only) |
|---|---|---|---|
| **Range** | Video fades out at 1.2–2.4 km | As long as the cable: 5, 10 or 20 km | Unlimited |
| **Hills and trees** | Block the signal | Don't matter | Don't matter |
| **Jamming (EW)** | Jammed | Immune | Immune to front-line jammers |
| **Delay** | 12 ms, up to 180 ms when the signal is weak | 10 ms | 50 ms |
| **Downside** | Easy to lose | The spool is heavy (0.55–1.9 kg); the cable runs out along the path you fly, loops included | — |

### Distance

![Radio link quality vs distance](docs/images/link-range.svg)

The video picture goes first, at 1.2–2.4 km. The control link lasts much longer (3–6 km), so the pilot can still
steer a drone they can barely see. More powerful or lower-frequency video transmitters, which you can fit in the
hangar, stretch the video curve by **×1.8 to ×6.6**. The factors come from radio physics (free-space path loss).

### Line of sight

![Line of sight: hills and trees between the operator and the drone weaken the signal](docs/images/line-of-sight.svg)

The game draws a line from the operator's antenna to the drone and counts what it passes through. A **hill**
leaves 30 % of the signal; each **tree, building or vehicle** leaves 80 %. The analog video suffers most;
the control link holds up better. Flying low behind a tree line can cost the picture.

### Jamming (EW)

![EW station jamming level by distance](docs/images/jammer.svg)

An EW station jams both video and control. It is strongest up close and fades out at 280 m. You can weaken it
by destroying its antennas, silence it by destroying its generator, or ignore it by flying a fiber-optic drone.
As the signal gets weaker the picture fills with snow, rolls and tears like real analog FPV footage, then
turns into static.

---

## 3. Real numbers and invented numbers

The project has one rule: **every number either comes from a public source, or it is marked as invented.**

- 🟢 **Public source:** manufacturer specs, Wikipedia, news reports, Betaflight source code.
- 🟡 **Derived:** calculated from a public source (e.g. range from radio physics) or measured on a 3D model.
- 🔴 **Invented:** a gameplay value, tuned until it plays well. Real data is unknown or secret.

![How many numbers in each area come from sources vs are invented](docs/images/sources.svg)

### 🟢 From public sources (examples)

| What | Value | Source |
|---|---|---|
| Stick-to-rotation formula | Betaflight "Actual Rates" | Betaflight source code |
| 7" drone frame | 0.47 kg, 6-cell Li-ion battery 0.6 kg | oscarliang.com builds |
| 10" drone motors | 4.0 kg of thrust each | T-Motor 3115 test data |
| Warheads | PG-7 2.2 kg, PG-7VR tandem 4.5 kg, OG-7V 1.35 kg | Ukrainian intelligence UAV catalogue, Wikipedia, manufacturer |
| Thermal cameras | 60–73.5 g, 256 to 640 pixels | Caddx specifications |
| Fiber cable | 80 g per km | Manufacturer listing |
| Hornet | 2.2 m wingspan, 15 kg, 100–120 km/h cruise, Starlink | Ukrainian news reports (2026) |
| Starlink delay | 25–60 ms | starlink.com |
| Interceptor drone speed | ~310 km/h | Ukrainian news reports (2026) |
| Vehicle fuel and ammunition | e.g. T-72B: 705 L, 22 + 17 rounds | Wikipedia, GlobalSecurity |

### 🔴 Invented for gameplay (examples)

| What | Why it is invented |
|---|---|
| Video range 1.2–2.4 km, control 3–6 km | Sized to fit the mission maps |
| How much hills and trees block the signal | Real values depend on the terrain and the radio; we picked a simple rule |
| EW station radius (280 m) and strength | Real jammer specifications are not public |
| PID gains, motor response time, drag | Tuned until the drone felt right to fly |
| Chance that an ammunition fire blows the turret off (50 %) | Chosen from combat footage, not measured |
| Interceptor turn rate and kill chance, AA gun accuracy | Not public; tuned for balance |
| Damage and armour penetration values | Abstract balance numbers |

The full list, with a source for every 🟢 value, is in the
[detailed document](docs/PROCESS-technical.md#3-where-the-numbers-come-from).

---

## 4. How AI was used

**Yes, AI was used, heavily.** The game was built with **Claude Code** (Anthropic's AI coding assistant,
model Claude Opus 5.5) working in this repository. **92 of the 94 commits** are marked as co-authored by Claude.

![Development timeline: commits per day](docs/images/timeline.svg)

### Who did what

| 👤 Human (project owner) | 🤖 AI (Claude Code) |
|---|---|
| The idea, the scope and what to build next | Wrote the code: flight model, damage, link, missions, menus, shaders |
| Played the game and gave feedback | Wrote the automated tests (about 125) |
| Accepted or rejected each feature | Searched the internet for public sources for each number |
| Set the rules: check every number against public sources, mark invented values | Wrote the scripts that prepare 3D models, textures and sounds |
| | Wrote the commit messages, with sources and test results |

### Tools the AI used

- **Claude Code**: editing code, running Unity's tests, Git.
- **Web search**: specs, manufacturer pages, news, research reports.
- **Blender** controlled by Python scripts: cleaning up 3D models, cutting hatches, baking smoke and fire.
- **Python scripts**: procedural textures, sound preparation, the figures in this document
  (`Tools/docs_figures.py`, which draws the charts from the game's own numbers).
- **Several AI sessions in parallel** on separate branches (for example the effects rework and the menu
  redesign), merged afterwards.

### What was *not* made by AI

The 3D models, sounds and HDRI skies come from free libraries (Sketchfab, Poly Haven, Freesound) under their
own licences ([CREDITS.md](CREDITS.md)). No AI-generated images, sounds or models are in the game.

### Honest limits

- The AI found and read the sources itself. Each one is cited so that anyone can check it.
- Some mistakes were caught and fixed later in the history. Warheads were first 2–5 times too light, the 10"
  could not really lift the tandem warhead, and one source was cited without checking it.
