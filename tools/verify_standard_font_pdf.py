#!/usr/bin/env python3
"""Independent Standard-14 PDF geometry QA using PyMuPDF (optional QA dependency).

Usage: python tools/verify_standard_font_pdf.py artifacts/examples/StandardFontProof.pdf
Emits PASS/FAIL and returns nonzero on glyph-font/position/advance mismatches.
This is NOT a Windows preview or printer comparison, nor a Unicode shaping claim.
"""
from __future__ import annotations
import argparse
import math
import re
import sys
from pathlib import Path

FACES = (
    ("Helvetica", "helv"),
    ("Helvetica-Bold", "hebo"),
    ("Helvetica-Oblique", "heit"),
    ("Helvetica-BoldOblique", "hebi"),
    ("Times-Roman", "tiro"),
    ("Times-Bold", "tibo"),
    ("Times-Italic", "tiit"),
    ("Times-BoldItalic", "tibi"),
    ("Courier", "cour"),
    ("Courier-Bold", "cobo"),
    ("Courier-Oblique", "coit"),
    ("Courier-BoldOblique", "cobi"),
)
PROBES = (r"AVATAR WIMi []{} 0123456789 -+()\/", "the quick brown fox: .,;!?@#$%&*")


def check_source_advances(fitz) -> None:
    # Complements the PDF smoke: inspect every printable-ASCII width constant, not
    # merely the glyphs present in the two human-readable runs. The other eight
    # proportional tables must agree with a separately implemented Base-14 font.
    src = Path(__file__).resolve().parents[1] / "src" / "VisualReports.Engine"
    helvetica = (src / "FieldHandlers.cs").read_text(encoding="utf-8")
    times = (src / "StandardPdfFontMetrics.cs").read_text(encoding="utf-8")
    tables = (
        ("Regular", "helv", helvetica), ("Bold", "hebo", helvetica),
        ("Oblique", "heit", helvetica), ("BoldOblique", "hebi", helvetica),
        ("TimesRegular", "tiro", times), ("TimesBold", "tibo", times),
        ("TimesItalic", "tiit", times), ("TimesBoldItalic", "tibi", times),
    )
    tested = 0
    for key, face, text in tables:
        match = re.search(r"\b" + re.escape(key) + r"\s*=\s*\[([^\]]+)\]", text)
        if match is None:
            raise AssertionError(f"Cannot find Standard-14 {key} advance table")
        widths = [int(v.strip()) for v in match.group(1).split(",") if v.strip()]
        if len(widths) != 95:
            raise AssertionError(f"{key}: expected 95 printable ASCII widths, found {len(widths)}")
        font = fitz.Font(face)
        for offset, width in enumerate(widths):
            expected = font.text_length(chr(32 + offset), fontsize=1000)
            if abs(width - expected) > .25:
                raise AssertionError(f"{key} ASCII {32 + offset}: source={width}, independently measured={expected:.3f}")
            tested += 1
    for face in ("cour", "cobo", "coit", "cobi"):
        font = fitz.Font(face)
        for code in range(32, 127):
            if abs(font.text_length(chr(code), fontsize=1000) - 600) > .25:
                raise AssertionError(f"{face} ASCII {code} is not fixed-width 600")
            tested += 1
    print(f"PASS: {tested}/1140 independently checked printable-ASCII advances across all 12 faces")


def check_file(path: Path) -> None:
    try:
        import fitz
    except ImportError as exc:
        raise RuntimeError("Install PyMuPDF in an isolated QA environment (python -m pip install pymupdf).") from exc
    check_source_advances(fitz)
    doc = fitz.open(path)
    if len(doc) != 2:
        raise AssertionError(f"Expected 2 pages, found {len(doc)}")
    seen = 0
    for index, (face, font_id) in enumerate(FACES):
        page_num, row = divmod(index, 6)
        spans = [span for block in doc[page_num].get_text("dict")["blocks"]
                 for line in block.get("lines", []) for span in line.get("spans", [])]
        base14 = fitz.Font(font_id)
        for probe_index, probe in enumerate(PROBES):
            matches = [span for span in spans if span["text"] == probe
                       and math.isclose(span["origin"][1], 46 + 90 * row + (37 if probe_index == 0 else 66), abs_tol=.07)]
            if len(matches) != 1:
                raise AssertionError(f"Expected one exact {face} probe {probe_index + 1}, found {len(matches)}")
            span = matches[0]
            if span["font"] != face or not math.isclose(span["size"], 14, abs_tol=.01):
                raise AssertionError(f"PDF substituted font for {face}: {span['font']}, {span['size']} pt")
            if not math.isclose(span["origin"][0], 54, abs_tol=.04):
                raise AssertionError(f"Unexpected X origin for {face}: {span['origin']}")
            measured = span["bbox"][2] - span["bbox"][0]
            expected = base14.text_length(probe, fontsize=14)
            if abs(measured - expected) > .12:
                raise AssertionError(f"Incorrect {face} glyph advance: PDF={measured:.4f}, independent={expected:.4f}")
            seen += 1
    # Reject duplicated/substituted proof lines, even if the 24 expected lines exist.
    total = sum(1 for page in doc for block in page.get_text("dict")["blocks"]
                for line in block.get("lines", []) for span in line.get("spans", [])
                if span["text"] in PROBES)
    if total != seen:
        raise AssertionError(f"Found {total} proof spans, expected {seen}")
    print(f"PASS: {seen}/24 exact glyph runs; 12/12 Standard-14 faces; page count 2; PDF names, points, baselines, advances verified")


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("pdf", type=Path)
    args = parser.parse_args()
    try:
        check_file(args.pdf)
        return 0
    except Exception as exc:
        print(f"FAIL: {exc}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    raise SystemExit(main())
