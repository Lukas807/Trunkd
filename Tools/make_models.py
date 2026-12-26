"""Baut Scooter, Spielzimmer und Treffer-Teile. Aufruf im Projektordner:
blender -b --factory-startup -P Tools/make_models.py

Maße und Materialnamen: siehe shapes.py. Die Figuren baut make_drivers.py, die anderen Spielfelder make_maps.py.
"""
import math
import os
import random
import sys
import bmesh
import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.join(os.getcwd(), "Tools"))
from shapes import Part, around, coil, egg, export, paint, pipe, soft, spun, star, torus

ARENA_RADIUS = 16.0
random.seed(5)

bpy.ops.wm.read_factory_settings(use_empty=True)


# ---------- Aufzieh-Scooter. Höhen zählen ab der Straße, vorn ist +z. ----------

RING = (0.95, 1.35)      # halbe Breite und halbe Länge der Mitte des Luftrings
TUBE = 0.30              # Dicke des Luftrings
LAMP = (0.5, 0.86, 1.0)  # Mitte des rechten Scheinwerfers


def oval(w, l, y, count=48, front=0.0):
    """Eiförmiger Umriss, front macht die Nase schmaler."""
    points = []
    for i in range(count):
        a = 2 * math.pi * i / count
        x, z = math.sin(a) * w, math.cos(a) * l
        points.append((x * (1 - front * max(0.0, z / l) ** 2), y, z))
    return points


def scooter_body():
    """Aufgeblasener Oldtimer: weiche Haube mit Kotflügeln, Lederwulst, Zielscheiben an den Seiten."""
    p = Part("Scooter_Body")
    lean = lambda degrees: Matrix.Rotation(math.radians(degrees), 3, "X")
    eggs = [((0, 0.72, -0.12), (0.84, 0.40, 1.02)), ((0, 0.72, 0.55), (0.5, 0.30, 0.66)), ((0, 0.86, -0.72), (0.5, 0.32, 0.5))]
    for s in (-1, 1):
        eggs += [((s * 0.5, 0.74, 0.62), (0.29, 0.27, 0.50)), ((s * 0.52, 0.80, -0.68), (0.32, 0.33, 0.52))]
    stripe = lambda face: "Stripe" if 0.075 < abs(face.calc_center_median().x) < 0.2 and abs(face.calc_center_median().z + 0.1) > 0.45 and face.normal.y > 0.15 else "PlayerOne"
    soft(p, eggs, stripe, voxel=0.04, smooth=5, cuts=[((s * x, 0, 0), (1, 0, 0)) for s in (-1, 1) for x in (0.075, 0.2)])
    # Cremefarbenes Band mit Chromleiste
    p.loft([oval(w, l, y, 56, 0.08) for w, l, y in ((0.80, 1.16, 0.40), (0.90, 1.26, 0.46), (0.91, 1.27, 0.60), (0.80, 1.14, 0.70))], "Cream")
    trim = oval(0.915, 1.275, 0.625, 72, 0.08)
    p.loft([[tuple(Vector(q) + Vector((q[0], 0, q[2])).normalized() * 0.026 * math.cos(b) + Vector((0, 0.026 * math.sin(b), 0))) for b in (2 * math.pi * k / 8 for k in range(8))] for q in trim], "Chrome", caps=False)

    # Lederwulst um den Sitz, Kissen für Kissen
    p.loft([[(x, y, z - 0.14) for x, y, z in ring] for ring in spun(((0.5, 0.95), (0.5, 1.13)), 40)], "Dark")
    loops, count = [], 120
    for i in range(count):
        a = 2 * math.pi * i / count
        puff = 0.088 * (0.80 + 0.26 * abs(math.sin(a * 9)) ** 0.5)
        out = Vector((math.sin(a), 0, math.cos(a)))
        middle = Vector((out.x * 0.53, 1.10 - 0.05 * out.z, out.z * 0.53 - 0.14))
        loops.append([tuple(middle + (out * math.cos(b) + Vector((0, 1, 0)) * math.sin(b)) * puff) for b in (2 * math.pi * k / 10 for k in range(10))])
    p.loft(loops, "Leather", caps=False)
    for i in range(4):
        x = (i - 1.5) * 0.17
        pipe(p, ((x, 1.0, -0.62), (x, 1.35, -0.70), (x * 0.96, 1.62 - 0.05 * abs(i - 1.5), -0.80)), 0.088, "Leather", 14, 4)
        egg(p, (x * 0.96, 1.62 - 0.05 * abs(i - 1.5), -0.80), (0.088, 0.088, 0.088), "Leather", rings=10, sides=14)

    # Lampen, ihre Lider sind eigene Teile
    upright = Matrix.Rotation(math.radians(90), 3, "X")
    for s in (-1, 1):
        egg(p, (s * LAMP[0], LAMP[1], LAMP[2]), (0.19, 0.19, 0.19), "PlayerOne", rings=12, sides=24)
        egg(p, (s * LAMP[0], LAMP[1], LAMP[2] + 0.05), (0.185, 0.185, 0.17), "Light", rings=14, sides=24)
        torus(p, (s * LAMP[0], LAMP[1], LAMP[2] + 0.07), 0.19, 0.024, "Chrome", upright, sides=32, around_wire=8)
    # Kühlergrill
    egg(p, (0, 0.72, 1.17), (0.27, 0.125, 0.06), "Dark", rings=10, sides=28)
    torus(p, (0, 0.72, 1.19), 1.0, 0.03, "Chrome", upright, (0.27, 0.125), 40, 8)
    for i in range(9):
        x = (i - 4) * 0.055
        p.tube((x, 0.72, 1.215), 0.013, 0.22 * math.sqrt(1 - (x / 0.28) ** 2), "Chrome", "y", 8)

    # Zielscheiben: hier zählt der Treffer
    for s in (-1, 1):
        face = Matrix.Rotation(s * math.radians(-68), 3, "Z") @ Matrix.Rotation(0, 3, "Y")
        middle = Vector((s * 0.86, 0.93, -0.16))
        for radius, height, color in ((0.29, 0.05, "Cream"), (0.225, 0.062, "Target"), (0.155, 0.07, "Cream"), (0.085, 0.078, "Target")):
            p.loft([[tuple(middle + face @ Vector(q)) for q in ring] for ring in spun(((radius, 0.0), (radius, height - 0.004), (radius - 0.008, height)), 36)], color)
        torus(p, middle, 0.305, 0.04, "Chrome", face, sides=40, around_wire=10)
        # Auspuff
        pipe(p, ((s * 0.36, 0.66, -1.05), (s * 0.38, 0.68, -1.32), (s * 0.40, 0.86, -1.52)), (0.075, 0.08, 0.095), "Chrome", 18, 7)
        end = Vector((0, 0.18, -0.2)).normalized()
        turn = Vector((0, 1, 0)).rotation_difference(end).to_matrix()
        p.loft([[tuple(Vector((s * 0.40, 0.86, -1.52)) + turn @ Vector(q)) for q in ring] for ring in spun(((0.08, 0.0), (0.075, 0.012)), 18)], "Dark")
    # Lager für den Aufziehschlüssel
    p.tube((0, 0.98, -1.15), 0.10, 0.2, "Chrome", "z", 18, 0.03, steps=2)

    # Lenkrad
    wheel = Matrix.Rotation(math.radians(58), 3, "X")
    torus(p, (0, 1.33, 0.27), 0.215, 0.036, "Leather", wheel, sides=36, around_wire=10)
    for turn in (90, 210, 330):
        spoke = Vector((math.sin(math.radians(turn)), 0, math.cos(math.radians(turn)))) * 0.2
        pipe(p, ((0, 1.33, 0.27), Vector((0, 1.33, 0.27)) + wheel @ spoke), 0.016, "Chrome", 8, 2)
    egg(p, (0, 1.33, 0.27), (0.05, 0.05, 0.05), "Chrome", rings=8, sides=14)
    pipe(p, ((0, 1.33, 0.27), (0, 1.05, 0.42)), 0.028, "Dark", 10, 2)
    return p.finish()


def scooter_ring():
    """Aufblasbarer Ring: vorn und hinten schwarz, an den Seiten gestreift. Zwölf pralle Kissen und eine Naht."""
    p = Part("Scooter_Ring")
    count, cushions = 240, 12
    loops, colors = [], []
    for i in range(count):
        a = 2 * math.pi * i / count
        seam = abs((i / count * cushions + 0.5) % 1 - 0.5) * 2        # 0 an der Naht, 1 in der Kissenmitte
        puff = 1.02 - 0.13 * math.exp(-(seam / 0.09) ** 2) - 0.05 * (1 - seam) ** 2
        out = Vector((math.sin(a) / RING[0], 0, math.cos(a) / RING[1])).normalized()
        middle = Vector((math.sin(a) * RING[0], 0.36, math.cos(a) * RING[1]))
        loops.append([tuple(middle + (out * math.cos(b) * TUBE + Vector((0, 1, 0)) * math.sin(b) * 0.31) * puff) for b in (2 * math.pi * k / 18 for k in range(18))])
        side = (i + 0.5) / count * 360 % 180
        colors.append("Rubber" if not 36 <= side < 144 else "PlayerOne" if int((side - 36) / 6) % 2 == 0 else "Cream")
    p.loft(loops, colors, caps=False)
    cord = [(Vector((math.sin(a) * RING[0], 0.35, math.cos(a) * RING[1])) + Vector((math.sin(a) / RING[0], 0, math.cos(a) / RING[1])).normalized() * (TUBE + 0.004)) for a in (2 * math.pi * i / 96 for i in range(96))]
    p.loft([[tuple(q + Vector((q.x, 0, q.z)).normalized() * 0.018 * math.cos(b) + Vector((0, 0.018 * math.sin(b), 0))) for b in (2 * math.pi * k / 8 for k in range(8))] for q in cord], "Rubber", caps=False)
    p.loft([oval(0.88, 1.28, 0.14, 32), oval(0.9, 1.3, 0.42, 32)], "Dark")
    return p.finish()


def donut_ring():
    """Luftring der Ente: Donut mit Schokoguss und Streuseln. Gleich groß wie scooter_ring(), damit die Stoßform passt."""
    p = Part("Donut_Ring")
    count = 160

    def at(a, b, thick):
        out = Vector((math.sin(a) / RING[0], 0, math.cos(a) / RING[1])).normalized()
        middle = Vector((math.sin(a) * RING[0], 0.36, math.cos(a) * RING[1]))
        return tuple(middle + (out * math.cos(b) + Vector((0, 1, 0)) * math.sin(b)) * thick)

    angles = [2 * math.pi * i / count for i in range(count)]
    p.loft([[at(a, 2 * math.pi * k / 20, 0.295) for k in range(20)] for a in angles], "Dough", caps=False)
    # Der Guss läuft außen unterschiedlich weit herunter.
    drip = lambda a: -0.10 + 0.30 * math.sin(a * 9) * math.sin(a * 4 + 1) - 0.10 * math.sin(a * 17)
    icing = []
    for a in angles:
        low, high = drip(a), math.pi + 0.2
        arc = [low + (high - low) * k / 12 for k in range(13)]
        icing.append([at(a, b, 0.30 if k in (0, 12) else 0.33) for k, b in enumerate(arc)] + [at(a, b, 0.27) for b in reversed(arc)])
    p.loft(icing, "Icing", caps=False)
    rng = random.Random(8)
    for i in range(170):
        a, b = rng.uniform(0, 2 * math.pi), rng.uniform(0.35, 2.3)
        away = (Vector(at(a, b, 1)) - Vector(at(a, b, 0))).normalized()
        turn = Vector((0, 1, 0)).rotation_difference(away).to_matrix() @ Matrix.Rotation(rng.uniform(0, math.pi), 3, "Y")
        egg(p, at(a, b, 0.335), (0.045, 0.016, 0.017), ("ToyRed", "ToyBlue", "ToyYellow", "ToyGreen", "Cream", "SoapPink")[i % 6], turn, 5, 6)
    p.loft([oval(0.88, 1.28, 0.14, 32), oval(0.9, 1.3, 0.42, 32)], "Dark")
    return p.finish()


def scooter_lid():
    """Augenlid für einen Scheinwerfer, Drehpunkt in der Lampenmitte. Zeigt nach vorn oben."""
    p = Part("Scooter_Lid")
    shape = bmesh.new()
    bmesh.ops.create_uvsphere(shape, u_segments=32, v_segments=20, radius=0.25)
    bmesh.ops.bisect_plane(shape, geom=shape.verts[:] + shape.edges[:] + shape.faces[:], plane_co=(0, 0.02, 0), plane_no=(0, -1, 0), clear_outer=True)
    rim = [e for e in shape.edges if e.is_boundary]
    bmesh.ops.contextual_create(shape, geom=rim)
    p.add(shape, "PlayerOne", bevel=0.012, steps=2)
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


def scooter_hull():
    """Unsichtbare Stoßform des Luftrings, 2,5 x 3,3 m. Bestimmt Fahrgefühl und Treffer, nicht verändern."""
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
    """Runder Flauschteppich. Unity lässt den Flor 10 cm nach oben wachsen, die Farben stecken in den Punkten."""
    p = Part("Rug")
    teal, orange, cream = paint(0x1A7E80), paint(0xF4663C), paint(0xF4DAC4)
    for inner, outer, color in ((0, 4.1, teal), (4.1, 4.9, cream), (4.9, 11.7, orange), (11.7, 12.6, cream), (12.6, 18.2, teal), (18.2, 19.4, cream)):
        radii = [inner + (outer - inner) * i / 3 for i in range(4)] if inner else [0.02, outer / 2, outer]
        shape = bmesh.new()
        rows = [[shape.verts.new(around(r, 2 * math.pi * k / 120)) for k in range(120)] for r in radii]
        for one, two in zip(rows, rows[1:]):
            for k in range(120):
                shape.faces.new((one[k], one[(k + 1) % 120], two[(k + 1) % 120], two[k]))
        bmesh.ops.recalc_face_normals(shape, faces=shape.faces)
        shape.normal_update()
        if next(iter(shape.faces)).normal.y < 0:
            bmesh.ops.reverse_faces(shape, faces=shape.faces)
        p.add(shape, "Rug", tint=lambda q, color=color: color)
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


def cotton():
    """Wattebausch, wie er unter jedem Sofa liegt."""
    p = Part("Cotton")
    soft(p, [((0, 0.62, 0), (0.95, 0.72, 0.8)), ((0.95, 0.45, 0.2), (0.62, 0.5, 0.6)), ((-0.85, 0.42, 0.35), (0.6, 0.46, 0.55)), ((0.2, 0.36, 0.85), (0.6, 0.4, 0.5)),
             ((-1.65, 0.27, 0.6), (0.38, 0.3, 0.36)), ((0.3, 1.05, -0.1), (0.5, 0.42, 0.46))], "Cotton", voxel=0.08, smooth=4)
    return p.finish()


def carton():
    """Pappkarton mit heruntergeklappter Lasche und rotem Klebeband."""
    p = Part("Carton")
    p.box((0, 1.7, 0), (6.4, 3.4, 4.8), "Card", 0.07, 2)
    p.box((0, 3.42, 0), (6.42, 0.03, 0.42), "Tape", 0.0)
    for s in (-1, 1):
        p.box((s * 3.215, 2.9, 0), (0.03, 1.05, 0.42), "Tape", 0.0)
    flap = Matrix.Rotation(math.radians(32), 3, "Z")
    middle = Vector((-5.75, 1.72, 0))
    p.box(middle, (6.0, 0.12, 4.6), "Card", 0.04, 1, None, flap)
    p.box(middle + flap @ Vector((0, 0.075, 0)), (6.0, 0.02, 0.42), "Tape", 0.0, 1, None, flap)
    return p.finish()


def backdrop():
    """Nahtlose Hohlkehle für die Menübühne: Boden läuft weich in die Wand."""
    p = Part("Backdrop")
    line = [(-40, 0), (0, 0), (9, 0)] + [(9 + 9 * math.sin(a), 9 - 9 * math.cos(a)) for a in (math.radians(9 * i) for i in range(1, 11))] + [(18, 40)]
    shape = bmesh.new()
    rows = [[shape.verts.new((x, y, z)) for x in (-60, 60)] for z, y in line]
    for a, b in zip(rows, rows[1:]):
        shape.faces.new((a[0], b[0], b[1], a[1]))
    p.add(shape, "Studio")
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

export("Car", [scooter_body(), scooter_ring(), donut_ring(), scooter_lid(), scooter_key(), spring()])
export("CarHull", [scooter_hull()])
export("Arena", [stacker(), toy_block(), rug(), book(), pencil(), marble(), sofa(), cotton(), carton(), backdrop()])
export("Effects", [burst(), star_bit(), screw()])
