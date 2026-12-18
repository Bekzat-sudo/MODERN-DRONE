---
name: explore
description: How to find out how something works in the MODERN DRONE repo — code graph first, then targeted reads — and how to check public sources for real-world figures. Use before any change to game mechanics, vehicle/drone stats, or a system you have not read yet.
when_to_use: Answering "how does X work", "what calls X", "what breaks if I change X", or "what is the real figure for X".
allowed-tools: Read, Grep, Glob, Bash, WebSearch, WebFetch
---

# Explore

## 1. The graph comes before grep

The repo carries a graphify knowledge graph of the game code in `graphify-out/` (generated, not
committed; scope set by `.graphifyignore`). Use it first — it answers "what touches this" in one
call where grep takes ten:

```bash
graphify query "<question>"
graphify explain "<Class>"
graphify path "<A>" "<B>"
```

`graphify-out/GRAPH_REPORT.md` names the hub classes — `VehicleDamageModel`, `MissionController`,
`DroneController`. A change to a hub is never local; read its dependents before you plan.

If `graphify-out/` is missing, build it from the repo root with `graphify update .` (AST only,
no LLM, no API key). If graphify is not installed, say so in your report and fall back to Grep —
do not pretend you consulted the graph.

## 2. Then read, narrowly

- Code lives in `Assets/_Project/`, split by asmdef: Core <- Damage, Drone, Video, Vehicles <-
  Missions, UI. Editor tools in `Editor/`, tests in `Tests/EditMode` and `Tests/PlayMode`.
- Tunables are ScriptableObjects under `Assets/_Project/Data/` (warheads, armor, vehicles, drones) —
  a "number" question is usually answered by an asset, not by code.
- Scenes are generated. `Editor/*SceneBuilder.cs` and `Editor/VehicleCatalog.cs` are the truth,
  not the `.unity` files.
- Read the file at the line the graph gave you. Do not read whole large files to "get context".

## 3. Report what covers it

Always find the existing tests for the area (`Assets/_Project/Tests/**`) and name them. A change
with no test covering it is a finding worth reporting.

## 4. Public sources are mandatory for mechanics and stats

Project rule (`CLAUDE.md`): before any change to flight physics, link/EW behaviour, damage rules,
or vehicle/drone characteristics, check public sources — docs, specs, reputable articles — and
carry the URL back so it lands in a commit message or a code comment.

- Keep numbers at the level of publicly reported figures.
- A figure chosen for balance rather than realism must be reported as deliberately abstract, so it
  gets marked as such in the code.
- Two independent sources beat one. A forum post is not a source.

## 5. Never invent

A file path, a line number, a class name or a figure you did not verify is worse than "UNKNOWN".
Write UNKNOWN.
