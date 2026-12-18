"""Original travelling kit for the Meridian. Blender 3.4, metres, Unity car space."""
from pathlib import Path
from math import cos,sin,tau,radians
import bpy
from mathutils import Vector
root=Path(__file__).resolve().parents[2]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version=0
chrome,ivory,black,hide,brass=0xD5D1BB,0xF8DFB2,0x161A1F,0x86462A,0xDAA65C
mat=bpy.data.materials.new('Touring kit')
mat.use_nodes=True
attr=mat.node_tree.nodes.new('ShaderNodeVertexColor')
attr.layer_name='Paint'
mat.node_tree.links.new(attr.outputs['Color'],mat.node_tree.nodes['Principled BSDF'].inputs['Base Color'])

def frame(label,at,angle):
    global name,origin,c,s
    name=label
    origin=Vector(at)
    c,s=cos(radians(angle)),sin(radians(angle))
def point(p):
    x,y,z=p
    a,b,d=origin+Vector((c*x+s*z,y,-s*x+c*z))
    return Vector((-a,-d,b))
def mesh(label,points,faces,color):
    m=bpy.data.meshes.new(label)
    m.from_pydata([point(p) for p in points],[],faces)
    m.update()
    o=bpy.data.objects.new(name+' | '+label,m)
    bpy.context.collection.objects.link(o)
    m.materials.append(mat)
    paint=m.color_attributes.new(name='Paint',type='BYTE_COLOR',domain='CORNER')
    rgba=tuple(((color>>k)&255)/255 for k in (16,8,0))+(1,)
    for x in paint.data:x.color_srgb=rgba
    return o
def box(label,pos,size,color,bevel=0):
    pts=[tuple(p+t*d*.5 for p,d,t in zip(pos,size,(a,b,h))) for h in (-1,1) for b in (-1,1) for a in (-1,1)]
    o=mesh(label,pts,[(0,1,3,2),(4,6,7,5),(0,4,5,1),(2,3,7,6),(0,2,6,4),(1,5,7,3)],color)
    if bevel:
        mod=o.modifiers.new('Rounded edges','BEVEL')
        mod.width=bevel
        mod.segments=2
def rod(label,a,b,r,color,n=16):
    a,b=Vector(a),Vector(b)
    axis=(b-a).normalized()
    u=axis.orthogonal().normalized()*r
    v=axis.cross(u)
    pts=[p+u*cos(i*tau/n)+v*sin(i*tau/n) for p in (a,b) for i in range(n)]
    faces=[(i,n+i,n+(i+1)%n,(i+1)%n) for i in range(n)]
    faces.extend([tuple(range(n)),tuple(reversed(range(n,2*n)))])
    mesh(label,pts,faces,color)

# A 35 mm rangefinder with a collapsible coated lens, wind lever and leather half case.
frame('Rangefinder',(.49,.906,.682),32)
box('Grip',(0,.042,0),(.153,.078,.05),black,.009)
box('Top plate',(0,.076,0),(.154,.019,.051),chrome,.004)
box('Leather shoe',(0,.01,0),(.157,.019,.054),0x643625,.004)
box('Base piping',(0,.019,0),(.154,.0025,.052),brass)
box('Finder',(-.049,.076,-.027),(.025,.013,.004),black,.001)
box('Finder glass',(-.049,.076,-.0295),(.019,.009,.002),0x6CA3AC)
box('Hot shoe',(0,.087,0),(.023,.004,.022),black)
for side in [-1,1]:
    x=side*.054
    rod('Wind knob',(x,.085,0),(x,.095,0),.013,chrome,24)
    rod('Knob inset',(x,.095,0),(x,.096,0),.009,black)
    box('Index',(x,.0965,0),(.012,.001,.0018),ivory)
    box('Strap lug',(side*.077,.05,0),(.008,.011,.008),brass,.001)
box('Advance lever',(.04,.093,.009),(.04,.003,.007),chrome,.001)
rod('Shutter',(.028,.085,-.012),(.028,.092,-.012),.005,0x943822)
rod('Meter',(-.022,.076,-.026),(-.022,.076,-.03),.005,0x325555)
for i,(r,col) in enumerate([(.034,chrome),(.032,black),(.031,chrome),(.030,black),(.031,black),(.029,brass),(.028,black),(.025,chrome),(.024,black),(.020,0x21465A),(.016,0x101728)]):
    z=-.024-.004*i
    rod('Lens',(.007,.043,z),(.007,.043,z-.0041),r,col,36)
for i in range(32):
    a=tau*i/32
    x,y=.007+.031*cos(a),.043+.031*sin(a)
    rod('Focus rib',(x,y,-.036),(x,y,-.044),.0009,0x63635E,5)
    if i%2==0:rod('Aperture mark',(x,y,-.031),(x,y,-.033),.00085,ivory,4)
rod('Catchlight',(.001,.05,-.068),(.001,.05,-.069),.004,0x99CCCB)
rod('Reflection',(.014,.037,-.068),(.014,.037,-.069),.002,0xA17C50)
box('Red dot',(.058,.05,-.0255),(.017,.01,.002),0xB33E26,.0009)
for x in (-.07,.069):
    rod('Rivet',(x,.076,-.026),(x,.076,-.027),.002,black,8)
# Hotel luggage faces the driver. The handle folds forward over the stitched lid.
frame('Overnight case',(.13,.686,-1.18),-174)
box('Body',(0,.156,0),(.57,.312,.225),0x653823,.03)
box('Lid',(0,.156,-.085),(.576,.316,.069),hide,.019)
box('Piping',(0,.156,-.057),(.581,.321,.011),0xBD8252,.005)
for side in (-1,1):
    x=.196*side
    box('Strap',(x,.157,0),(.04,.324,.252),0x3F241A,.013)
    box('Clasp',(x,.247,-.129),(.054,.055,.007),brass,.003)
    box('Leather tab',(x,.245,-.134),(.035,.037,.007),0x553425,.003)
    box('Pin',(x,.25,-.139),(.006,.029,.004),brass)
    for i in range(16):
        for edge in (-1,1):box('Stitch',(x+edge*.015,.026+i*.017,-.1264),(.0015,.008,.001),0xD6A776)
    for h in (.025,.289):
        box('Corner',(side*.255,h,-.112),(.058,.046,.023),brass,.009)
    rod('Handle mount',(side*.080,.31,0),(side*.080,.36,0),.01,brass)
rod('Grip',(-.081,.36,0),(.081,.36,0),.014,0x412219)
box('Name plate',(0,.23,-.122),(.108,.041,.008),brass,.003)
box('Card',(0,.23,-.127),(.088,.024,.003),ivory)
# Pinched felt crown with ribbon and a rolled, curved brim.
frame('Felt hat',(-.36,.699,-1.14),-156)
def felt(rows,col):
    pts=[]
    for r,y,pinch in rows:
        for i in range(40):
            a=i*tau/40
            pts.append((.163*r*cos(a)*(1-pinch*max(0,-sin(a))),y+.012*cos(2*a)*r**3,.178*r*sin(a)))
    mesh('Felt',pts,[(j+i,j+(i+1)%40,j+40+(i+1)%40,j+40+i) for j in range(0,len(pts)-40,40) for i in range(40)],col)
felt([(1,0,0),(1,.005,0),(.69,.014,0),(.64,.103,.19),(.58,.124,.27),(.49,.129,.32),(.3,.104,.25),(0,.103,0)],0x75604C)
felt([(.7,.018,0),(.686,.052,.06)],0x282226)
box('Bow',(-.112,.035,0),(.009,.031,.087),0x332927,.004)
box('Knot',(-.118,.035,0),(.009,.027,.018),0x4E392A,.003)
bpy.ops.object.select_all(action='SELECT')
bpy.context.view_layer.objects.active=bpy.context.selected_objects[0]
bpy.ops.wm.save_as_mainfile(filepath=str(root/'ArtSource/Arrival/TouringKit.blend'))
bpy.ops.object.convert(target='MESH')
bpy.ops.object.join()
bpy.context.object.name='TouringKit'
bpy.ops.export_scene.fbx(filepath=str(root/'Assets/Resources/Arrival/TouringKit.fbx'),use_selection=True,axis_forward='-Z',axis_up='Y',bake_space_transform=True,apply_scale_options='FBX_SCALE_UNITS',bake_anim=False,colors_type='SRGB')
