#!/usr/bin/env python3
"""Offline DocFX documentation preflight.

Validates TOC targets, local Markdown links, fragment anchors and API project
inputs without fetching anything or changing the generated site. It is not a
substitute for the full DocFX website build (especially API xrefs/templates).
"""
from pathlib import Path
import json
import re
import sys
from collections import Counter
from urllib.parse import unquote, urlsplit

project = Path(__file__).resolve().parents[1]
docs = project / "docs"
errors: list[str] = []
checks = Counter()

# Matches explicitly authored links, not inline backtick code or embedded images.
markdown_link = re.compile(r"\[[^]]+\]\(([^)]+)\)")
markdown_heading = re.compile(r"^#{1,6}\s+(.+?)\s*#*\s*$")
heading_inline_markup = re.compile(r"[*_`~]|<[^>]*>")


def anchors(path: Path) -> set[str]:
    """Approximate Markdown heading fragments, including duplicate suffixes."""
    result: set[str] = set()
    counts: Counter[str] = Counter()
    for line in path.read_text(encoding="utf-8").splitlines():
        matched = markdown_heading.match(line)
        if not matched:
            continue
        label = heading_inline_markup.sub("", matched.group(1)).lower()
        label = re.sub(r"[^\w\- ]", "", label)
        slug = re.sub(r"\s+", "-", label.strip())
        number = counts[slug]
        counts[slug] += 1
        result.add(slug if number == 0 else f"{slug}-{number}")
    # DocFX/HTML can also emit literal named anchors.
    content = path.read_text(encoding="utf-8")
    result.update(re.findall(r'<a\s+(?:name|id)=["\']([^"\']+)["\']', content))
    return result


def check(href: str, parent: Path, location: str, *, from_toc: bool = False) -> None:
    href = href.strip().strip("\"'").split(" ", 1)[0]
    if not href or href.startswith(("xref:", "mailto:", "data:")):
        return
    parsed = urlsplit(href)
    if parsed.scheme or parsed.netloc:
        return
    target_name = unquote(parsed.path)
    if target_name == "api/" and from_toc:
        return  # Generated from DocFX metadata only after the full build.
    target = (parent / target_name) if target_name else parent / Path(location.split(":")[0]).name
    if not target.exists():
        errors.append(f"{location}: missing target {href}")
        return
    checks["paths"] += 1
    if parsed.fragment and target.suffix.lower() == ".md":
        if unquote(parsed.fragment) not in anchors(target):
            errors.append(f"{location}: invalid fragment #{parsed.fragment} in {target.relative_to(project)}")
        else:
            checks["fragments"] += 1


for toc in sorted(docs.rglob("toc.yml")):
    for index, line in enumerate(toc.read_text(encoding="utf-8").splitlines(), 1):
        matched = re.match(r"^\s*href:\s*([^\s]+)", line)
        if matched:
            check(matched.group(1), toc.parent, f"{toc.relative_to(project)}:{index}", from_toc=True)
            checks["toc"] += 1

for markdown in sorted(docs.rglob("*.md")):
    for index, line in enumerate(markdown.read_text(encoding="utf-8").splitlines(), 1):
        for matched in markdown_link.finditer(line):
            check(matched.group(1), markdown.parent,
                  f"{markdown.relative_to(project)}:{index}")
            checks["markdown"] += 1

spec = json.loads((docs / "docfx.json").read_text(encoding="utf-8"))
for metadata in spec.get("metadata", []):
    for source in metadata.get("src", []):
        for item in source.get("files", []):
            target = (docs / source["src"] / item).resolve()
            if not target.is_file():
                errors.append(f"docs/docfx.json: missing API metadata project {target}")
            checks["api_projects"] += 1

expected_projects = set(json.loads((docs / 'api-coverage-baseline.json').read_text())['assemblies'])
actual_projects = {Path(item).stem for metadata in spec.get('metadata', []) for source in metadata.get('src', []) for item in source.get('files', [])}
if expected_projects != actual_projects:
    errors.append(f'Full DocFX project coverage mismatch: missing {expected_projects - actual_projects}, unexpected {actual_projects - expected_projects}')

if errors:
    print("\n".join(errors), file=sys.stderr)
    sys.exit(1)
print(f"PASS: offline DocFX preflight: {checks['toc']} TOC references, "
      f"{checks['markdown']} Markdown links, {checks['fragments']} fragments, "
      f"{checks['api_projects']} API projects; this preflight does not validate the generated site.")
