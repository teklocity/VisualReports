#!/usr/bin/env python3
"""Independent evidence check: PDF geometry, colors and optional Skia PDF/PNG parity.

Usage: python engineering/qa/check_pdf_preview_geometry.py <standard-proof.pdf> <skia-proof.pdf> <skia-proof.png> <result.json>
Requires PyMuPDF, Pillow and NumPy in the QA workstation, not the Visual Reports product.
Results are a local-engineering raster baseline, not a printer/font-licensing certificate.
"""
from __future__ import annotations
import json
import pathlib
import sys
import fitz
import numpy as np
from PIL import Image


def raster(pdf: pathlib.Path) -> tuple[np.ndarray, object]:
    with fitz.open(str(pdf)) as document:
        if len(document) != 1:
            raise AssertionError(f"Expected one proof page in {pdf}")
        page = document[0]
        data = page.get_text("dict")
        pix = page.get_pixmap(matrix=fitz.Matrix(1, 1), alpha=False)
        result = np.frombuffer(pix.samples, dtype=np.uint8).reshape(pix.height, pix.width, 3).copy()
    return result, data


def sample(image: np.ndarray, x: int, y: int, color: tuple[int, int, int], label: str) -> None:
    pixel = image[y, x].astype(int)
    if np.max(np.abs(pixel - np.array(color, dtype=int))) > 4:
        raise AssertionError(f"{label} is {pixel.tolist()}, expected {color}")


def main() -> None:
    if len(sys.argv) != 5:
        raise SystemExit(__doc__)
    direct, skia_pdf, skia_png, result = map(pathlib.Path, sys.argv[1:])
    standard, data = raster(direct)
    spans = [span for block in data["blocks"] if block.get("type") == 0
             for line in block.get("lines", []) for span in line.get("spans", [])]
    text = next((item for item in spans if item["text"] == "AVATAR"), None)
    if text is None or text.get("font") != "Times-Roman":
        raise AssertionError("Standard PDF glyphs were rasterized/lost or font face was changed")
    if abs(text["origin"][0] - 15) > 0.05 or abs(text["origin"][1] - 175) > 0.05:
        raise AssertionError(f"PDF text baseline moved: {text['origin']}")
    sample(standard, 25, 25, (198, 38, 51), "direct red rectangle")
    sample(standard, 110, 25, (29, 78, 216), "direct blue rectangle")
    sample(standard, 88, 25, (255, 255, 255), "transparent separator")
    native_pdf, _ = raster(skia_pdf)
    native_png = np.asarray(Image.open(skia_png).convert("RGB"), dtype=np.uint8)
    if native_png.shape != native_pdf.shape:
        raise AssertionError(f"Skia preview/PDF dimensions differ {native_png.shape}, {native_pdf.shape}")
    diff = np.abs(native_png.astype(np.int16) - native_pdf.astype(np.int16))
    mean_error = float(np.mean(diff))
    fraction = float(np.mean(np.max(diff, axis=2) > 20))
    if mean_error > 2.5 or fraction > 0.03:
        raise AssertionError(f"Skia PDF/PNG geometry/raster divergence: MAE={mean_error:.3f}, >20={fraction:.3%}")
    for label, image in (("Skia PDF", native_pdf), ("Skia PNG", native_png)):
        sample(image, 25, 25, (198, 38, 51), label + " red rectangle")
        sample(image, 110, 25, (29, 78, 216), label + " blue rectangle")
        sample(image, 88, 25, (255, 255, 255), label + " transparent separator")
    output = {
        "status": "PASS",
        "direct_pdf_standard_14_times_baseline": list(text["origin"]),
        "direct_pdf_native_searchable_text": text["text"],
        "skia_pdf_png_mean_absolute_channel_difference": round(mean_error, 4),
        "skia_pdf_png_pixel_fraction_max_channel_difference_over_20": round(fraction, 5),
        "scope": "Linux 72-DPI engine geometry; PDF reader rasterization and Skia preview; no native Windows or printer acceptance",
    }
    result.parent.mkdir(parents=True, exist_ok=True)
    result.write_text(json.dumps(output, indent=2) + "\n", encoding="utf-8")
    print(json.dumps(output, indent=2))


if __name__ == "__main__":
    main()
