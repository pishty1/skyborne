"""Print the detective's travel papers, clock and dashboard details on one atlas."""
from pathlib import Path
import math
from PIL import Image, ImageDraw, ImageFont

fonts = Path('/System/Library/Fonts/Supplemental')
sheet = Image.new('RGB', (1024,1024), '#222226')
d = ImageDraw.Draw(sheet)
ink, rust, cream = '#253a3e', '#9d4028', '#f5dfad'
def label(x,y,word,size,colour=ink,face='DIN Alternate Bold.ttf',anchor='mm'):
    d.text((x,y), word, font=ImageFont.truetype(str(fonts/face),size), fill=colour,anchor=anchor)

# Typist's carbon copy. The names repeat information already heard in the interview.
d.rectangle((0,0,511,511),'#dac9a1')
d.rectangle((32,31,477,477),outline=ink,width=2)
label(254,70,'DISTRICT CONSTABULARY',29)
d.line((48,101,460,101),ink,4)
d.line((48,109,460,109),ink,1)
label(255,147,'MISSING PERSON',45,rust)
for i,t in enumerate(['05   /   BELL, MARTIN','Age       46','Address   Spindle Quay','Hotel     Mile End']):
    y=202+i*55
    label(52,y,t,29,ink,'Courier New Bold.ttf','lm')
    d.line((48,y+22,460,y+22),'#998568',1)
d.rectangle((273,415,448,461),outline=rust,width=4)
label(360,438,'OPEN   •   05',27,rust)
# Fold-out district map
d.rectangle((512,0,1023,511),'#d1bf94')
for i in range(16):
    d.line([(x,82+i*29+19*math.sin(x*.033+i*.4)+8*math.sin(x*.062)) for x in range(515,1022)],'#b8a880',2)
d.polygon([(810,510),(823,462),(910,421),(900,362),(956,327),(934,265),(1023,228),(1023,511)],'#719497')
route=[(531,494),(610,399),(595,340),(677,297),(762,327),(808,244),(738,167),(833,109),(947,132)]
d.line(route,cream,20,joint='curve')
d.line(route,rust,8,joint='curve')
for x,y in route[1::2]:d.ellipse((x-9,y-9,x+9,y+9),cream,ink,4)
label(772,48,'LOWER VALLEY',42)
label(736,384,'Mile End',28)
label(899,204,'Spindle Quay',32)
label(617,155,'Oven Row',26)
d.line((768,0,768,511),'#b1a07d',3)
# Ivory hands on a dark emerald instrument, reading 05:47
cx,cy=256,768
d.ellipse((2,514,510,1022),'#112629','#cb995b',8)
def point(i,r):
    return cx+r*math.sin(i*math.pi/30),cy-r*math.cos(i*math.pi/30)
for i in range(60):
    d.line([point(i,232),point(i,203 if i%5==0 else 219)],cream,6 if i%5==0 else 3)
    if i%5==0:label(*point(i,168),str(i//5 or 12),49,cream)
label(cx,cy-64,'MERIDIAN',23,cream)
for h,r,w in [(28.92,112,15),(47,197,10)]:
    d.line([point(h,-32),point(h,r)],cream,w)
d.ellipse((241,753,271,783),'#dc9a46')
# Touring pass, enamel dash script and gear pattern.
d.rectangle((512,512,1023,767),'#eacf95')
d.rectangle((528,527,1008,752),outline=ink,width=5)
d.rectangle((534,533,1002,597),ink)
label(768,565,'SPINDLE QUAY   •   FERRY',39,cream)
label(766,645,'MOTOR   /   SINGLE',47)
label(767,713,'06.00      No.  07136',32,rust,'Courier New Bold.ttf')
d.rectangle((512,768,1023,879),'#342820')
label(768,824,'M E R I D I A N    •    6',47,cream,'Baskerville.ttc')
d.rectangle((512,880,1023,1023),'#211f1d')
for i in range(3):
    x=544+i*40
    d.line((x,929,x,975),cream,4)
    for y,v in [(909,'135'[i]),(995,'24R'[i])]:label(x,y,v,29,cream)
d.line((544,951,624,951),cream,4)
for x,name in [(740,'LIGHTS'),(915,'CHOKE')]:label(x,948,name,36,cream)
sheet.save(Path(__file__).resolve().parents[2]/'Assets/Resources/Arrival/SaloonPrints.png')
