"""Search the vendored video prompt collection without extra dependencies."""

import argparse
import json
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]
COLLECTION = ROOT / "references" / "awesome-opus5-5-videos"


def positive_int(value):
    number = int(value)
    if number < 1:
        raise argparse.ArgumentTypeError("must be at least 1")
    return number


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("query", nargs="?", default="", help="Search prompt, author or slug")
    parser.add_argument("--category", choices=["motion", "explainer", "3d", "interactive"])
    parser.add_argument("--tag", help="Filter by a technology tag, e.g. canvas or threejs")
    parser.add_argument("--limit", type=positive_int, default=10)
    parser.add_argument("--show", metavar="SLUG", help="Print one full prompt and its sources")
    args = parser.parse_args()

    try:
        entries = json.loads((COLLECTION / "data" / "videos.json").read_text(encoding="utf-8"))
    except (OSError, ValueError) as error:
        parser.exit(1, f"Cannot read the prompt collection: {error}\n")

    if args.show:
        entry = next((item for item in entries if item["slug"] == args.show), None)
        if entry is None:
            parser.exit(1, f"Unknown slug: {args.show}\n")
        print(f"{entry['slug']} | @{entry['author']} | {entry['category']}")
        print(f"Source: {entry['post_url']}")
        print(f"Preview: {entry.get('skillry_url') or entry['post_url']}")
        if entry.get("prompt_partial"):
            print("Note: the source provides only a partial prompt or description.")
        print(f"\n{entry.get('prompt') or '(No published prompt; see the source post.)'}")
        return

    matches = []
    for entry in entries:
        if args.category and entry["category"] != args.category:
            continue
        tags = entry.get("tech_tags", [])
        if args.tag and args.tag.casefold() not in [tag.casefold() for tag in tags]:
            continue
        searchable = " ".join(str(entry.get(key) or "") for key in ("slug", "author", "prompt"))
        if args.query.casefold() not in searchable.casefold():
            continue
        matches.append(entry)

    print(f"{len(matches)} matches; showing {min(len(matches), args.limit)}")
    for entry in matches[:args.limit]:
        preview = " ".join((entry.get("prompt") or "(See source post)").split())[:140]
        partial = " [partial]" if entry.get("prompt_partial") else ""
        print(f"\n{entry['slug']} | {entry['category']} | {', '.join(entry.get('tech_tags', []))}{partial}")
        print(preview)
        print(f"  references/awesome-opus5-5-videos/prompts/{entry['slug']}.md")


if __name__ == "__main__":
    main()
