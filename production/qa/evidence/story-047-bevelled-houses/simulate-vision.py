"""Deterministic QA views of a retained native screenshot; does not change geometry.

Usage: python simulate-vision.py screenshot.png
Machado et al. (2009), full-severity matrices applied in linear sRGB:
https://doi.org/10.1109/TVCG.2009.113
Matrix data cross-check: https://rdrr.io/cran/PortinariColors/src/R/colorblind.R
These are simulated review views, not an in-game accessibility mode.
"""
from pathlib import Path
import hashlib
import sys

import numpy as np
from PIL import Image

MATRICES = {
    "protan": ((0.152286, 1.052583, -0.204868),
               (0.114503, 0.786281, 0.099216),
               (-0.003882, -0.048116, 1.051998)),
    "deutan": ((0.367322, 0.860646, -0.227968),
               (0.280085, 0.672501, 0.047413),
               (-0.011820, 0.042940, 0.968881)),
    "tritan": ((1.255528, -0.076749, -0.178779),
               (-0.078411, 0.930809, 0.147602),
               (0.004733, 0.691367, 0.303900)),
}

def encode(linear):
    linear = np.clip(linear, 0, 1)
    srgb = np.where(linear <= 0.0031308, linear * 12.92,
                    1.055 * np.power(linear, 1 / 2.4) - 0.055)
    return np.rint(srgb * 255).astype(np.uint8)

def main(source):
    source = Path(source)
    original = Image.open(source).convert("RGB")
    srgb = np.asarray(original, dtype=np.float64) / 255
    linear = np.where(srgb <= 0.04045, srgb / 12.92,
                      np.power((srgb + 0.055) / 1.055, 2.4))
    grey = linear @ np.array((0.2126, 0.7152, 0.0722))
    views = {"grey": np.repeat(grey[..., None], 3, axis=2)}
    for kind, matrix in MATRICES.items():
        views[kind] = linear @ np.asarray(matrix).T
    for kind, transformed in views.items():
        target = source.with_name(source.stem + "-" + kind + ".png")
        Image.fromarray(encode(transformed)).save(target)
        print(target.name)
    print("source sha256", hashlib.sha256(source.read_bytes()).hexdigest())

if __name__ == "__main__":
    main(sys.argv[1])
