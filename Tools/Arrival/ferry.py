"""Build the editable inbound passenger car, then export its three rigid parts.

The origin is the centre of the front sill. Working coordinates are metres
with +Y up and +Z looking out to the quay, as in the landing authoring file.
"""
import math
import sys
from pathlib import Path

import bpy
from mathutils import Matrix, Vector

HERE = Path(__file__).resolve().parent
sys.dont_write_bytecode = True
sys.path.insert(0, str(HERE))
import export_edits

ROOT = HERE.parents[1]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version = 0
scene = bpy.context.scene
scene.unit_settings.system = 'METRIC'

def point(p):
    return Vector((-p[0], -p[2], p[1]))

def collection(name):
    result = bpy.data.collections.new(name)
    scene.collection.children.link(result)
    return result

body = collection('Ferry saloon')
port = collection('Port gate')
starboard = collection('Starboard gate')
green = '416864'
ink = '293E40'
verdigris = '779389'
cream = 'E4D6B7'
dark = '5D4A43'
red = '94523F'
brass = 'BD995F'
gold = 'DBB77A'
oak = '94775D'

def pigment(value):
    if value not in bpy.data.materials:
        c = [int(value[i:i+2],16)/255 for i in (0,2,4)]
        material = bpy.data.materials.new(value)
        material.diffuse_color = tuple(x/12.92 if x<=.04045 else ((x+.055)/1.055)**2.4 for x in c)+(1,)
    return bpy.data.materials[value]

def finish(obj,group,name,color):
    obj.name = name
    for old in list(obj.users_collection):
        old.objects.unlink(obj)
    group.objects.link(obj)
    obj.data.materials.append(pigment(color))
    return obj

def board(group,name,centre,size,color,bevel=0):
    bpy.ops.mesh.primitive_cube_add(size=1,location=point(centre))
    obj = bpy.context.object
    obj.scale = (size[0],size[2],size[1])
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    if bevel:
        mod=obj.modifiers.new('Broken paint edge','BEVEL')
        mod.width=bevel
        mod.segments=1
    return finish(obj,group,name,color)

def rod(group,name,start,end,radius,color,sides=10):
    a,b=point(start),point(end)
    direction=b-a
    bpy.ops.mesh.primitive_cylinder_add(vertices=sides,radius=radius,depth=direction.length,location=(a+b)*.5)
    obj=bpy.context.object
    obj.rotation_euler=direction.to_track_quat('Z','Y').to_euler()
    return finish(obj,group,name,color)

def lettering(name,body_text,centre,width,height):
    data=bpy.data.curves.new(name,'FONT')
    data.body=body_text
    data.align_x='CENTER'; data.align_y='CENTER'; data.resolution_u=4
    obj=bpy.data.objects.new(name,data); body.objects.link(obj)
    bpy.context.view_layer.update()
    corners=[Vector(v) for v in obj.bound_box]
    lo=Vector((min(v.x for v in corners),min(v.y for v in corners)))
    hi=Vector((max(v.x for v in corners),max(v.y for v in corners)))
    mid=(lo+hi)*.5
    right,up,normal=point((1,0,0)), point((0,1,0)), point((0,0,-1))
    sx,sy=width/(hi.x-lo.x), height/(hi.y-lo.y)
    obj.matrix_world=Matrix.Translation(point(centre)-right*mid.x*sx-up*mid.y*sy) @ Matrix((right*sx,up*sy,normal)).transposed().to_4x4()
    data.materials.append(pigment(cream))

# Narrow mahogany floorboards run lengthwise; the metal nosing meets the station timber.
board(body,'Riveted floor pan',(0,-.11,-1.92),(3.25,.19,4.07),ink,.04)
for i in range(19):
    x=(i-9)*.165
    board(body,'Waxed floor plank',(x,-.003,-1.91),(.161,.045,3.99),
          [oak,'957A64','8F725C','A28A70','947B65'][i%5],.004)
board(body,'Folding bridge plate',(0,.012,.16),(2.72,.036,.30),ink,.01)
for i in range(6):
    board(body,'Brass anti-slip strip',(0,.034,.047+i*.047),(2.67,.009,.013),brass)
board(body,'Ceiling',(0,2.60,-1.94),(3.35,.15,4.16),'B7A989',.035)
for i in range(7):
    board(body,'Arched roof bow',(0,2.50,-.04-i*.62),(3.22,.08,.068),'836D55',.012)

# A ribbed waist panel, open side lights, and bent brass grips on each side.
for s in (-1,1):
    x=s*1.55
    board(body,'Lower end panel',(x,.40,-1.94),(.12,.78,3.95),green,.025)
    board(body,'Painted waist moulding',(x,.79,-1.92),(.151,.075,3.99),verdigris,.016)
    board(body,'Sill capping',(x,.86,-1.92),(.17,.085,3.99),dark,.018)
    for z in (-3.83,-2.60,-1.31,-.03):
        board(body,'Window stile',(x,1.68,z),(.105,1.64,.097),green,.018)
        board(body,'Varnished stile lining',(x-s*.062,1.68,z),(.021,1.59,.077),oak,.008)
    board(body,'Top quarterlight rail',(x,2.42,-1.92),(.16,.14,3.99),green,.02)
    for z in (-3.66,-2.77,-1.48,-.20):
        rod(body,'Waist rail bracket',(s*1.52,1.02,z),(s*1.42,1.02,z),.023,brass)
    rod(body,'Long brass side rail',(s*1.42,1.02,-3.69),(s*1.42,1.02,-.17),.028,gold,14)
    for i in range(10):
        board(body,'Recessed saloon batten',(s*1.475,.40,-3.75+i*.387),(.032,.61,.038),verdigris,.006)
    side=s*1.385
    board(body,'Door jamb',(side,1.25,-.02),(.117,2.5,.145),green,.018)
    board(body,'Brass wear plate',(side,.50,-.101),(.101,.78,.021),brass,.009)
    board(body,'Jamb capital',(side,2.31,-.012),(.186,.082,.177),brass,.012)
    for h in (.18,.84,2.31):
        rod(body,'Slotted screw',(side,h,-.117),(side,h,-.109),.016,ink,10)
    # Knee braces form a small rounded corner beneath the front header.
    rod(body,'Coach corner bracket',(side,2.13,-.035),(side-s*.29,2.40,-.035),.041,brass)

board(body,'Lintel fascia',(0,2.43,-.01),(3.16,.25,.15),green,.019)
board(body,'Cream lintel bead',(0,2.315,-.096),(2.79,.022,.033),cream,.008)
board(body,'Enamel fleet plate',(-1.03,2.43,-.095),(.36,.164,.017),ink,.014)
lettering('Fleet number','03',(-1.03,2.435,-.107),.18,.105)
board(body,'Builders plate',(0,2.44,-.096),(1.45,.158,.02),ink,.011)
lettering('Operator','UPPER LINE', (0,2.44,-.109),1.12,.10)

# Opposite bulkhead and upholstered transverse seat complete the view when the player turns.
board(body,'Rear bulkhead',(0,1.22,-3.90),(3.14,2.44,.12),green,.026)
for i in range(3):
    x=(i-1)*.87
    board(body,'Rear window brass surround',(x,1.64,-3.822),(.81,.97,.03),brass,.033)
    board(body,'Frosted rear window',(x,1.64,-3.796),(.748,.91,.028),'79918E',.022)
    board(body,'Rear window divider',(x,1.83,-3.777),(.748,.029,.024),cream)
board(body,'Seat cushion',(0,.53,-3.43),(2.84,.14,.55),red,.05)
board(body,'Seat backrest',(0,.87,-3.68),(2.84,.54,.14),red,.042)
for x in (-1.16,1.16):
    board(body,'Seat pedestal',(x,.235,-3.43),(.10,.46,.36),ink,.022)
for x in (-1.34,1.34):
    rod(body,'Luggage rack standard',(x,2.13,-3.39),(x,2.13,-3.84),.026,brass)
for z in (-3.46,-3.59,-3.72):
    rod(body,'Luggage rack tube',(-1.35,2.13,z),(1.35,2.13,z),.019,gold)

# Two separately pivoted nickel-capped gates fold back along the cabin sides.
for s,group in ((-1,port),(1,starboard)):
    centre=s*.69
    for x in (s*1.33,s*.050):
        board(group,'Gate upright',(x,.50,0),(.069,.94,.076),green,.018)
    board(group,'Top rail',(centre,.975,0),(1.352,.061,.083),dark,.018)
    rod(group,'Polished gate grip',(s*.035,1.012,0),(s*1.345,1.012,0),.024,gold,14)
    for h in (.135,.735):
        board(group,'Pressed rail',(centre,h,0),(1.30,.052,.063),green,.009)
    for i in range(7):
        x=s*(.119+i*.183)
        rod(group,'Gate spindle',(x,.153,0),(x,.716,0),.014,verdigris)
    for i in range(3):
        x=s*(.185+i*.385)
        rod(group,'Diamond grille',(x-.136,.435,0),(x,.670,0),.011,brass)
        rod(group,'Diamond grille',(x,.670,0),(x+.136,.435,0),.011,brass)
        rod(group,'Diamond grille',(x+.136,.435,0),(x,.20,0),.011,brass)
        rod(group,'Diamond grille',(x,.20,0),(x-.136,.435,0),.011,brass)
    for h in (.29,.79):
        rod(group,'Hinge knuckle',(s*1.38,h-.066,0),(s*1.38,h+.066,0),.046,brass,12)

for z in (-3.39,-.48):
    rod(body,'Hanger brace',(-1.28,2.67,z),(0,3.73,z),.061,ink)
    rod(body,'Hanger brace',(1.28,2.67,z),(0,3.73,z),.061,ink)
rod(body,'Track cable',(0,3.91,-18),(0,3.91,2.20),.033,ink,12)
for z in (-3.39,-.48):
    rod(body,'Sheave axle',(-.14,3.78,z),(.14,3.78,z),.153,dark,14)
    rod(body,'Hub',(-.15,3.78,z),(.15,3.78,z),.064,brass,12)

source=ROOT/'ArtSource/Arrival/InboundFerry.blend'
for area in bpy.context.screen.areas:
    if area.type=='VIEW_3D':
        area.spaces.active.shading.color_type='MATERIAL'
        area.spaces.active.region_3d.view_distance=6
        area.spaces.active.region_3d.view_location=point((0,1.3,-1.5))
bpy.context.view_layer.update()
bpy.ops.wm.save_as_mainfile(filepath=str(source))
origin,parts=export_edits.batches()['InboundFerry']
export_edits.export('InboundFerry',origin,parts,ROOT/'Assets/Resources/Arrival')
