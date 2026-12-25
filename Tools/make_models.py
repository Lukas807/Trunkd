"""Baut alle Spielmodelle, die Porträts und das Programmsymbol. Aufruf im Projektordner:
blender -b --factory-startup -P Tools/make_models.py

Maße und Materialnamen: siehe shapes.py. Die Spielfelder baut make_maps.py.
"""
import math
import os
import random
import sys
import bmesh
import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.join(os.getcwd(), "Tools"))
from shapes import Part, around, coil, egg, export, spun, star, torus

ICON = os.path.join(os.getcwd(), "Assets", "Trunkd", "Icon")
ARENA_RADIUS = 16.0
random.seed(5)

bpy.ops.wm.read_factory_settings(use_empty=True)


# ---------- Aufzieh-Scooter. Höhen zählen ab der Straße, vorn ist +z. ----------

RING = (0.98, 1.38)      # halbe Breite und halbe Länge der Mitte des Luftrings
TUBE = 0.27              # Dicke des Luftrings


def oval(w, l, y, count=48, front=0.0):
    """Eiförmiger Umriss, front macht die Nase schmaler."""
    points = []
    for i in range(count):
        a = 2 * math.pi * i / count
        x, z = math.sin(a) * w, math.cos(a) * l
        points.append((x * (1 - front * max(0.0, z / l) ** 2), y, z))
    return points


def scooter_body():
    p = Part("Scooter_Body")
    count = 48
    # Lackierte Haube, hinten höher als vorn
    lift = lambda ring, k: [(x, y - k * max(0.0, (z + 0.1) / 1.3) ** 2, z) for x, y, z in ring]
    shell = [(0.90, 1.24, 0.42, 0), (0.93, 1.27, 0.55, 0), (0.92, 1.25, 0.72, 0.02), (0.87, 1.17, 0.88, 0.08), (0.78, 1.04, 1.02, 0.16),
             (0.68, 0.87, 1.12, 0.22), (0.57, 0.68, 1.18, 0.18)]
    rings = [lift([(x, y, z - 0.0 - 0.16 * (i / 6) ** 2) for x, y, z in oval(w, l, y, count, 0.12)], k) for i, (w, l, y, k) in enumerate(shell)]
    rim = [(x, 1.19, z - 0.17) for x, _, z in oval(0.52, 0.55, 0, count)]
    floor = [(x, 0.6, z - 0.17) for x, _, z in oval(0.42, 0.45, 0, count)]
    p.loft(rings + [rim, floor], ["PlayerOne"] * 6 + ["Dark"] * 2)
    # Cremefarbener Zackenrand unten
    skirt = lambda grow, up: [(x * (1 + grow), y + (up if i % 4 == 0 else -0.02 if i % 4 == 2 else up * 0.5 - 0.01), z * (1 + grow))
                              for i, (x, y, z) in enumerate(oval(0.925, 1.265, 0.62, 48, 0.12))]
    low = [(x, y, z) for x, y, z in oval(0.94, 1.28, 0.38, 48, 0.12)]
    p.loft([low, skirt(0.022, 0.14), skirt(-0.02, 0.13)], "Cream", caps=False)
    torus(p, (0, 1.2, -0.17), 0.555, 0.075, "Cream", stretch=(1, 1.06), sides=40, around_wire=12)

    # Scheinwerferaugen, Kühler
    for s in (-1, 1):
        egg(p, (s * 0.47, 0.80, 1.0), (0.235, 0.235, 0.22), "PlayerOne")
        egg(p, (s * 0.475, 0.79, 1.075), (0.19, 0.19, 0.17), "Light", rings=12, sides=20)
        torus(p, (s * 0.475, 0.79, 1.12), 0.185, 0.025, "Chrome", Matrix.Rotation(math.radians(90), 3, "X"), sides=24, around_wire=6)
    for i in range(5):
        x = (i - 2) * 0.095
        p.box((x, 0.66 + 0.012 * abs(i - 2), 1.225 - 0.02 * abs(i - 2)), (0.05, 0.24, 0.07), "Chrome", 0.022, 2)

    # Auspuffrohre hinten
    for s in (-1, 1):
        tilt = Matrix.Rotation(math.radians(18), 3, "X")
        shape = bmesh.new()
        bmesh.ops.create_cone(shape, cap_ends=True, segments=18, radius1=0.1, radius2=0.085, depth=0.5)
        p.add(shape, "Chrome", (s * 0.42, 0.78, -1.28), tilt, 0.015, 2)
        shape = bmesh.new()
        bmesh.ops.create_cone(shape, cap_ends=True, segments=18, radius1=0.07, radius2=0.07, depth=0.02)
        p.add(shape, "Dark", (s * 0.42, 0.702, -1.525), tilt)
    # Lager für den Aufziehschlüssel
    p.tube((0, 0.95, -1.12), 0.12, 0.2, "Chrome", "z", 18, 0.03, steps=2)

    # Fahrer ohne Kopf, Arme, Lenkrad
    egg(p, (0, 1.02, -0.27), (0.3, 0.34, 0.26), "Fur", rings=12, sides=20)
    wheel = Matrix.Rotation(math.radians(-62), 3, "X")
    torus(p, (0, 1.3, 0.2), 0.2, 0.038, "Dark", wheel, sides=28, around_wire=8)
    p.box((0, 1.28, 0.2), (0.36, 0.03, 0.05), "Dark", 0.01, 1, None, wheel)
    p.tube((0, 1.19, 0.25), 0.035, 0.2, "Chrome", "y", 10)
    for s in (-1, 1):
        egg(p, (s * 0.25, 1.18, -0.04), (0.085, 0.085, 0.24), "Fur", Matrix.Rotation(math.radians(-24), 3, "X"), 10, 14)
        egg(p, (s * 0.2, 1.31, 0.16), (0.095, 0.1, 0.095), "Paw", rings=10, sides=14)
    return p.finish()


def scooter_ring():
    """Luftring aus prallen Kissen."""
    p = Part("Scooter_Ring")
    loops, count, cushions = [], 126, 18
    for i in range(count):
        a = 2 * math.pi * i / count
        puff = TUBE * (0.86 + 0.2 * abs(math.sin(a * cushions / 2)) ** 0.6)
        out = Vector((math.sin(a) / RING[0], 0, math.cos(a) / RING[1])).normalized()
        middle = Vector((math.sin(a) * RING[0], 0.31, math.cos(a) * RING[1]))
        loops.append([tuple(middle + (out * math.cos(b) + Vector((0, 1, 0)) * math.sin(b)) * puff) for b in (2 * math.pi * k / 12 for k in range(12))])
    p.loft(loops, "Rubber", caps=False)
    p.loft([oval(0.9, 1.3, 0.14, 32), oval(0.92, 1.32, 0.4, 32)], "Dark")
    return p.finish()


def scooter_lid():
    """Augenlid für einen Scheinwerfer, Drehpunkt in der Lampenmitte. Zeigt nach vorn oben."""
    p = Part("Scooter_Lid")
    shape = bmesh.new()
    bmesh.ops.create_uvsphere(shape, u_segments=24, v_segments=14, radius=0.245)
    bmesh.ops.bisect_plane(shape, geom=shape.verts[:] + shape.edges[:] + shape.faces[:], plane_co=(0, 0.02, 0), plane_no=(0, -1, 0), clear_outer=True)
    p.add(shape, "PlayerOne")
    return p.finish()


def scooter_key():
    """Aufziehschlüssel, dreht sich um z."""
    p = Part("Scooter_Key")
    p.tube((0, 0, -0.2), 0.05, 0.4, "Gold", "z", 14)
    upright = Matrix.Rotation(math.radians(90), 3, "X")
    for s in (-1, 1):
        torus(p, (0, s * 0.2, -0.5), 0.17, 0.055, "Gold", Matrix.Rotation(math.radians(90), 3, "Z"), (1, 1), 24, 10)
    egg(p, (0, 0, -0.42), (0.085, 0.085, 0.085), "Gold", rings=10, sides=14)
    return p.finish()


def spring():
    """Hals, 1 m hoch gebaut. Unity staucht ihn auf die richtige Länge."""
    p = Part("Spring")
    coil(p, (0, 0, 0), 0.125, 0.026, 1.0, 5.5, "Chrome")
    return p.finish()


# Köpfe, Drehpunkt am Hals, Blick nach +z

def eyes(p, spread, height, front, size, lid, tilt):
    """Kulleraugen mit grimmigen Lidern."""
    for s in (-1, 1):
        egg(p, (s * spread, height, front), (size, size, size), "EyeWhite")
        egg(p, (s * (spread - 0.02), height - 0.02, front + size * 0.86), (size * 0.36, size * 0.42, size * 0.22), "Dark", rings=10, sides=16)
        egg(p, (s * (spread - 0.02) + 0.02, height + 0.025, front + size * 1.04), (0.018, 0.018, 0.014), "EyeWhite", rings=6, sides=8)
        shape = bmesh.new()
        bmesh.ops.create_uvsphere(shape, u_segments=22, v_segments=14, radius=size * 1.09)
        bmesh.ops.bisect_plane(shape, geom=shape.verts[:] + shape.edges[:] + shape.faces[:], plane_co=(0, size * 0.3, 0), plane_no=(0, -1, 0), clear_outer=True)
        p.add(shape, lid, (s * spread, height, front), Matrix.Rotation(s * math.radians(tilt), 3, "Z") @ Matrix.Rotation(math.radians(12), 3, "X"))


def head_bull():
    p = Part("Head_Bull")
    egg(p, (0, 0.44, 0), (0.46, 0.47, 0.44), "Bull")
    egg(p, (0, 0.24, 0.34), (0.34, 0.235, 0.22), "Snout")
    for s in (-1, 1):
        egg(p, (s * 0.13, 0.28, 0.545), (0.055, 0.065, 0.03), "BullDark", rings=8, sides=12)
        egg(p, (s * 0.52, 0.48, -0.03), (0.17, 0.09, 0.06), "Bull", Matrix.Rotation(s * math.radians(-18), 3, "Z"), 10, 16)
        # Horn: gebogener Kegel
        loops = []
        for i in range(9):
            t = i / 8
            middle = Vector((s * (0.33 + 0.27 * math.sin(t * 1.5)), 0.72 + 0.40 * t * t + 0.03 * t, -0.02 + 0.05 * t))
            r = 0.115 * (1 - t) ** 0.7 + 0.008
            side = Vector((math.cos(t * 1.4), -s * math.sin(t * 1.4) * 0.6, 0)).normalized()
            up = Vector((0, 0, 1))
            loops.append([tuple(middle + (side * math.cos(b) + up * math.sin(b)) * r) for b in (2 * math.pi * k / 14 for k in range(14))])
        p.loft(loops, "Horn")
    # Tolle
    for x, z, r in ((-0.1, 0.05, 0.12), (0.0, 0.1, 0.14), (0.1, 0.05, 0.12), (0.0, -0.05, 0.13)):
        egg(p, (x, 0.89, z), (r * 0.8, r * 0.85, r * 1.25), "BullDark", rings=10, sides=14)
    torus(p, (0, 0.13, 0.54), 0.085, 0.02, "Gold", Matrix.Rotation(math.radians(80), 3, "X"), sides=22, around_wire=8)
    eyes(p, 0.18, 0.53, 0.33, 0.165, "Bull", 16)
    return p.finish()


def head_penguin():
    p = Part("Head_Penguin")
    egg(p, (0, 0.46, 0), (0.42, 0.49, 0.41), "Penguin")
    for s in (-1, 1):
        egg(p, (s * 0.17, 0.40, 0.14), (0.225, 0.33, 0.30), "EyeWhite")
    egg(p, (0, 0.40, 0.44), (0.17, 0.075, 0.2), "Beak", Matrix.Rotation(math.radians(6), 3, "X"))
    egg(p, (0, 0.32, 0.40), (0.13, 0.05, 0.14), "Beak", Matrix.Rotation(math.radians(20), 3, "X"))
    eyes(p, 0.155, 0.555, 0.31, 0.155, "Penguin", 14)
    # Bommelmütze
    p.loft(spun(((0.45, 0.72), (0.44, 0.82), (0.385, 0.95), (0.27, 1.06), (0.12, 1.12), (0.02, 1.13))), "Hat")
    torus(p, (0, 0.735, 0), 0.435, 0.085, "Wool", sides=36, around_wire=12)
    egg(p, (0, 1.2, 0), (0.14, 0.14, 0.14), "Wool")
    return p.finish()


def scooter_hull():
    """Unsichtbare Stoßform des Luftrings."""
    p = Part("Car_Hull")
    p.loft([oval(RING[0] + TUBE, RING[1] + TUBE, y, 32) for y in (0.12, 0.55)], "Rubber")
    return p.finish()


# ---------- Spielzimmer ----------

def stacker():
    """Stapelturm als Prellbock: bunte, weiche Ringe mit Kugel."""
    p = Part("Stacker")
    for radius, wire, y, color in ((0.62, 0.36, 0.36, "ToyBlue"), (0.5, 0.31, 0.95, "ToyYellow"), (0.38, 0.27, 1.45, "ToyRed")):
        torus(p, (0, y, 0), radius, wire, color, sides=40, around_wire=16)
    p.tube((0, 0.9, 0), 0.2, 1.7, "Wood", sides=20)
    egg(p, (0, 1.95, 0), (0.3, 0.3, 0.3), "ToyGreen")
    return p.finish()


def toy_block():
    """Bauklotz, 1,5 m, Holzrahmen mit farbigen Feldern und hellen Sternen. Steht auf dem Boden."""
    p = Part("Block")
    size, h = 1.5, 0.75
    p.box((0, h, 0), (size, size, size), "Wood", 0.12, 3)
    faces = [Matrix.Rotation(math.radians(a), 3, "Y") @ Matrix.Rotation(math.radians(90), 3, "X") for a in (0, 90, 180, 270)] + [Matrix.Identity(3)]
    for turn in faces:
        place = lambda x, y, z: tuple(Vector((0, h, 0)) + turn @ Vector((x, y, z)))
        p.box(place(0, h, 0), (1.14, 0.03, 1.14), "ToyBlue", 0.012, 1, None, turn)
        p.loft([[place(x, h + y, z) for x, z in star(r, 0.52)] for r, y in ((0.42, 0.0), (0.42, 0.05), (0.38, 0.065))], "Cream")
    return p.finish()


def rug():
    """Runder Teppich mit Ringen. Die Farbringe liegen knapp übereinander, damit nichts flimmert."""
    p = Part("Rug")
    p.loft(spun(((19.4, 0.0), (19.4, 0.012), (18.9, 0.02)), 96), "RugCream")
    disc = lambda radius, y, color: p.flat([[(math.sin(2 * math.pi * i / 96) * radius, math.cos(2 * math.pi * i / 96) * radius) for i in range(96)]], y, color)
    for i, (radius, color) in enumerate(((18.2, "RugTeal"), (12.6, "RugCream"), (11.7, "RugOrange"), (4.9, "RugCream"), (4.1, "RugTeal"))):
        disc(radius, 0.024 + 0.005 * i, color)
    return p.finish()


def book():
    """Dickes Buch, 9 x 6,5 m."""
    p = Part("Book")
    p.box((0, 0.13, 0), (9, 0.26, 6.5), "ToyGreen", 0.08, 2)
    p.box((0, 1.77, 0), (9, 0.26, 6.5), "ToyGreen", 0.08, 2)
    p.box((-4.4, 0.95, 0), (0.3, 1.85, 6.5), "ToyGreen", 0.12, 3)
    p.box((0.05, 0.95, 0), (8.5, 1.4, 6.1), "Paper", 0.03)
    p.box((0.4, 1.91, 0), (5, 0.03, 0.9), "ToyYellow", 0)
    return p.finish()


def pencil():
    """Buntstift, 13 m lang, liegt entlang x."""
    p = Part("Pencil")
    p.tube((0, 0.7, 0), 0.8, 10, "ToyRed", "x", 6, 0.06, steps=2)
    p.tube((5.9, 0.7, 0), 0.8, 1.8, "Wood", "x", 6, top=0.28)
    p.tube((7.15, 0.7, 0), 0.28, 0.7, "ToyRed", "x", 12, top=0.04)
    p.tube((-5.15, 0.7, 0), 0.74, 0.3, "Cream", "x", 24, 0.1, steps=2)
    return p.finish()


def marble():
    p = Part("Marble")
    egg(p, (0, 0.8, 0), (0.8, 0.8, 0.8), "MarbleBlue", rings=20, sides=32)
    return p.finish()


def sofa():
    """Riesiges Sofa als Hintergrund, Vorderkante bei z = 0, Lehne nach +z."""
    p = Part("Sofa")
    puffy = dict(bevel=1.3, steps=5)
    p.box((0, 3.2, 6), (64, 4.4, 12), "Sofa", **puffy)
    p.box((0, 9.5, 11.5), (64, 11, 5), "Sofa", **puffy)
    for i in range(3):
        p.box(((i - 1) * 21, 6.3, 5.2), (20.6, 3.0, 11), "SofaLight", **puffy)
        p.box(((i - 1) * 21, 12.2, 9.4), (20.6, 9.5, 3.6), "SofaLight", **puffy)
    for s in (-1, 1):
        p.box((s * 34, 6, 6), (6, 10, 13), "Sofa", bevel=2.2, steps=6)
        p.tube((s * 29, 0.6, 1.4), 0.7, 1.3, "Wood", sides=20)
    return p.finish()


# ---------- Treffer ----------

def burst():
    """Comic-Knall aus zwei Zackensternen, steht aufrecht und zeigt nach -z."""
    p = Part("Burst")
    random.seed(11)
    for points, outer, inner, depth, color in ((9, 3.3, 1.75, 0.0, "BurstOuter"), (9, 2.35, 1.35, -0.08, "BurstInner")):
        shape = []
        for i in range(points * 2):
            a = math.pi * i / points
            r = (outer * random.uniform(0.75, 1.15)) if i % 2 == 0 else inner
            shape.append((math.sin(a) * r, math.cos(a) * r, depth))
        p.loft([[(x, y, z - 0.03) for x, y, z in shape], [(x, y, z + 0.03) for x, y, z in shape]], color)
    return p.finish()


def star_bit():
    p = Part("Star_Bit")
    p.loft([[(x, y, z) for x, z in star(0.5, 0.5)] for y in (-0.09, 0.09)], "Star")
    return p.finish()


def screw():
    p = Part("Screw")
    p.tube((0, 0.42, 0), 0.34, 0.22, "Chrome", sides=6, bevel=0.03)
    p.tube((0, -0.05, 0), 0.17, 0.8, "Chrome", sides=14, bevel=0.02)
    for y in (-0.35, -0.22, -0.09, 0.04):
        torus(p, (0, y, 0), 0.17, 0.025, "Chrome", sides=14, around_wire=4)
    return p.finish()


# ---------- Ausgabe ----------

COLORS = {"PlayerOne": 0xE3202B, "PlayerTwo": 0x1E88E0, "Dark": 0x1C1A1E, "Cream": 0xF6E6C8, "Light": 0xFFFBEA, "Chrome": 0xD5DAE2, "Gold": 0xE5A21A,
          "Rubber": 0x1D1B1F, "Fur": 0x3A1C12, "Paw": 0x24110B, "Bull": 0x5A2A18, "BullDark": 0x2C130B, "Snout": 0xF0937F, "Horn": 0xF5E3BE,
          "Penguin": 0x14193C, "EyeWhite": 0xFFFFFF, "Beak": 0xF77A1E, "Hat": 0xEF4B37, "Wool": 0xEFE0C6}


def look(name, rgb):
    linear = [((c / 255 + 0.055) / 1.055) ** 2.4 if c > 10 else c / 3294 for c in (rgb >> 16, rgb >> 8 & 255, rgb & 255)]
    material = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    material.use_nodes = True
    shader = material.node_tree.nodes["Principled BSDF"]
    shader.inputs["Base Color"].default_value = (*linear, 1)
    shader.inputs["Metallic"].default_value = 1.0 if name in ("Chrome", "Gold") else 0.0
    shader.inputs["Roughness"].default_value = {"Chrome": 0.12, "Gold": 0.2, "Wool": 0.9, "Hat": 0.7, "Rubber": 0.42}.get(name, 0.22)
    return material


def render(path, things, target, offset, width, size):
    scene = bpy.context.scene
    for thing in scene.objects:
        if thing.type == "MESH":
            thing.hide_render = thing not in things
    scene.camera.data.ortho_scale = width
    target = Vector(target)
    scene.camera.location = target + Vector(offset)
    scene.camera.rotation_euler = (target - scene.camera.location).to_track_quat("-Z", "Y").to_euler()
    scene.render.resolution_x = scene.render.resolution_y = size
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


def set_up_studio():
    for name, rgb in COLORS.items():
        look(name, rgb)
    scene = bpy.context.scene
    world = bpy.data.worlds.new("w")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (1.0, 0.86, 0.68, 1)
    world.node_tree.nodes["Background"].inputs[1].default_value = 0.55
    scene.world = world
    for energy, size, place in ((900, 3, (-4, -6, 7)), (350, 4, (6, -4, 3)), (500, 2, (2, 6, 6))):
        lamp = bpy.data.objects.new("lamp", bpy.data.lights.new("lamp", "AREA"))
        lamp.data.energy, lamp.data.size, lamp.location = energy, size, place
        lamp.rotation_euler = (Vector((0, 0, 1)) - lamp.location).to_track_quat("-Z", "Y").to_euler()
        scene.collection.objects.link(lamp)
    camera = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    camera.data.type = "ORTHO"
    scene.collection.objects.link(camera)
    scene.camera = camera
    scene.render.film_transparent = True
    scene.view_settings.view_transform = "Standard"


def place(part, x=0.0, y=0.0, z=0.0, scale=(1, 1, 1)):
    """Setzt ein fertiges Teil an eine Stelle in Unity-Koordinaten."""
    part.location, part.scale = Vector((-x, -z, y)), (scale[0], scale[2], scale[1])
    return part


body, ring, lid, key, neck = scooter_body(), scooter_ring(), scooter_lid(), scooter_key(), spring()
bull, penguin = head_bull(), head_penguin()
export("Car", [body, ring, lid, key, neck, bull, penguin])
export("CarHull", [scooter_hull()])
export("Arena", [stacker(), toy_block(), rug(), book(), pencil(), marble(), sofa()])
export("Effects", [burst(), star_bit(), screw()])

set_up_studio()
second_lid = lid.copy()
bpy.context.scene.collection.objects.link(second_lid)
for part, x in ((lid, 0.475), (second_lid, -0.475)):
    place(part, x, 0.79, 1.05).rotation_euler = (math.radians(-25), math.radians(-14 if x > 0 else 14), 0)
place(key, 0, 0.95, -1.2)
place(neck, 0, 1.3, -0.24, (1, 0.34, 1))
for head in (bull, penguin):
    place(head, 0, 1.6, -0.22)
render(os.path.join(ICON, "Icon.png"), [body, ring, lid, second_lid, key, neck, bull], (0, 0, 1.25), (-4, -7, 3.4), 3.7, 512)
render(os.path.join(ICON, "Boller.png"), [bull, neck], (0, 0.22, 2.05), (-2.2, -6, 0.9), 1.55, 256)
render(os.path.join(ICON, "Frieda.png"), [penguin, neck], (0, 0.22, 2.16), (2.2, -6, 0.9), 1.65, 256)
