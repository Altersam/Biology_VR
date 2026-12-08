"""Build chapter five's infected endothelial cell. Run with Blender in background.

    blender -b --factory-startup --python-exit-code 1 -P Tools/marked_cell.py

The origin is the centre of the wall attachment; Blender +Z points into the lumen.
The five T receptors are independent objects so each successful hit can remove one.
"""
import math
from pathlib import Path

import bpy
from mathutils import Vector


ROOT = Path(__file__).resolve().parents[1]
OUTPUT = ROOT / "Assets/BiologyVR/BiologyVR2/Art/Resources/Bvr2MarkedEndothelium.fbx"


def mesh_part(name, vertices, faces, loop_colors, smooth=True):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(vertices, [], faces)
    mesh.validate()
    mesh.update()
    colors = mesh.color_attributes.new(name="CellColor", type="BYTE_COLOR", domain="CORNER")
    for face, color in zip(mesh.polygons, loop_colors):
        face.use_smooth = smooth
        for loop_index in face.loop_indices:
            colors.data[loop_index].color_srgb = (*color, 1)
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    return obj


def ellipsoid(name, center, axes, color, rings, sectors, relief=None):
    vertices = [(center[0], center[1], center[2] + axes[2])]
    for i in range(1, rings):
        polar = i * math.pi / rings
        for j in range(sectors):
            az = 2 * math.pi * j / sectors
            radial = math.sin(polar)
            delta = relief(az, radial) if relief else 1.0
            vertices.append((center[0] + axes[0] * radial * delta * math.cos(az),
                             center[1] + axes[1] * radial * delta * math.sin(az),
                             center[2] + axes[2] * math.cos(polar)))
    lower = len(vertices)
    vertices.append((center[0], center[1], center[2] - axes[2]))
    faces = []
    for j in range(sectors):
        k = (j + 1) % sectors
        faces.append((0, 1 + j, 1 + k))
        for i in range(rings - 2):
            p = 1 + i * sectors
            faces.append((p + j, p + j + sectors, p + k + sectors, p + k))
        p = lower - sectors
        faces.append((p + j, lower, p + k))
    colors = []
    for face in faces:
        z = sum(vertices[i][2] for i in face) / len(face)
        light = 0.74 + 0.26 * (z - center[2] + axes[2]) / (axes[2] * 2)
        colors.append(tuple(v * light for v in color))
    return mesh_part(name, vertices, faces, colors)


def join(name, parts):
    bpy.ops.object.select_all(action="DESELECT")
    for part in parts:
        part.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    parts[0].name = name
    parts[0].data.name = name
    return parts[0]


def receptor(index, phi):
    # Spread the stems away from the dome so their T silhouette also reads from above.
    radial = Vector((math.cos(phi), math.sin(phi), 0))
    across = Vector((-radial.y, radial.x, 0))
    tangent = Vector((0, 0, 1))
    along = (radial * 0.78 + tangent * 0.62).normalized()
    depth = across.cross(along).normalized()
    base = Vector((0.69 * radial.x, 0.52 * radial.y, 0.50))
    outline = [(-0.054, -0.07), (0.054, -0.07), (0.063, 0.33), (0.22, 0.325),
               (0.25, 0.36), (0.24, 0.435), (-0.24, 0.435), (-0.25, 0.36),
               (-0.22, 0.325), (-0.063, 0.33)]
    verts = [base + x * across + y * along + side * depth
             for side in (-0.047, 0.047) for x, y in outline]
    n = len(outline)
    faces = [tuple(reversed(range(n))), tuple(range(n, 2 * n))]
    faces += [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)]
    gold = (1.0, 0.80, 0.53)
    flag = mesh_part("T_Receptor_" + str(index), verts, faces, [gold] * len(faces), False)
    bevel = flag.modifiers.new("Rounded protein edges", "BEVEL")
    bevel.width = 0.021
    bevel.segments = 2
    bpy.context.view_layer.objects.active = flag
    with bpy.context.temp_override(object=flag):
        bpy.ops.object.modifier_apply(modifier=bevel.name)
    return flag


def build():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    parts = []
    def membrane_relief(a, r):
        return 1 + r * (0.07 * math.sin(3 * a + 0.2) + 0.035 * math.cos(5 * a - 0.6))
    parts.append(ellipsoid("Membrane", (0, 0, 0.17), (1.16, 0.93, 0.45),
                           (0.65, 0.35, 0.85), 12, 40, membrane_relief))
    parts.append(ellipsoid("Violet nucleus", (-0.05, 0.035, 0.52), (0.44, 0.36, 0.25),
                           (0.41, 0.20, 0.66), 9, 24, membrane_relief))
    parts.append(ellipsoid("Nucleolus", (-0.095, 0.025, 0.715), (0.16, 0.13, 0.08),
                           (0.90, 0.61, 0.99), 6, 14))
    markers = []
    for i in range(5):
        a = i * (2 * math.pi / 5) + 0.17
        parts.append(ellipsoid("Receptor socket", (0.69 * math.cos(a), 0.52 * math.sin(a), 0.48),
                               (0.13, 0.13, 0.095), (0.80, 0.56, 0.89), 5, 12))
        markers.append(receptor(i + 1, a))
    for i in range(8):
        a = i * math.pi / 4 + 0.44
        parts.append(ellipsoid("Membrane granule", (0.81 * math.cos(a), 0.64 * math.sin(a), 0.41),
                               (0.07, 0.085, 0.052), (0.80, 0.46, 0.84), 4, 8))
    body = join("Cell_Membrane", parts)
    bpy.ops.object.select_all(action="SELECT")
    bpy.context.view_layer.objects.active = body
    OUTPUT.parent.mkdir(parents=True, exist_ok=True)
    bpy.ops.export_scene.fbx(filepath=str(OUTPUT), use_selection=True, axis_forward="-Z",
                             axis_up="Y", apply_scale_options="FBX_SCALE_ALL",
                             bake_space_transform=True, object_types={"MESH"},
                             bake_anim=False, colors_type="SRGB")
    # Inspect the exported geometry through the importer as well as the source.
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(OUTPUT), colors_type="SRGB")
    meshes = [obj for obj in bpy.context.scene.objects if obj.type == "MESH"]
    assert sorted(obj.name for obj in meshes) == ["Cell_Membrane"] + [f"T_Receptor_{i}" for i in range(1, 6)]
    assert all(obj.data.color_attributes for obj in meshes)
    for obj in meshes:
        obj.data.calc_loop_triangles()
    tris = sum(len(obj.data.loop_triangles) for obj in meshes)
    assert 1800 < tris < 6000, tris
    print(f"CHAPTER5_CELL_VERIFIED objects={len(meshes)} vertex_colour_layers=6 triangles={tris} bytes={OUTPUT.stat().st_size}")


if __name__ == "__main__":
    build()
