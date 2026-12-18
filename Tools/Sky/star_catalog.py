"""Bake the upper hemisphere's star positions for the First Light shader.

The texture stores catalogue records, not star images. Each nearby texel can look
up the same center. The shader measures angle from that center in 3D.
"""
from pathlib import Path
import math
import random
import struct
import zlib

SIZE = 512
REACH = 4  # Cells; the shader decodes offsets using this same radius.
RNG = random.Random(21972)
STARS = []


def direction(azimuth, altitude):
    az, alt = map(math.radians, (azimuth, altitude))
    return (math.sin(az)*math.cos(alt), math.sin(alt), math.cos(az)*math.cos(alt))


def add_star(ray, power, tint):
    # Keep close pairs optically distinct, including near catalogue cell boundaries.
    min_squared = math.radians(.96)**2
    for x,y,z,_,_ in STARS:
        if (ray[0]-x)**2 + (ray[1]-y)**2 + (ray[2]-z)**2 < min_squared:
            return
    STARS.append((*ray, power, tint))


def populate():
    # A few loose patterns add landmarks for a player who returns to the quay.
    patterns = [
        (38,49, ((-6,0,.68),(-2,1.4,.93),(.5,.9,.58),(3,-1,.82),(5,-2.1,.48))),
        (-81,39, ((-5,1,.75),(-2,2,.64),(1,2.2,.86),(4,.4,.45),(1,-1,.58))),
        (141,67, ((-7,0,.90),(-3,-1.2,.68),(2,.7,.40),(4,2.5,.77))),
    ]
    for az,alt,shape in patterns:
        for x,y,brightness in shape:
            add_star(direction(az+x/math.cos(math.radians(alt)),alt+y), brightness, RNG.random())
    # Equal solid angle in azimuth and sine of altitude. Add fainter members
    # along the same broad galactic band as the existing dust layer.
    while len(STARS) < 1850:
        y, az = RNG.random(), RNG.random()*math.tau
        horizontal = math.sqrt(1-y*y)
        ray = (horizontal*math.sin(az), y, horizontal*math.cos(az))
        band = .53*ray[0] + .74*ray[1] - .414*ray[2]
        if RNG.random() > .51 + .49*math.exp(-(band/.23)**2):
            continue
        power = .08 + .92*(RNG.random()**3.1)
        add_star(ray,power,RNG.random())


def channel(value):
    return round(255*max(0,min(1,value)))


def offset_byte(delta):
    # Thirty-two exact substeps per cell make adjacent records decode to the
    # same sky direction. Each signed offset occupies one byte.
    return max(0,min(255,128+round(delta*32)))


def bake():
    records = bytearray(SIZE*SIZE*4)
    nearest = [float('inf')]*(SIZE*SIZE)
    for x,y,z,power,tint in STARS:
        norm = abs(x)+y+abs(z)
        cx, cy = (.5+.5*x/norm)*SIZE, (.5+.5*z/norm)*SIZE
        for j in range(max(0, int(cy)-REACH), min(SIZE, int(cy)+REACH+1)):
            for i in range(max(0, int(cx)-REACH), min(SIZE, int(cx)+REACH+1)):
                dx, dy = cx-(i+.5), cy-(j+.5)
                if max(abs(dx),abs(dy)) >= REACH:
                    continue
                # Several texels can see one star, even across an octant edge.
                # Use sky distance for the decision where lookup regions overlap.
                px, pz = (i+.5)*2/SIZE-1, (j+.5)*2/SIZE-1
                py = 1-abs(px)-abs(pz)
                alignment = (x*px+y*py+z*pz)/math.sqrt(px*px+py*py+pz*pz)
                distance = 1-alignment
                idx = (SIZE-1-j)*SIZE+i  # PNG scanlines run from the top down.
                if distance < nearest[idx]:
                    nearest[idx] = distance
                    records[idx*4:idx*4+4] = bytes((offset_byte(dx),offset_byte(dy),
                                                     channel(power),channel(tint)))
    return records


def write_png(path, data):
    def chunk(tag, payload):
        return struct.pack('!I',len(payload))+tag+payload+struct.pack('!I',zlib.crc32(tag+payload))
    stride = SIZE*4
    rows = b''.join(b'\0'+data[i:i+stride] for i in range(0,len(data),stride))
    path.write_bytes(b'\x89PNG\r\n\x1a\n' +
                     chunk(b'IHDR',struct.pack('!2I5B',SIZE,SIZE,8,6,0,0,0)) +
                     chunk(b'IDAT',zlib.compress(rows,9)) + chunk(b'IEND',b''))


if __name__ == '__main__':
    populate()
    dest = Path(__file__).resolve().parents[2]/'Assets/Resources/FlightLandscape/StarCatalog.png'
    write_png(dest,bake())
    print(f'{len(STARS)} stars baked into {dest.name}')
