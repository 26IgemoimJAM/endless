---
name: ccgs-localize
description: "Localization pipeline — find hardcoded strings, extract string tables, cultural review, VO, RTL, enforce string freeze."
---

# ccgs-localize

Read `../../../docs/ccgs/runtime.md` relative to this skill folder first.
Then read `../../../.claude/skills/localize/SKILL.md` and follow it
using the user's arguments and the shared runtime's tool translation.
Resolve the original skill's relative references from `.claude/skills/localize/`.
Do not treat Claude model pins, hooks, or inline shell preprocessing as active here.
