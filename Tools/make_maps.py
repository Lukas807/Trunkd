"""Baut die Modelle für Küchentisch, Badewanne, Sandkasten und Nachtschicht. Aufruf im Projektordner:
blender -b --factory-startup -P Tools/make_maps.py

Die Umrisse müssen zu den Maßen in Tools/BuildScene.cs passen.
"""
import math
import os
import random
import sys
import bmesh
import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.join(os.getcwd(), "Tools"))
from shapes import Part, around, egg, export, rounded, soft, spun, star, torus

bpy.ops.wm.read_factory_settings(use_empty=True)
RAD = math.radians


def turned(axis, degrees):
    return Matrix.Rotation(RAD(degrees), 3, axis)


def slab(p, a, b, corner, layers, material, steps=10):
    """Körper über demselben Umriss. layers sind (Zugabe nach außen, Höhe)."""
    p.loft([rounded(a + grow, b + grow, max(0.05, corner + grow), y, steps) for grow, y in layers], material)


def blob(p, radius, bottom, top, material, seed, wild=0.22, count=40):
    """Zerlaufener Fladen mit runder Kante."""
    rng = random.Random(seed)
    waves = [(k, rng.uniform(0.3, 1) * wild / k ** 0.5, rng.uniform(0, 6.3)) for k in (2, 3, 5)]
    r = lambda a: radius * (1 + sum(s * math.sin(k * a + o) for k, s, o in waves))
    ring = lambda grow, y: [around(max(0.05, r(2 * math.pi * i / count) + grow), 2 * math.pi * i / count, y) for i in range(count)]
    h = top - bottom
    p.loft([ring(0, bottom), ring(0.02, bottom + h * 0.45), ring(-h * 0.35, top - h * 0.12), ring(-h * 0.9, top)], material)


def moved(points, x, z):
    return [(px + x, y, pz + z) for px, y, pz in points]


# ---------- Küchentisch: 42 x 30 m, Oberkante bei 0 ----------

def table():
    p = Part("Table")
    slab(p, 21, 15, 7, ((-0.7, -1.9), (-0.1, -1.7), (0, -1.1), (0, -0.4), (-0.12, -0.12), (-0.4, 0.0), (-0.86, 0.0), (-0.9, -0.1)), "TableWood")
    # Frotteedecke, ihre Schlingen wachsen in Unity bis auf Tischhöhe.
    p.loft([rounded(20.1, 14.1, 6.1, y, 12) for y in (-0.12, -0.06)], "Cloth")
    p.tube((0, -9, 0), 3.0, 14.5, "TableWood", sides=28, top=2.2)
    p.loft(spun(((8, -16), (7.6, -15.2), (3.6, -14.4), (2.8, -13.5)), 36), "TableWood")
    return p.finish()


def pancakes():
    p = Part("Pancakes")
    p.loft(spun(((2.6, 0.0), (3.0, 0.12), (4.35, 0.5), (4.42, 0.62), (4.2, 0.6), (3.1, 0.28), (0.1, 0.24)), 56), "Plate")
    rng = random.Random(4)
    for i in range(4):
        y, x, z = 0.3 + 0.46 * i, rng.uniform(-0.14, 0.14), rng.uniform(-0.14, 0.14)
        r = 2.75 - 0.07 * i
        p.loft([moved(ring, x, z) for ring in spun(((r - 0.3, y), (r - 0.05, y + 0.08), (r, y + 0.23), (r - 0.05, y + 0.38), (r - 0.3, y + 0.46)), 44)],
               ["PancakeEdge", "PancakeEdge", "PancakeEdge", "PancakeEdge"])
        p.loft([moved(ring, x, z) for ring in spun(((r - 0.32, y + 0.45), (r - 0.36, y + 0.475)), 44)], "Pancake")
    blob(p, 1.95, 2.14, 2.34, "Syrup", 3, 0.3)
    for angle, length in ((0.9, 1.5), (2.4, 1.1), (4.0, 1.7), (5.3, 1.0)):
        x, _, z = around(2.6, angle)
        egg(p, (x, 2.12 - length / 2, z), (0.36, length / 2 + 0.15, 0.2), "Syrup", turned("Y", math.degrees(angle)))
    p.box((0.1, 2.55, 0), (1.25, 0.5, 1.15), "Butter", 0.12, 3, None, turned("Y", 24))
    return p.finish()


def toaster():
    p = Part("Toaster")
    p.box((0, 0.25, 0), (8.6, 0.5, 4.6), "Dark", 0.18, 3)
    p.box((0, 2.75, 0), (8.0, 4.7, 4.0), "ToasterRed", 1.0, 6)
    for z in (-0.85, 0.85):
        p.box((-0.2, 5.08, z), (5.4, 0.1, 0.8), "Dark", 0.03)
    p.box((4.06, 3.2, 0), (0.12, 2.6, 0.35), "Dark", 0.03)
    p.box((4.4, 3.9, 0), (0.7, 0.35, 1.1), "Chrome", 0.12, 3)
    p.tube((4.25, 1.5, 0), 0.5, 0.5, "Chrome", "x", 24, 0.08, steps=2)
    return p.finish()


def toast():
    """Scheibe, steht aufrecht, Unterkante bei 0."""
    p = Part("Toast")
    outline = [(-1.55, 0), (-1.55, 1.9)] + [(-1.0 + math.cos(a) * 0.72, 2.15 + math.sin(a) * 0.62) for a in [math.pi * (1.05 - i / 9) for i in range(9)]]
    outline += [(1.0 + math.cos(a) * 0.72, 2.15 + math.sin(a) * 0.62) for a in [math.pi * (0.85 - i / 9) for i in range(9)]] + [(1.55, 1.9), (1.55, 0)]
    grow = lambda k, z: [(x * k, 1.3 + (y - 1.3) * k, z) for x, y in outline]
    p.loft([grow(0.95, -0.27), grow(1, -0.2), grow(1, 0.2), grow(0.95, 0.27)], "Crust")
    p.loft([grow(0.86, -0.285), grow(0.86, 0.285)], "Bread")
    return p.finish()


def mug():
    p = Part("Mug")
    p.loft(spun(((1.75, 0), (2.0, 0.12), (2.15, 0.6), (2.2, 3.9), (2.1, 4.05), (1.95, 4.0), (1.92, 3.2)), 44), "MugYellow")
    p.loft(spun(((1.93, 3.2), (0.1, 3.22)), 44), "Coffee")
    torus(p, (2.5, 2.1, 0), 1.05, 0.26, "MugYellow", turned("X", 90), sides=32, around_wire=12)
    return p.finish()


def shaker():
    p = Part("Shaker")
    p.loft(spun(((1.15, 0), (1.25, 0.12), (1.2, 0.5), (0.88, 2.75)), 32), "Salt")
    p.loft(spun(((0.95, 2.7), (0.98, 3.0), (0.8, 3.45), (0.4, 3.65), (0.05, 3.68)), 32), "Chrome")
    for i in range(5):
        x, _, z = around(0.42 if i else 0, i * 1.57)
        p.tube((x, 3.62 if i else 3.68, z), 0.08, 0.06, "Dark", sides=10)
    return p.finish()


def cookie():
    p = Part("Cookie")
    blob(p, 1.6, 0, 0.62, "Cookie", 8, 0.05)
    rng = random.Random(2)
    for i in range(9):
        x, _, z = around(rng.uniform(0.2, 1.05), i * 2.4)
        egg(p, (x, 0.62, z), (0.2, 0.14, 0.18), "Choco", rings=8, sides=12)
    return p.finish()


def fork():
    p = Part("Fork")
    p.box((0, 0.08, -2.6), (0.55, 0.14, 6.4), "Chrome", 0.06, 2, lambda x, y, z: (x * (1 + 0.35 * max(0, -z / 3.2) ** 2), y, z))
    p.box((0, 0.08, 1.4), (1.7, 0.14, 2.0), "Chrome", 0.06, 2, lambda x, y, z: (x * (0.35 if z < -0.9 else 1), y, z))
    for i in range(4):
        p.box(((i - 1.5) * 0.46, 0.09, 3.2), (0.24, 0.13, 2.4), "Chrome", 0.05, 2)
    return p.finish()


def sugar():
    p = Part("Sugar")
    p.box((0, 0.75, 0), (1.5, 1.5, 1.5), "Sugar", 0.14, 3)
    return p.finish()


# ---------- Badewanne: Boden 42 x 28 m, ganz rund an den Enden ----------

def tub():
    p = Part("Tub")
    wall = ((-2.2, 0.0), (-0.4, 0.05), (0.2, 0.35), (0.7, 1.1), (1.5, 2.8), (2.3, 4.2), (2.9, 4.75), (3.8, 4.9), (4.5, 4.6), (4.6, 4.1), (3.6, 2.5), (2.2, -2.0), (0.5, -7.0))
    p.loft([rounded(21 + grow, 14 + grow, 13.9 + grow, y, 14) for grow, y in wall], "Enamel")
    p.loft([rounded(19.0, 12.0, 11.9, y, 14) for y in (0.0, 0.03)], "TubWater")
    return p.finish()


def drain():
    p = Part("Drain")
    p.loft(spun(((2.15, 0.02), (2.15, 0.1), (1.95, 0.15), (1.6, 0.11), (1.55, 0.03)), 44), "Chrome")
    p.loft(spun(((1.62, 0.03), (1.62, 0.07)), 40), "Dark")
    for i in range(6):
        x, _, z = around(0.95, i * math.pi / 3)
        p.tube((x, 0.075, z), 0.3, 0.02, "Hole", sides=18)
    return p.finish()


def swirl():
    """Weiße Strudelbögen, drehen sich im Spiel um den Abfluss."""
    p = Part("Swirl")
    shape = []
    for start, r0, r1, length in ((0, 2.7, 4.4, 4.6), (2.1, 3.2, 5.6, 4.0), (4.2, 3.8, 6.6, 3.6)):
        steps = 40
        for i in range(steps):
            quad = []
            for k, side in ((i, 1), (i + 1, 1), (i + 1, -1), (i, -1)):
                t = k / steps
                quad.append(around(r0 + (r1 - r0) * t + side * 0.11 * math.sin(math.pi * t) ** 0.5, start + length * t)[::2])
            shape.append(quad)
    p.flat(shape, 0.055, "Foam")
    return p.finish()


def soap():
    p = Part("Soap")
    egg(p, (0, 0.95, 0), (2.7, 0.98, 1.6), "SoapPink", rings=20, sides=36)
    torus(p, (0, 1.78, 0), 1.0, 0.09, "SoapPink", stretch=(1.35, 0.72), sides=36)
    return p.finish()


def sponge():
    p = Part("Sponge")
    p.box((0, 1.15, 0), (6.0, 2.3, 3.8), "Sponge", 0.25, 3)
    p.box((0, 2.75, 0), (6.1, 0.95, 3.9), "Scrub", 0.2, 3)
    return p.finish()


def foam(name, seed, count, spread, big):
    p = Part(name)
    rng = random.Random(seed)
    eggs = []
    for i in range(count):
        x, _, z = around(spread * (i / count) ** 0.6, i * 2.4)
        r = big * rng.uniform(0.6, 1.0) * (1 - 0.35 * i / count)
        eggs.append(((x * 1.25, r * 0.72, z), (r, r, r)))
    soft(p, eggs, "Foam", voxel=0.12, smooth=3)
    return p.finish()


def faucet():
    """Hahn mit rotem und blauem Griff, steht hinten auf dem Wannenrand."""
    p = Part("Faucet")
    p.tube((0, 2.5, 0), 1.0, 5, "Chrome", sides=32, bevel=0.1, steps=2)
    loops = []
    for i in range(13):
        a = math.pi / 2 * i / 12
        middle = Vector((0, 5 + math.sin(a) * 2.2, -(1 - math.cos(a)) * 2.2))
        out = Vector((0, math.cos(a), -math.sin(a)))
        across, up = Vector((1, 0, 0)), out.cross(Vector((1, 0, 0)))
        loops.append([tuple(middle + (across * math.cos(b) + up * math.sin(b)) * 1.0) for b in (2 * math.pi * k / 24 for k in range(24))])
    p.loft(loops, "Chrome")
    p.tube((0, 7.2, -3.4), 1.0, 2.6, "Chrome", "z", 28, 0.08, steps=2)
    for s, color in ((-1, "ToyRed"), (1, "ToyBlue")):
        p.loft([moved(ring, s * 6, 0) for ring in spun(((1.1, 0), (1.1, 0.5), (0.7, 0.9), (0.7, 2.4), (0.9, 2.6)), 28)], "Chrome")
        for turn in (0, 90):
            p.box((s * 6, 3.0, 0), (3.8, 0.8, 1.0), "Chrome", 0.25, 3, None, turned("Y", turn + 20))
        p.tube((s * 6, 3.5, 0), 0.75, 0.3, color, sides=28, bevel=0.08, steps=2)
    return p.finish()


# ---------- Sandkasten: 42 x 29 m ----------

def frame():
    p = Part("Frame")
    a, b, w, h = 21, 14.5, 1.9, 1.7
    for s in (-1, 1):
        p.box((0, h / 2 - 0.2, s * (b + w / 2)), (2 * a + 2 * w, h + 0.4, w), "SandWood", 0.16, 3)
        p.box((s * (a + w / 2), h / 2 - 0.22, 0), (w, h + 0.36, 2 * b + 0.2), "SandWood", 0.16, 3)
        for t in (-1, 1):
            p.loft([moved(ring, s * (a + 0.9), t * (b + 0.9)) for ring in spun(((1.0, 0), (1.0, h), (2.0, h + 0.1), (2.15, h + 0.3), (2.05, h + 0.55), (0.1, h + 0.62)), 36)], "Coral")
    return p.finish()


def tower(p, x, z, radius, height, teeth, material="SandCake"):
    p.loft([moved(ring, x, z) for ring in spun(((radius * 1.16, 0), (radius * 1.08, height * 0.3), (radius, height), (radius * 1.12, height + 0.1), (radius * 1.12, height + 0.4), (0.05, height + 0.4)), 30)], material)
    for i in range(teeth):
        a = 2 * math.pi * i / teeth
        cx, _, cz = around(radius * 0.93, a)
        p.box((x + cx, height + 0.65, z + cz), (radius * 0.42, 0.6, radius * 0.34), material, 0.06, 1, None, turned("Y", math.degrees(a)))


def castle():
    p = Part("Castle")
    for x in (-2.7, 2.7):
        for z in (-2.7, 2.7):
            tower(p, x, z, 1.15, 2.5, 7)
        p.box((x, 1.0, 0), (0.9, 2.0, 4.6), "SandCake", 0.1, 2)
        p.box((0, 1.0, x), (4.6, 2.0, 0.9), "SandCake", 0.1, 2)
    tower(p, 0, 0, 1.75, 4.0, 9)
    p.tube((0, 6.2, 0), 0.08, 3.6, "Cream", sides=10)
    p.box((0.95, 7.4, 0), (1.8, 1.1, 0.06), "ToyRed", 0.01, 1, lambda x, y, z: (x, y, z + 0.1 * math.sin(x * 4)))
    return p.finish()


def bucket():
    """Liegt auf der Seite, Öffnung nach -z."""
    p = Part("Bucket")
    rings = spun(((1.65, 0), (1.75, 0.1), (2.3, 4.1), (2.5, 4.2), (2.5, 4.45), (2.25, 4.45), (1.6, 0.35), (0.05, 0.3)), 40)
    tilt = Matrix.Rotation(RAD(-97), 3, "X")
    p.loft([[tuple(tilt @ Vector(v) + Vector((0, 2.35, 2.2))) for v in ring] for ring in rings], "BucketBlue")
    return p.finish()


def shovel():
    p = Part("Shovel")
    egg(p, (3.2, 0.3, 0), (2.0, 0.32, 1.35), "ToyYellow", rings=12, sides=28)
    p.box((-0.9, 0.42, 0), (5.0, 0.34, 0.55), "ToyYellow", 0.14, 3)
    p.box((-3.4, 0.42, 0), (0.7, 0.4, 1.9), "ToyYellow", 0.18, 3)
    return p.finish()


def mold():
    p = Part("Mold")
    shape = star(1.75, 0.55)
    p.loft([[(x * k, y, z * k) for x, z in shape] for k, y in ((1, 0), (1, 0.85), (0.93, 0.98), (0.75, 0.98))], "ToyGreen")
    return p.finish()


def mound(name="Mound", radius=4.4, height=0.95, material="Sand"):
    """Flacher Hügel zum Drüberspringen, zugleich Kollisionsform."""
    p = Part(name)
    rings = 12
    p.loft(spun([(radius * (1 - i / rings) + 0.02, height * 0.5 * (1 - math.cos(math.pi * i / rings)) - (0.02 if i == 0 else 0)) for i in range(rings + 1)], 40), material)
    return p.finish()


def ruts():
    """Zwei festgefahrene Spuren rund um die Burg. Maße wie SandField.lane."""
    p = Part("Ruts")
    count, quads = 120, []
    for side in (-0.85, 0.85):
        ring = lambda grow, i: ((13.2 + grow) * math.sin(2 * math.pi * i / count), (8.6 + grow) * math.cos(2 * math.pi * i / count))
        for i in range(count):
            quads.append([ring(side - 0.34, i), ring(side - 0.34, i + 1), ring(side + 0.34, i + 1), ring(side + 0.34, i)][::-1])
    p.flat(quads, 0.03, "SandDark")
    return p.finish()


def lawn():
    """Grashalme und Blumen rund um den Kasten."""
    p = Part("Lawn")
    rng = random.Random(6)
    shape = bmesh.new()
    placed = 0
    while placed < 260:
        x, z = rng.uniform(-44, 44), rng.uniform(-30, 40)
        if abs(x) < 24.5 and abs(z) < 18:
            continue
        placed += 1
        a, h, w = rng.uniform(0, 6.3), rng.uniform(0.9, 2.3), rng.uniform(0.12, 0.2)
        side, lean = Vector((math.cos(a), 0, math.sin(a))) * w, Vector((rng.uniform(-0.6, 0.6), 0, rng.uniform(-0.6, 0.6)))
        base = Vector((x, -0.25, z))
        v = [shape.verts.new(q) for q in (base - side, base + side, base + side * 0.7 + lean * 0.35 + Vector((0, h * 0.6, 0)), base - side * 0.7 + lean * 0.35 + Vector((0, h * 0.6, 0)), base + lean + Vector((0, h, 0)))]
        shape.faces.new((v[0], v[1], v[2], v[3]))
        shape.faces.new((v[3], v[2], v[4]))
    p.add(shape, "Blade")
    for x, z, color in ((-27, 9, "Petal"), (-15, 21, "PetalPink"), (12, 22, "Petal"), (27, 12, "Petal"), (28, -8, "PetalPink"), (-28, -9, "Petal"), (-4, 25, "Petal"), (22, 24, "PetalPink")):
        p.tube((x, 0.9, z), 0.09, 2.3, "Blade", sides=6)
        for i in range(8):
            dx, _, dz = around(0.62, i * math.pi / 4)
            egg(p, (x + dx, 2.1, z + dz), (0.24, 0.1, 0.46), color, turned("Y", i * 45), 8, 12)
        egg(p, (x, 2.16, z), (0.36, 0.2, 0.36), "ToyYellow", rings=8, sides=14)
    return p.finish()


def sand_cake():
    p = Part("Sand_Cake")
    tower(p, 0, 0, 0.72, 1.0, 5)
    return p.finish()


# ---------- Nachtschicht: Schneidematte 40 x 28 m auf dem Schreibtisch ----------

def mat():
    p = Part("Mat")
    slab(p, 21.6, 15.6, 5.6, ((0, -0.35), (0, -0.05), (-0.06, 0.0)), "CuttingMat")
    return p.finish()


def keyboard():
    p = Part("Keyboard")
    p.box((0, 0.6, 0), (30, 1.2, 9.4), "KeyboardBody", 0.3, 3, lambda x, y, z: (x, y + (0.09 * (z + 4.7) if y > 0 else 0), z))
    for row in range(4):
        for column in range(13):
            name = "ToyRed" if (row, column) in ((3, 1), (2, 6), (1, 10)) else "Keycap"
            p.box(((column - 6) * 2.2, 1.65 + 0.2 * row, (row - 1.5) * 2.15), (1.9, 0.9, 1.85), name, 0.22, 2)
    return p.finish()


def lamp():
    p = Part("Lamp")
    p.loft(spun(((3.2, 0), (3.3, 0.3), (3.1, 0.9), (2.2, 1.3), (0.1, 1.4)), 40), "ToyRed")
    p.tube((0, 1.6, 0), 0.4, 1.0, "Chrome", sides=16)
    shape = bmesh.new()
    bmesh.ops.create_cone(shape, cap_ends=True, segments=14, radius1=0.24, radius2=0.24, depth=16)
    p.add(shape, "Chrome", (-1.6, 9.4, 0), turned("X", 90) @ turned("Y", -12))
    return p.finish()


def notes():
    p = Part("Notes")
    p.box((0.15, 0.25, 0.1), (5.4, 0.5, 5.4), "NoteYellow", 0.03, 1, None, turned("Y", 5))
    p.box((0, 0.72, 0), (5.4, 0.42, 5.4), "NotePurple", 0.03, 1, lambda x, y, z: (x, y + 0.02 * max(0, x) ** 2, z))
    return p.finish()


RULER = 11.0


def ruler():
    """Rampe: Anfang bei z = 0 am Boden, steigt nach +z auf 1,9 m."""
    p = Part("Ruler")
    rise = math.asin(1.9 / RULER)
    turn = Matrix.Rotation(-rise, 3, "X")
    at = lambda x, y, z: tuple(turn @ Vector((x, y, z)))
    p.box(at(0, -0.06, RULER / 2), (4.4, 0.16, RULER), "RulerYellow", 0.03, 1, None, turn)
    for i in range(1, 22):
        length = 1.5 if i % 5 == 0 else 0.8
        p.box(at(2.2 - length / 2 - 0.06, 0.03, i * 0.5), (length, 0.02, 0.09), "Dark", 0, 1, None, turn)
    p.box((0, 0.8, RULER * math.cos(rise) - 1.5), (3.8, 1.55, 2.4), "EraserPink", 0.2, 3)
    return p.finish()


def ruler_ramp():
    """Unsichtbarer Keil unter dem Lineal, damit niemand darunter gerät."""
    p = Part("Ruler_Ramp")
    end = RULER * math.cos(math.asin(1.9 / RULER))
    p.loft([[(x, -0.3, 0), (x, 0.03, 0), (x, 1.93, end), (x, -0.3, end)] for x in (-2.2, 2.2)], "Dark")
    return p.finish()


def clip():
    p = Part("Clip")
    path, wire = [], 0.11
    for cx, cz, r, a0, a1 in ((0, 2.0, 0.85, -90, 90), (0.0, -2.0, 0.85, 90, 270), (-0.17, 1.4, 0.68, -90, 90), (-0.17, -1.1, 0.5, 90, 250)):
        for i in range(11):
            a = RAD(a0 + (a1 - a0) * i / 10)
            path.append(Vector((cx + math.sin(a) * r, 0.14, cz + math.cos(a) * r)))
    loops = []
    for i, point in enumerate(path):
        along = (path[min(i + 1, len(path) - 1)] - path[max(i - 1, 0)]).normalized()
        side = along.cross(Vector((0, 1, 0)))
        loops.append([tuple(point + (side * math.cos(b) + Vector((0, 1, 0)) * math.sin(b)) * wire) for b in (2 * math.pi * k / 8 for k in range(8))])
    p.loft(loops, "Chrome")
    return p.finish()


def eraser():
    """Radiergummi als Randstein, liegt entlang x."""
    p = Part("Eraser")
    p.box((0, 0.5, 0), (2.5, 1.0, 1.3), "EraserPink", 0.18, 3)
    p.box((-0.35, 0.5, 0), (1.3, 1.06, 1.36), "Cream", 0.06, 2)
    return p.finish()


# ---------- Schlüssel, Nitro, Stoßring ----------

def pickup_key():
    """Aufziehschlüssel zum Einsammeln, schwebt schräg um den Drehpunkt."""
    p = Part("Pickup_Key")
    p.tube((0, 0, 0.15), 0.13, 1.7, "Gold", "z", 16, 0.03, steps=2)
    p.box((0, -0.3, 0.75), (0.14, 0.5, 0.3), "Gold", 0.04, 2)
    p.box((0, -0.22, 0.35), (0.14, 0.34, 0.22), "Gold", 0.04, 2)
    for s in (-1, 1):
        torus(p, (0, s * 0.44, -0.95), 0.38, 0.13, "Gold", turned("Z", 90), sides=28, around_wire=12)
    egg(p, (0, 0, -0.75), (0.2, 0.2, 0.2), "Gold", rings=10, sides=16)
    return p.finish()


def halo():
    p = Part("Halo")
    torus(p, (0, 0.1, 0), 1.35, 0.09, "Glow", sides=48, around_wire=8)
    return p.finish()


def flame():
    """Nitroflamme, Wurzel im Drehpunkt, Spitze nach -z."""
    p = Part("Flame")
    for scale, color in ((1.0, "FlameOuter"), (0.62, "FlameInner")):
        rings = [(0.10, 0), (0.24, 0.22), (0.27, 0.5), (0.19, 0.95), (0.09, 1.4), (0.01, 1.75)]
        p.loft([[(math.sin(a) * r * scale, math.cos(a) * r * scale + (0.0 if scale == 1 else 0.13), -z * (scale + 0.08)) for a in (2 * math.pi * k / 14 for k in range(14))] for r, z in rings], color)
    return p.finish()


def shock():
    """Flacher Ring mit Radius 1, wächst bei jedem Stoß."""
    p = Part("Shock")
    count = 48
    p.flat([[around(r, 2 * math.pi * k / count)[::2] for r, k in ((0.82, i), (1, i), (1, i + 1), (0.82, i + 1))] for i in range(count)], 0, "Glow")
    return p.finish()


export("Kitchen", [table(), pancakes(), toaster(), toast(), mug(), shaker(), cookie(), fork(), sugar()])
export("Bath", [tub(), drain(), swirl(), soap(), sponge(), foam("Foam_Big", 3, 13, 1.9, 1.15), foam("Foam_Small", 5, 6, 0.75, 0.85), faucet()])
export("Sandbox", [frame(), castle(), bucket(), shovel(), mold(), mound(), ruts(), lawn(), sand_cake()])
export("Desk", [mat(), keyboard(), lamp(), notes(), ruler(), ruler_ramp(), clip(), eraser()])
export("Boost", [pickup_key(), halo(), flame(), shock()])
