---
name: explore
description: How to find out how something works in the MODERN DRONE repo — code graph first, then targeted reads — and how to check public sources for real-world figures. Use before any change to game mechanics, vehicle/drone stats, or a system you have not read yet.
when_to_use: Answering "how does X work", "what calls X", "what breaks if I change X", or "what is the real figure for X".
allowed-tools: Read, Grep, Glob, Bash, WebSearch, WebFetch
---

# Explore

## 1. The graph first, when there is one

The repo carries a graphify knowledge graph of the game code in `graphify-out/` (generated, not
committed; scope set by `.graphifyignore`). Where it exists it answers "what touches this" in one
call where grep takes ten:

```bash
graphify query "<question>"
graphify explain "<Class>"
graphify path "<A>" "<B>"
```

`graphify-out/GRAPH_REPORT.md` names the hub classes — `VehicleDamageModel`, `MissionController`,
`DroneController`. A change to a hub is never local; read its dependents before you plan.

**`graphify-out/` is absent in every fresh worktree**, and often in the main checkout too: it is
generated and not committed. Building it is the orchestrator's job, in the main checkout — a
read-only worker never runs `graphify update .`.

So: try `graphify query` once. If it answers, use it. If the directory is missing or graphify is
not installed, go straight to Grep. That is the sanctioned route and not a degraded one — do not
report it, do not apologise for it, and write no preamble: the report format has no room for one.
The only thing you may never do is claim a graph you did not consult.

## 2. Then read, narrowly

- Code lives in `Assets/_Project/`, split by asmdef: Core <- Damage, Drone, Video, Vehicles <-
  Missions, UI. Editor tools in `Editor/`, tests in `Tests/EditMode` and `Tests/PlayMode`.
- Tunables are ScriptableObjects under `Assets/_Project/Data/` (warheads, armor, vehicles, drones) —
  a "number" question is usually answered by an asset, not by code.
- Scenes are generated. `Editor/*SceneBuilder.cs` and `Editor/VehicleCatalog.cs` are the truth,
  not the `.unity` files.
- Read the file at the line the graph or Grep gave you. Do not read whole large files to "get
  context" — but §5 binds: a line you never printed is a line you may not cite.

## 3. Report what covers it

Always find the existing tests for the area (`Assets/_Project/Tests/**`) and name them. A change
with no test covering it is a finding worth reporting.

## 4. Public sources are mandatory for mechanics and stats

Project rule (`CLAUDE.md`): before any change to flight physics, link/EW behaviour, damage rules,
or vehicle/drone characteristics, check public sources — docs, specs, reputable articles — and
carry the URL back so it lands in a commit message or a code comment.

- Keep numbers at the level of publicly reported figures.
- A figure chosen for balance rather than realism must be reported as deliberately abstract, so it
  gets marked as such in the code. Saying "no public figure exists for this" is a complete answer,
  not a failure.
- **Every figure in SOURCES carries a sentence quoted from the page you fetched.** No quote, no
  SOURCES entry. The quote is what tells a figure you read apart from one you remembered.
- **A page that 403s, times out, or returns an empty body was not read.** Its figure goes to
  UNKNOWN with the URL and what happened — never to SOURCES.
- **One source you opened beats two you cited.** Do not reach for a second URL to look thorough:
  an unread second link is what turns a sound brief into a wrong one.
- A forum post is not a source. A vendor's own page is a source for what the vendor claims, and
  must be reported as the vendor's claim, not as a measurement.

## 5. Cite only what you printed

"Do not invent" is a prohibition, not a method. The method:

- **Cite only a line you have printed in this session**, in Grep output or a Read. A number
  inferred from nearby output lands near the right symbol instead of on it.
- **Cite the single line a symbol is declared on, never a range.** A range is where a near miss
  hides: `DroneController.cs:269-273` reads as careful while the method sits at 220.
- Get the number from a search that prints it, then cite that number:

```bash
grep -n "TotalMass" Assets/_Project/Scripts/Drone/DroneController.cs
```

- A file path, a class name or a figure you did not verify is worse than "UNKNOWN". Write
  UNKNOWN.
