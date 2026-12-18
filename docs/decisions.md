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

## 2026-12-18 — Workers cite only lines they printed, and only sources they opened

**Why:** The orchestra's first smoke run put both briefs through stand-in workers with the skill
text pasted in. The research brief came back with 39 of ~40 `file:line` references exact and one
wrong — `DroneController.cs:269-273` cited for `TotalMass`/`ApplyMass`, which are at 220 and 226;
269-273 is `SetHome`/`SetInput`. A cited *range* is where that kind of near miss hides. Separately,
five source URLs reached the report and two of them cannot be fetched at all (optics.org serves an
empty body, getfpv.com returns 403), with one figure resting on nothing — the old "two independent
sources beat one" line is what pressured the extra links in. So `explore/SKILL.md` now gives a
procedure instead of a prohibition: cite the single declaration line from a search that printed it,
quote a sentence from each page in SOURCES, and send an unfetchable page to UNKNOWN.
**Source:** this repo's own run; the figures are internal, not public claims.
**Touches:** `.claude/skills/explore/SKILL.md` §1 §2 §4 §5

## 2026-12-18 — A diff that makes an old defect bite is BLOCKING, not PRE-EXISTING

**Why:** The review brief's only finding that mattered was of this kind, and the previous wording
("pre-existing problems go under PRE-EXISTING") would have let a weaker worker file it away and
pass the diff. The rule now says to split such a finding: the diff's part under BLOCKING, the older
cause under PRE-EXISTING, as one finding. `review-pass/SKILL.md` §C also gained the missing row for
a check that *passes* — clean checks had been landing under RULE BREAKS, which reads as a defect.
**Source:** this repo's own run.
**Touches:** `.claude/agents/reviewer.md`, `.claude/skills/review-pass/SKILL.md` §C

## 2026-12-18 — Every worker report has a NOTES section

**Why:** The report shapes ended at their last data section and the researcher's said "in this
shape, and nothing else", so both workers invented sections of their own to hold method notes and
caveats — exactly what the shape was meant to prevent. A report format with no room for a caveat
does not stop caveats; it stops them being findable.
**Source:** this repo's own run.
**Touches:** all four files in `.claude/agents/`

## 2026-12-19 — The orchestra loads; the smoke run failed on a stale checkout, not on nesting

**Why:** The first smoke run reported that nothing loaded — no agents, no project skills, no
`CLAUDE_CODE_SUBAGENT_MODEL` — and blamed the worktree's position inside the project's own
`.claude/worktrees/`. Two probes settled it. The main checkout had simply never been pulled: it
fast-forwarded `e29bbf9` → `0068d24`, 14 files, no collision with its 45 dirty Unity assets. A
session started in the worktree afterwards registered all four agents, dispatched `researcher` and
got a real finding back (`GameLayers`, line 8), listed all five skills, and had
`CLAUDE_CODE_SUBAGENT_MODEL=haiku` set. Nesting does not defeat discovery.

The ordering is the evidence, and it carries one caveat worth keeping: the worktree saw nothing
while the main checkout had no `.claude/`, and saw everything once it did. That points at project
config in a worktree resolving against the **main checkout**, not the worktree's own copy — which
is why `issues.md` still carries that question. Until it is answered, change `.claude/` in the main
checkout, not in a worktree.

What could not be measured: `claude -p` will not start from inside an app session or from a
subagent of one — the stored OAuth session is expired, and only `claude auth login` in a terminal
fixes it. Every fresh-process probe in this round failed on that.
**Source:** this repo's own sessions; no public claim involved.
**Touches:** `docs/issues.md`, and the whole of `.claude/`
