"""
Bibliothèque de construction des personnages de Project Door to Heaven (Blender 5.x, lancé sans fenêtre).

Principe :
- le personnage est construit en pose en T, debout sur le sol (z = 0), face à -Y, 1,80 m ;
- squelette aux noms standard de Mixamo (Hips, Spine, LeftArm...) : Unity le reconnaît comme humanoïde
  et lui applique les animations partagées du jeu ;
- un corps lisse (modificateur Skin + subdivision) dont les poids suivent les os les plus proches,
  puis des pièces d'équipement (armure, ceinture, casque...) attachées chacune à un os ;
- les matériaux portent leur aspect dans leur nom (« Gold_M100_S70 » : métal 100 %, lissé 70 %),
  lu par Unity à l'import (CharacterMaterialPostprocessor).

Utilisé par build_character.py.
"""

import math

import bmesh
import bpy
from mathutils import Vector

# ----------------------------------------------------------------------------------------------
# Squelette
# ----------------------------------------------------------------------------------------------

# Os : nom -> (tête, queue, parent). Les os « Left » sont du côté +X (le personnage regarde vers -Y).
_CENTER_BONES = [
    ("Hips", (0, 0, 0.95), (0, 0, 1.05), None),
    ("Spine", (0, 0, 1.05), (0, 0, 1.17), "Hips"),
    ("Spine1", (0, 0, 1.17), (0, 0, 1.29), "Spine"),
    ("Spine2", (0, 0, 1.29), (0, 0, 1.45), "Spine1"),
    ("Neck", (0, 0, 1.47), (0, 0, 1.56), "Spine2"),
    ("Head", (0, 0, 1.56), (0, 0, 1.80), "Neck"),
]
_SIDE_BONES = [
    ("Shoulder", (0.03, 0, 1.43), (0.17, 0, 1.43), "Spine2"),
    ("Arm", (0.17, 0, 1.43), (0.45, 0, 1.43), "Shoulder"),
    ("ForeArm", (0.45, 0, 1.43), (0.70, 0, 1.43), "Arm"),
    ("Hand", (0.70, 0, 1.43), (0.84, 0, 1.43), "ForeArm"),
    ("UpLeg", (0.095, 0, 0.92), (0.10, 0, 0.50), "Hips"),
    ("Leg", (0.10, 0, 0.50), (0.10, 0, 0.09), "UpLeg"),
    ("Foot", (0.10, 0, 0.09), (0.10, -0.12, 0.03), "Leg"),
    ("ToeBase", (0.10, -0.12, 0.03), (0.10, -0.19, 0.03), "Foot"),
]

LIMB_BONES = {"Shoulder", "Arm", "ForeArm", "Hand", "UpLeg", "Leg", "Foot", "ToeBase"}


def bone_list():
    """Liste (nom, tête, queue, parent) de tous les os."""
    bones = list(_CENTER_BONES)
    for side, sign in (("Left", 1), ("Right", -1)):
        for name, head, tail, parent in _SIDE_BONES:
            mirrored_parent = parent if parent in ("Spine2", "Hips") else side + parent
            bones.append((side + name, (head[0] * sign, head[1], head[2]), (tail[0] * sign, tail[1], tail[2]), mirrored_parent))
    return bones


def side_bone(side_sign, name):
    """Nom d'un os d'un côté : side_sign = +1 (gauche, +X) ou -1 (droite)."""
    return ("Left" if side_sign > 0 else "Right") + name


def create_armature():
    arm_data = bpy.data.armatures.new("Armature")
    arm = bpy.data.objects.new("Armature", arm_data)
    bpy.context.collection.objects.link(arm)
    bpy.context.view_layer.objects.active = arm
    arm.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    edit_bones = {}
    for name, head, tail, parent in bone_list():
        bone = arm_data.edit_bones.new(name)
        bone.head = Vector(head)
        bone.tail = Vector(tail)
        bone.roll = 0.0
        if parent:
            bone.parent = edit_bones[parent]
            bone.use_connect = False
        edit_bones[name] = bone
    bpy.ops.object.mode_set(mode="OBJECT")
    arm.select_set(False)
    return arm


# ----------------------------------------------------------------------------------------------
# Matériaux
# ----------------------------------------------------------------------------------------------

def _srgb_to_linear(c):
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def material(name, srgb, metallic=0.0, roughness=0.6):
    """
    Matériau dont le nom porte l'aspect pour Unity : « <nom>_M<métal>_S<lissé> ».
    srgb : couleur telle qu'on la voit à l'écran (comme dans un sélecteur de couleur), convertie pour Blender.
    """
    color = tuple(_srgb_to_linear(c) for c in srgb)
    full_name = f"{name}_M{int(round(metallic * 100))}_S{int(round((1.0 - roughness) * 100))}"
    existing = bpy.data.materials.get(full_name)
    if existing:
        return existing
    mat = bpy.data.materials.new(full_name)
    mat.diffuse_color = (*color, 1.0)
    try:
        mat.use_nodes = True
    except AttributeError:
        pass
    if mat.node_tree:
        bsdf = mat.node_tree.nodes.get("Principled BSDF")
        if bsdf:
            bsdf.inputs["Base Color"].default_value = (*color, 1.0)
            bsdf.inputs["Metallic"].default_value = metallic
            bsdf.inputs["Roughness"].default_value = roughness
    return mat


# ----------------------------------------------------------------------------------------------
# Formes
# ----------------------------------------------------------------------------------------------

def _activate(obj):
    for other in bpy.context.selected_objects:
        other.select_set(False)
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)


def _finish(obj, mat, bind, smooth):
    """Applique les transformations, le matériau, l'os de rattachement et le lissage."""
    _activate(obj)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    for modifier in list(obj.modifiers):
        bpy.ops.object.modifier_apply(modifier=modifier.name)
    obj.data.materials.clear()
    obj.data.materials.append(mat)
    for poly in obj.data.polygons:
        poly.use_smooth = smooth
    obj["bind"] = bind or ""
    obj.select_set(False)
    return obj


def box(center, size, mat, bind, bevel=0.006, rotation=(0, 0, 0)):
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=center, rotation=rotation)
    obj = bpy.context.object
    obj.scale = size
    if bevel > 0:
        _activate(obj)
        bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
        mod = obj.modifiers.new("Bevel", "BEVEL")
        mod.width = bevel
        mod.segments = 2
    return _finish(obj, mat, bind, smooth=False)


def ellipsoid(center, radii, mat, bind, segments=20, rings=12, rotation=(0, 0, 0)):
    bpy.ops.mesh.primitive_uv_sphere_add(radius=1.0, segments=segments, ring_count=rings, location=center, rotation=rotation)
    obj = bpy.context.object
    obj.scale = radii
    return _finish(obj, mat, bind, smooth=True)


def tube(start, end, radius_start, radius_end, mat, bind, vertices=16, smooth=True):
    """Cylindre (éventuellement conique) fermé, de start à end."""
    a, b = Vector(start), Vector(end)
    direction = b - a
    bpy.ops.mesh.primitive_cone_add(vertices=vertices, radius1=radius_start, radius2=radius_end, depth=direction.length,
                                    location=(a + b) / 2, end_fill_type="NGON")
    obj = bpy.context.object
    obj.rotation_mode = "QUATERNION"
    obj.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(direction.normalized())
    return _finish(obj, mat, bind, smooth=smooth)


def arc_slab(name, center, radii_bottom, radii_top, z0, z1, angle_from, angle_to, thickness, mat, bind,
             segments=12, axis="Z", smooth=True):
    """
    Plaque courbe : portion d'un tube elliptique (rayons x, y en bas et en haut), entre les angles donnés
    (degrés ; -90 = devant, le personnage regarde vers -Y), d'épaisseur donnée vers l'extérieur.
    axis = "Z" (autour du corps), "X" (autour d'un bras : z0/z1 deviennent des x, l'angle 180 est le dessus).
    """
    mesh = bpy.data.meshes.new(name)
    bm = bmesh.new()
    rows = []
    for z, (rx, ry) in ((z0, radii_bottom), (z1, radii_top)):
        for offset in (0.0, thickness):
            ring = []
            for i in range(segments + 1):
                t = math.radians(angle_from + (angle_to - angle_from) * i / segments)
                ring.append(bm.verts.new(((rx + offset) * math.cos(t), (ry + offset) * math.sin(t), z)))
            rows.append(ring)
    inner_bottom, outer_bottom, inner_top, outer_top = rows
    full_circle = abs(angle_to - angle_from) >= 359.9
    for i in range(segments):
        bm.faces.new((outer_bottom[i], outer_bottom[i + 1], outer_top[i + 1], outer_top[i]))
        bm.faces.new((inner_bottom[i + 1], inner_bottom[i], inner_top[i], inner_top[i + 1]))
        bm.faces.new((inner_top[i], outer_top[i], outer_top[i + 1], inner_top[i + 1]))
        bm.faces.new((inner_bottom[i + 1], outer_bottom[i + 1], outer_bottom[i], inner_bottom[i]))
    if not full_circle:
        for idx in (0, segments):
            face = (inner_bottom[idx], outer_bottom[idx], outer_top[idx], inner_top[idx])
            bm.faces.new(face if idx == segments else tuple(reversed(face)))
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    if axis == "X":
        obj.rotation_euler = (0, math.radians(90), 0)  # z local -> x monde ; x local -> -z monde (angle 180 = dessus)
    obj.location = center
    return _finish(obj, mat, bind, smooth)


# ----------------------------------------------------------------------------------------------
# Corps lisse
# ----------------------------------------------------------------------------------------------

def body(nodes, edges, mat, subdivisions=1):
    """
    Corps d'un seul tenant : graphe de points (position, rayon x, rayon y) relié par des arêtes,
    habillé par le modificateur Skin puis lissé. Poids calculés plus tard (bind = "auto").
    """
    mesh = bpy.data.meshes.new("BodySkin")
    mesh.from_pydata([n[0] for n in nodes], edges, [])
    obj = bpy.data.objects.new("BodySkin", mesh)
    bpy.context.collection.objects.link(obj)
    _activate(obj)
    skin = obj.modifiers.new("Skin", "SKIN")
    skin.use_smooth_shade = True
    for i, node in enumerate(nodes):
        vertex = mesh.skin_vertices[0].data[i]
        vertex.radius = (node[1], node[2])
        vertex.use_root = i == 0
    sub = obj.modifiers.new("Subdivision", "SUBSURF")
    sub.levels = subdivisions
    sub.render_levels = subdivisions
    bpy.ops.object.modifier_apply(modifier="Skin")
    bpy.ops.object.modifier_apply(modifier="Subdivision")
    obj.data.materials.clear()
    obj.data.materials.append(mat)
    for poly in obj.data.polygons:
        poly.use_smooth = True
    obj["bind"] = "auto"
    obj.select_set(False)
    return obj


def paint_regions(obj, rules):
    """
    Matériaux par zone du corps : rules = liste de (matériau, test(centre de la face) -> bool) ;
    la première règle vraie l'emporte, sinon la face garde le premier matériau.
    """
    for mat, _ in rules:
        if mat.name not in obj.data.materials:
            obj.data.materials.append(mat)
    names = [m.name for m in obj.data.materials]
    for poly in obj.data.polygons:
        c = poly.center
        for mat, test in rules:
            if test(c):
                poly.material_index = names.index(mat.name)
                break


# ----------------------------------------------------------------------------------------------
# Poids
# ----------------------------------------------------------------------------------------------

def _segment_distance(p, a, b):
    ab = b - a
    t = max(0.0, min(1.0, (p - a).dot(ab) / max(ab.length_squared, 1e-9)))
    return (p - (a + ab * t)).length


def auto_weights(obj, falloff=0.025, max_influences=3):
    """
    Poids d'un maillage souple : chaque sommet suit les os les plus proches (décroissance exponentielle).
    Les membres d'un côté ne prennent jamais les os de l'autre côté ; le bas des jambes ignore le tronc.
    """
    bones = [(name, Vector(head), Vector(tail)) for name, head, tail, _ in bone_list()]
    groups = {name: obj.vertex_groups.get(name) or obj.vertex_groups.new(name=name) for name, _, _ in bones}
    for vertex in obj.data.vertices:
        p = vertex.co
        candidates = []
        for name, head, tail in bones:
            limb = any(name.endswith(n) for n in LIMB_BONES)
            if limb:
                bone_side = 1 if name.startswith("Left") else -1
                if abs(p.x) > 0.02 and (p.x > 0) != (bone_side > 0):
                    continue
            elif p.z < 0.78 and name != "Hips":
                continue  # jambes : pas de tronc
            elif abs(p.x) > 0.26 and p.z > 1.2:
                continue  # bras : pas de tronc au-delà de l'épaule
            candidates.append((_segment_distance(p, head, tail), name))
        candidates.sort()
        best = candidates[:max_influences]
        d0 = best[0][0]
        weights = [(math.exp(-(d - d0) / falloff), name) for d, name in best]
        total = sum(w for w, _ in weights)
        for w, name in weights:
            if w / total > 0.02:
                groups[name].add([vertex.index], w / total, "REPLACE")


def rigid_weights(obj, bind):
    """
    Pièce rigide : bind = « Os » (suit cet os), ou « Os1:0.6,Os2:0.4 » (partagée entre plusieurs os,
    pour une plaque qui ne doit suivre qu'en partie un membre, comme la jupe sur la cuisse).
    """
    indices = [v.index for v in obj.data.vertices]
    for entry in bind.split(","):
        name, _, weight = entry.partition(":")
        group = obj.vertex_groups.get(name) or obj.vertex_groups.new(name=name)
        group.add(indices, float(weight) if weight else 1.0, "REPLACE")


def blend(bone_a, bone_b, share_b):
    """Rattachement partagé entre deux os (share_b : part du second, de 0 à 1)."""
    return f"{bone_a}:{1.0 - share_b:.2f},{bone_b}:{share_b:.2f}"


# ----------------------------------------------------------------------------------------------
# Assemblage, export, rendus
# ----------------------------------------------------------------------------------------------

def assemble(name, armature):
    """Poids de chaque pièce, puis une seule maquette attachée au squelette."""
    parts = [o for o in bpy.context.scene.objects if o.type == "MESH" and "bind" in o.keys()]
    for part in parts:
        if part["bind"] == "auto":
            auto_weights(part)
        else:
            rigid_weights(part, part["bind"])
    for other in bpy.context.selected_objects:
        other.select_set(False)
    for part in parts:
        part.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    character = bpy.context.object
    character.name = name
    character.data.name = name
    modifier = character.modifiers.new("Armature", "ARMATURE")
    modifier.object = armature
    character.parent = armature
    character.select_set(False)
    return character


def report(character):
    triangles = sum(len(p.vertices) - 2 for p in character.data.polygons)
    zs = [v.co.z for v in character.data.vertices]
    ys = [v.co.y for v in character.data.vertices]
    print(f"[dth] {character.name} : {triangles} triangles, hauteur {max(zs) - min(zs):.3f} m (de {min(zs):.3f} à {max(zs):.3f}), "
          f"profondeur {min(ys):.3f} à {max(ys):.3f}, {len(character.data.materials)} matériaux")


def export_fbx(path):
    bpy.ops.export_scene.fbx(
        filepath=path,
        use_selection=False,
        object_types={"ARMATURE", "MESH"},
        add_leaf_bones=False,
        bake_anim=False,
        use_armature_deform_only=True,
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        mesh_smooth_type="FACE",
        primary_bone_axis="Y",
        secondary_bone_axis="X",
    )
    print("[dth] FBX exporté :", path)


def pose_test(armature):
    """Pose de contrôle des poids : bras le long du corps, coude plié, genou levé, buste et tête tournés."""
    _activate(armature)
    bpy.ops.object.mode_set(mode="POSE")
    pose = armature.pose.bones
    for bone in pose:
        bone.rotation_mode = "XYZ"
    # Os des bras couchés sur l'axe X : la rotation autour de leur axe X local les lève ou les baisse.
    pose["RightArm"].rotation_euler = (math.radians(-75), 0, 0)
    pose["LeftArm"].rotation_euler = (math.radians(-75), 0, 0)
    pose["LeftForeArm"].rotation_euler = (0, 0, math.radians(70))
    pose["LeftUpLeg"].rotation_euler = (math.radians(-60), 0, 0)
    pose["LeftLeg"].rotation_euler = (math.radians(80), 0, 0)
    pose["Spine1"].rotation_euler = (0, math.radians(20), 0)
    pose["Head"].rotation_euler = (0, math.radians(-25), 0)
    bpy.ops.object.mode_set(mode="OBJECT")


def rest_pose(armature):
    for bone in armature.pose.bones:
        bone.rotation_euler = (0, 0, 0)
        bone.rotation_quaternion = (1, 0, 0, 0)


def render_views(prefix, views):
    """Rendus de contrôle : views = liste de (suffixe, angle autour du personnage en degrés, hauteur caméra, distance, hauteur visée)."""
    scene = bpy.context.scene
    try:
        scene.render.engine = "BLENDER_EEVEE"
    except TypeError:
        scene.render.engine = "BLENDER_WORKBENCH"
    scene.render.resolution_x = 720
    scene.render.resolution_y = 960
    scene.render.film_transparent = False
    world = bpy.data.worlds.new("World") if scene.world is None else scene.world
    scene.world = world
    try:
        world.use_nodes = True
    except AttributeError:
        pass
    if world.node_tree and world.node_tree.nodes.get("Background"):
        world.node_tree.nodes["Background"].inputs[0].default_value = (0.32, 0.34, 0.38, 1)
        world.node_tree.nodes["Background"].inputs[1].default_value = 0.9
    if not bpy.data.objects.get("KeyLight"):
        key = bpy.data.objects.new("KeyLight", bpy.data.lights.new("KeyLight", "SUN"))
        key.data.energy = 3.5
        key.rotation_euler = (math.radians(50), 0, math.radians(-35))
        bpy.context.collection.objects.link(key)
        fill = bpy.data.objects.new("FillLight", bpy.data.lights.new("FillLight", "SUN"))
        fill.data.energy = 1.2
        fill.rotation_euler = (math.radians(60), 0, math.radians(150))
        bpy.context.collection.objects.link(fill)
    camera = bpy.data.objects.get("PreviewCamera")
    if camera is None:
        camera = bpy.data.objects.new("PreviewCamera", bpy.data.cameras.new("PreviewCamera"))
        bpy.context.collection.objects.link(camera)
    camera.data.lens = 60
    scene.camera = camera
    for suffix, angle, height, distance, target_z in views:
        target = Vector((0, 0, target_z))
        a = math.radians(angle)
        camera.location = Vector((math.sin(a) * distance, -math.cos(a) * distance, height))
        camera.rotation_euler = (target - camera.location).to_track_quat("-Z", "Y").to_euler()
        scene.render.filepath = f"{prefix}_{suffix}.png"
        bpy.ops.render.render(write_still=True)
        print("[dth] Rendu :", scene.render.filepath)
