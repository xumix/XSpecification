#!/usr/bin/env python3
"""
Automated perfect-docs checks for XSpecification:
  1. Examples: every csharp code block in docs/ uses a valid checked snippet from docs/examples/.
  2. Coverage: every public exported type in Core/Linq/Elasticsearch has a Reference entry, and vice versa.
  3. Cross-links: every inline-code export mention in Quick starts/Learn/Guides links to Reference,
                  and every Reference entry links to Learn.
  4. Links: every internal markdown link and #anchor resolves.
  5. Redirects: every URL/anchor removed from docs/urls.txt has a redirect in mkdocs.yml.
"""

from __future__ import annotations

import argparse
import os
import re
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
DOCS = ROOT / "docs"
EXAMPLES = DOCS / "examples"
MKDOCS_YML = ROOT / "mkdocs.yml"
URLS_FILE = DOCS / "urls.txt"

EXCLUDED_DIRS = {"superpowers", "examples"}
REF_FILES = {
    "core": DOCS / "reference" / "core.md",
    "linq": DOCS / "reference" / "linq.md",
    "elasticsearch": DOCS / "reference" / "elasticsearch.md",
}


def slugify(heading: str) -> str:
    text = re.sub(r"`([^`]*)`", r"\1", heading)
    text = re.sub(r"\\([<>])", r"\1", text)
    text = text.strip().lower()
    text = re.sub(r"[^\w\s-]", "", text)
    text = re.sub(r"[\s]+", "-", text)
    return text.strip("-")


def published_md_files() -> list[Path]:
    result: list[Path] = []
    for p in sorted(DOCS.rglob("*.md")):
        rel = p.relative_to(DOCS)
        if rel.parts and rel.parts[0] in EXCLUDED_DIRS:
            continue
        result.append(p)
    return result


def parse_headings(md_path: Path) -> list[tuple[int, str, str, int]]:
    """Return list of (level, title, anchor, line_no) outside fenced code blocks."""
    headings: list[tuple[int, str, str, int]] = []
    in_fence = False
    for idx, raw in enumerate(md_path.read_text(encoding="utf-8").splitlines(), 1):
        stripped = raw.strip()
        if stripped.startswith("```"):
            in_fence = not in_fence
            continue
        if in_fence:
            continue
        m = re.match(r"^(#{1,6})\s+(.*)$", raw)
        if not m:
            continue
        level = len(m.group(1))
        rest = m.group(2).strip()
        explicit = re.search(r"\{\s*#([A-Za-z0-9_-]+)\s*\}\s*$", rest)
        if explicit:
            anchor = explicit.group(1)
            title = rest[: explicit.start()].strip()
        else:
            title = rest
            anchor = slugify(title)
        headings.append((level, title, anchor, idx))
    return headings


def parse_explicit_aliases(md_path: Path) -> set[str]:
    text = md_path.read_text(encoding="utf-8")
    return set(re.findall(r'<a\s+id="([^"]+)"\s*></a>', text))


def get_exported_types() -> dict[str, set[str]]:
    env = os.environ.copy()
    env.setdefault("DOTNET_CLI_HOME", str(ROOT))
    nuget_cache = ROOT / ".nuget" / "packages"
    if nuget_cache.exists():
        env.setdefault("NUGET_PACKAGES", str(nuget_cache))

    cmd = [
        "dotnet",
        "run",
        "--project",
        str(EXAMPLES / "XSpecification.Docs.Examples.csproj"),
        "--no-build",
    ]
    proc = subprocess.run(cmd, capture_output=True, text=True, env=env, check=False)
    if proc.returncode != 0:
        raise RuntimeError(
            f"Failed to dump exported types via dotnet run:\n{proc.stdout}\n{proc.stderr}"
        )

    exports: dict[str, set[str]] = {"core": set(), "linq": set(), "elasticsearch": set()}
    for line in proc.stdout.splitlines():
        line = line.strip()
        if ":" in line:
            pkg, name = line.split(":", 1)
            if pkg in exports:
                exports[pkg].add(name)
    return exports


def check_examples(files: list[Path]) -> list[str]:
    errors: list[str] = []
    snippet_cache: dict[str, str] = {}

    for md in files:
        lines = md.read_text(encoding="utf-8").splitlines()
        i = 0
        while i < len(lines):
            line = lines[i]
            m = re.match(r"^(\s*)```([A-Za-z0-9_-]*)\s*$", line)
            if not m:
                i += 1
                continue
            lang = m.group(2).lower()
            start_line = i + 1
            block_lines: list[str] = []
            i += 1
            while i < len(lines) and not re.match(r"^\s*```\s*$", lines[i]):
                block_lines.append(lines[i])
                i += 1
            i += 1

            if lang not in {"csharp", "cs", "c#"}:
                continue

            non_empty = [l.strip() for l in block_lines if l.strip()]
            if not non_empty or not all(l.startswith("--8<--") for l in non_empty):
                errors.append(
                    f"[examples] {md.relative_to(ROOT)}:{start_line}: raw unchecked csharp block; "
                    f"must include a compiled snippet from docs/examples/ via --8<--."
                )
                continue

            for directive in non_empty:
                sm = re.match(r'^--8<--\s+"([^"]+)"\s*$', directive)
                if not sm:
                    errors.append(
                        f"[examples] {md.relative_to(ROOT)}:{start_line}: invalid snippet directive: {directive}"
                    )
                    continue
                target = sm.group(1)
                if ":" in target:
                    fname, section = target.split(":", 1)
                else:
                    fname, section = target, None
                fpath = EXAMPLES / fname
                if not fpath.is_file():
                    errors.append(
                        f"[examples] {md.relative_to(ROOT)}:{start_line}: missing example file docs/examples/{fname}"
                    )
                    continue
                if fname not in snippet_cache:
                    snippet_cache[fname] = fpath.read_text(encoding="utf-8")
                if section:
                    start_marker = f"--8<-- [start:{section}]"
                    end_marker = f"--8<-- [end:{section}]"
                    if start_marker not in snippet_cache[fname] or end_marker not in snippet_cache[fname]:
                        errors.append(
                            f"[examples] {md.relative_to(ROOT)}:{start_line}: missing section '{section}' in docs/examples/{fname}"
                        )
    return errors


def check_coverage(exports: dict[str, set[str]]) -> list[str]:
    errors: list[str] = []
    for pkg, ref_path in REF_FILES.items():
        if not ref_path.is_file():
            errors.append(f"[coverage] Missing reference file: {ref_path.relative_to(ROOT)}")
            continue
        entries = {anchor for level, _, anchor, _ in parse_headings(ref_path) if level == 2}
        expected = exports[pkg]
        for missing in sorted(expected - entries):
            errors.append(
                f"[coverage] Missing Reference entry for {pkg} export '{missing}' in {ref_path.relative_to(ROOT)}"
            )
        for stale in sorted(entries - expected):
            errors.append(
                f"[coverage] Stale Reference entry '{stale}' in {ref_path.relative_to(ROOT)} (not a public export)"
            )
    return errors


def check_cross_links(files: list[Path], exports: dict[str, set[str]]) -> list[str]:
    errors: list[str] = []
    all_exports = set().union(*exports.values())

    # 1. Every inline-code mention of a public export in Quick starts / Learn / Guides must be linked.
    for md in files:
        rel = md.relative_to(DOCS)
        if rel.parts and rel.parts[0] == "reference":
            continue
        in_fence = False
        for line_no, raw in enumerate(md.read_text(encoding="utf-8").splitlines(), 1):
            stripped = raw.strip()
            if stripped.startswith("```"):
                in_fence = not in_fence
                continue
            if in_fence or stripped.startswith("#"):
                continue

            # Remove markdown links whose text contains inline code so we only inspect unlinked code spans.
            without_linked_code = re.sub(r"\[`[^`]+`\]\([^)]+\)", "", raw)
            for m in re.finditer(r"`([^`]+)`", without_linked_code):
                token = m.group(1).strip()
                base = token.split("<", 1)[0].split("(", 1)[0]
                if base in all_exports:
                    errors.append(
                        f"[cross-links] {md.relative_to(ROOT)}:{line_no}: unlinked public export `{token}`"
                    )

    # 2. Every Reference entry (## heading) must link to at least one Learn page.
    for pkg, ref_path in REF_FILES.items():
        lines = ref_path.read_text(encoding="utf-8").splitlines()
        headings = [(idx, anchor) for level, _, anchor, idx in parse_headings(ref_path) if level == 2]
        for i, (start_line, anchor) in enumerate(headings):
            end_line = headings[i + 1][0] - 1 if i + 1 < len(headings) else len(lines)
            section_text = "\n".join(lines[start_line - 1 : end_line])
            if not re.search(r"\]\((?:\.\./)?(?:learn/|index\.md)", section_text):
                errors.append(
                    f"[cross-links] {ref_path.relative_to(ROOT)}:{start_line}: entry '{anchor}' has no link to Learn"
                )
    return errors


def check_links(files: list[Path]) -> list[str]:
    errors: list[str] = []
    anchors_by_file: dict[Path, set[str]] = {}
    for md in files:
        anchors = {anchor for _, _, anchor, _ in parse_headings(md)}
        anchors |= parse_explicit_aliases(md)
        anchors_by_file[md.resolve()] = anchors

    for md in files:
        in_fence = False
        for line_no, raw in enumerate(md.read_text(encoding="utf-8").splitlines(), 1):
            if raw.strip().startswith("```"):
                in_fence = not in_fence
                continue
            if in_fence:
                continue
            for m in re.finditer(r"\[[^\]]*\]\(([^)]+)\)", raw):
                href = m.group(1).strip()
                if href.startswith(("http://", "https://", "mailto:")):
                    continue
                if "#" in href:
                    path_part, anchor_part = href.split("#", 1)
                else:
                    path_part, anchor_part = href, ""

                target = md.resolve() if not path_part else (md.parent / path_part).resolve()
                if target not in anchors_by_file:
                    errors.append(
                        f"[links] {md.relative_to(ROOT)}:{line_no}: broken internal link '{href}'"
                    )
                    continue
                if anchor_part and anchor_part not in anchors_by_file[target]:
                    errors.append(
                        f"[links] {md.relative_to(ROOT)}:{line_no}: broken anchor '#{anchor_part}' in '{href}'"
                    )
    return errors


def build_url_list(files: list[Path]) -> list[str]:
    urls: list[str] = []
    for md in files:
        rel = md.relative_to(DOCS).as_posix()
        urls.append(rel)
        for _, _, anchor, _ in parse_headings(md):
            urls.append(f"{rel}#{anchor}")
        for alias in sorted(parse_explicit_aliases(md)):
            urls.append(f"{rel}#{alias}")
    return sorted(set(urls))


def parse_redirect_maps() -> dict[str, str]:
    text = MKDOCS_YML.read_text(encoding="utf-8")
    redirects: dict[str, str] = {}
    in_maps = False
    for line in text.splitlines():
        if re.match(r"^\s*redirect_maps:\s*$", line):
            in_maps = True
            continue
        if in_maps:
            m = re.match(r"^\s{8,}([^:\s]+):\s*(\S+)\s*$", line)
            if m:
                redirects[m.group(1).strip("'\"")] = m.group(2).strip("'\"")
            elif line.strip() and not line.startswith("        "):
                in_maps = False
    return redirects


def check_redirects(files: list[Path], update: bool) -> list[str]:
    current = build_url_list(files)
    if update:
        URLS_FILE.write_text("\n".join(current) + "\n", encoding="utf-8")
        print(f"Updated {URLS_FILE.relative_to(ROOT)} ({len(current)} entries).")
        return []

    if not URLS_FILE.is_file():
        return [f"[redirects] Missing committed URL list: {URLS_FILE.relative_to(ROOT)}"]

    committed = [l.strip() for l in URLS_FILE.read_text(encoding="utf-8").splitlines() if l.strip()]
    current_set = set(current)
    redirects = parse_redirect_maps()
    errors: list[str] = []

    for old in committed:
        if old in current_set:
            continue
        page = old.split("#", 1)[0]
        if page in redirects:
            continue
        errors.append(
            f"[redirects] Removed URL/anchor '{old}' has no redirect in mkdocs.yml or alias on target page"
        )

    if current != committed:
        added = sorted(current_set - set(committed))
        if added:
            errors.append(
                f"[redirects] {len(added)} new URL(s) not yet committed to docs/urls.txt; "
                f"run `python3 scripts/check_docs.py --update-urls`"
            )
    return errors


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--update-urls", action="store_true", help="Regenerate docs/urls.txt")
    args = parser.parse_args()

    files = published_md_files()
    exports = get_exported_types()

    errors: list[str] = []
    errors.extend(check_examples(files))
    errors.extend(check_coverage(exports))
    errors.extend(check_cross_links(files, exports))
    errors.extend(check_links(files))
    errors.extend(check_redirects(files, update=args.update_urls))

    if errors:
        for err in errors:
            print(err, file=sys.stderr)
        print(f"\nDocs checks FAILED with {len(errors)} violation(s).", file=sys.stderr)
        return 1

    print(
        f"All 5 perfect-docs checks PASSED "
        f"({len(files)} pages, {sum(len(v) for v in exports.values())} public exports)."
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
