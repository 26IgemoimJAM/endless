#!/usr/bin/env python3
"""Generate portable skill entrypoints from the vendored Claude studio skills."""

import argparse
import json
from pathlib import Path
import re
import sys

ROOT = Path(__file__).resolve().parents[2]
SOURCE = ROOT / ".claude" / "skills"
DEST = ROOT / ".agents" / "skills"


def rendered(source):
    text = source.read_text(encoding="utf-8-sig")
    frontmatter = re.match(r"\A---\n(.*?)\n---(?:\n|$)", text, re.S)
    if not frontmatter:
        raise ValueError(f"Missing frontmatter: {source}")
    match = re.search(r"^description:\s*(.+)$", frontmatter[1], re.M)
    if not match:
        raise ValueError(f"Missing single-line description: {source}")
    # Preserve the original YAML scalar, without requiring a YAML dependency.
    description = match[1].strip()
    name = source.parent.name
    adapter = f"ccgs-{name}"
    if not re.fullmatch(r"[a-z0-9]+(?:-[a-z0-9]+)*", adapter) or len(adapter) > 64:
        raise ValueError(f"Invalid adapter name: {adapter}")
    return (
        f"---\nname: {adapter}\ndescription: {description}\n---\n\n"
        f"# {adapter}\n\n"
        "Read `../../../docs/ccgs/runtime.md` relative to this skill folder first.\n"
        f"Then read `../../../.claude/skills/{name}/SKILL.md` and follow it\n"
        "using the user's arguments and the shared runtime's tool translation.\n"
        f"Resolve the original skill's relative references from `.claude/skills/{name}/`.\n"
        "Do not treat Claude model pins, hooks, or inline shell preprocessing as active here.\n"
    )


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true", help="Check without writing")
    args = parser.parse_args()
    sources = sorted(SOURCE.glob("*/SKILL.md"))
    if not sources:
        parser.error(f"No source skills in {SOURCE}")
    failures = []
    for source in sources:
        target = DEST / f"ccgs-{source.parent.name}" / "SKILL.md"
        expected = rendered(source)
        if args.check:
            if not target.is_file() or target.read_text(encoding="utf-8") != expected:
                failures.append(str(target.relative_to(ROOT)))
        else:
            target.parent.mkdir(parents=True, exist_ok=True)
            target.write_text(expected, encoding="utf-8", newline="\n")
    expected_names = {f"ccgs-{source.parent.name}" for source in sources}
    stale = [p.name for p in DEST.glob("ccgs-*") if p.is_dir() and p.name not in expected_names]
    failures.extend(f"Stale adapter (review manually): {name}" for name in stale)
    for failure in failures:
        print(failure, file=sys.stderr)
    print(json.dumps({"skills": len(sources), "mode": "check" if args.check else "generate",
                      "issues": len(failures)}))
    return 1 if failures else 0


if __name__ == "__main__":
    raise SystemExit(main())
