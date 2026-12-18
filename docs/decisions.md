# Decisions

Choices that are not obvious from the code, with the reason and the source. A decision stays here
even after the code moves, so nobody re-litigates it.

<!-- Format:
## YYYY-MM-DD — <decision>
**Why:** <reason>
**Source:** <URL, or "balance — deliberately abstract">
**Touches:** <files>
-->

## 2026-12-17 — Orchestrator is Opus at xhigh effort, workers are Haiku

**Why:** Planning, briefing and verification need the strong model; research, mechanical edits,
test runs and checklist reviews do not. Opus writes the briefs and checks every result, Haiku
does the volume. Opus input/output is 40x the price of Haiku's, so the split is where the cost
goes.
**Source:** https://platform.claude.com/pricing — balance of model split is a judgement call.
**Touches:** `.claude/settings.json`, `.claude/agents/*.md`
