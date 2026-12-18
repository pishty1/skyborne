"""Export a saved arrival art document with Blender, keeping the working file intact."""
import argparse
import os
import sys
from pathlib import Path
from tempfile import TemporaryDirectory

import bpy
from mathutils import Matrix, Vector

ROOT = Path(__file__).resolve().parents[2]
ZERO = (0, 0, 0)
QUAY = ("01 | Quay structure", "02 | Cable ferry no. 2", "03 | Platform wayfinding",
        "04 | Landing hardware", "05 | Rail marks and lamps")
WITNESSES = ("WindowWitness", "WipingSleeve", "QuayBird")
# Sheet positions are Blender world coordinates. Runtime assets each have their own origin.
CAST = {
    "Porter": ("01 • Arden, quay porter", ZERO, {"Porter": ZERO}),
    "BirthdayCake": ("02 • Elias's birthday cake and trolley", (.84, 0, 0),
                     {"Trolley": ZERO, "Carrier": (0, 0, .845)}),
    "Case": ("03 • Detective's travelling case", (-.68, -.58, 0), {"Case": ZERO}),
    "Passenger": ("04 • Mera, morning passenger", (-1.11, .14, 0),
                  {"SeatedPassenger": ZERO, "LeftLeg": (-.105, -.28, .455),
                   "RightLeg": (.105, -.28, .455)})}
# The first shipped Cast.blend predates the arrival_part custom property.
TROLLEY_PARTS = {"Caster fork", "Iron-rimmed caster", "Wheel spoke", "Caster hub",
                "Turned trolley leg", "Rail mortise", "Ash shelf board", "Tray grip"}
LEG_PARTS = {"Knitted stocking", "Stocking rib", "Passenger shoe", "Shoe welt", "Shoe buckle"}
LEFT_LEG = {"Knitted stocking.001", "Stocking rib.001", "Stocking rib.002", "Stocking rib.003",
            "Passenger shoe.001", "Shoe welt.001", "Shoe buckle"}


def components(collection, part_names, inherited=None):
    """Moving parts may be assigned by collection or the object's custom property."""
    selected_part = collection.name if collection.name in part_names else inherited
    for obj in collection.objects:
        if obj.type in {'MESH', 'FONT', 'CURVE', 'SURFACE'} and not obj.hide_render:
            yield obj, obj.get("arrival_part", selected_part)
    for child in collection.children:
        if not child.hide_render:
            yield from components(child, part_names, selected_part)


def cast_part(asset, obj):
    root_name = obj.name.rsplit(".", 1)[0] if obj.name[-4:-3] == "." and obj.name[-3:].isdigit() else obj.name
    if asset == "BirthdayCake":
        return "Trolley" if root_name in TROLLEY_PARTS else "Carrier"
    if asset == "Passenger":
        if root_name in LEG_PARTS:
            return "LeftLeg" if obj.name in LEFT_LEG else "RightLeg"
        return "SeatedPassenger"
    return asset


def batches():
    groups = bpy.context.scene.collection.children
    if "Ferry saloon" in groups:
        parts = {}
        # X changes sign between the game and the Blender working document.
        for group, name, pivot in (("Ferry saloon", "Coachwork", ZERO),
                                   ("Port gate", "PortGate", (1.38, 0, 0)),
                                   ("Starboard gate", "StarboardGate", (-1.38, 0, 0))):
            parts[name] = (pivot, [o for o, _ in components(groups[group], ())])
        return {"InboundFerry": (ZERO, parts)}
    if QUAY[0] in groups:
        parts = {}
        for key in QUAY:
            part = key.split(" | ")[1]
            parts[part] = (ZERO, [o for o, _ in components(groups[key], ())])
        return {"Quay": (ZERO, parts)}
    if CAST["Porter"][0] in groups:
        result = {}
        for asset, (group, origin, pivots) in CAST.items():
            parts = {name: (pivot, []) for name, pivot in pivots.items()}
            seen = set()
            for obj, assigned in components(groups[group], pivots):
                part = assigned or cast_part(asset, obj)
                if part not in parts:
                    raise ValueError(f"{obj.name}: unknown arrival_part {part!r} for {asset}")
                if obj in seen:
                    raise ValueError(f"{obj.name}: link this object to one export collection in {group}")
                parts[part][1].append(obj)
                seen.add(obj)
            result[asset] = origin, parts
        return result
    if WITNESSES[0] in groups:
        return {key: (ZERO, {key: (ZERO, [o for o, _ in components(groups[key], ())])})
                for key in WITNESSES}
    raise ValueError("Open Quay.blend, Cast.blend, Witnesses.blend, InboundFerry.blend, or an edited copy.")


def vertex_paint(mesh):
    """Normalize to one FBX colour set. Unpainted pieces use their material viewport colour."""
    colors = mesh.color_attributes
    paint = colors.get("Paint")
    if paint and paint.domain == 'CORNER' and paint.data_type == 'BYTE_COLOR':
        for layer in list(colors):
            if layer != paint:
                colors.remove(layer)
        return
    values = []
    if paint:
        if paint.domain not in {'POINT', 'CORNER'}:
            raise ValueError(f"{mesh.name}: Paint must use the point or face-corner domain")
        for i, loop in enumerate(mesh.loops):
            index = i if paint.domain == 'CORNER' else loop.vertex_index
            values.append(tuple(paint.data[index].color))
    else:
        values = [(1, 1, 1, 1)] * len(mesh.loops)
        for face in mesh.polygons:
            slot = face.material_index
            mat = mesh.materials[slot] if slot < len(mesh.materials) else None
            if mat:
                for i in face.loop_indices:
                    values[i] = tuple(mat.diffuse_color)
    for layer in list(colors):
        colors.remove(layer)
    paint = colors.new(name="Paint", type='BYTE_COLOR', domain='CORNER')
    for corner, value in zip(paint.data, values):
        corner.color = value


def flat_triangles(mesh):
    """Triangulate like the quay generator while retaining authored shading."""
    mesh.calc_loop_triangles()
    points = [vert.co.copy() for vert in mesh.vertices]
    faces = [tuple(tri.vertices) for tri in mesh.loop_triangles]
    smooth = [mesh.polygons[tri.polygon_index].use_smooth for tri in mesh.loop_triangles]
    normals = None
    if mesh.has_custom_normals:
        mesh.calc_normals_split()
        normals = [tuple(mesh.loops[i].normal) for tri in mesh.loop_triangles for i in tri.loops]
    colors = mesh.color_attributes["Paint"].data
    pigments = [tuple(colors[i].color) for tri in mesh.loop_triangles for i in tri.loops]
    result = bpy.data.meshes.new("Quay triangles")
    result.from_pydata(points, [], faces)
    result.update()
    for face, shade_smooth in zip(result.polygons, smooth):
        face.use_smooth = shade_smooth
    if normals:
        result.use_auto_smooth = True
        result.normals_split_custom_set(normals)
    paint = result.color_attributes.new(name="Paint", type='BYTE_COLOR', domain='CORNER')
    for corner, value in zip(paint.data, pigments):
        corner.color = value
    bpy.data.meshes.remove(mesh)
    return result


def packed_part(name, objects, origin, pivot, quay, material, graph):
    if not objects:
        raise ValueError(f"Export group {name!r} has no renderable geometry")
    clones = []
    frame = Matrix.Translation(-Vector(origin) - Vector(pivot))
    for obj in sorted(objects, key=lambda o: o.name):
        evaluated = obj.evaluated_get(graph)
        mesh = bpy.data.meshes.new_from_object(evaluated, preserve_all_data_layers=True, depsgraph=graph)
        if not mesh.polygons:
            bpy.data.meshes.remove(mesh)
            continue
        vertex_paint(mesh)
        transform = frame @ evaluated.matrix_world
        mesh.transform(transform)
        if transform.to_3x3().determinant() < 0:
            mesh.flip_normals()
        if quay:
            mesh = flat_triangles(mesh)
        mesh.materials.clear()
        if material:
            mesh.materials.append(material)
        clone = bpy.data.objects.new("Export component", mesh)
        bpy.context.scene.collection.objects.link(clone)
        clones.append(clone)
    if not clones:
        raise ValueError(f"Export group {name!r} has no faces")
    bpy.ops.object.select_all(action='DESELECT')
    for clone in clones:
        clone.select_set(True)
    bpy.context.view_layer.objects.active = clones[0]
    if len(clones) > 1:
        bpy.ops.object.join()
    packed = clones[0]
    existing = bpy.data.objects.get(name)
    if existing and existing != packed:
        existing.name = name + " (source)"
    packed.name = name
    packed.data.name = name
    packed.location = pivot
    return packed


def export(asset, origin, parts, destination):
    graph = bpy.context.evaluated_depsgraph_get()
    material = (bpy.data.materials.get("Quay | painted timber, iron and enamel") if asset == "Quay"
                else bpy.data.materials.get("Matte station pigments") if asset in WITNESSES else None)
    packed = [packed_part(name, members, origin, pivot, asset == "Quay", material, graph)
              for name, (pivot, members) in parts.items()]
    bpy.ops.object.select_all(action='DESELECT')
    for obj in packed:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = packed[0]
    result = bpy.ops.export_scene.fbx(filepath=str(destination / (asset + ".fbx")), use_selection=True,
            object_types={'MESH'}, axis_forward='-Z', axis_up='Y', apply_unit_scale=True,
            apply_scale_options='FBX_SCALE_UNITS', bake_space_transform=True, bake_anim=False,
            add_leaf_bones=False, mesh_smooth_type='FACE', colors_type='SRGB', use_tspace=False)
    if result != {'FINISHED'}:
        raise RuntimeError(f"Blender FBX export failed for {asset}")
    for obj in packed:
        bpy.data.objects.remove(obj, do_unlink=True)


def main():
    if not bpy.app.background:
        raise RuntimeError("Run this exporter with Blender --background on a saved .blend file.")
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--out", type=Path, default=ROOT / "Assets/Resources/Arrival")
    parser.add_argument("--asset", help="Export a single model from the open source")
    args = parser.parse_args(sys.argv[sys.argv.index("--")+1:] if "--" in sys.argv else [])
    assets = batches()
    if args.asset:
        if args.asset not in assets:
            parser.error(f"{args.asset!r} is unavailable. Select one of {', '.join(assets)}")
        assets = {args.asset: assets[args.asset]}
    args.out.mkdir(parents=True, exist_ok=True)
    with TemporaryDirectory(dir=args.out) as tmp:
        for asset, (origin, parts) in assets.items():
            export(asset, origin, parts, Path(tmp))
        for asset in assets:
            filename = asset + ".fbx"
            os.replace(Path(tmp) / filename, args.out / filename)
            print("Exported", args.out / filename)


if __name__ == "__main__":
    main()
