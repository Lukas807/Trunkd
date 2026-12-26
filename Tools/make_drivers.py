"""Baut die vier Figuren am Steuer (Boller, Frieda, Frosch, Ente), dazu Frosch und Ente stehend als Zuschauer. Aufruf im Projektordner:
blender -b --factory-startup -P Tools/make_drivers.py

Material "Plush" bekommt in Unity echtes Fell. Farbe und Felllänge stecken in den Punktfarben, siehe paint() in shapes.py.
Drehpunkte: Kopf am Hals, Arm an der Schulter (zeigt nach oben), Lid in der Augenmitte. Blick nach +z.
"""
import math
import os
import random
import sys
import bmesh
import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.join(os.getcwd(), "Tools"))
from shapes import Part, blend, cap, egg, export, eye, inside, paint, pipe, soft, spun, torus

bpy.ops.wm.read_factory_settings(use_empty=True)


def rot(axis, degrees):
    return Matrix.Rotation(math.radians(degrees), 3, axis)


def lid(name, size, material):
    """Augenlid, bei 0 Grad bedeckt es genau die obere Hälfte."""
    p = Part(name)
    cap(p, (0, 0, 0), size * 1.075, 90, (0, 1, 0), material, 32, 12)
    cap(p, (0, 0, 0), size * 1.05, 90, (0, 1, 0), material, 32, 12)
    return p.finish()


def scarf_band(p, center, radius, wire, knit, turn=None, stretch=(1, 1)):
    """Gestrickter Schal: Zopfmuster als echte Wülste."""
    turn = turn or Matrix.Identity(3)
    loops, count = [], 320
    for i in range(count):
        a = 2 * math.pi * i / count
        out = Vector((math.sin(a), 0, math.cos(a)))
        middle = Vector((out.x * radius * stretch[0], 0, out.z * radius * stretch[1]))
        loop = []
        for k in range(32):
            b = 2 * math.pi * k / 32
            stitch = abs(math.sin(a * knit / 2 + 1.5 * abs(2 * (b / 2 / math.pi * 4 % 1) - 1))) ** 0.7
            r = wire * (0.80 + 0.26 * stitch)
            loop.append(tuple(Vector(center) + turn @ (middle + out * math.cos(b) * r * 0.75 + Vector((0, 1, 0)) * math.sin(b) * r * 1.25)))
        loops.append(loop)
    p.loft(loops, "Scarf", caps=False)


def scarf_tail(p, points, width, thick):
    """Wehendes Schalende mit demselben Zopfmuster."""
    points = [Vector(q) for q in points]
    loops, steps = [], 110
    for i in range(steps + 1):
        t = i / steps * (len(points) - 1)
        k = min(int(t), len(points) - 2)
        f = t - k
        a, b, c, d = points[max(0, k - 1)], points[k], points[k + 1], points[min(len(points) - 1, k + 2)]
        place = 0.5 * (2 * b + (c - a) * f + (2 * a - 5 * b + 4 * c - d) * f * f + (3 * b - a - 3 * c + d) * f ** 3)
        along = (0.5 * ((c - a) + 2 * (2 * a - 5 * b + 4 * c - d) * f + 3 * (3 * b - a - 3 * c + d) * f * f)).normalized()
        up = Vector((0, 1, 0))
        side = along.cross(up).normalized()
        up = side.cross(along).normalized()
        loop = []
        for m in range(32):
            r = 2 * math.pi * m / 32
            across = math.cos(r)
            stitch = abs(math.sin(i / steps * 17 + 1.5 * abs(2 * ((across + 1) % 1) - 1))) ** 0.7
            loop.append(tuple(place + up * across * width * (0.93 + 0.09 * stitch) + side * math.sin(r) * thick * (0.55 + 0.75 * stitch)))
        loops.append(loop)
    p.loft(loops, "Scarf")


def bandana(p, center, radius, material, front=0.34):
    """Halstuch mit Punkten: Wulst um den Hals und Dreieck auf der Brust."""
    center = Vector(center)
    loops, count = [], 72
    surface = {}
    for i in range(count):
        a = 2 * math.pi * i / count
        ahead = max(0.0, math.cos(a))
        drop = front * max(0.0, 1 - abs(((a + math.pi) % (2 * math.pi)) - math.pi) / 0.95)
        out = Vector((math.sin(a), 0, math.cos(a)))
        wave = 0.012 * math.sin(a * 11)
        rows = [(radius - 0.05, 0.07), (radius + 0.02, 0.085 + wave), (radius + 0.06, 0.03), (radius + 0.065 + 0.02 * ahead, -0.05 - drop * 0.5), (radius + 0.045 + 0.02 * ahead, -0.09 - drop), (radius - 0.03, -0.07 - drop * 0.96)]
        loops.append([tuple(center + out * r + Vector((0, y, 0))) for r, y in rows])
        surface[i] = loops[-1]
    p.loft(loops, material, caps=False)
    rng = random.Random(3)
    for i in range(0, count, 4):
        for row in (0, 1, 2):
            a, b = Vector(surface[i][2]), Vector(surface[i][4])
            depth = (a - b).length
            t = (row + (0.5 if i % 8 else 0.12)) * 0.125 / max(depth, 0.01)
            if t > 0.93:
                continue
            place = a.lerp(Vector(surface[i][3]), t * 2) if t < 0.5 else Vector(surface[i][3]).lerp(b, t * 2 - 1)
            out = (place - center)
            out = Vector((out.x, 0, out.z)).normalized()
            turn = Vector((0, 1, 0)).rotation_difference(out).to_matrix()
            egg(p, place, (0.024, 0.012, 0.024), "Dot", turn, 6, 10)


# ---------- Boller, der Stier ----------

BROWN, DARK, PINK, BELLY = paint(0x7A3F1E, 0.42), paint(0x3A1B0E, 0.55), paint(0xF0A088, 0.10), paint(0xE6CFA8, 0.42)


def bull_body():
    p = Part("Bull_Body")
    fur = lambda q: blend(BROWN, BELLY, inside(q, (0, 1.12, 0.12), (0.25, 0.42, 0.2), 0.10))
    soft(p, [((0, 1.12, -0.22), (0.37, 0.48, 0.32)), ((0, 1.40, -0.22), (0.31, 0.26, 0.27))], "Plush", fur, 0.04, 6)
    bandana(p, (0, 1.50, -0.2), 0.30, "BandanaRed")
    return p.finish()


def bull_arm():
    p = Part("Bull_Arm")
    fist = lambda q: blend(BROWN, DARK, (q.y - 0.36) / 0.16)
    soft(p, [((0, 0.02, 0), (0.15, 0.17, 0.15)), ((0, 0.18, 0), (0.135, 0.2, 0.135)), ((0, 0.34, 0.02), (0.14, 0.18, 0.14)), ((0, 0.50, 0.05), (0.18, 0.19, 0.17))], "Plush", fist, 0.03, 6)
    return p.finish()


def bull_head():
    p = Part("Bull_Head")

    def fur(q):
        muzzle = max(inside(q, (0, 0.36, 0.42), (0.43, 0.27, 0.36), 0.10), inside(q, (0, 0.30, 0.55), (0.40, 0.22, 0.3), 0.10))
        color = blend(BROWN, PINK, muzzle)
        near_eye = max(inside(q, (s * 0.21, 0.70, 0.36), (0.27, 0.27, 0.3), 0.15) for s in (-1, 1))
        return (*color[:3], color[3] * (1 - 0.7 * near_eye))

    soft(p, [((0, 0.62, -0.02), (0.53, 0.50, 0.48)), ((0, 0.40, 0.02), (0.50, 0.40, 0.46)), ((0, 0.36, 0.34), (0.40, 0.25, 0.30)),
             ((-0.17, 0.40, 0.42), (0.22, 0.20, 0.23)), ((0.17, 0.40, 0.42), (0.22, 0.20, 0.23))], "Plush", fur, 0.038, 6)
    for s in (-1, 1):
        # Ohr mit rosa Innenseite
        inner = lambda q: blend(BROWN, paint(0xD98A72, 0.16), inside(q, (0, 0.0, 0.11), (0.17, 0.075, 0.085), 0.2))
        soft(p, [((0, 0, 0), (0.25, 0.145, 0.10))], "Plush", inner, 0.025, 3, turn=rot("Z", s * 14) @ rot("Y", s * -12), move=(s * 0.70, 0.56, -0.06))
        # Horn
        pipe(p, ((s * 0.40, 0.92, -0.02), (s * 0.60, 0.99, 0.0), (s * 0.74, 1.12, 0.03), (s * 0.77, 1.32, 0.07)), (0.135, 0.115, 0.075, 0.018), "Horn", 18, 7)
        # Nasenlöcher
        egg(p, (s * 0.125, 0.475, 0.665), (0.048, 0.036, 0.03), "NoseHole", rot("Z", s * 20), 10, 16)
        eye(p, (s * 0.205, 0.735, 0.345), 0.195, "IrisOrange", (s * -0.10, 0.16, 1))
        # Lachfalten am Mundwinkel
    # Mund mit Zähnen und Zunge
    egg(p, (0, 0.235, 0.565), (0.24, 0.085, 0.10), "Mouth", rot("X", 24), 14, 28, lambda x, y, z: (x, y + 0.42 * x * x / 0.24, z))
    for s in (-1, 1):
        p.box((s * 0.062, 0.268, 0.665), (0.112, 0.105, 0.06), "EyeWhite", 0.028, 3, None, rot("X", 14))
    egg(p, (0, 0.185, 0.625), (0.12, 0.03, 0.075), "Tongue", rot("X", 20), 10, 20)
    torus(p, (0, 0.40, 0.715), 0.082, 0.024, "Gold", rot("X", 78), sides=30, around_wire=12)
    # Buschige Braue und wilder Schopf
    brow = lambda q: paint(0x34170B, 0.62)
    soft(p, [((x, 0.945 + 0.02 * math.cos(x * 6), 0.30 - 0.35 * x * x), (0.12, 0.075, 0.10)) for x in (-0.3, -0.2, -0.1, 0, 0.1, 0.2, 0.3)], "Plush", brow, 0.028, 4)
    tuft = lambda q: paint(0x3E1C0D, 1.0 if q.y > 1.02 else 0.75)
    soft(p, [((0, 1.03, 0.06), (0.30, 0.13, 0.25)), ((-0.1, 1.10, 0.08), (0.14, 0.11, 0.15)), ((0.1, 1.10, 0.04), (0.14, 0.12, 0.15)), ((0, 1.14, 0.02), (0.13, 0.12, 0.14))], "Plush", tuft, 0.03, 3)
    return p.finish()


# ---------- Frieda, der Pinguin ----------

BLUE, WHITE = paint(0x2146B4, 0.36), paint(0xF7EEDC, 0.36)


def penguin_body():
    p = Part("Penguin_Body")
    fur = lambda q: blend(BLUE, WHITE, inside(q, (0, 1.10, 0.12), (0.29, 0.52, 0.24), 0.08))
    soft(p, [((0, 1.12, -0.22), (0.38, 0.48, 0.33)), ((0, 1.40, -0.22), (0.32, 0.26, 0.28))], "Plush", fur, 0.04, 6)
    scarf_band(p, (0, 1.52, -0.2), 0.33, 0.12, 40, rot("Z", 5))
    scarf_tail(p, ((-0.22, 1.50, 0.12), (-0.42, 1.53, 0.12), (-0.60, 1.62, -0.02), (-0.76, 1.56, -0.18), (-0.94, 1.62, -0.30)), 0.13, 0.045)
    return p.finish()


def penguin_arm():
    p = Part("Penguin_Arm")
    soft(p, [((0, 0.03, 0), (0.12, 0.16, 0.14)), ((0, 0.22, 0), (0.10, 0.24, 0.16)), ((0, 0.42, 0), (0.105, 0.24, 0.175)), ((0, 0.60, 0), (0.08, 0.13, 0.13))], "Plush", lambda q: BLUE, 0.028, 6)
    return p.finish()


def penguin_head():
    p = Part("Penguin_Head")

    def fur(q):
        face = max(max(inside(q, (s * 0.19, 0.64, 0.36), (0.26, 0.28, 0.40), 0.08), inside(q, (s * 0.20, 0.36, 0.32), (0.29, 0.26, 0.40), 0.08)) for s in (-1, 1))
        color = blend(BLUE, WHITE, face)
        cheek = max(inside(q, (s * 0.36, 0.38, 0.36), (0.13, 0.095, 0.2), 0.45) for s in (-1, 1))
        color = blend(color, paint(0xF58A78, 0.34), cheek * 0.85)
        near_eye = max(inside(q, (s * 0.2, 0.68, 0.36), (0.25, 0.25, 0.3), 0.15) for s in (-1, 1))
        return (*color[:3], color[3] * (1 - 0.65 * near_eye))

    soft(p, [((0, 0.58, 0), (0.51, 0.52, 0.47)), ((-0.17, 0.36, 0.10), (0.33, 0.28, 0.35)), ((0.17, 0.36, 0.10), (0.33, 0.28, 0.35))], "Plush", fur, 0.038, 6)
    for s in (-1, 1):
        eye(p, (s * 0.20, 0.69, 0.335), 0.20, "IrisBlue", (s * -0.08, 0.16, 1), 37)
        pipe(p, ((s * 0.12, 1.00, 0.40), (s * 0.22, 1.035, 0.365), (s * 0.35, 0.965, 0.30)), (0.022, 0.036, 0.018), "Navy", 12, 6)
    # Offener Schnabel
    soft(p, [((0, 0.50, 0.50), (0.175, 0.078, 0.18)), ((0, 0.515, 0.60), (0.115, 0.062, 0.13))], "Beak", None, 0.02, 4)
    egg(p, (0, 0.405, 0.48), (0.125, 0.10, 0.12), "Mouth", rings=12, sides=20)
    soft(p, [((0, 0.325, 0.47), (0.135, 0.05, 0.15))], "Beak", None, 0.018, 3, turn=None)
    egg(p, (0, 0.372, 0.55), (0.078, 0.038, 0.085), "Tongue", rings=10, sides=16)
    # Drei kecke Federn
    for x, tip, high in ((-0.05, -0.17, 0.17), (0, 0.01, 0.23), (0.05, 0.17, 0.16)):
        pipe(p, ((x, 1.05, 0.02), (x + tip * 0.5, 1.10 + high * 0.55, 0.0), (x + tip, 1.10 + high, -0.05)), (0.04, 0.042, 0.016), "Navy", 12, 6)
    return p.finish()


# ---------- Frosch, glattes Gummi ----------

# Der Gummi-Shader rechnet Punktfarben nicht um, deshalb hier schon einmal vorweg.
def rubber(rgb):
    return (*(c ** 2.2 for c in paint(rgb)[:3]), 1.0)


GREEN, LIME, BLUSH = rubber(0x5CC41E), rubber(0xF2D98A), rubber(0xF5A45A)


def frog_face(p, y, extra=(), color=None):
    """Froschkopf mit dem Hals auf Höhe y. extra sind weitere Körperteile, die nahtlos mit ihm verschmelzen."""
    blush = lambda q: 0.8 * max(inside(q, (s * 0.46, y + 0.41, 0.30), (0.11, 0.09, 0.2), 0.4) for s in (-1, 1))
    skin = lambda q: blend(color(q) if color else GREEN, BLUSH, blush(q))
    eggs = [((0, y + 0.39, 0.02), (0.60, 0.36, 0.44)), ((0, y + 0.30, 0.16), (0.50, 0.27, 0.38))]
    eggs += [((s * 0.30, y + 0.73, 0.05), (0.24, 0.23, 0.22)) for s in (-1, 1)]
    soft(p, eggs + list(extra), "Satin", skin, 0.035, 6)
    for s in (-1, 1):
        eye(p, (s * 0.30, y + 0.75, 0.13), 0.185, "IrisYellow", (s * -0.05, 0.1, 1), 36)
        egg(p, (s * 0.07, y + 0.52, 0.52), (0.018, 0.014, 0.012), "NoseHole", rings=6, sides=10)
    egg(p, (0, y + 0.27, 0.42), (0.33, 0.11, 0.13), "Mouth", rot("X", 10), 14, 30, lambda x, h, z: (x, h + 0.5 * x * x / 0.33, z))
    pipe(p, ((0.06, y + 0.21, 0.50), (0.07, y + 0.15, 0.58), (0.08, y + 0.03, 0.58), (0.08, y - 0.05, 0.55)), (0.06, 0.07, 0.072, 0.045), "Tongue", 14, 6)
    egg(p, (0.08, y - 0.055, 0.55), (0.055, 0.045, 0.045), "Tongue", rings=8, sides=14)


def frog():
    p = Part("Frog")
    legs = [((0, 0.55, 0), (0.42, 0.50, 0.33))]
    for s in (-1, 1):
        legs += [((s * 0.24, 0.14, 0.05), (0.20, 0.16, 0.24))] + [((s * 0.24 + x, 0.08, 0.26), (0.075, 0.07, 0.10)) for x in (-0.12, 0, 0.12)]
    frog_face(p, 0.95, legs, lambda q: blend(GREEN, LIME, inside(q, (0, 0.52, 0.30), (0.33, 0.44, 0.22), 0.12)))
    for s in (-1, 1):
        cap(p, (s * 0.30, 1.70, 0.13), 0.205, 90, (0, 0.55 if s > 0 else 1, -0.8 if s > 0 else -0.1), "LidGreen", 32, 12)
    bandana(p, (0, 0.98, 0), 0.32, "BandanaYellow", 0.26)
    return p.finish()


def frog_head():
    p = Part("Frog_Head")
    frog_face(p, 0.03)
    return p.finish()


def frog_body():
    p = Part("Frog_Body")
    skin = lambda q: blend(GREEN, LIME, inside(q, (0, 1.12, 0.12), (0.26, 0.44, 0.22), 0.10))
    soft(p, [((0, 1.12, -0.22), (0.36, 0.48, 0.31)), ((0, 1.40, -0.22), (0.29, 0.26, 0.26))], "Satin", skin, 0.04, 6)
    bandana(p, (0, 1.50, -0.2), 0.30, "BandanaYellow", 0.30)
    return p.finish()


def frog_arm():
    p = Part("Frog_Arm")
    soft(p, [((0, 0.03, 0), (0.11, 0.14, 0.11)), ((0, 0.2, 0), (0.09, 0.2, 0.09)), ((0, 0.42, 0), (0.13, 0.12, 0.10))] + [((x, 0.55, 0.0), (0.055, 0.07, 0.055)) for x in (-0.1, 0, 0.1)], "Satin", lambda q: GREEN, 0.026, 5)
    return p.finish()


# ---------- Ente mit Kochmütze ----------

YELLOW, STRAW = paint(0xF2C81E, 0.62), paint(0xF0DC96, 0.62)


def duck_face(p, y, extra=(), color=None):
    """Entenkopf mit Kochmütze, der Hals auf Höhe y. extra sind weitere Körperteile, die nahtlos mit ihm verschmelzen."""
    def fur(q):
        c = color(q) if color else YELLOW
        near_eye = max(inside(q, (s * 0.2, y + 0.51, 0.34), (0.25, 0.24, 0.25), 0.15) for s in (-1, 1))
        return (*c[:3], c[3] * (1 - 0.7 * near_eye))

    soft(p, [((0, y + 0.41, 0), (0.46, 0.44, 0.42))] + list(extra), "Plush", fur, 0.038, 6)
    for s in (-1, 1):
        eye(p, (s * 0.19, y + 0.53, 0.30), 0.18, "IrisGreen", (s * -0.06, 0.08, 1), 36)
        soft(p, [((s * 0.10, y + 0.695, 0.42), (0.10, 0.05, 0.07)), ((s * 0.24, y + 0.74, 0.38), (0.12, 0.06, 0.07))], "Plush", lambda q: paint(0xC07A16, 0.5), 0.025, 3)
    soft(p, [((0, y + 0.38, 0.46), (0.25, 0.07, 0.16)), ((0, y + 0.42, 0.42), (0.13, 0.09, 0.15))], "Beak", None, 0.022, 5)
    egg(p, (0, y + 0.30, 0.42), (0.15, 0.09, 0.12), "Mouth", rings=12, sides=20)
    soft(p, [((0, y + 0.21, 0.44), (0.17, 0.045, 0.15))], "Beak", None, 0.022, 4)
    egg(p, (0, y + 0.25, 0.49), (0.09, 0.035, 0.085), "Tongue", rings=10, sides=16)
    # Kochmütze
    tilt, brim = rot("Z", -9), Vector((0, y + 0.73, 0))
    p.loft([[tuple(brim + tilt @ Vector(q)) for q in ring] for ring in spun(((0.34, 0.0), (0.355, 0.04), (0.35, 0.26), (0.33, 0.28)), 40)], "Cloth White")
    soft(p, [(tuple(brim + tilt @ Vector((math.sin(a) * 0.25, 0.42, math.cos(a) * 0.25))), (0.22, 0.20, 0.22)) for a in (i * math.pi / 4 for i in range(8))]
         + [(tuple(brim + tilt @ Vector((0, 0.50, 0))), (0.30, 0.17, 0.30))], "Cloth White", None, 0.03, 3)


def duck():
    p = Part("Duck")
    duck_face(p, 0.89, [((0, 0.54, 0), (0.47, 0.46, 0.38)), ((0, 0.95, 0), (0.34, 0.3, 0.3))],
              lambda q: blend(YELLOW, STRAW, inside(q, (0, 0.50, 0.30), (0.33, 0.42, 0.22), 0.12)))
    for s in (-1, 1):
        soft(p, [((s * 0.2 + x, 0.06, 0.16 + 0.05 * (x == 0)), (0.08, 0.06, 0.13)) for x in (-0.1, 0, 0.1)] + [((s * 0.2, 0.06, 0.05), (0.13, 0.06, 0.14))], "Beak", None, 0.025, 4)
    bandana(p, (0, 0.92, 0), 0.31, "Cloth White", 0.24)
    return p.finish()


def duck_head():
    p = Part("Duck_Head")
    duck_face(p, 0.06)
    return p.finish()


def duck_body():
    p = Part("Duck_Body")
    fur = lambda q: blend(YELLOW, STRAW, inside(q, (0, 1.10, 0.12), (0.28, 0.48, 0.22), 0.10))
    soft(p, [((0, 1.12, -0.22), (0.38, 0.48, 0.33)), ((0, 1.40, -0.22), (0.31, 0.26, 0.28))], "Plush", fur, 0.04, 6)
    bandana(p, (0, 1.50, -0.2), 0.31, "Cloth White", 0.28)
    return p.finish()


def duck_arm():
    p = Part("Duck_Arm")
    soft(p, [((0, 0.03, 0), (0.12, 0.15, 0.14)), ((0, 0.22, 0), (0.12, 0.24, 0.17)), ((0, 0.42, 0), (0.10, 0.17, 0.15))], "Plush", lambda q: YELLOW, 0.028, 5)
    return p.finish()


export("Drivers", [bull_body(), bull_arm(), bull_head(), lid("Bull_Lid", 0.195, "Lid"), penguin_body(), penguin_arm(), penguin_head(), lid("Penguin_Lid", 0.20, "LidBlue"),
                   frog_body(), frog_head(), lid("Frog_Lid", 0.185, "LidGreen"), duck_body(), duck_head(), lid("Duck_Lid", 0.18, "LidYellow")])
export("Fans", [frog(), frog_arm(), duck(), duck_arm()])
