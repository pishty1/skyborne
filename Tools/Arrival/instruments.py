"""Draw the saloon's backlit instrument artwork at four pixels per millimetre."""
from pathlib import Path
from math import radians, sin, cos
from PIL import Image, ImageDraw, ImageFont, ImageFilter, ImageChops

folder = Path(__file__).resolve().parents[2] / "Assets/Resources/Arrival"
amber = (255, 200, 116)
paper = (255, 225, 168)
red = (255, 84, 36)
font_path = "/System/Library/Fonts/Supplemental/DIN Alternate Bold.ttf"

def text(x, y, label, size, color=amber):
    font = ImageFont.truetype(font_path, size)
    draw.text((x, y), label, font=font, anchor="mm", fill=color)

def save(name):
    halo = image.filter(ImageFilter.GaussianBlur(8))
    ImageChops.add(image, halo, scale=1.16).save(folder / (name + ".png"))

image = Image.new("RGB", (2048, 800), (9, 12, 14))
draw = ImageDraw.Draw(image)
for cx, radius, label, steps, stride in [(212,146,"FUEL",4,1),(688,296,"MPH",12,10),
                                          (1360,296,"RPM × 1000",8,1),(1836,146,"TEMP",4,1)]:
    cy = 400
    def point(angle, r):
        return cx + r*sin(radians(angle)), cy - r*cos(radians(angle))
    small = radius < 200
    arc = 78 if small else 132
    draw.ellipse((cx-radius,cy-radius,cx+radius,cy+radius),fill=(12,15,16),outline=(121,83,49),width=6)
    for i in range(steps*5+1):
        theta = -arc + 2*arc*i/(steps*5)
        color = red if (label.startswith("RPM") and i>=30) or (label=="TEMP" and i>=17) else paper
        major = i%5==0
        draw.line([point(theta,radius*.92),point(theta,radius*(.79 if major else .86))],fill=color,width=7 if major else 4)
        if major and not small:
            text(*point(theta,radius*.66), str(i//5*stride), 44, color)
    if small:
        text(cx-84,cy-19,"E" if label=="FUEL" else "C",34)
        text(cx+84,cy-19,"F" if label=="FUEL" else "H",34)
    text(cx,cy+(60 if small else 102),label,30 if small else 32)
    if label=="MPH":
        draw.rounded_rectangle((cx-110,cy+144,cx+110,cy+199),6,fill=(48,38,26))
        text(cx,cy+170,"0 8 7 3 1 6",38,paper)
    if label.startswith("RPM"):
        text(cx,cy+163,"◀     ▶",32,(109,144,102))
save("SaloonDials")

image=Image.new("RGB",(1024,192),(18,17,13))
draw=ImageDraw.Draw(image)
for i in range(101):
    x=42+i*9.4
    draw.line((x,36,x,69 if i%5==0 else 51),fill=amber,width=3)
    if i%10==0:
        text(x,100,str(88+i//5),32,paper)
draw.line((27,130,998,130),fill=(125,92,52),width=2)
text(512,157,"F M      •      S T E R E O",25)
draw.line((397,12,397,181),fill=red,width=7)
save("SaloonRadio")
