"""Bake the high-cloud mask in ValleySkyAtlas, preserving its other layers.

Run with Python, NumPy and Pillow. Coordinates are world-space unit directions,
so noise frequency and tuft width do not depend on distance from the horizon.
"""
from pathlib import Path
import sys

import numpy as np
from PIL import Image

ATLAS = Path(__file__).resolve().parents[2] / "Assets/Resources/FlightLandscape/ValleySkyAtlas.png"
LATTICE = np.random.default_rng(56083).uniform(-1, 1, (64, 64, 64)).astype(np.float32)


def ease(t):
    return t*t*(3-2*t)


def ramp(lo, hi, t):
    return ease(np.clip((t-lo)/(hi-lo), 0, 1))


def noise(x, y, z):
    # Interpolated noise in three dimensions; the same direction sampled on
    # either side of an atlas fold always names the same part of the cloud.
    ix, iy, iz = (np.floor(k).astype(np.int32) for k in (x, y, z))
    fx, fy, fz = (ease(k-i) for k, i in ((x, ix), (y, iy), (z, iz)))
    def sample(dz):
        row0 = (1-fx)*LATTICE[ix%64, iy%64, (iz+dz)%64] + fx*LATTICE[(ix+1)%64, iy%64, (iz+dz)%64]
        row1 = (1-fx)*LATTICE[ix%64, (iy+1)%64, (iz+dz)%64] + fx*LATTICE[(ix+1)%64, (iy+1)%64, (iz+dz)%64]
        return (1-fy)*row0 + fy*row1
    return (1-fz)*sample(0) + fz*sample(1)


def cloud_mask(x, y, z):
    # A few loose banks with clear blue air between them. Position and wind
    # direction both vary across the dome rather than following atlas rows.
    along = .80*x - .60*z
    across = .60*x + .80*z
    broad = noise(3.8*x+7, 3.8*y+9, 3.8*z+2)
    broad += .39*noise(7.4*x+22, 7.4*y+3, 7.4*z+31)
    banks = ramp(-.18, .36, broad)
    turn = noise(3.6*y+8, 3.6*along+2, 3.6*across+13)
    shear = noise(6*along+11, 6*across+41, 6*y+1)
    plume = noise(5.1*along+1.4*turn, 12.1*across+1.35*turn, 8.3*y+.55*shear)
    wisps = noise(12.5*along+1.9*turn, 31*across+2.6*shear, 19*y+1.3*turn)
    edge = noise(31*x+8, 31*y+12, 31*z+1)
    shape = .76*plume + .34*wisps + .16*edge
    density = .055 + .93*ramp(-.50, .46, shape)
    return banks*density*ramp(.035, .20, y)


def bake(path):
    with Image.open(path) as source:
        image = np.array(source.convert('RGBA'))
    height, width = image.shape[:2]
    x = 2*(np.arange(width, dtype=np.float32)+.5)/width - 1
    for row in range(0, height, 64):
        rows = np.arange(row, min(row+64, height), dtype=np.float32)
        z = 1 - 2*(rows[:, None]+.5)/height
        # Inverse of FirstLight.SkyUv; use the top-left PNG origin.
        y = 1 - np.abs(x) - np.abs(z)
        inv_length = 1/np.sqrt(x*x + y*y + z*z)
        green = cloud_mask(x*inv_length, y*inv_length, z*inv_length)
        image[row:row+len(rows), :, 1] = np.rint(np.clip(green, 0, 1)*255).astype(np.uint8)
    Image.fromarray(image).save(path, optimize=True)


if __name__ == '__main__':
    bake(Path(sys.argv[1]) if len(sys.argv)>1 else ATLAS)
