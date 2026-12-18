---
name: test-runner
description: How to run the MODERN DRONE Unity EditMode and PlayMode test suites from the command line on this machine, read the NUnit results, and report failures honestly. Load before claiming anything about whether tests pass.
when_to_use: Running the Unity test suites, or checking whether the suite is currently green.
allowed-tools: Read, Grep, Glob, Bash
---

# Running the tests

Unity editor on this machine:
`C:/Program Files/Unity/Hub/Editor/6000.6.2f1/Editor/Unity.exe`

## The commands

Run from the repo root. `$PWD` must be the checkout you want tested (a worktree tests itself).

```bash
UNITY="C:/Program Files/Unity/Hub/Editor/6000.6.2f1/Editor/Unity.exe"
OUT="$PWD/Logs"; mkdir -p "$OUT"

"$UNITY" -batchmode -nographics -projectPath "$PWD" \
  -runTests -testPlatform EditMode \
  -testResults "$OUT/EditMode.xml" -logFile "$OUT/EditMode.log"
```

PlayMode is the same with `-testPlatform PlayMode` (and drop `-nographics` if a test needs a
render target).

## Sharp edges — read these before you blame the code

- **Never pass `-quit` together with `-runTests`.** Unity quits before the run finishes and you
  get an empty or missing results file. The run exits on its own.
- **One Unity per project path.** The Editor is normally open on the main checkout, so a run
  there will fail to take the lock. Run against the worktree path instead.
- **First run in a fresh worktree rebuilds `Library/`** — expect 5–15 minutes and a lot of log.
  Run it in the background and wait for the exit, do not poll the log.
- **Terrain assets are generated.** `TerrainBootstrap` skips batch mode, so PlayMode scenes that
  need terrain may need `GameBuild`'s regeneration path first.
- **PlayMode ticks while unfocused only if `PlayerSettings.runInBackground` is on.**
- Exit code 0 = all passed, 2 = tests failed, 3 = run failed. Do not read the exit code alone;
  read the XML.

## Reading the result

```bash
grep -o 'total="[0-9]*" passed="[0-9]*" failed="[0-9]*"' Logs/EditMode.xml | head -1
grep -B2 -A12 '<failure' Logs/EditMode.xml | head -80
```

Compile errors never reach the XML — they are in the log:

```bash
grep -n "error CS" Logs/EditMode.log | head -40
```

## What counts as a pass

Only a run that produced results with `failed="0"` and no `error CS` in the log. A run that
crashed, timed out, never started, or could not take the Editor lock is **did-not-run**, and you
report it as did-not-run. Paste failure assertions verbatim; never paraphrase them.
