---
name: review-pass
description: The MODERN DRONE review checklist — project rule breaks (asmdefs, layers, generated scenes, hardcoded input, missing sources) plus ordinary correctness, judged against a diff. Load before reviewing a change in this repo.
when_to_use: Reviewing a diff or a set of changed files in this project before the change is accepted.
allowed-tools: Read, Grep, Glob, Bash
---

# Review pass

Get the diff first: `git diff`, or `git diff main...HEAD` for a branch.

## A. Project rule breaks (this repo's own rules, from CLAUDE.md)

1. **Assembly direction.** Core <- Damage/Drone/Video/Vehicles <- Missions/UI. Any new asmdef
   reference pointing backwards is blocking.
2. **Layers.** A new or changed physics layer must appear in both `Scripts/Core/GameLayers.cs`
   and TagManager. `Module` must stay query-only.
3. **Generated content edited by hand.** A changed `Scenes/*.unity`, a changed prefab, or a
   committed `*_Terrain.asset` is blocking — the builder in `Assets/_Project/Editor/` should have
   changed instead. In a worktree, a regenerated scene must not be committed at all.
4. **Hardcoded input.** A `KeyCode`, a raw axis name, or legacy `Input.` in gameplay or menu code.
   Pilot input goes through `ControlInput`; menus use the Input System.
5. **`ControlSettings` migration.** A new saved field without a `CurrentVersion` bump and a
   `Migrate()` line will silently load as default for existing players.
6. **Testability.** New damage/ballistics math inside a MonoBehaviour instead of plain C#.
7. **Tunables as constants.** A new magic number in code where a `Data/` ScriptableObject field
   belongs.
8. **FX data.** A new vehicle root without a `VehicleFxProfile`, or compartments without vents /
   hatches wired — `VehicleFxSetup.Validate` covers this; check the test still passes.
9. **Missing source.** A changed figure in flight physics, link/EW, damage, or vehicle/drone
   stats with no public source URL in a comment or the commit message, and not marked as a
   deliberately abstract balance number.
10. **Graph not updated.** Classes added, renamed or deleted with no `graphify update .` run.

## B. Correctness

Unity-specific things that bite here:

- Work done in `Update` that belongs in `FixedUpdate` at 250 Hz, or the reverse; `Time.deltaTime`
  where `Time.fixedDeltaTime` is meant.
- Allocation per physics tick (LINQ, `GetComponent`, boxing) on a path that runs 250 times a
  second.
- Null after a scene reload: cached references, static state that survives play mode.
- Division by zero / NaN propagation in ballistics and link math — a NaN in a transform kills the
  frame silently.
- Off-by-one in the 30 x 16 OSD grid.
- Coordinate and unit mix-ups: metres vs centimetres, degrees vs radians, mm of armour vs m.

## C. How to report

Every finding is a concrete failure: **inputs or state → wrong output or crash**, with
`file:line`. No style preferences, no "consider extracting".

Every check from A and B lands in exactly one place:

| the check | where it goes |
|---|---|
| fails because of this diff | BLOCKING |
| fails because of code the diff did not touch | PRE-EXISTING |
| an older defect the diff newly makes produce a wrong result | both: the diff's part BLOCKING, the cause PRE-EXISTING |
| passes | NOTHING FOUND IN, named |
| you could not run it | NOTHING FOUND IN, with why |

**A rule you checked and found kept is not a rule break.** Listing it under RULE BREAKS to show
you looked is the most common way this report goes wrong.

If the whole diff is clean, say it is clean and name what you checked. A review that invents
findings to look thorough is worse than no review.
