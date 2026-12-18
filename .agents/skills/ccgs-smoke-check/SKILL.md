---
name: ccgs-smoke-check
description: "Critical-path smoke gate before QA hand-off — runs the automated suite. A failed check means the build is not QA-ready."
---

# ccgs-smoke-check

Read `../../../docs/ccgs/runtime.md` relative to this skill folder first.
Then read `../../../.claude/skills/smoke-check/SKILL.md` and follow it
using the user's arguments and the shared runtime's tool translation.
Resolve the original skill's relative references from `.claude/skills/smoke-check/`.
Do not treat Claude model pins, hooks, or inline shell preprocessing as active here.
