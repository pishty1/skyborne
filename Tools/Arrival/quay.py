"""Rebuild the Spindle Quay set with Blender (background --python this_file).

Design coordinates follow the game: metres, up Y, looking down +Z from the
passenger threshold. Editable construction groups are saved before batching.
"""
import math
import random
from pathlib import Path
from itertools import product

import bpy
from mathutils import Vector, Matrix

ROOT = Path(__file__).resolve().parents[2]
SOURCE = ROOT / "ArtSource/Arrival/Quay.blend"
EXPORT = ROOT / "Assets/Resources/Arrival/Quay.fbx"
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version = 0
scene = bpy.context.scene
scene.unit_settings.system = 'METRIC'
rng = random.Random(1919)
TAU = math.tau
# Seafront paint, warm-weathered oak, enamel and brass. Hex colours are sRGB.
INK="243437"; SHADE="32494A"; SEA="426764"; TEAL="517D78"; PALE="8FA9A1"
RED="84483B"; REDLIGHT="AE6B50"; OCHRE="BC8D59"; BRASS="CCA96D"; GOLD="E3C38D"
CREAM="E3D6B5"; PAPER="F3E5C5"; SIENNA="8E7060"; TIMBER="9E8C79"
WOOD="75685B"; DARKWOOD="594F48"; GLASS="638183"
WHITE="FFFFFF"
groups = {}
text_objects = {}
materials = {}
V=Vector

def to_bl(p):
    return V((-p[0],-p[2],p[1]))

def collection(name):
    if name not in groups:
        c=bpy.data.collections.new(name)
        scene.collection.children.link(c)
        groups[name]=c
    return groups[name]

def rgb(hexcol, brightness=1):
    return tuple(min(1,((int(hexcol[i:i+2],16)/255)*brightness)) for i in (0,2,4))

def linear(c):
    return c/12.92 if c<.04045 else ((c+.055)/1.055)**2.4

paint=bpy.data.materials.new("Quay | painted timber, iron and enamel")
paint.use_nodes=True
attr=paint.node_tree.nodes.new('ShaderNodeVertexColor')
attr.layer_name="Paint"
shader=paint.node_tree.nodes.get('Principled BSDF')
shader.inputs['Roughness'].default_value=.79
paint.node_tree.links.new(attr.outputs['Color'],shader.inputs['Base Color'])

class Part:
    """One editable mesh per fabrication operation, batched at export."""
    def __init__(self, group, name):
        self.group,self.name = group,name
        self.v=[]; self.f=[]; self.colors=[]

    def face(self, pts, color, shade=1, outward=None):
        pts=[V(p) for p in pts]
        if outward is not None and (pts[1]-pts[0]).cross(pts[2]-pts[0]).dot(V(outward))<0:
            pts.reverse()
        # The game-space to Blender basis reverses handedness.
        pts.reverse()
        first=len(self.v)
        self.v.extend(to_bl(p) for p in pts)
        self.f.append(tuple(range(first,first+len(pts))))
        self.colors.append(rgb(color,shade))

    def box(self, c, dims, color, bevel=0, axes=None):
        c=V(c); h=[v*.5 for v in dims]
        basis=[V((1,0,0)),V((0,1,0)),V((0,0,1))] if axes is None else axes
        def vec(q):
            return basis[0]*q[0]+basis[1]*q[1]+basis[2]*q[2]
        def ring(k, s, edge):
            a,b=(k+1)%3,(k+2)%3
            out=[]
            for u,v in ((-1,-1),(1,-1),(1,1),(-1,1)):
                q=[0,0,0];q[k]=s*h[k];q[a]=u*(h[a]-edge);q[b]=v*(h[b]-edge)
                out.append(c+vec(q))
            return out
        r=min(bevel,min(h)*.65)
        for k in range(3):
            for s in (-1,1):
                self.face(ring(k,s,r),color,1 if k==1 else .965,outward=basis[k]*s)
        if r < .0001: return
        def tip(signs,k):
            return c+vec([s*(h[i]-(0 if i==k else r)) for i,s in enumerate(signs)])
        for k in range(3):
            a,b=(k+1)%3,(k+2)%3
            for u,v in product((-1,1),repeat=2):
                signs=[0,0,0];signs[k]=-1;signs[a]=u;signs[b]=v
                p0,p1=tip(signs,a),tip(signs,b)
                signs[k]=1
                self.face([p0,p1,tip(signs,b),tip(signs,a)],color,1.02,outward=basis[a]*u+basis[b]*v)
        for signs in product((-1,1),repeat=3):
            self.face([tip(signs,i) for i in range(3)],color,1.03,outward=vec(signs))

    def beam(self, a,b, width,depth,color,bevel=0):
        a,b=V(a),V(b);axis=(b-a).normalized()
        side=axis.cross(V((0,1,0)) if abs(axis.y)<.95 else V((0,0,1))).normalized()
        self.box((a+b)/2,(width,(b-a).length,depth),color,bevel,[side,axis,side.cross(axis)])

    def tube(self,a,b,r,color,n=10,r1=None,cap=True):
        a,b=V(a),V(b);axis=(b-a).normalized()
        u=axis.cross(V((0,1,0)) if abs(axis.y)<.9 else V((0,0,1))).normalized()
        v=axis.cross(u)
        radial=[u*math.cos(TAU*i/n)+v*math.sin(TAU*i/n) for i in range(n)]
        aa=[a+d*r for d in radial]; bb=[b+d*(r if r1 is None else r1) for d in radial]
        for i in range(n):
            j=(i+1)%n; self.face([aa[i],aa[j],bb[j],bb[i]],color,outward=radial[i]+radial[j])
        if cap:
            self.face(aa,color,outward=-axis); self.face(bb,color,outward=axis)

    def finish(self):
        if not self.v: return
        m=bpy.data.meshes.new(self.name);m.from_pydata(self.v,[],self.f);m.update()
        attr=m.color_attributes.new(name="Paint",type='BYTE_COLOR',domain='CORNER')
        for p,c in zip(m.polygons,self.colors):
            val=(*map(linear,c),1)
            for idx in p.loop_indices: attr.data[idx].color=val
        m.materials.append(paint)
        o=bpy.data.objects.new(self.name,m);collection(self.group).objects.link(o)
        return o

def sign(group,name,message,center,width,height,color,face=(0,0,-1)):
    """Editable signwriter's outlines; baked to paint in the FBX."""
    face=V(face).normalized()
    right=face.cross(V((0,1,0))).normalized()
    up=right.cross(face).normalized()
    curve=bpy.data.curves.new(name,'FONT')
    curve.body=message;curve.align_x='CENTER';curve.align_y='CENTER';curve.space_character=1.12
    curve.resolution_u=4;curve.size=1
    o=bpy.data.objects.new(name,curve)
    collection(group).objects.link(o)
    # Use Blender's built-in typeface; the source contains no external font dependency.
    bpy.context.view_layer.update()
    bound=[V(p) for p in o.bound_box]
    w=max(p.x for p in bound)-min(p.x for p in bound)
    h=max(p.y for p in bound)-min(p.y for p in bound)
    sx,sy=width/w,height/h
    center_2d=(V((min(p.x for p in bound),min(p.y for p in bound)))+V((max(p.x for p in bound),max(p.y for p in bound))))*.5
    o.matrix_world=Matrix.Translation(to_bl(center)-to_bl(right)*center_2d.x*sx-to_bl(up)*center_2d.y*sy) @ Matrix((to_bl(right)*sx,to_bl(up)*sy,to_bl(face))).transposed().to_4x4()
    if color not in materials:
        m=bpy.data.materials.new("Enamel lettering | "+color)
        m.diffuse_color=(*map(linear,rgb(color)),1); materials[color]=m
    curve.materials.append(materials[color])
    text_objects[o.name]=color

def outline_xy(part,points,z,color):
    part.face([(x,y,z) for x,y in points],color,outward=(0,0,-1))

# Wharf deck. Deck boards, exposed end grain, splice plates and dowel heads.
deck=Part("01 | Quay structure","Quayside | caulked oak deck and fascia")
planks=['988779','A08D7A','958576','AA9580','9E8D77','A79583','968675']
for i in range(40):
    z=-3.1+i*.245
    seam=1.1 if i%3==0 else -1.6 if i%3==1 else -.45
    for x0,x1 in ((-5.75,seam-.006),(seam+.006,3.72)):
        deck.box(((x0+x1)/2,-.075,z),(x1-x0,.145,.233),rng.choice(planks))
    for x in (-3.14,1.45):
        dx=rng.uniform(-.03,.03)
        deck.face([(x+dx-.013,.0007,z),(x+dx,.0007,z+.017),(x+dx+.014,.0007,z+.001),(x+dx,.0007,z-.014)],WOOD,outward=(0,1,0))
    # Narrow tapering checks, painted into individual boards.
    for j in range(2):
        x=rng.uniform(-5.5,2.2);zz=z+rng.uniform(-.07,.07);l=rng.uniform(.13,.95)
        deck.face([(x,.001,zz),(x+l*.4,.001,zz+.007),(x+l,.001,zz+.003)],WOOD,.99,outward=(0,1,0))
deck.box((-1.01,-.23,6.60),(9.6,.42,.22),DARKWOOD,.015)
deck.box((-5.78,-.23,1.72),(.21,.43,10.0),WOOD,.015)
deck.box((3.73,-.21,1.72),(.18,.40,10.0),WOOD,.012)
# Practical loading edge, with short individually worn ivory line segments.
for i in range(10):
    deck.box((-5.35+i*.91,.006,6.09),(.81,.009,.074),CREAM)
deck.finish()

frame=Part("01 | Quay structure","Bent piles, braced stringers and steel straps")
for x in (-5.33,-1.12,3.35):
    frame.beam((x,-.37,-3.17),(x,-.37,6.62),.27,.43,WOOD)
    for z in (-2.85,1.45,6.16):
        frame.box((x,-2.35,z),(.43,4.65,.45),WOOD,.025)
        for h in (-.44,-1.31): frame.box((x,h,z),(.46,.085,.48),SHADE,.008)
for x0,x1 in ((-5.33,-1.12),(-1.12,3.35)):
    frame.beam((x0,-3.8,6.16),(x1,-.55,6.16),.20,.20,DARKWOOD)
    frame.beam((x0,-.55,6.04),(x1,-3.8,6.04),.19,.18,SIENNA)
# The right-hand boardwalk meets the original town quay.
for i in range(27):
    x=3.87+i*.23;frame.box((x,-.085,1.4),(.218,.15,1.72),rng.choice(planks))
for z in (.64,2.16):
    frame.beam((3.72,-.27,z),(10,-.27,z),.18,.24,WOOD)
    for x in (4.05,6.62,9.30):
        frame.box((x,.45,z),(.11,.96,.11),TEAL,.012)
    frame.beam((4.05,.9,z),(9.92,.9,z),.085,.095,WOOD,.008)
frame.finish()

# A unique car, built from a sheet-metal waist, shutters and timber-framed apertures.
cab=Part("02 | Cable ferry no. 2","No 02 | car shell, running boards and interior")
cx,cz=-3.60,3.69
cab.box((cx,.13,cz),(3.82,.25,2.54),INK,.09)
cab.box((cx,.266,cz),(3.57,.055,2.34),WOOD,.022)
for z in (2.49,4.89):
    cab.box((cx,.62,z),(3.63,.83,.115),SEA,.028)
    cab.box((cx,.93,z),(3.65,.094,.15),CREAM,.015)
    cab.box((cx,.50,z),(3.65,.039,.145),OCHRE,.007)
for x in (-5.37,-1.83):
    cab.box((x,.65,cz),(.12,.82,2.40),SEA,.031)
    cab.box((x,.93,cz),(.15,.094,2.40),CREAM,.012)
    cab.box((x,.50,cz),(.15,.039,2.4),OCHRE,.006)
    for z in (2.53,4.84):
        cab.box((x,1.66,z),(.135,1.52,.135),SEA,.025)
    # Side hatch glass preserves a dark innermost sill.
    cab.box((x,2.215,cz),(.13,.17,2.4),SEA,.021)
    for z in (3.00,3.54,4.38): cab.box((x,1.58,z),(.126,1.29,.062),TEAL,.014)
    for z in (2.73,3.26,4.59): cab.box((x,1.62,z),(.053,1.11,.36 if z!=3.26 else .47),GLASS)
    # The remaining panes have dark drawn roller blinds.
    cab.box((x,1.60,3.955),(.080,1.17,.78),SHADE,.018)
for x in (-5.12,-2.04):
    cab.box((x,.49,2.435),(.17,.26,.055),REDLIGHT,.015)
# Front face: split weather shutters, central sign and sealed narrow entry.
for a,b in ((-5.31,-4.31),(-4.20,-3.20),(-3.09,-2.52)):
    cab.box(((a+b)/2,1.64,2.505),(b-a,1.20,.083),SHADE,.014)
    for n in range(12):
        yy=1.11+n*.095
        cab.box(((a+b)/2,yy,2.453),(b-a-.035,.070,.055),rng.choice([SEA,TEAL,SEA]),.008)
        cab.box(((a+b)/2,yy+.030,2.420),(b-a-.044,.008,.009),PALE)
for x in (-5.34,-4.26,-3.145,-2.46):
    cab.box((x,1.62,2.435),(.085,1.38,.12),CREAM,.014)
cab.box((cx,2.245,2.5),(3.65,.16,.16),SEA,.025)
for z in (4.89,):
    cab.box((cx,2.34,z),(3.65,.21,.13),SEA,.022)
    for x,ww in ((-5.03,.64),(-2.16,.59)):
        cab.box((x,1.60,z),(ww,1.28,.12),SEA,.014)
        for n in range(6):cab.box((x,1.18+n*.158,z+.07),(ww-.1,.032,.035),TEAL,.004)
    for x in (-4.68,-2.52):
        cab.box((x,1.65,z),(.085,1.25,.15),CREAM,.013)
    cab.box((-3.60,1.015,z),(2.26,.074,.165),OCHRE,.013)
    cab.box((-3.60,2.24,z),(2.26,.074,.155),CREAM,.012)
# A glazed sash retains a narrow top reflection strip and one subdividing bar.
cab.box((-3.60,2.175,4.882),(2.04,.07,.025),GLASS)
cab.box((-4.41,1.64,4.90),(.029,1.20,.05),TEAL)
# Curved coach-style roof, outlined in pale fascia, then tarred standing seams.
for name,h,w,dep,col in [('rain drip',2.43,3.91,2.68,CREAM),('eave',2.50,3.94,2.70,RED),
                        ('crown',2.58,3.76,2.54,TEAL),('cap',2.65,3.49,2.12,SEA)]:
    cab.box((cx,h,cz),(w,.094,dep),col,.040)
for x in (-5.05,-4.49,-3.91,-3.31,-2.72,-2.14):
    cab.box((x,2.709,cz),(.032,.040,2.07),PALE,.011)
cab.finish()

fittings=Part("02 | Cable ferry no. 2","No 02 | door, brass fittings, seals and hanger")
fittings.box((-2.13,1.42,2.429),(.59,1.76,.115),WOOD,.024)
fittings.box((-2.13,1.73,2.365),(.415,.89,.031),GLASS,.02)
fittings.box((-2.13,.91,2.36),(.42,.60,.025),SEA,.016)
for x in (-2.37,-1.88):
    fittings.box((x,1.42,2.35),(.042,1.70,.03),BRASS,.008)
fittings.box((-1.94,1.15,2.315),(.052,.22,.043),BRASS,.012)
fittings.beam((-2.43,.98,2.315),(-1.85,1.32,2.315),.087,.018,CREAM,.002)
fittings.tube((-2.15,1.14,2.30),(-2.15,1.14,2.282),.053,RED,12)
for x in [-5.26,-4.93,-4.60,-4.27,-3.94,-3.61,-3.28,-2.95,-2.62]:
    for y in (.40,.84,2.25): fittings.tube((x,y,2.42),(x,y,2.402),.019,BRASS,6)
for x in (-5.1,-2.1):
    for z in (2.77,4.54):
        fittings.beam((x,2.71,z),(cx,3.57,cz),.083,.09,INK,.012)
fittings.box((cx,3.64,cz),(.51,.22,.30),RED,.025)
for x in (-3.81,-3.40):
    fittings.tube((x,3.85,cz-.085),(x,3.85,cz+.085),.199,INK,16)
    fittings.tube((x,3.85,cz-.105),(x,3.85,cz+.105),.125,BRASS,14)
    fittings.tube((x,3.85,cz-.118),(x,3.85,cz+.118),.060,RED,8)
# Elevated rail to a side siding connects this sealed vehicle to the terminal.
fittings.beam((-8.1,4.045,cz),(-.62,4.045,cz),.10,.10,INK,.008)
for x in (-5.60,-.73):
    fittings.beam((x,0,5.88),(x,4.41,5.88),.16,.21,TEAL,.018)
    fittings.beam((x,4.36,5.87),(x,4.36,3.64),.14,.17,SEA,.011)
    fittings.beam((x,3.48,5.85),(x,4.33,4.68),.078,.10,INK,.008)
    fittings.beam((x,4.36,3.7),(x,4.04,3.7),.059,.082,BRASS,.004)
# The right-hand shutter mullion carries the plate at the passenger sightline.
plate_x=-3.15
fittings.box((plate_x,1.65,2.36),(1.10,.53,.074),INK,.036)
fittings.box((plate_x,1.65,2.315),(1.04,.475,.019),OCHRE,.024)
fittings.box((plate_x,1.65,2.300),(.99,.432,.015),RED,.020)
fittings.finish()
sign("02 | Cable ferry no. 2","No 02 | fleet number","02",(plate_x,1.655,2.285),.58,.28,PAPER)

# Platform identity: double post, gently rounded enamel board, inlaid trim and
# brass countersunk fixings; arranged as an asymmetrical counterweight to the cabin.
station=Part("03 | Platform wayfinding","Station enamel, coved posts and brackets")
sx,sz=1.16,5.53
for x in (sx-1.95,sx+1.95):
    station.box((x,.15,sz),(.30,.30,.31),DARKWOOD,.022)
    station.box((x,1.51,sz),(.18,2.95,.19),SEA,.018)
    station.box((x,2.48,sz),(.23,.72,.25),TEAL,.019)
    station.box((x,3.13,sz),(.24,.095,.25),BRASS,.012)
    station.tube((x,3.17,sz),(x,3.26,sz),.132,SEA,8,.039)
station.box((sx,2.73,sz),(4.40,.87,.14),INK,.063)
station.box((sx,2.73,sz-.074),(4.32,.797,.028),BRASS,.038)
station.box((sx,2.73,sz-.093),(4.23,.718,.022),SEA,.033)
for x in (sx-2.04,sx+2.04):
    for y in (2.48,2.97):
        station.tube((x,y,sz-.104),(x,y,sz-.115),.022,BRASS,8)
station.box((sx,2.49,sz-.106),(2.77,.012,.007),PALE)
station.finish()
sign("03 | Platform wayfinding","Quay enamel | lettering","SPINDLE QUAY",(sx,2.77,sz-.12),3.42,.324,PAPER)

# Architectural signal, maritime rope fittings and hand brake on the right edge.
ops=Part("04 | Landing hardware","Capstan, rope guides and stop signal")
def ring(part,c,r,wire,axis,color,n=24):
    axis=V(axis).normalized()
    u=axis.cross(V((0,1,0)) if abs(axis.y)<.95 else V((1,0,0))).normalized()
    v=axis.cross(u)
    pts=[V(c)+r*(u*math.cos(TAU*i/n)+v*math.sin(TAU*i/n)) for i in range(n)]
    for i in range(n):part.tube(pts[i],pts[(i+1)%n],wire,color,5,cap=False)
for x,z in ((2.90,-.15),(3.08,4.30),(-5.43,1.21)):
    ops.box((x,.051,z),(.42,.10,.43),INK,.017)
    ops.tube((x,.10,z),(x,.36,z),.146,INK,12,.107)
    ops.tube((x,.34,z),(x,.42,z),.177,TEAL,12,.144)
    for a in range(4):
        dx=.17*math.cos(a*math.pi/2+.785);dz=.17*math.sin(a*math.pi/2+.785)
        ops.tube((x+dx,.102,z+dz),(x+dx,.118,z+dz),.025,BRASS,6)
for i in range(4):ring(ops,(2.91,.052+i*.031,.36),.235-.02*i,.017,(0,1,0),OCHRE,20)
# Short west end and distant right railing leave the foreground interview unobstructed.
for a,b in (((-5.5,.94,-1.80),(-5.5,.94,.55)),((-.4,.88,6.30),(3.28,.88,6.30))):
    ops.beam(a,b,.078,.097,WOOD,.009)
    for f in (0,.5,1):
        v=V(a).lerp(V(b),f)
        ops.box((v.x,v.y*.50,v.z),(.10,v.y,.12),SEA,.011)
        ops.box((v.x,v.y-.12,v.z),(.12,.041,.14),BRASS,.004)
    a=V(a);b=V(b); a.y=.50;b.y=.50
    mid=(a+b)*.5;mid.y-=.10
    ops.tube(a,mid,.020,INK,7);ops.tube(mid,b,.020,INK,7)
# A single coat hook and port-side jamb frame the player's original threshold.
ops.box((-1.16,.60,-1.35),(.088,1.20,.17),SEA,.016)
ops.box((-1.16,1.08,-1.36),(.107,.070,.21),BRASS,.012)
ops.box((-1.67,.62,-1.35),(.95,.73,.105),TEAL,.018)
ops.box((-1.67,1.018,-1.35),(1.08,.092,.17),WOOD,.025)
ops.finish()

# Protective timber backrests, gangway ribbing and painted passing marks.
trim=Part("05 | Rail marks and lamps","Lamp standards and quay work light")
def lamp(p,stem=True):
    x,y,z=p
    if stem:
        trim.box((x,y+.76,z),(.126,1.52,.13),TEAL,.012)
        trim.box((x,y+.11,z),(.205,.22,.21),SHADE,.012)
    h=y+(1.52 if stem else 0)
    for y0,y1,r0,r1,col in ((0,.08,.13,.11,INK),(.08,.135,.11,.16,BRASS),(.135,.39,.14,.105,"EAD8A9"),(.39,.47,.18,.08,SEA),(.47,.52,.07,.034,BRASS)):
        trim.tube((x,h+y0,z),(x,h+y1,z),r0,col,8,r1)
    for i in range(4):
        a=TAU*(i/4+.125)
        trim.beam((x+.143*math.cos(a),h+.13,z+.143*math.sin(a)),(x+.11*math.cos(a),h+.393,z+.11*math.sin(a)),.017,.018,INK)
lamp((3.24,0,3.08))
lamp((-5.17,2.72,3.07),False)
# Period timetable print in a gasketed notice case. Its 2:3 paper is supplied
# as a separate texture by the scene; cabinet and glass clips stay editable.
px,py,pz=2.26,1.54,2.93
trim.box((px,1.03,pz+.15),(.15,2.06,.16),TEAL,.016)
trim.box((px,.12,pz+.15),(.235,.24,.24),INK,.015)
trim.box((px,py,pz+.092),(.89,1.30,.15),INK,.027)
trim.box((px,py,pz+.046),(.86,1.27,.076),BRASS,.016)
trim.box((px,py,pz+.015),(.802,1.181,.028),PAPER,.008)
trim.box((px,py+.676,pz+.031),(.95,.075,.20),SEA,.023)
for side in (-1,1):
    for level in (-1,1):
        x=px+side*.416;y=py+level*.606
        trim.tube((x,y,pz+.012),(x,y,pz+.0008),.015,INK,6)
# The bird's feet meet the weather-worn cap above the cable-stop chain.
bx,bz=-1.17,2.48
trim.box((bx,.79,bz),(.194,1.58,.203),SEA,.018)
trim.box((bx,.13,bz),(.27,.25,.27),INK,.012)
trim.box((bx,1.50,bz),(.215,.075,.222),BRASS,.009)
trim.box((bx,1.625,bz),(.29,.13,.28),WOOD,.022)
trim.beam((bx,1.11,bz),(-1.57,.97,3.1),.034,.039,INK)
trim.finish()

# Preserve the working source, its editable station type, and inspection viewpoint.
SOURCE.parent.mkdir(exist_ok=True,parents=True);EXPORT.parent.mkdir(exist_ok=True,parents=True)
scene.world=bpy.data.worlds.new("Quay daylight")
scene.world.color=(.34,.38,.40)
for area in bpy.context.screen.areas:
    if area.type=='VIEW_3D':
        space=area.spaces.active
        space.region_3d.view_rotation=to_bl((0,-.04,1)).to_track_quat('-Z','Y')
        space.region_3d.view_distance=11
        space.region_3d.view_location=to_bl((-.42,1.30,2.1))
        space.shading.color_type='VERTEX'
bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE))

# Export one mesh per fabrication group, using a single shared paint slot.
# The editable Blender document above retains independent assemblies and lettering.
export_objects=[]
graph=bpy.context.evaluated_depsgraph_get()
for name,c in groups.items():
    vs=[];fs=[];cs=[]
    for src in list(c.objects):
        e=src.evaluated_get(graph);m=e.to_mesh()
        m.calc_loop_triangles()
        # Apply object transforms here so importer output has a single metre-space pivot.
        base=len(vs);vs.extend(src.matrix_world @ v.co for v in m.vertices)
        att=m.color_attributes.get("Paint")
        flat=(*map(linear,rgb(text_objects[src.name])),1) if src.name in text_objects else None
        for tri in m.loop_triangles:
            fs.append(tuple(base+j for j in tri.vertices))
            cs.extend([tuple(att.data[q].color) for q in tri.loops] if att else [flat]*3)
        e.to_mesh_clear()
    mesh=bpy.data.meshes.new(name+" export")
    mesh.from_pydata(vs,[],fs);mesh.update()
    color=mesh.color_attributes.new(name="Paint",type='BYTE_COLOR',domain='CORNER')
    for dst,src in zip(color.data,cs):dst.color=src
    mesh.materials.append(paint)
    obj=bpy.data.objects.new(name.split('|')[1].strip(),mesh);scene.collection.objects.link(obj);export_objects.append(obj)
bpy.ops.object.select_all(action='DESELECT')
for o in export_objects:o.select_set(True)
bpy.context.view_layer.objects.active=export_objects[0]
bpy.ops.export_scene.fbx(filepath=str(EXPORT),use_selection=True,axis_forward='-Z',axis_up='Y',
    bake_space_transform=True,apply_scale_options='FBX_SCALE_UNITS',add_leaf_bones=False,
    object_types={'MESH'},bake_anim=False,mesh_smooth_type='FACE',use_tspace=False)
print("QUAY_EXPORT",len(export_objects),"meshes;",sum(len(o.data.polygons) for o in export_objects),"triangles.",EXPORT)
