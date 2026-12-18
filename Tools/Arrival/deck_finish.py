"""Bake architecture-only occlusion and a tileable cut-oak grain, using Blender."""
import math
from pathlib import Path
import struct
import zlib

import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

out = Path(__file__).resolve().parents[2] / 'Assets/Resources/Arrival'

def gray_png(name, values):
    height, width = values.shape
    pixels = np.asarray(np.clip(values*255+.5,0,255), dtype=np.uint8)
    def chunk(kind, data):
        return struct.pack('!I',len(data)) + kind + data + struct.pack('!I',zlib.crc32(kind+data))
    # Images are passed in UV order (origin in the lower left).
    rows = b''.join(b'\0'+row.tobytes() for row in pixels[::-1])
    (out/name).write_bytes(b'\x89PNG\r\n\x1a\n' +
        chunk(b'IHDR',struct.pack('!2I5B',width,height,8,0,0,0,0)) +
        chunk(b'IDAT',zlib.compress(rows,9)) + chunk(b'IEND',b''))

# Ring boundaries follow the board length. All phase functions wrap around the tile.
v,u = np.mgrid[0:512,0:512]/512
tau = math.tau
phase = v*19 + .43*np.sin(tau*(u+v)) + .19*np.sin(tau*(2*u-3*v))
for cx,cy in ((.26,.68),(.73,.18)):
    dx = np.sin(math.pi*(u-cx))
    dy = np.sin(math.pi*(v-cy))
    phase += .83*np.exp(-7*dx*dx-39*dy*dy)
fine = v*78 + .35*np.sin(tau*phase) + .21*np.sin(tau*(3*u-v))
grain = .57 - .19*((1+np.cos(tau*phase))*.5)**6 - .105*((1+np.cos(tau*fine))*.5)**7
grain += .043*np.sin(tau*(v*6+u)) + .021*np.random.default_rng(805).normal(size=u.shape)
gray_png('OakGrain.png',grain)

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=str(out/'Quay.fbx'))
verts, faces = [], []
for obj in bpy.context.selected_objects:
    if obj.type != 'MESH':
        continue
    base = len(verts)
    verts.extend(obj.matrix_world @ vertex.co for vertex in obj.data.vertices)
    faces.extend([tuple(base+i for i in p.vertices) for p in obj.data.polygons])
tree = BVHTree.FromPolygons(verts,faces)
# Cosine-weighted hemisphere, restricted to two metres so the result works at every hour.
rays = []
for k in range(40):
    r = math.sqrt((k+.5)/40)
    theta = tau*.618033989*k
    rays.append(Vector((r*math.cos(theta),r*math.sin(theta),math.sqrt(1-r*r))))
size = 192
occlusion = np.empty((size,size))
for j in range(size):
    z = -4 + 11*(j+.5)/size
    for i in range(size):
        x = -7 + 18*(i+.5)/size
        origin = Vector((-x,-z,.022))
        blocked = 0
        for ray in rays:
            dist = tree.ray_cast(origin,ray,2.4)[3]
            if dist is not None:
                blocked += 1-min(1,dist/2.4)**1.5
        occlusion[j,i] = 1-blocked/len(rays)
gray_png('DeckOcclusion.png',occlusion)
print('Baked quay occlusion using',len(faces),'faces; minimum ambient visibility',occlusion.min())
