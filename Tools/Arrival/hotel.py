"""Mile End exterior. See ArtSource/Arrival/Hotel for the model and CC BY credit."""
import bpy
from pathlib import Path
root=Path(__file__).resolve().parents[2]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=str(root/'ArtSource/Arrival/Hotel/HotelBuilding.glb'))
palette=dict(mat18=0xDDBF91,mat20=0x634137,mat21=0xF3DBAD,mat22=0xC89548,mat23=0x283942,mat24=0xFFB957)
vertices,faces,paint=[],[],[]
for obj in bpy.context.scene.objects:
    if obj.type!='MESH':continue
    base=len(vertices)
    mesh=obj.data
    for v in mesh.vertices:
        x,y,z=obj.matrix_world@v.co
        vertices.append(((x-2.01)*5.2,y*5.2,(z+.96)*5.2))
    for p in mesh.polygons:
        faces.append(tuple(i+base for i in p.vertices))
        color=palette[mesh.materials[p.material_index].name]
        paint.append(tuple(((color>>k)&255)/255 for k in (16,8,0))+(1,))
bpy.ops.object.select_all(action='DESELECT')
m=bpy.data.meshes.new('MileEnd')
m.from_pydata(vertices,[],faces)
m.update()
attr=m.color_attributes.new(name='Paint',type='BYTE_COLOR',domain='CORNER')
for p,col in zip(m.polygons,paint):
    for i in p.loop_indices:attr.data[i].color_srgb=col
o=bpy.data.objects.new('MileEnd',m)
bpy.context.collection.objects.link(o)
o.select_set(True)
bpy.ops.export_scene.fbx(filepath=str(root/'Assets/Resources/Arrival/MileEnd.fbx'),use_selection=True,
    object_types={'MESH'},axis_forward='-Z',axis_up='Y',bake_space_transform=True,
    apply_scale_options='FBX_SCALE_UNITS',bake_anim=False,colors_type='SRGB',add_leaf_bones=False)
