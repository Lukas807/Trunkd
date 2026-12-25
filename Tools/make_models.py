"""Baut alle Spielmodelle und das Programmsymbol. Aufruf im Projektordner:
blender -b --factory-startup -P Tools/make_models.py

Alle Maße stehen in Unity-Koordinaten (x rechts, y hoch, z vorwärts, Meter). Jedes Teil liegt um seinen Drehpunkt.
Materialnamen sind die Namen aus Assets/Trunkd/Materials, die Farben setzt Unity.
"""
import math
import os
import random
import bmesh
import bpy
from mathutils import Matrix, Vector

OUT = os.path.join(os.getcwd(), "Assets", "Trunkd", "Models")
ICON = os.path.join(os.getcwd(), "Assets", "Trunkd", "Icon", "Icon.png")
SEGMENTS = 32          # Bandensteine rund um die Arena, wie in BuildScene.cs
ARENA_RADIUS = 16.0
random.seed(5)

bpy.ops.wm.read_factory_settings(use_empty=True)


class Part:
    """Sammelt Formen in Unity-Koordinaten und wird am Ende ein Blender-Objekt."""

    def __init__(self, name):
        self.name = name
        self.bm = bmesh.new()
        self.materials = []

    def add(self, shape, material, move=(0, 0, 0), turn=None, bevel=0.0, steps=1, bend=None):
        if bend:
            for v in shape.verts:
                v.co = Vector(bend(*v.co))
        if bevel:
            shape.normal_update()
            sharp = [e for e in shape.edges if e.calc_face_angle(0) > math.radians(40)]
            bmesh.ops.bevel(shape, geom=sharp, offset=bevel, segments=steps, profile=0.5, affect="EDGES", clamp_overlap=True)
        matrix = Matrix.Translation(move) @ (turn.to_4x4() if turn else Matrix())
        shape.transform(matrix)
        if material not in self.materials:
            self.materials.append(material)
        for face in shape.faces:
            face.material_index = self.materials.index(material)
        temp = bpy.data.meshes.new("temp")
        shape.to_mesh(temp)
        self.bm.from_mesh(temp)
        bpy.data.meshes.remove(temp)
        shape.free()

    def box(self, center, size, material, bevel=0.04, steps=1, bend=None, turn=None):
        shape = bmesh.new()
        bmesh.ops.create_cube(shape, size=1)
        shape.transform(Matrix.Diagonal((*size, 1)))
        self.add(shape, material, center, turn, bevel, steps, bend)

    def tube(self, center, radius, length, material, axis="y", sides=16, bevel=0.0, top=None, steps=1):
        """Zylinder oder Kegelstumpf. top ist der Radius am Ende in Achsenrichtung."""
        shape = bmesh.new()
        bmesh.ops.create_cone(shape, cap_ends=True, segments=sides, radius1=radius, radius2=radius if top is None else top, depth=length)
        turn = {"x": Matrix.Rotation(math.pi / 2, 3, "Y"), "y": Matrix.Rotation(-math.pi / 2, 3, "X"), "z": Matrix()}[axis]
        shape.transform(turn.to_4x4())
        self.add(shape, material, center, None, bevel, steps)

    def ball(self, center, size, material, rings=6, sides=10):
        shape = bmesh.new()
        bmesh.ops.create_uvsphere(shape, u_segments=sides, v_segments=rings, radius=1)
        shape.transform(Matrix.Rotation(-math.pi / 2, 4, "X"))
        shape.transform(Matrix.Diagonal((*size, 1)))
        self.add(shape, material, center)

    def ring(self, inner, outer, bottom, height, material, sides=64):
        """Geschlossener Ring mit rechteckigem Querschnitt."""
        shape = bmesh.new()
        loops = []
        for i in range(sides):
            a = 2 * math.pi * i / sides
            loops.append([shape.verts.new((math.sin(a) * r, y, math.cos(a) * r))
                          for r, y in ((inner, bottom), (outer, bottom), (outer, bottom + height), (inner, bottom + height))])
        for i in range(sides):
            a, b = loops[i], loops[(i + 1) % sides]
            for k in range(4):
                shape.faces.new((a[k], a[(k + 1) % 4], b[(k + 1) % 4], b[k]))
        bmesh.ops.recalc_face_normals(shape, faces=shape.faces)
        self.add(shape, material)

    def text(self, text, center, size, material, thickness=0.03):
        """Flach liegende Schrift, von hinten oben lesbar."""
        curve = bpy.data.curves.new("text", "FONT")
        curve.body, curve.size, curve.extrude, curve.offset = text, size, thickness, 0.025
        curve.align_x, curve.align_y, curve.resolution_u = "CENTER", "CENTER", 3
        helper = bpy.data.objects.new("text", curve)
        bpy.context.scene.collection.objects.link(helper)
        mesh = bpy.data.meshes.new_from_object(helper.evaluated_get(bpy.context.evaluated_depsgraph_get()))
        shape = bmesh.new()
        shape.from_mesh(mesh)
        # Schriftebene (x, y) wird Boden (x, z). Das spiegelt, darum die Flächen umdrehen.
        for v in shape.verts:
            v.co = Vector((v.co.x, v.co.z, v.co.y))
        bmesh.ops.reverse_faces(shape, faces=shape.faces)
        bpy.data.objects.remove(helper)
        self.add(shape, material, center)

    def finish(self):
        # Unity (x, y, z) -> Blender (-x, -z, y). Auch das spiegelt.
        for v in self.bm.verts:
            v.co = Vector((-v.co.x, -v.co.z, v.co.y))
        bmesh.ops.reverse_faces(self.bm, faces=self.bm.faces)
        mesh = bpy.data.meshes.new(self.name)
        for name in self.materials:
            mesh.materials.append(bpy.data.materials.get(name) or bpy.data.materials.new(name))
        self.bm.to_mesh(mesh)
        self.bm.free()
        part = bpy.data.objects.new(self.name, mesh)
        bpy.context.scene.collection.objects.link(part)
        return part


# ---------- Auto. Höhen von Karosserie und Kofferraum zählen ab 0,3 m über der Straße. ----------

def car_body():
    p = Part("Car_Body")
    nose = lambda x, y, z: (x * (0.9 if z > 0.3 else 1), y - (0.07 if z > 0.3 and y > 0 else 0), z)
    p.box((0, 0.29, 0.4), (1.3, 0.48, 2.25), "PlayerOne", 0.1, 2, nose)
    p.box((0, 0.53, 0.97), (1.06, 0.16, 0.98), "PlayerOne", 0.06, 2, nose)
    p.box((0, 0.575, 0.97), (0.3, 0.1, 0.96), "Edge", 0.02, 1, nose)

    cabin = lambda x, y, z: (x * (0.8 if y > 0 else 1), y, z - (0.24 if z > 0 and y > 0 else 0) + (0.05 if z < 0 and y > 0 else 0))
    p.box((0, 0.75, -0.03), (1.14, 0.48, 1.18), "Glass", 0.05, 1, cabin)
    pillar = lambda x, y, z: (x * (0.8 if y > 0 else 1), y, z)
    p.box((0, 0.75, -0.12), (1.19, 0.49, 0.13), "PlayerOne", 0.02, 1, pillar)
    p.box((0, 1.0, -0.13), (1.02, 0.12, 0.98), "PlayerOne", 0.05, 2)

    for s in (-1, 1):
        p.box((s * 0.68, 0.45, 1.0), (0.36, 0.14, 0.92), "PlayerOne", 0.06, 2)
        p.box((s * 0.68, 0.66, 0.42), (0.2, 0.13, 0.1), "PlayerOne", 0.03)
        p.tube((s * 0.4, 0.36, 1.5), 0.21, 0.1, "Tyre", "z", 14, 0.02)
        p.tube((s * 0.4, 0.36, 1.55), 0.16, 0.08, "Light", "z", 14, 0.03)
        # Schräge Augenlider geben ein freches Gesicht.
        p.box((s * 0.4, 0.52, 1.55), (0.42, 0.1, 0.16), "PlayerOne", 0.03, 1, None, Matrix.Rotation(s * math.radians(14), 3, "Z"))
    p.box((0, 0.3, 1.53), (0.3, 0.13, 0.06), "TrunkInside", 0.02)
    p.box((0, 0.1, 1.56), (1.36, 0.2, 0.18), "Edge", 0.07, 2)
    return p.finish()


def car_trunk():
    p = Part("Car_Trunk")
    p.box((0, 0.5, 0.04), (2.06, 0.98, 0.12), "PlayerOne", 0.04)
    p.box((0, 0.5, -0.04), (1.86, 0.92, 0.05), "TrunkInside", 0)
    p.box((0, 0.08, -0.52), (1.86, 0.07, 1.04), "TrunkInside", 0)
    p.box((0, 0.07, -1.07), (1.96, 0.2, 0.16), "PlayerOne", 0.05, 2)
    for s in (-1, 1):
        p.box((s * 0.99, 0.5, -0.5), (0.16, 0.96, 1.22), "Target", 0.05, 2)
        p.box((s * 0.905, 0.5, -0.5), (0.02, 0.88, 1.04), "TrunkInside", 0)
        p.box((s * 1.02, 1.0, -0.5), (0.3, 0.14, 1.28), "Target", 0.05, 2)
        # Zielscheibe: hier rammen
        for radius, material, out in ((0.28, "Tyre", 1.075), (0.2, "Target", 1.082), (0.1, "Tyre", 1.089)):
            p.tube((s * out, 0.62, -0.72), radius, 0.02, material, "x", 18)
        p.box((s * 0.99, 0.62, -1.12), (0.11, 0.3, 0.05), "Bumper", 0.02)
    return p.finish()


def car_lid():
    p = Part("Car_Lid")
    p.box((0, 0.05, -0.55), (1.72, 0.1, 1.12), "PlayerOne", 0.04, 2)
    p.box((0, -0.015, -0.53), (1.66, 0.05, 0.98), "TrunkInside", 0)
    p.box((0, -0.3, -1.08), (1.72, 0.7, 0.08), "PlayerOne", 0.03)
    p.box((0, -0.36, -1.13), (0.5, 0.09, 0.07), "Edge", 0.02)
    for s in (-1, 1):
        p.box((s * 0.5, 0.1, -0.55), (0.12, 0.06, 0.9), "PlayerOne", 0.02)
    return p.finish()


def car_wheel():
    p = Part("Car_Wheel")
    p.tube((0, 0, 0), 0.36, 0.3, "Tyre", "x", 16, 0.05, steps=2)
    p.tube((0, 0, 0), 0.2, 0.33, "Edge", "x", 10, 0.02)
    p.box((0, 0, 0), (0.345, 0.07, 0.3), "Tyre", 0)
    p.box((0, 0, 0), (0.345, 0.3, 0.07), "Tyre", 0)
    return p.finish()


def car_number(number):
    p = Part(f"Car_Number{number}")
    if number == 1:
        # Die 1 der Schrift wäre nur ein Strich, darum mit Fuß und Fähnchen aus Balken.
        p.box((0.02, 1.07, -0.13), (0.15, 0.06, 0.66), "Edge", 0)
        p.box((0.02, 1.07, -0.42), (0.42, 0.06, 0.13), "Edge", 0)
        p.box((-0.1, 1.071, 0.1), (0.3, 0.06, 0.13), "Edge", 0, 1, None, Matrix.Rotation(math.radians(-40), 3, "Y"))
    else:
        p.text(str(number), (0, 1.07, -0.13), 0.95, "Edge")
    return p.finish()


# ---------- Arena ----------

def bumper():
    p = Part("Bumper")
    p.tube((0, 0.14, 0), 1.02, 0.28, "Tyre", sides=24, bevel=0.06)
    p.tube((0, 0.5, 0), 0.84, 0.6, "Edge", sides=24)
    p.ball((0, 0.78, 0), (1.0, 0.62, 1.0), "Bumper", 10, 24)
    for i in range(6):
        a = 2 * math.pi * i / 6
        p.ball((math.sin(a) * 0.7, 1.16, math.cos(a) * 0.7), (0.17, 0.09, 0.17), "Edge", 5, 10)
    p.ball((0, 1.38, 0), (0.26, 0.08, 0.26), "Edge", 5, 12)
    return p.finish()


def barrier():
    """Ein Stein der Bande. Sein Drehpunkt ist die Arenamitte, er steht im Norden."""
    p = Part("Barrier")
    slope = math.tan(math.pi / SEGMENTS)
    wedge = lambda x, y, z: (math.copysign((ARENA_RADIUS + 0.55 + z) * slope - 0.02, x), y, z)
    p.box((0, 0.55, ARENA_RADIUS + 0.55), (3, 1.1, 1.1), "Edge", 0.16, 3, wedge)
    return p.finish()


def disc():
    p = Part("Disc")
    p.tube((0, -0.05, 0), 1, 0.1, "Floor", sides=96)
    return p.finish()


# ---------- Stadion ----------

ROWS = [(18.4 + 1.7 * i, 1.0 + 0.8 * i) for i in range(5)]   # Innenradius und Höhe jeder Sitzreihe
TOP_RADIUS = ROWS[-1][0] + 1.7


def stands():
    p = Part("Stands")
    p.ring(18.0, 18.42, 0, 1.45, "Edge")
    for i, (radius, height) in enumerate(ROWS):
        p.ring(radius, radius + 1.7, 0, height, "StandA" if i % 2 else "StandB")
    p.ring(TOP_RADIUS, TOP_RADIUS + 0.7, 0, 5.6, "Edge")
    for i in range(24):
        a = 2 * math.pi * (i + 0.5) / 24
        x, z = math.sin(a) * (TOP_RADIUS + 0.35), math.cos(a) * (TOP_RADIUS + 0.35)
        turn = Matrix.Rotation(a, 3, "Y")
        color = "FanOne" if x < 0 else "FanTwo"
        p.tube((x, 6.9, z), 0.07, 2.8, "Edge", sides=6)
        flag = lambda fx, fy, fz: (fx, fy * (0.12 if fx > 0 else 1), fz)
        p.box(tuple(Vector((x, 7.75, z)) + turn @ Vector((0.75, 0, 0))), (1.4, 0.95, 0.05), color, 0, 1, flag, turn)
    for i in range(4):
        a = math.pi / 4 + math.pi / 2 * i
        turn = Matrix.Rotation(a, 3, "Y")
        at = lambda x, y, r: tuple(turn @ Vector((x, y, r)))
        p.tube(at(0, 6.5, 30), 0.34, 13, "Mast", sides=8, top=0.22)
        lean = turn @ Matrix.Rotation(math.radians(-28), 3, "X")
        p.box(at(0, 13.2, 29.8), (4.2, 2.3, 0.35), "Mast", 0.08, 1, None, lean)
        for column in (-1.35, 0, 1.35):
            for row in (-0.55, 0.55):
                lamp = Vector(at(0, 13.2, 29.8)) + lean @ Vector((column, row, -0.2))
                p.box(tuple(lamp), (1.05, 0.85, 0.12), "Lamp", 0.04, 1, None, lean)
    return p.finish()


def crowd():
    """Fans, links für Spieler 1 und rechts für Spieler 2, je drei Gruppen zum versetzten Hüpfen."""
    groups = {(side, k): Part(f"Crowd_{side}_{k}") for side in ("One", "Two") for k in range(3)}
    for radius, height in ROWS:
        r = radius + 0.95
        seats = int(2 * math.pi * r / 1.05)
        for i in range(seats):
            if random.random() < 0.14:
                continue
            a = 2 * math.pi * (i + random.uniform(-0.15, 0.15)) / seats
            x, z = math.sin(a) * r, math.cos(a) * r
            side = "One" if x < 0 else "Two"
            p = groups[side, random.randrange(3)]
            tall = random.uniform(0.62, 0.85)
            shirt = "Edge" if random.random() < 0.2 else "Fan" + side
            p.tube((x, height + tall / 2 - 0.1, z), 0.33, tall + 0.2, shirt, sides=6, top=0.22)
            p.ball((x, height + tall + 0.16, z), (0.21, 0.22, 0.21), random.choice(("SkinA", "SkinB", "SkinC")), 4, 6)
            if random.random() < 0.45:
                for s in (-1, 1):
                    turn = Matrix.Rotation(a, 3, "Y") @ Matrix.Rotation(s * math.radians(-22), 3, "Z")
                    arm = Vector((x, height + tall * 0.95, z)) + turn @ Vector((s * 0.24, 0.22, 0))
                    p.box(tuple(arm), (0.11, 0.55, 0.11), shirt, 0, 1, None, turn)
    return [p.finish() for p in groups.values()]


def export(name, parts):
    bpy.ops.object.select_all(action="DESELECT")
    for part in parts:
        part.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, name + ".fbx"), use_selection=True, object_types={"MESH"},
                             apply_scale_options="FBX_SCALE_ALL", bake_space_transform=True, mesh_smooth_type="FACE", bake_anim=False)
    for part in parts:
        size = part.dimensions
        print(f"MODELL {name:8} {part.name:12} {len(part.data.polygons):6} Flächen  {size.x:.2f} x {size.z:.2f} x {size.y:.2f} m")


def render_icon(parts):
    """Programmsymbol: das orange Auto schräg von vorn."""
    colors = {"PlayerOne": 0xFF5B3A, "Edge": 0xF6F1E7, "Glass": 0xCDEFFB, "Tyre": 0x231C33, "Light": 0xFFF6D8,
              "TrunkInside": 0x26102E, "Target": 0xFFD22E, "Bumper": 0xEE4C93}
    for name, rgb in colors.items():
        linear = [((c / 255 + 0.055) / 1.055) ** 2.4 if c > 10 else c / 3294 for c in (rgb >> 16, rgb >> 8 & 255, rgb & 255)]
        material = bpy.data.materials[name]
        material.use_nodes = True
        material.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (*linear, 1)
        material.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 0.6
    scene = bpy.context.scene
    body, trunk, lid, wheel = parts
    lift = Vector((0, 0, 0.3))
    body.location = lift
    trunk.location = lift + Vector((0, 0.75, 0))
    lid.location = trunk.location + Vector((0, 0, 1))
    lid.rotation_euler.x = math.radians(68)
    shown = [body, trunk, lid]
    for x, y in ((-0.72, -1), (0.72, -1), (-1.16, 1), (1.16, 1)):
        copy = wheel.copy()
        copy.location = (x, y, 0.34)
        scene.collection.objects.link(copy)
        shown.append(copy)
    for thing in scene.objects:
        thing.hide_render = thing not in shown
    world = bpy.data.worlds.new("w")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.55, 0.65, 0.85, 1)
    scene.world = world
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
    sun.data.energy, sun.rotation_euler = 2.6, (math.radians(45), 0, math.radians(-30))
    camera = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    camera.data.type, camera.data.ortho_scale = "ORTHO", 4.0
    camera.data.shift_x, camera.data.shift_y = -0.05, 0.065
    target = Vector((0, 0.05, 0.85))
    camera.location = target + Vector((-5, -7, 5))
    camera.rotation_euler = (target - camera.location).to_track_quat("-Z", "Y").to_euler()
    for thing in (sun, camera):
        scene.collection.objects.link(thing)
    scene.camera = camera
    scene.render.film_transparent = True
    scene.render.resolution_x = scene.render.resolution_y = 512
    scene.view_settings.view_transform = "Standard"
    scene.render.filepath = ICON
    bpy.ops.render.render(write_still=True)


car = [car_body(), car_trunk(), car_lid(), car_wheel()]
export("Car", car + [car_number(1), car_number(2)])
export("Arena", [bumper(), barrier(), disc()])
export("Stadium", [stands()] + crowd())
render_icon(car)
