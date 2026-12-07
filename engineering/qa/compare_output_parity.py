#!/usr/bin/env python3
"""Optional PDF-versus-Preview raster QA for Visual Reports generated evidence.

Requires PyMuPDF, Pillow and NumPy. Runs offline. Thresholds are qualification
probes, not a substitute for approved Windows/physical-printer golden images.

Usage: python engineering/qa/compare_output_parity.py <evidence-dir> [--strict]
"""
from __future__ import annotations

import argparse
import json
from pathlib import Path


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('evidence_dir', type=Path)
    parser.add_argument('--strict', action='store_true',
                        help='Fail if sampled discrepancies exceed candidate reference thresholds')
    args = parser.parse_args()
    import fitz
    import numpy as np
    from PIL import Image

    root = args.evidence_dir
    cases = ('overview', 'picture', 'strokes', 'invoice')
    outcomes = []
    for case in cases:
        pdf = root / f'{case}.pdf'
        if not pdf.exists():
            raise FileNotFoundError(f'Expected qualification PDF missing: {pdf}')
        with fitz.open(pdf) as document:
            for page_no, page in enumerate(document, start=1):
                png_path = root / f'{case}-p{page_no}-preview.png'
                with Image.open(png_path) as im:
                    preview = np.asarray(im.convert('RGB'), dtype=np.int16)
                pix = page.get_pixmap(matrix=fitz.Matrix(1, 1), alpha=False)
                vector = np.asarray(Image.frombytes('RGB', (pix.width, pix.height), pix.samples), dtype=np.int16)
                if vector.shape != preview.shape:
                    raise ValueError(f'{case} page {page_no} geometry differs: {vector.shape}, {preview.shape}')
                differences = np.abs(preview - vector)
                mean_channel_difference = float(differences.mean())
                significant_pixel_fraction = float((differences.max(axis=2) > 30).mean())
                item = {'report': case, 'page': page_no,
                        'dimensions': list(preview.shape[:2]),
                        'mean_rgb_channel_difference': round(mean_channel_difference, 3),
                        'fraction_pixels_over_30': round(significant_pixel_fraction, 5),
                        'reference_threshold_pass': mean_channel_difference < 3 and significant_pixel_fraction < 0.04}
                outcomes.append(item)
                print(f"{case} page {page_no}: mean RGB delta={mean_channel_difference:.3f}, "
                      f"significant pixels={significant_pixel_fraction:.2%}, candidate threshold {'PASS' if item['reference_threshold_pass'] else 'REVIEW'}")
    summary = {'evidence_only': True, 'physical_printer_certified': False,
               'platform_dependence': 'Font rasterization and antialiasing may differ across OS and PDF viewers',
               'samples': outcomes}
    target = root / 'pdf-preview-geometry.json'
    target.write_text(json.dumps(summary, indent=2), encoding='utf-8')
    print('Evidence:', target)
    return int(args.strict and any(not r['reference_threshold_pass'] for r in outcomes))


if __name__ == '__main__':
    raise SystemExit(main())
