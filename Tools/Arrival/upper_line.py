"""Bake Quaternius CC0 sources into flat-shaded sections for the Quest road."""
import bpy
import math
import random
from pathlib import Path
from collections import defaultdict

root = Path(__file__).resolve().parents[2]
source = root/'ArtSource/Arrival/Quaternius'
output = root/'Assets/Resources/Arrival'
rng = random.Random(2703)
pick, uniform = rng.choice, rng.uniform
models = defaultdict(list)
bpy.ops.wm.read_factory_settings(use_empty=True)
for path in sorted(source.glob('*.glb')):
    name=path.stem
    bpy.ops.import_scene.gltf(filepath=str(path))
    for obj in list(bpy.context.scene.objects):
        if obj.type != 'MESH':continue
        # Preserve moving axle origins. Thin out small distant foliage offline.
        mesh=obj.data
        limit={'BirchTree_Autumn_4':350,'BirchTree_2':350,'PineTree_2':280,
               'BushBerries_1':138,'Bush_2':84,'WoodLog_Moss':182,'Flowers':108,
               'Plant_4':88,'TreeStump_Moss':106,'Grass_2':46,'Wagon':2000}.get(name,20000)
        if len(mesh.polygons)>limit:
            mod=obj.modifiers.new('Road detail','DECIMATE')
            mod.ratio=limit/len(mesh.polygons)
            obj=obj.evaluated_get(bpy.context.evaluated_depsgraph_get())
            mesh=obj.data
        points=[obj.matrix_world@v.co for v in mesh.vertices]
        mesh.calc_loop_triangles()
        faces=[(tuple(f.vertices),mesh.materials[f.material_index].name.split('.')[0]) for f in mesh.loop_triangles]
        models[name].append((obj.name,points,faces))
    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.object.delete(use_global=False)

colours=dict(White=0xCCC5A9,Black=0x332F29,Green=0x648249,DarkGreen=0x395342,
             Orange=0xC76B2C,LightOrange=0xEDAA48,Rock=0x707178,Wood=0x684839,
             Mushroom_Top=0xC48B52,Mushroom_Bottom=0xE5BC92,Berry=0xC33722,
             Yellow=0xFFD55B,Cyan=0xAABAE4)
livery=dict(Black=0x19232B,Grey=0x56636B,Windows=0xFFBE5E,Green=0x22605A,
            DarkGreen=0x143E39,Red=0x902C20,LightWood=0xC79053,Wood=0x593B2A,
            Steel=0x898D8C,DarkWood=0x773B2B)
batches=defaultdict(lambda: [[],[],[]])
def add(batch,verts,faces,palette,shade=1):
    v,f,c=batches[batch]
    start=len(v)
    v.extend(verts)
    for tri,material in faces:
        colour=palette[material]
        f.append(tuple(start+i for i in tri))
        c.append(tuple(min(1,shade*((colour>>k)&255)/255) for k in (16,8,0))+(1,))
def emit(name):
    bpy.ops.object.select_all(action='DESELECT')
    for batch,(verts,faces,colours) in batches.items():
        m=bpy.data.meshes.new(batch)
        m.from_pydata(verts,[],faces)
        m.update()
        attr=m.color_attributes.new(name='Paint',type='BYTE_COLOR',domain='CORNER')
        for i,color in enumerate(colours):
            for k in range(3):attr.data[3*i+k].color_srgb=color
        o=bpy.data.objects.new(batch,m)
        bpy.context.collection.objects.link(o)
        o.select_set(True)
        print('Baked',batch,len(faces))
    bpy.ops.export_scene.fbx(filepath=str(output/(name+'.fbx')),use_selection=True,object_types={'MESH'},
        axis_forward='-Z',axis_up='Y',bake_space_transform=True,apply_scale_options='FBX_SCALE_UNITS',
        bake_anim=False,colors_type='SRGB',add_leaf_bones=False)
    batches.clear()

# A coal-black locomotive followed by two illuminated coaches and a luggage van.
for n,name in enumerate(('Engine','Coach','Coach','Wagon')):
    for part,verts,faces in models[name]:
        offset=8.17*n
        points=[(p.x+offset,p.y,p.z) for p in verts]
        if 'Wheel' in part:
            add('Axle_%d_%s'%(n,part),points,faces,livery)
        else:
            add('UpperLine',points,faces,livery)
emit('ValleyExpress')
for i in range(-2,3):
    for _,verts,faces in models['Rail']:
        add('Rails',[(v.x+18*i,v.y,v.z) for v in verts],faces,livery)
emit('TrackBed')

def bend(z):
    return 1.12*(1-math.cos(min(z,0)*.041))**2
def place(name,side,z,edge,scale,angle=None):
    if side>0 and abs(z-114)<26 and edge<17:return
    if abs(z+51)<3 and edge>4: return
    x=1+bend(z)+side*(3.25+edge)
    yaw=uniform(-math.pi,math.pi) if angle is None else angle
    cos,sin=math.cos(yaw)*scale,math.sin(yaw)*scale
    shade=uniform(.76,1.17)
    palette=colours.copy()
    if name.startswith('Pine'):palette['Green']=pick([0x284E42,0x365749,0x305354])
    if name.startswith('Rock'):palette['Green']=0x586642
    if name.startswith('Bush'):palette['Green']=pick([0x577044,0x88954C,0x657E48,0x9A6F36])
    for _,verts,faces in models[name]:
        pts=[(-x+cos*v.x-sin*v.y,-z+sin*v.x+cos*v.y,scale*v.z-.024) for v in verts]
        add('Verge_%02d'%int((z+155)//26),pts,faces,palette,shade)
for side in (-1,1):
    for i in range(68):
        z=-132+i*4+uniform(-1,1)
        place(pick(['BirchTree_2','BirchTree_Autumn_4','PineTree_2','PineTree_2']),side,z,uniform(3,10),uniform(.95,2.35))
    for i in range(86):
        z=-127+i*3+uniform(-1,1)
        place(pick(['Bush_2','BushBerries_1','Rock_Moss_2','Rock_Moss_5','TreeStump_Moss','Bush_2']),side,z,uniform(1.32,4),uniform(.53,1.36))
        if i%5==1:place('WoodLog_Moss',side,z,uniform(2.15,3.7),uniform(.58,1.1),uniform(-.58,.58))
        for j in range(3):
            place(pick(['Flowers','Grass_2','Plant_4','Grass_2']),side,z+uniform(-.7,.7),uniform(.42,1.19),uniform(.19,.46))
emit('CutoffWoods')
