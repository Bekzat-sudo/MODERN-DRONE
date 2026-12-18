---
name: reflect
description: The self-improvement pass — read what actually went wrong in this session and rewrite the other skills and agent files so the same mistake cannot repeat. Run at the end of a session, or whenever a worker got something wrong that its skill should have prevented.
when_to_use: End of a working session, or right after a worker produced a wrong result that a better-written skill would have prevented.
allowed-tools: Read, Edit, Write, Grep, Glob, Bash
---

# Reflect

This is the only skill that edits the other skills. It closes the loop: what the orchestra got
wrong this session becomes a rule next session.

## Input

What actually happened: failed test runs, a review that caught something a builder should not
have written, a researcher that invented a path, a command that did not work on this machine,
a rule in `CLAUDE.md` that a worker walked past.

## The pass

1. **List the misses.** For each one, name the single file that should have prevented it:
   `.claude/skills/<name>/SKILL.md` or `.claude/agents/<name>.md`.
2. **Ask whether it is general.** A one-off typo is not a rule. A mistake that any worker would
   make again from the same instructions is.
3. **Rewrite, do not append.** Put the correction where the worker would read it — near the top
   of the relevant section, as an imperative. Delete the sentence it replaces. Skills that only
   grow stop being read.
4. **Prefer a command to a paragraph.** If the fix is "the flag is `-testPlatform`, not
   `-platform`", write the exact command line.
5. **Keep each `SKILL.md` under ~200 lines.** If a skill is bursting, the material belongs in a
   reference file next to it (`.claude/skills/<name>/<topic>.md`) that the skill links to.
6. **Check the frontmatter still describes the skill.** A `description` that no longer matches
   means the skill stops being loaded at the right moment — that is the most expensive kind of
   rot.
7. **Record the decision**, one line, in `docs/decisions.md`, so the next session sees why the
   rule exists.

## Do not

- Do not rewrite a skill because a run merely felt slow. Only on a concrete wrong result.
- Do not add rules that duplicate `CLAUDE.md` — link to it instead; it is the one source.
- Do not touch `.claude/settings.json` here. Model, effort and compaction are the pilot's call.

## Report

```
REWRITTEN
- <file> — <the rule added or replaced> — <the miss it came from>

LEFT ALONE
- <miss> — <why it is not a rule>
```
