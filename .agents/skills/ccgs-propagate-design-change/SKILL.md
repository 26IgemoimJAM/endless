---
name: ccgs-propagate-design-change
description: "Finds architecture decisions (ADRs) made stale by a changed GDD and walks through resolving each. Use when the user changed a number or rule in a GDD and asks which ADRs or architecture decisions are now out of date."
---

# ccgs-propagate-design-change

Read `../../../docs/ccgs/runtime.md` relative to this skill folder first.
Then read `../../../.claude/skills/propagate-design-change/SKILL.md` and follow it
using the user's arguments and the shared runtime's tool translation.
Resolve the original skill's relative references from `.claude/skills/propagate-design-change/`.
Do not treat Claude model pins, hooks, or inline shell preprocessing as active here.
