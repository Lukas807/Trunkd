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
        for face in shape.faces:
            name = material(face) if callable(material) else material
            if name not in self.materials:
                self.materials.append(name)
            face.material_index = self.materials.index(name)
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

    def loft(self, loops, material, caps=True):
        """Spannt eine Haut über Ringe mit gleich vielen Punkten. material darf je Zwischenraum verschieden sein.
        Ohne caps schließt sich der letzte Ring an den ersten an, wie bei einem Reifen."""
        shape = bmesh.new()
        rows = [[shape.verts.new(p) for p in loop] for loop in loops]
        count, names = len(loops[0]), {}
        for i in range(len(rows) if not caps else len(rows) - 1):
            a, b = rows[i], rows[(i + 1) % len(rows)]
            for k in range(count):
                face = shape.faces.new((a[k], a[(k + 1) % count], b[(k + 1) % count], b[k]))
                names[face] = material[i] if isinstance(material, list) else material
        if caps:
            for row, name in ((rows[0], 0), (rows[-1], -1)):
                names[shape.faces.new(row)] = material[name] if isinstance(material, list) else material
        bmesh.ops.recalc_face_normals(shape, faces=shape.faces)
        self.add(shape, lambda face: names[face](face) if callable(names[face]) else names[face])

    def block(self, bottom, top, material):
        """Körper aus zwei Vierecken."""
        self.loft([bottom, top], material)

    def flat(self, polygons, height, material):
        """Flächen am Boden, Punkte als (x, z) im Uhrzeigersinn von oben gesehen."""
        shape = bmesh.new()
        for polygon in polygons:
            shape.faces.new([shape.verts.new((x, height, z)) for x, z in polygon])
        self.add(shape, material)

    def text(self, text, center, size, material, thickness=0.03, turn=None):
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
        self.add(shape, material, center, turn)

    def finish(self):
        # Unity (x, y, z) -> Blender (-x, -z, y). Auch das spiegelt.
        for v in self.bm.verts:
            v.co = Vector((-v.co.x, -v.co.z, v.co.y))
        bmesh.ops.reverse_faces(self.bm, faces=self.bm.faces)
        mesh = bpy.data.meshes.new(self.name)
        for name in self.materials:
            mesh.materials.append(bpy.data.materials.get(name) or bpy.data.materials.new(name))
        for face in self.bm.faces:
            face.smooth = True
        self.bm.to_mesh(mesh)
        self.bm.free()
        mesh.set_sharp_from_angle(angle=math.radians(34))
        part = bpy.data.objects.new(self.name, mesh)
        bpy.context.scene.collection.objects.link(part)
        return part


# ---------- Autoscooter. Höhen von Karosserie und Kofferraum zählen ab 0,3 m über der Straße. ----------

def resample(points, count):
    """Verteilt count Punkte gleichmäßig auf einem geschlossenen Linienzug (x, z)."""
    closed = points + points[:1]
    lengths = [math.dist(a, b) for a, b in zip(closed, closed[1:])]
    step, result, index, start = sum(lengths) / count, [], 0, 0.0
    for i in range(count):
        while start + lengths[index] < i * step:
            start += lengths[index]
            index += 1
        t = (i * step - start) / lengths[index]
        a, b = closed[index], closed[index + 1]
        result.append((a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t))
    return result


def outline(grow, tail, front=1.55, half=1.0, count=56):
    """Umriss von oben, beginnend hinten in der Mitte: hinten fast eckig, vorn rund."""
    w, corner = half + grow, 0.2
    curve = [(0.0, tail)]
    curve += [(w - corner + corner * math.sin(a), tail + corner - corner * math.cos(a)) for a in (i * math.pi / 12 for i in range(7))]
    for i in range(25):
        a = i / 24 * math.pi / 2
        curve.append((w * math.cos(a) ** 0.8, 0.4 + (front + grow - 0.4) * math.sin(a) ** 0.8))
    curve += [(-x, z) for x, z in reversed(curve[1:-1])]
    return resample(curve, count)


def cockpit(grow, count=56):
    curve = []
    for i in range(72):
        a = 2 * math.pi * i / 72
        x, z = math.sin(a), -math.cos(a)
        curve.append((math.copysign(abs(x) ** 0.7, x) * (0.56 + grow), math.copysign(abs(z) ** 0.7, z) * (0.48 + grow) - 0.08))
    return resample(curve, count)


def at_height(points, y, slope=0.0):
    return [(x, y - slope * max(0.0, min(1.0, (z - 0.4) / 1.15)) ** 2, z) for x, z in points]


def car_body():
    p = Part("Car_Body")
    p.loft([at_height(outline(-0.14, -1.7), -0.17), at_height(outline(-0.1, -1.72), 0.05)], "TrunkInside")

    # Gummiring rundum. An den Seiten hinten gelb wie der Kofferraum: dort zählt ein Treffer.
    rubber = lambda face: "Target" if face.calc_center_median().z < -0.62 and abs(face.calc_center_median().x) > 0.8 else "Tyre"
    p.loft([at_height(outline(g, -1.78 - g), y) for g, y in
            ((-0.1, 0.02), (0.0, 0.0), (0.05, 0.03), (0.075, 0.1), (0.075, 0.24), (0.05, 0.31), (0.0, 0.34), (-0.1, 0.32))], rubber, caps=False)

    # Lackierte Wanne mit offenem Cockpit
    p.loft([at_height(outline(-0.06, -0.7), 0.1), at_height(outline(-0.03, -0.7), 0.4), at_height(outline(-0.06, -0.7), 0.54, 0.06),
            at_height(outline(-0.12, -0.7), 0.63, 0.12), at_height(outline(-0.2, -0.7), 0.68, 0.17), at_height(outline(-0.3, -0.7), 0.7, 0.2),
            at_height(cockpit(0.07), 0.73), at_height(cockpit(0.02), 0.73), at_height(cockpit(0.0), 0.68), at_height(cockpit(-0.04), 0.12)],
           ["PlayerOne"] * 6 + ["Chrome"] * 2 + ["TrunkInside"])
    p.loft([at_height(outline(g, -0.7), y) for g, y in ((-0.08, 0.36), (0.0, 0.37), (0.02, 0.4), (0.0, 0.43), (-0.08, 0.44))], "Chrome")

    for s in (-1, 1):
        p.tube((s * 0.47, 0.5, 1.24), 0.2, 0.16, "Chrome", "z", 18, 0.03, steps=2)
        p.ball((s * 0.47, 0.5, 1.32), (0.155, 0.155, 0.09), "Light", 8, 16)
        # Heckflosse als Seitenschwung
        p.box((s * 0.8, 0.72, -0.35), (0.1, 0.16, 0.7), "PlayerOne", 0.04, 2, lambda x, y, z: (x, y - (0.1 if z > 0 and y > 0 else 0), z))
    p.box((0, 0.3, 1.56), (0.62, 0.09, 0.12), "Chrome", 0.03)

    # Sitz, Lenkrad, Scheibe
    p.box((0, 0.6, -0.5), (0.86, 0.7, 0.13), "Bumper", 0.05, 2)
    p.box((0, 0.3, -0.25), (0.8, 0.16, 0.5), "Bumper", 0.04)
    lean = Matrix.Rotation(math.radians(-38), 3, "X")
    p.box((0, 0.88, 0.43), (0.92, 0.3, 0.03), "Glass", 0.01, 1, lambda x, y, z: (x * (0.82 if y > 0 else 1), y, z), lean)
    p.tube((0, 0.8, 0.2), 0.03, 0.4, "Chrome", "z", 8)
    p.tube((0, 0.84, 0.08), 0.19, 0.05, "Tyre", "z", 16, 0.015)

    # Fahrer mit Helm in Autofarbe
    p.tube((0, 0.72, -0.24), 0.27, 0.62, "Edge", sides=12, top=0.18, bevel=0.03)
    for s in (-1, 1):
        p.box((s * 0.24, 0.86, -0.06), (0.11, 0.11, 0.42), "Edge", 0.03, 1, None, Matrix.Rotation(s * math.radians(-16), 3, "Y"))
        p.ball((s * 0.17, 0.87, 0.12), (0.08, 0.08, 0.08), "SkinA", 5, 8)
    p.ball((0, 1.2, -0.2), (0.22, 0.24, 0.22), "SkinA", 8, 14)
    p.ball((0, 1.27, -0.24), (0.28, 0.25, 0.28), "PlayerOne", 10, 18)
    p.box((0, 1.17, 0.0), (0.34, 0.12, 0.1), "TrunkInside", 0.04, 2)
    p.box((0, 1.5, -0.24), (0.09, 0.06, 0.34), "Edge", 0.02)

    # Stromstange
    p.tube((0, 1.5, -0.63), 0.032, 2.0, "Chrome", sides=8)
    p.box((0, 2.5, -0.63), (0.5, 0.05, 0.12), "Chrome", 0.015)
    p.ball((0, 0.62, -0.63), (0.09, 0.09, 0.07), "Chrome", 6, 10)
    return p.finish()


def car_trunk():
    p = Part("Car_Trunk")
    p.box((0, 0.5, 0.03), (1.86, 0.96, 0.1), "PlayerOne", 0.04, 2)
    p.box((0, 0.5, -0.04), (1.7, 0.9, 0.05), "TrunkInside", 0)
    p.box((0, 0.08, -0.5), (1.7, 0.07, 1.0), "TrunkInside", 0)
    p.box((0, 0.2, -1.02), (1.8, 0.24, 0.12), "PlayerOne", 0.05, 2)
    for s in (-1, 1):
        p.box((s * 0.91, 0.55, -0.49), (0.16, 0.86, 1.14), "Target", 0.06, 3)
        p.box((s * 0.825, 0.5, -0.49), (0.02, 0.86, 1.0), "TrunkInside", 0)
        p.box((s * 0.93, 0.99, -0.49), (0.27, 0.14, 1.2), "Target", 0.06, 3)
        # Zielscheibe: hier rammen
        for radius, material, out in ((0.24, "Tyre", 0.992), (0.17, "Target", 0.998), (0.09, "Tyre", 1.004)):
            p.tube((s * out, 0.66, -0.5), radius, 0.02, material, "x", 24)
        p.tube((s * 0.9, 0.7, -1.07), 0.075, 0.05, "Bumper", "z", 14, 0.015)
    return p.finish()


def car_lid():
    p = Part("Car_Lid")
    p.box((0, 0.05, -0.53), (1.56, 0.1, 1.06), "PlayerOne", 0.045, 3)
    p.box((0, -0.015, -0.51), (1.5, 0.05, 0.94), "TrunkInside", 0)
    p.box((0, -0.3, -1.03), (1.56, 0.7, 0.08), "PlayerOne", 0.035, 2)
    p.box((0, -0.34, -1.08), (0.5, 0.09, 0.07), "Chrome", 0.025, 2)
    for s in (-1, 1):
        p.box((s * 0.52, 0.1, -0.53), (0.1, 0.05, 0.9), "Chrome", 0.02)
    return p.finish()


def car_wheel():
    p = Part("Car_Wheel")
    p.tube((0, 0, 0), 0.17, 0.12, "Tyre", "x", 14, 0.03)
    return p.finish()


def car_number(number):
    """Startnummer auf der Haube."""
    p = Part(f"Car_Number{number}")
    tilt = Matrix.Rotation(math.radians(9), 3, "X")
    place = lambda x, y, z: tuple(Vector((0, 0.665, 0.84)) + tilt @ Vector((x, y, z)))
    plate = bmesh.new()
    bmesh.ops.create_cone(plate, cap_ends=True, segments=28, radius1=0.31, radius2=0.31, depth=0.04)
    plate.transform(Matrix.Rotation(-math.pi / 2, 4, "X"))
    p.add(plate, "Edge", place(0, 0, 0), tilt)
    if number == 1:
        # Die 1 der Schrift wäre nur ein Strich, darum mit Fuß und Fähnchen aus Balken.
        flag = tilt @ Matrix.Rotation(math.radians(-40), 3, "Y")
        p.box(place(0.01, 0.03, 0), (0.1, 0.03, 0.4), "Tyre", 0, 1, None, tilt)
        p.box(place(0.01, 0.03, -0.17), (0.27, 0.03, 0.08), "Tyre", 0, 1, None, tilt)
        p.box(place(-0.065, 0.031, 0.14), (0.19, 0.03, 0.08), "Tyre", 0, 1, None, flag)
    else:
        p.text(str(number), place(0, 0.03, 0), 0.56, "Tyre", 0.015, tilt)
    return p.finish()


def car_hull():
    """Unsichtbare Stoßform des Gummirings, ab Straßenhöhe."""
    p = Part("Car_Hull")
    p.loft([at_height(outline(0.075, -1.855, count=28), y) for y in (0.3, 0.68)], "Edge")
    return p.finish()


# ---------- Arena ----------

def around(radius, angle, y=0.0):
    return (math.sin(angle) * radius, y, math.cos(angle) * radius)


def bulbs(part, points, size=0.13):
    for point in points:
        part.ball(tuple(point), (size, size, size), "BulbOn", 5, 8)


def bumper():
    """Prellbock im Kirmesstil: Gummireifen, gestreifte Trommel, leuchtende Kuppel."""
    p = Part("Bumper")
    p.loft([[around(r, 2 * math.pi * i / 32, y) for i in range(32)] for r, y in
            ((0.8, 0.02), (0.95, 0.0), (1.04, 0.1), (1.04, 0.34), (0.95, 0.44), (0.8, 0.42))], "Tyre", caps=False)
    for i in range(12):
        a, b = 2 * math.pi * i / 12, 2 * math.pi * (i + 1) / 12
        ends = lambda r, y: [around(0.1, a, y), around(r, a, y), around(r, (a + b) / 2, y), around(r, b, y), around(0.1, b, y)]
        p.loft([ends(0.8, 0.3), ends(0.88, 1.0)], "Edge" if i % 2 else "Bumper")
    p.tube((0, 1.04, 0), 0.95, 0.1, "Chrome", sides=32, bevel=0.03)
    p.ball((0, 1.08, 0), (0.78, 0.4, 0.78), "Neon", 10, 24)
    bulbs(p, [around(0.9, 2 * math.pi * i / 12, 1.12) for i in range(12)], 0.075)
    return p.finish()


def barrier():
    """Ein Stein der Bande. Sein Drehpunkt ist die Arenamitte, er steht im Norden."""
    p = Part("Barrier")
    slope = math.tan(math.pi / SEGMENTS)
    wedge = lambda middle: lambda x, y, z: (math.copysign((middle + z) * slope, x), y, z)
    p.box((0, 0.5, ARENA_RADIUS + 0.65), (3, 1.0, 0.9), "Edge", 0.05, 2, wedge(ARENA_RADIUS + 0.65))
    p.box((0, 0.46, ARENA_RADIUS + 0.11), (3, 0.42, 0.22), "Tyre", 0.08, 3, wedge(ARENA_RADIUS + 0.11))
    p.box((0, 1.03, ARENA_RADIUS + 0.65), (3, 0.1, 0.98), "SignBack", 0, 1, wedge(ARENA_RADIUS + 0.65))
    return p.finish()


def barrier_bulbs(group):
    p = Part(f"Barrier_Bulbs_{group}")
    bulbs(p, [around(ARENA_RADIUS + 0.65, 2 * math.pi * (2 * i + group) / 128, 1.14) for i in range(64)], 0.15)
    return p.finish()


def clip_to_circle(polygon, radius, sides=72):
    for i in range(sides):
        nx, nz = math.sin(2 * math.pi * i / sides), math.cos(2 * math.pi * i / sides)
        inside = lambda q: q[0] * nx + q[1] * nz - radius
        result = []
        for a, b in zip(polygon, polygon[1:] + polygon[:1]):
            da, db = inside(a), inside(b)
            if da <= 0:
                result.append(a)
            if da * db < 0:
                t = da / (da - db)
                result.append((a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t))
        polygon = result
        if len(polygon) < 3:
            return None
    return polygon


def floor():
    """Fahrfläche aus Stahlplatten mit Stern in der Mitte."""
    p = Part("Floor")
    radius, plate, gap = 18.0, 2.4, 0.035
    circle = [(math.sin(2 * math.pi * i / 72) * radius, math.cos(2 * math.pi * i / 72) * radius) for i in range(72)]
    p.flat([circle], 0.006, "FloorGap")
    for shade in range(2):
        plates = []
        for ix in range(-8, 8):
            for iz in range(-8, 8):
                if (ix + iz) % 2 != shade:
                    continue
                x, z = ix * plate + gap, iz * plate + gap
                size = plate - 2 * gap
                clipped = clip_to_circle([(x, z), (x, z + size), (x + size, z + size), (x + size, z)], radius - 0.05)
                if clipped:
                    plates.append(clipped)
        p.flat(plates, 0.016, "Floor" if shade else "FloorB")
    p.ring(10.0, 10.35, 0.0, 0.026, "FloorRing")
    p.ring(3.3, 3.6, 0.0, 0.026, "FloorRing")
    star = [(math.sin(math.pi * i / 5) * r, math.cos(math.pi * i / 5) * r) for i in range(10) for r in [2.9 if i % 2 == 0 else 1.25]]
    p.flat([star], 0.026, "FloorRing")
    return p.finish()


# ---------- Kirmes ringsum ----------

ROWS = [(18.4 + 1.7 * i, 1.0 + 0.8 * i) for i in range(4)]   # Innenradius und Höhe jeder Stufe
TOP_RADIUS = ROWS[-1][0] + 1.7
# Zwei Leuchtschilder links und rechts im Norden, dort verdeckt sie keine Anzeige. (Text, Mitte, Schriftgröße)
SIGNS = [("TRUNK'D", Vector((-11.6, 3.7, 17.2)), 2.1), ("AUTOSCOOTER", Vector((11.6, 3.7, 17.2)), 1.45)]
SIGN_SIZE = (10.4, 2.8)
SIGN_TURN = Matrix.Rotation(math.radians(-50), 3, "X")   # liegt erst flach und kippt dann zur Kamera


def stands():
    p = Part("Stands")
    p.ring(18.0, 18.42, 0, 1.3, "Bumper")
    p.ring(17.9, 18.5, 1.3, 0.14, "SignBack")
    for i, (radius, height) in enumerate(ROWS):
        p.ring(radius, radius + 1.7, 0, height, "StandA" if i % 2 else "StandB")

    # Gestreiftes Zeltdach mit Zacken
    inner, outer, low, high, panels = TOP_RADIUS + 0.2, TOP_RADIUS + 5.5, 5.0, 7.4, 48
    for i in range(panels):
        a, b = 2 * math.pi * i / panels, 2 * math.pi * (i + 1) / panels
        color = "Bumper" if i % 2 else "Edge"
        roof = lambda drop: [around(inner, a, low - drop), around(inner, b, low - drop), around(outer, b, high - drop), around(outer, a, high - drop)]
        p.block(roof(0.12), roof(0), color)
        middle = (a + b) / 2
        for start, end in ((a, middle), (middle, b)):
            tip = (start + end) / 2
            fringe = lambda r: [around(r, start, low), around(r, end, low), around(r, end, low - 0.45), around(r, tip, low - 0.8), around(r, start, low - 0.45)]
            p.loft([fringe(inner - 0.03), fringe(inner + 0.03)], "Edge" if i % 2 else "Bumper")
    for i in range(16):
        p.tube(around(inner + 0.25, 2 * math.pi * (i + 0.5) / 16, low / 2), 0.11, low, "Chrome", sides=10)

    for i in range(20):
        a = 2 * math.pi * (i + 0.5) / 20
        turn = Matrix.Rotation(a, 3, "Y")
        x, y, z = around(outer - 0.3, a, 9.6)
        p.tube((x, 8.6, z), 0.06, 2.8, "Chrome", sides=6)
        flag = lambda fx, fy, fz: (fx, fy * (0.12 if fx > 0 else 1), fz)
        p.box(tuple(Vector((x, y, z)) + turn @ Vector((0.75, 0, 0))), (1.4, 0.95, 0.05), "PlayerOne" if x < 0 else "PlayerTwo", 0, 1, flag, turn)

    for text, center, size in SIGNS:
        on_sign = lambda x, y, z: tuple(center + SIGN_TURN @ Vector((x, y, z)))
        p.box(on_sign(0, -0.15, 0), (SIGN_SIZE[0], 0.3, SIGN_SIZE[1]), "Chrome", 0.1, 2, None, SIGN_TURN)
        p.box(on_sign(0, 0.02, 0), (SIGN_SIZE[0] - 0.3, 0.1, SIGN_SIZE[1] - 0.3), "SignBack", 0, 1, None, SIGN_TURN)
        p.text(text, on_sign(0, 0.12, 0), size, "Neon", 0.06, SIGN_TURN)
        for s in (-1, 1):
            p.tube((center.x + s * 4, 1.6, center.z + 0.3), 0.12, 3.2, "Chrome", sides=10)
    return p.finish()


def fair_bulbs(group):
    """Lichterkette am Zeltdach und rund um die Schilder."""
    p = Part(f"Fair_Bulbs_{group}")
    bulbs(p, [around(TOP_RADIUS + 0.12, 2 * math.pi * (2 * i + group) / 144, 5.1) for i in range(72)], 0.16)
    w, h = SIGN_SIZE[0] / 2 - 0.3, SIGN_SIZE[1] / 2 - 0.3
    frame = resample([(-w, -h), (-w, h), (w, h), (w, -h)], 44)
    for _, center, _ in SIGNS:
        bulbs(p, [center + SIGN_TURN @ Vector((x, 0.1, z)) for x, z in frame[group::2]], 0.13)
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
            if any(abs(x - center.x) < SIGN_SIZE[0] / 2 + 0.3 and -1.5 < z - center.z < 3 for _, center, _ in SIGNS):
                continue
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
    """Programmsymbol: der orange Autoscooter schräg von vorn."""
    colors = {"PlayerOne": 0xFF5B3A, "Edge": 0xF6F1E7, "Glass": 0xCDEFFB, "Tyre": 0x231C33, "Light": 0xFFF6D8, "Chrome": 0xC9D2E4,
              "TrunkInside": 0x26102E, "Target": 0xFFD22E, "Bumper": 0xE8347F, "SkinA": 0xF3C9A5}
    for name, rgb in colors.items():
        linear = [((c / 255 + 0.055) / 1.055) ** 2.4 if c > 10 else c / 3294 for c in (rgb >> 16, rgb >> 8 & 255, rgb & 255)]
        material = bpy.data.materials[name]
        material.use_nodes = True
        shader = material.node_tree.nodes["Principled BSDF"]
        shader.inputs["Base Color"].default_value = (*linear, 1)
        shader.inputs["Roughness"].default_value = 0.35
    scene = bpy.context.scene
    body, trunk, lid, number = parts
    trunk.location = Vector((0, 0.75, 0))
    lid.location = trunk.location + Vector((0, 0, 1))
    lid.rotation_euler.x = math.radians(68)
    for thing in scene.objects:
        thing.hide_render = thing not in parts
    world = bpy.data.worlds.new("w")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.55, 0.6, 0.85, 1)
    scene.world = world
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
    sun.data.energy, sun.rotation_euler = 2.6, (math.radians(45), 0, math.radians(-30))
    camera = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    camera.data.type, camera.data.ortho_scale = "ORTHO", 4.3
    target = Vector((0, 0.05, 1.0))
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


car, numbers = [car_body(), car_trunk(), car_lid()], [car_number(1), car_number(2)]
export("Car", car + numbers + [car_wheel()])
export("CarHull", [car_hull()])
export("Arena", [bumper(), barrier(), floor()] + [barrier_bulbs(k) for k in range(2)])
export("Stadium", [stands()] + crowd() + [fair_bulbs(k) for k in range(2)])
render_icon(car + numbers[:1])
