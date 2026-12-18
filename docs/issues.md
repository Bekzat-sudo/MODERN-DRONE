# Issues

Things a worker noticed but was not briefed to fix. One line each. Workers append here instead of
widening their own scope; the orchestrator decides what gets picked up.

<!-- Format: - [ ] <file:line or area> — <what is wrong> — <found by, date> -->

- [ ] `docs/` — no automated check that `progress.md` is updated at the end of a session — orchestra setup, 2026-12-17
- [ ] `.claude/` in a worktree — does a worktree read its OWN `.claude/`, or the main checkout's? The configuration loads now (see `decisions.md`, 2026-12-19), but only after the main checkout was pulled, so this is still unmeasured. It matters: edit `.claude/` inside a worktree and the change may never apply. To settle it: put an agent file in a worktree's `.claude/agents/` and nowhere else, start a session there, see whether it dispatches. A `claude -p` probe cannot stand in — the stored OAuth session is expired and only `claude auth login` in a terminal fixes it — orchestra probes, 2026-12-19
- [ ] `Assets/_Project/Scripts/UI/CampaignMapLayout.cs` — reported by the smoke run's review brief and not independently confirmed here: `KeepGround` scores Mission_09 highest (0.536 vs Mission_01's 0.390) and anchors the ground to the one launch point eight of nine missions are not plotted from, for a reported 880 m error. Commit `5b7c1d4` claims the map "cannot drift from the land that is flown over" — orchestra smoke run, 2026-12-18
