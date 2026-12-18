"""Paint four deterministic pine silhouettes into the roadside cutout atlas."""
import math
import random
from pathlib import Path
from PIL import Image, ImageDraw

width, height = 256, 512
atlas = Image.new('RGBA', (width * 4, height), (48, 67, 58, 0))
for variant in range(4):
    rng = random.Random(806 + variant)
    tree = Image.new('RGBA', (width, height), (48, 67, 58, 0))
    draw = ImageDraw.Draw(tree)
    cx = width // 2
    draw.polygon([(cx-4,506),(cx-1,20),(cx+2,45),(cx+5,506)], fill='#685946')
    for _ in range(130):
        y = rng.randrange(180,497)
        x = cx + rng.randrange(-2,4)
        draw.line((x,y,x-1,y+rng.randrange(2,9)), fill=rng.choice(['#483f32','#8a7961']))
    for row in reversed(range(35)):
        t = row / 34
        y = 15 + row * (10 + variant * .34)
        for side in (-1,1):
            length = (4+104*t**.83)*rng.uniform(.68,1.06)
            sag = length*rng.uniform(.22,.48)
            draw.line((cx,y,cx+side*length*.55,y+sag*.85,cx+side*length,y+sag*.72), fill='#514e3e',width=2)
            for k in range(max(3,int(length*.63))):
                f=rng.random()
                px=cx+side*f*length
                py=y+sag*(1-(1-f)**2)-sag*.25*f**3
                brush=(5+15*t)*(1-.50*f)*rng.uniform(.62,1.24)
                for needle in range(8):
                    n=(needle-3.5)/3.5
                    green=rng.choice([(47,66,56),(58,79,64),(70,90,73),(81,99,80)])
                    draw.line((px,py,px+side*brush*(.3+n*.65),py+brush*(1-abs(n)*.46)),fill=green,width=2)
    atlas.paste(tree,(width*variant,0))
atlas.save(Path(__file__).resolve().parents[2]/'Assets/Resources/Arrival/RoadPines.png')
