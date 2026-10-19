#!/usr/bin/env python3
"""
generate_codemap.py

Generates/updates lightweight "code map" files (function/class signatures + line
numbers, no bodies) for a repo, using universal-ctags to extract symbols. Designed
to be run either:
  - Full scan:      python generate_codemap.py --root .
  - Incremental:    python generate_codemap.py --files src/Foo.cs src/bar.js

Requires: universal-ctags installed and on PATH (`ctags --version` should mention
"Universal Ctags").

Output: mirrors the source tree under an output directory (default: .codemap/),
one <name>.map.md per source file, in the format documented in the "Code Map" skill.
"""

import argparse
import json
import subprocess
import sys
from collections import defaultdict
from pathlib import Path

DEFAULT_LANGS = "C#,JavaScript,TypeScript,TSX,JSX"
DEFAULT_EXCLUDES = [
    ".git", "node_modules", "bin", "obj", "dist", "build",
    ".codemap", "*.min.js", "*.designer.cs",
]


import os
import shutil

def find_ctags():
    found = shutil.which("ctags")
    if found:
        return found
    local_app_data = os.environ.get("LOCALAPPDATA", "")
    if local_app_data:
        winget_dir = Path(local_app_data) / "Microsoft" / "WinGet" / "Packages"
        if winget_dir.exists():
            for exe in winget_dir.glob("**/ctags.exe"):
                if exe.is_file():
                    return str(exe)
    return "ctags"


def run_ctags(paths, langs):
    """Run ctags over the given paths (files or directories) and return list of tag dicts."""
    ctags_bin = find_ctags()
    cmd = [
        ctags_bin,
        "--output-format=json",
        "--fields=+n-P+S+K+Z",
        f"--languages={langs}",
    ]
    # Only recurse for directories; ctags handles a mix of files/dirs fine with -R
    # applied selectively, so just always pass -R (harmless for plain files).
    cmd.append("-R")
    for pat in DEFAULT_EXCLUDES:
        cmd.append(f"--exclude={pat}")
    cmd.extend(str(p) for p in paths)

    result = subprocess.run(cmd, capture_output=True, text=True)
    if result.returncode != 0:
        print(f"ctags failed: {result.stderr}", file=sys.stderr)
        sys.exit(1)

    tags = []
    for line in result.stdout.splitlines():
        line = line.strip()
        if not line:
            continue
        try:
            tags.append(json.loads(line))
        except json.JSONDecodeError:
            continue
    return tags


def group_by_file(tags):
    by_file = defaultdict(list)
    for t in tags:
        if t.get("_type") != "tag":
            continue
        by_file[str(Path(t["path"]).resolve())].append(t)
    return by_file


CONTAINER_KINDS = {"class", "interface", "struct", "enum", "namespace", "module"}


def full_scope_key(tag) -> str:
    """The dotted key children of this tag will reference via their own 'scope' field."""
    return f"{tag['scope']}.{tag['name']}" if tag.get("scope") else tag["name"]


def format_symbol_line(tag, depth):
    name = tag["name"]
    sig = tag.get("signature", "")
    line = tag.get("line", "?")
    kind = tag.get("kind", "")
    indent = "  " * depth
    if depth == 0:
        label = f"## {name}{sig}" if kind in CONTAINER_KINDS else f"## {name}{sig}"
        if kind in CONTAINER_KINDS:
            label = f"## {kind} {name}"
    else:
        label = f"{indent}- {name}{sig}"
    suffix = f"L{line}"
    if kind and kind not in ("function", "method") and kind not in CONTAINER_KINDS:
        suffix += f" | ({kind})"
    return f"{label}   {suffix}"


def build_map_content(src_path: Path, tags: list) -> str:
    try:
        total_lines = sum(1 for _ in src_path.open("r", errors="ignore"))
    except OSError:
        total_lines = "?"

    top_level = [t for t in tags if not t.get("scope")]
    children_by_scope = defaultdict(list)
    for t in tags:
        if t.get("scope"):
            children_by_scope[t["scope"]].append(t)

    lines = [f"# {src_path}  (last synced: source has {total_lines} lines)", ""]

    def render(tag, depth):
        lines.append(format_symbol_line(tag, depth))
        if tag.get("kind") in CONTAINER_KINDS:
            key = full_scope_key(tag)
            for child in sorted(children_by_scope.get(key, []), key=lambda x: x.get("line", 0)):
                render(child, depth + 1)
            if depth == 0:
                lines.append("")
        elif depth == 0:
            lines.append("")

    for t in sorted(top_level, key=lambda x: x.get("line", 0)):
        render(t, 0)

    return "\n".join(lines).rstrip() + "\n"


def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("--root", default=".", help="Repo root to scan (full scan mode)")
    ap.add_argument("--files", nargs="*", help="Specific file(s) to update (incremental mode)")
    ap.add_argument("--out-dir", default=".codemap", help="Where to write map files")
    ap.add_argument("--min-lines", type=int, default=60,
                     help="Skip generating a map for files shorter than this")
    ap.add_argument("--langs", default=DEFAULT_LANGS)
    args = ap.parse_args()

    targets = [Path(f) for f in args.files] if args.files else [Path(args.root)]
    tags = run_ctags(targets, args.langs)
    by_file = group_by_file(tags)

    out_dir = Path(args.out_dir)
    written, skipped = 0, 0

    # Also cover files ctags found no tags in at all but that were explicitly requested,
    # so we can still evaluate min-lines / remove a stale map if the file is now trivial.
    all_paths = set(by_file.keys()) | {str(p.resolve()) for p in targets if p.is_file()}

    for file_path_str in sorted(all_paths):
        src_path = Path(file_path_str)
        if not src_path.exists() or not src_path.is_file():
            continue

        try:
            line_count = sum(1 for _ in src_path.open("r", errors="ignore"))
        except OSError:
            continue

        rel = src_path.resolve().relative_to(Path(args.root).resolve()) if src_path.is_absolute() else src_path
        map_path = out_dir / rel.with_suffix(rel.suffix + ".map.md")

        if line_count < args.min_lines:
            if map_path.exists():
                map_path.unlink()
            skipped += 1
            continue

        content = build_map_content(src_path, by_file.get(file_path_str, []))
        map_path.parent.mkdir(parents=True, exist_ok=True)
        map_path.write_text(content)
        written += 1

    print(f"Code map updated: {written} file(s) written, {skipped} skipped (below --min-lines).")


if __name__ == "__main__":
    main()
