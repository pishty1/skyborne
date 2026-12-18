"""Rebuild the shearwater and the figure behind the ferry glass, in metres."""
from pathlib import Path
import math

import bpy
import bmesh
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[2]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version = 0
scene = bpy.context.scene
scene.unit_settings.system = 'METRIC'

def blender(p):
    return Vector((-p[0], -p[2], p[1]))

paint = bpy.data.materials.new('Matte station pigments')
paint.use_nodes = True
paint_attr = paint.node_tree.nodes.new('ShaderNodeVertexColor')
paint_attr.layer_name = 'Paint'
paint.node_tree.links.new(paint_attr.outputs['Color'], paint.node_tree.nodes['Principled BSDF'].inputs['Base Color'])
assemblies = {}

def group(name):
    coll = bpy.data.collections.new(name)
    scene.collection.children.link(coll)
    assemblies[name] = coll
    return coll

def component(name, rings, color, coll):
    """Watertight loft. Keep components separately selectable in the working file."""
    sides = len(rings[0])
    verts = [blender(p) for ring in rings for p in ring]
    faces = [tuple(reversed(range(sides)))]
    for level in range(len(rings) - 1):
        base = level * sides
        for i in range(sides):
            j = (i + 1) % sides
            faces.append((base+i, base+j, base+sides+j, base+sides+i))
    faces.append(tuple(range(len(verts)-sides, len(verts))))
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], faces)
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()
    pigment = mesh.color_attributes.new(name='Paint', type='BYTE_COLOR', domain='CORNER')
    rgb = [int(color[i:i+2], 16)/255 for i in (0,2,4)]
    linear = tuple(c/12.92 if c < .04045 else ((c+.055)/1.055)**2.4 for c in rgb) + (1,)
    for corner in pigment.data:
        corner.color = linear
    mesh.materials.append(paint)
    obj = bpy.data.objects.new(name, mesh)
    coll.objects.link(obj)
    return obj

def upright(name, stations, color, coll, sides=12):
    rings = [[(x+w*math.cos(i*math.tau/sides), y, z+d*math.sin(i*math.tau/sides))
              for i in range(sides)] for x,y,z,w,d in stations]
    return component(name,rings,color,coll)

def along_spine(name, stations, color, coll, sides=12):
    rings = [[(x+w*math.cos(i*math.tau/sides), y+h*math.sin(i*math.tau/sides),z)
              for i in range(sides)] for x,y,z,w,h in stations]
    return component(name,rings,color,coll)

def limb(name,a,b,r0,r1,color,coll,sides=10):
    a,b = Vector(a),Vector(b)
    direction=(b-a).normalized()
    u=direction.cross(Vector((0,1,0)) if abs(direction.y)<.9 else Vector((1,0,0))).normalized()
    v=direction.cross(u)
    radial=[u*math.cos(i*math.tau/sides)+v*math.sin(i*math.tau/sides) for i in range(sides)]
    return component(name,[[center+r*d for d in radial] for center,r in ((a,r0),(b,r1))],color,coll)

body = group('WindowWitness')
arm = group('WipingSleeve')
bird = group('QuayBird')

# An unlit interior should give away a hand and a gesture before it gives away a face.
upright('Heavy rain smock',[(0,.18,-.02,.22,.14),(0,.75,-.03,.24,.17),(-.03,1.06,-.04,.27,.18),
    (-.04,1.29,-.015,.29,.16),(-.04,1.38,0,.20,.11),(-.04,1.41,0,.09,.08)],'394544',body)
upright('Chin in the window', [(-.05,1.36,.02,.06,.06),(-.06,1.43,.04,.094,.093),
    (-.07,1.56,.018,.113,.105),(-.06,1.62,.00,.103,.101)],'83755E',body)
upright('Knitted watch cap',[(-.069,1.53,-.012,.13,.122),(-.07,1.6,-.011,.137,.13),
    (-.074,1.68,-.028,.085,.092),(-.08,1.704,-.035,.024,.029)],'27373A',body)
upright('Turned cap brim',[(-.07,1.533,-.005,.139,.13),(-.071,1.581,-.005,.139,.133)],'4C5B55',body)
limb('Arm in shadow',(-.24,1.25,0),(-.31,.81,.05),.091,.07,'38403E',body)

limb('Shoulder to bent elbow',(.18,1.28,-.012),(.355,1.13,.135),.102,.084,'4E5953',arm)
limb('Raised sleeve',(.355,1.13,.135),(.38,1.46,.28),.088,.068,'788077',arm)
limb('Folded cuff',(.378,1.428,.265),(.381,1.49,.29),.074,.064,'ADAD94',arm)
limb('Palm',(.381,1.47,.29),(.394,1.58,.325),.047,.052,'AE9576',arm)
# Handkerchief is an uneven, folded piece of fabric rather than a square of white light.
along_spine('Cloth folded round hand',[(.399,1.57,.324,.067,.087),(.389,1.557,.343,.095,.107),
    (.40,1.558,.366,.085,.102)],'D4C9AA',arm,8)
limb('Loose corner of rag',(.369,1.54,.347),(.322,1.40,.334),.045,.010,'C3B69A',arm,5)

# Perched shearwater, seen at arm's length. Distinct mantle, light breast, dark-tipped primaries.
along_spine('Pale belly',[(0,.25,-.26,.019,.028),(0,.28,-.18,.068,.057),(0,.242,-.02,.103,.106),
    (0,.232,.09,.113,.13),(0,.278,.17,.083,.102),(0,.319,.204,.038,.047)],'DDDBC5',bird,16)
along_spine('Grey mantle',[(0,.285,-.268,.015,.012),(0,.30,-.20,.064,.028),(0,.311,-.05,.105,.061),
    (0,.312,.076,.113,.072),(0,.345,.153,.08,.065)],'484E51',bird,16)
along_spine('Forehead and nape',[(0,.348,.092,.057,.066),(0,.386,.151,.079,.087),
    (0,.394,.207,.071,.079),(0,.381,.243,.056,.054),(0,.376,.258,.033,.025)],'515A5D',bird,16)
along_spine('White chin',[(0,.332,.151,.054,.037),(0,.344,.201,.068,.051),
    (0,.352,.241,.048,.029),(0,.368,.262,.023,.014)],'EFE8D2',bird)
along_spine('Tubular bill',[(0,.373,.239,.03,.022),(0,.375,.275,.022,.016),(0,.376,.314,.014,.012),
    (0,.368,.334,.009,.011),(0,.357,.339,.002,.003)],'3D4141',bird,10)
for s in (-1,1):
    upright('Dark eye',[(s*.064,.392,.219,.008,.010),(s*.066,.402,.219,.010,.012),
        (s*.064,.407,.219,.008,.009)],'191E21',bird)
    for k in range(5):
        x=s*(.047+.013*k)
        along_spine('Folded primary %s %s'%(s,k),[(x*.75,.288+.006*k,-.347+.024*k,.004,.004),
            (x,.304+.006*k,-.203+.016*k,.019,.010),(s*(.062+.009*k),.331-.001*k,-.032,.025,.023),
            (s*(.069+.008*k),.322,.073-.005*k,.027,.019)],['363D42','434B50','596265','62696B','50575B'][k],bird,8)
    limb('Narrow tarsus',(s*.045,.148,.004),(s*.053,.022,.023),.009,.007,'8E857A',bird,8)
    for k in range(3):
        toe=(s*.053+(k-1)*.027,.008,.097-abs(k-1)*.012)
        limb('Webbed toe',(s*.053,.016,.028),toe,.009,.003,'A39482',bird,6)
    along_spine('Web of foot',[(s*.053,.014,.025,.008,.004),(s*.053,.01,.077,.022,.004)],'A39482',bird,6)
for s in (-1,1):
    along_spine('Tail feather',[(s*.022,.294,-.356,.015,.006),(s*.023,.292,-.235,.026,.011),
        (s*.019,.291,-.135,.032,.012)],'40464B',bird,8)

# Store the three fabrication assemblies at the origin in separate collections.
# Toggle the collection eyes to isolate the two scales.
for area in bpy.context.screen.areas:
    if area.type=='VIEW_3D':
        area.spaces.active.shading.color_type='VERTEX'
        area.spaces.active.region_3d.view_distance=3.0
        area.spaces.active.region_3d.view_location=blender((0,.73,0))
master=ROOT/'ArtSource/Arrival/Witnesses.blend'
bpy.ops.wm.save_as_mainfile(filepath=str(master))
for name,collection in assemblies.items():
    bpy.ops.object.select_all(action='DESELECT')
    parts=list(collection.objects)
    for part in parts:
        part.select_set(True)
    bpy.context.view_layer.objects.active=parts[0]
    bpy.ops.object.join()
    bpy.context.object.name=name
    bpy.ops.export_scene.fbx(filepath=str(ROOT/'Assets/Resources/Arrival'/(name+'.fbx')),
        use_selection=True,axis_forward='-Z',axis_up='Y',bake_space_transform=True,
        apply_scale_options='FBX_SCALE_UNITS',add_leaf_bones=False,
        object_types={'MESH'},bake_anim=False,mesh_smooth_type='FACE')
