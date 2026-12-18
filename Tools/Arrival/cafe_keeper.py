"""Create Nell's editable waist-up counter portrait and the batched game mesh."""
from pathlib import Path
import math
import bpy
from mathutils import Vector
root=Path(__file__).resolve().parents[2]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version=0
paint=bpy.data.materials.new('Coffee counter pigments')
paint.use_nodes=True
attr=paint.node_tree.nodes.new('ShaderNodeVertexColor')
attr.layer_name='Paint'
paint.node_tree.links.new(attr.outputs['Color'],paint.node_tree.nodes['Principled BSDF'].inputs['Base Color'])
def point(p):
    x,y,z=p
    return Vector((-x,-z,y)) # author facing the camera (Unity -Z)
def part(name,color):
    o=bpy.context.object;o.name=name
    o.data.materials.append(paint)
    a=o.data.color_attributes.new(name='Paint',type='BYTE_COLOR',domain='CORNER')
    rgb=tuple(int(color[k:k+2],16)/255 for k in (0,2,4))+(1,)
    for c in a.data:c.color_srgb=rgb
    for face in o.data.polygons:face.use_smooth=True
    return o
def oval(name,p,size,color):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=16,ring_count=10,location=point(p))
    o=part(name,color);o.scale=(size[0],size[2],size[1]);return o
def link(name,a,b,r,s,color):
    direction=point(b)-point(a)
    bpy.ops.mesh.primitive_cone_add(vertices=14,radius1=r,radius2=s,depth=direction.length,location=(point(a)+point(b))/2)
    part(name,color).rotation_euler=direction.to_track_quat('Z','Y').to_euler()
skin='BA896D'; hair='635952'; wool='945E48'; apron='A8B7A5'
oval('Work blouse',(0,1.18,.31),(.232,.282,.143),wool)
oval('Apron bib',(0,1.14,.196),(.157,.223,.046),apron)
for side in (-1,1):
    link('Apron strap',(side*.12,1.28,.178),(side*.14,1.40,.27),.021,.018,apron)
    link('Rolled sleeve',(side*.18,1.36,.31),(side*.245,1.14,.16),.083,.066,wool)
    link('Cuff',(side*.245,1.17,.18),(side*.245,1.127,.14),.069,.064,'C8AA86')
    link('Forearm',(side*.245,1.14,.16),(side*.209,1.082,-.02),.05,.034,skin)
    oval('Hand resting on counter',(side*.206,1.081,-.055),(.047,.024,.065),skin)
    for j in range(4):
        oval('Finger',(side*.209+(j-1.5)*.018,1.078,-.102),(.010,.012,.036-abs(j-1)*.003),skin)
link('Neck',(0,1.37,.29),(0,1.49,.28),.06,.065,skin)
oval('Chin and cheeks',(0,1.56,.282),(.109,.137,.100),skin)
oval('Grey crown',(0,1.627,.301),(.115,.084,.105),hair)
oval('Chignon',(.035,1.604,.407),(.067,.057,.055),hair)
for s in (-1,1):
    oval('Temple',(s*.099,1.586,.292),(.021,.067,.068),hair)
    oval('Ear',(s*.107,1.55,.285),(.017,.036,.022),skin)
    oval('Eye',(s*.043,1.567,.190),(.026,.011,.010),'E3D4B9')
    oval('Iris',(s*.043,1.567,.181),(.008,.009,.005),'413D33')
    link('Brow',(s*.022,1.589,.186),(s*.073,1.588,.203),.004,.004,hair)
    for j in range(16):
        def rim(i):
            a=math.tau*i/16
            return (s*.044+.036*math.cos(a),1.563+.025*math.sin(a),.173)
        link('Copper spectacle rim',rim(j),rim(j+1),.0025,.0025,'9E8055')
link('Spectacle bridge',(-.013,1.57,.172),(.012,1.57,.172),.003,.003,'907850')
oval('Nose',(0,1.542,.181),(.021,.031,.027),'C29276')
link('Mouth',(-.029,1.504,.195),(.028,1.505,.195),.004,.003,'956952')
for i in range(3): oval('Apron button',(.03,1.275-i*.045,.15),(.006,.006,.004),'655D52')
for a in bpy.context.screen.areas:
    if a.type=='VIEW_3D':a.spaces.active.shading.color_type='VERTEX'
bpy.ops.wm.save_as_mainfile(filepath=str(root/'ArtSource/Arrival/Nell.blend'))
bpy.ops.object.select_all(action='SELECT')
bpy.ops.object.join()
o=bpy.context.object;o.name='Nell'
bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
bpy.ops.export_scene.fbx(filepath=str(root/'Assets/Resources/Arrival/Nell.fbx'),use_selection=True,axis_forward='-Z',axis_up='Y',bake_space_transform=True,apply_scale_options='FBX_SCALE_UNITS',bake_anim=False,colors_type='SRGB')
