"""Check StarSkyReview frames. Requires numpy, scipy and Pillow.

Run from the project root with: python3 Tests/star_sky.py
An optional first argument selects a different StarSkyReview output directory.
The 'after' set is required. The matching 'before' set adds baseline measurements.
"""
import math
from pathlib import Path
import sys

import numpy as np
from PIL import Image
from scipy import ndimage
from scipy.spatial import cKDTree


def star_peaks(path):
    with Image.open(path) as im:
        image = np.asarray(im.convert("L"), dtype=np.float64)
    signal = image - ndimage.gaussian_filter(image, 7)
    # Keep bright local maxima in the interior, clear of the ground and the
    # stronger perspective stretching at the very edge of any rectilinear view.
    peaks = (signal > 14) & (signal == ndimage.maximum_filter(signal, 11))
    y, x = np.nonzero(peaks)
    height, width = image.shape
    keep = (abs(x - width / 2) < width * .35) & (y > height * .15) & (y < height * .70)
    return signal, np.column_stack((x[keep], y[keep]))


def point_profiles(path):
    signal, peaks = star_peaks(path)
    ratios, sizes = [], []
    radius = 14
    yy, xx = np.mgrid[-radius:radius + 1, -radius:radius + 1]
    for x, y in peaks:
        cut = signal[y-radius:y+radius+1, x-radius:x+radius+1]
        weights = np.maximum(cut - .27 * signal[y, x], 0)
        connected, _ = ndimage.label(weights > 0)
        weights[connected != connected[radius, radius]] = 0
        mass = weights.sum()
        dx = xx - np.sum(weights*xx)/mass
        dy = yy - np.sum(weights*yy)/mass
        # Pixel-area variance (1/12) lets the same estimator handle a barely
        # resolved point and an elongated blob covering several pixels.
        covariance = np.cov(np.array([dx.ravel(), dy.ravel()]), aweights=weights.ravel(), ddof=0)
        small, large = np.linalg.eigvalsh(covariance + np.eye(2)/12)
        ratios.append(math.sqrt(large/small))
        sizes.append(2.355*(large*small)**.25)
    if len(peaks) < 30:
        raise ValueError(f"{path.name}: insufficient distinct bright sources ({len(peaks)})")
    return len(peaks), np.median(ratios), np.median(sizes)


def head_turn_error(folder):
    signal, left = star_peaks(folder/"midnight-seam-left.png")
    _, right = star_peaks(folder/"midnight-seam-right.png")
    # Both cameras rotate about world Y. Undo the 19-degree camera elevation
    # before the 0.2-degree head turn, then project through the second camera.
    height, width = signal.shape
    focal = height / (2*math.tan(math.radians(57/2)))
    cx, cy = (width-1)/2, (height-1)/2
    rays = np.stack(((left[:, 0]-cx)/focal, (cy-left[:, 1])/focal, np.ones(len(left))))
    cp, sp = math.cos(math.radians(19)), math.sin(math.radians(19))
    ca, sa = math.cos(math.radians(-.2)), math.sin(math.radians(-.2))
    pitch = np.array([[1,0,0],[0,cp,sp],[0,-sp,cp]])
    yaw = np.array([[ca,0,sa],[0,1,0],[-sa,0,ca]])
    x, y, z = pitch.T @ yaw @ pitch @ rays
    predicted = np.column_stack((cx+focal*x/z, cy-focal*y/z))
    # Only peaks clear of the region boundaries survive the turn in both views.
    interior = (abs(predicted[:,0]-cx)<width*.34) & (predicted[:,1]>height*.16) & (predicted[:,1]<height*.69)
    # Bright sources have stable maxima above the detection threshold in the second view.
    bright = signal[left[:,1], left[:,0]] > 30
    if np.count_nonzero(interior & bright) < 30 or len(right) < 30:
        raise ValueError("Too few bright stars to check a head turn.")
    errors, _ = cKDTree(right).query(predicted[interior & bright])
    return float(np.percentile(errors, 95))


def main(folder):
    for name in ("before", "after"):
        if name == "before" and not (folder / name).is_dir():
            continue
        for view in ("midnight-sky", "midnight-diagonal", "midnight-zenith"):
            n, ratio, size = point_profiles(folder/name/(view+".png"))
            print(f"{name:6} {view:18} {n:3} bright sources; median axis ratio {ratio:.2f}; width {size:.2f} px")
            # Allow perspective across this central region, but reject a return
            # of the stretched, blurred points seen on the painted atlas.
            if name == "after" and (ratio > 1.35 or size > 2.8):
                raise ValueError(f"{view}: star points are elongated or oversized.")
        error = head_turn_error(folder/name)
        print(f"{name:6} 0.2-degree head turn: 95th percentile star position error {error:.2f} px")
        if name == "after" and error > 1.25:
            raise ValueError("The overlapping sky does not track the head turn.")


if __name__ == "__main__":
    main(Path(sys.argv[1]) if len(sys.argv)>1 else Path("Builds/QA/StarSky"))
