# Issues

Things a worker noticed but was not briefed to fix. One line each. Workers append here instead of
widening their own scope; the orchestrator decides what gets picked up.

<!-- Format: - [ ] <file:line or area> — <what is wrong> — <found by, date> -->

- [ ] `docs/` — no automated check that `progress.md` is updated at the end of a session — orchestra setup, 2026-12-17
- [ ] `.claude/` — the project's agents, skills and settings are not discovered: a session started in the worktree sees `CLAUDE.md` but registers none of the four agents and none of the five skills, and `CLAUDE_CODE_SUBAGENT_MODEL` is unset in its environment. Untested hypothesis: the worktree sits inside the project's own `.claude/worktrees/`, so project config resolves against the main checkout's `.claude/`, which holds only `worktrees/`. To settle it: pull into the main checkout, start a session there, then start a second one in a worktree — orchestra smoke run, 2026-12-18
- [ ] `Assets/_Project/Scripts/UI/CampaignMapLayout.cs` — reported by the smoke run's review brief and not independently confirmed here: `KeepGround` scores Mission_09 highest (0.536 vs Mission_01's 0.390) and anchors the ground to the one launch point eight of nine missions are not plotted from, for a reported 880 m error. Commit `5b7c1d4` claims the map "cannot drift from the land that is flown over" — orchestra smoke run, 2026-12-18
