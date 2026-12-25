"""Werkzeugkasten für make_models.py und make_maps.py: Formen sammeln, Texturkoordinaten setzen, nach Unity ausgeben.

Alle Maße stehen in Unity-Koordinaten (x rechts, y hoch, z vorwärts, Meter). Jedes Teil liegt um seinen Drehpunkt.
Materialnamen sind die Namen aus Assets/Trunkd/Materials, die Farben setzt Unity.
"""
import math
import os
import bmesh
import bpy
from mathutils import Matrix, Vector

OUT = os.path.join(os.getcwd(), "Assets", "Trunkd", "Models")


class Part:
    """Sammelt Formen in Unity-Koordinaten und wird am Ende ein Blender-Objekt."""

    def __init__(self, name):
        self.name = name
        self.bm = bmesh.new()
        self.materials = []

    def add(self, shape, material, move=(0, 0, 0), turn=None, bevel=0.0, steps=1, bend=None, tint=None):
        """tint(Punkt) gibt für Plüsch die Farbe und Felllänge an der Stelle zurück, siehe paint()."""
        if bend:
            for v in shape.verts:
                v.co = Vector(bend(*v.co))
        if bevel:
            shape.normal_update()
            sharp = [e for e in shape.edges if e.calc_face_angle(0) > math.radians(40)]
            bmesh.ops.bevel(shape, geom=sharp, offset=bevel, segments=steps, profile=0.5, affect="EDGES", clamp_overlap=True)
        colors = shape.loops.layers.float_color.new("Col")
        for face in shape.faces:
            for loop in face.loops:
                loop[colors] = tint(loop.vert.co) if tint else (1, 1, 1, 1)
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

    def finish(self):
        # Texturkoordinaten: jede Fläche von ihrer Hauptrichtung aus projiziert, 1 Einheit = 1 Meter.
        self.bm.normal_update()
        layer = self.bm.loops.layers.uv.verify()
        for face in self.bm.faces:
            n = [abs(c) for c in face.normal]
            a, b = (0, 2) if n[1] == max(n) else (2, 1) if n[0] == max(n) else (0, 1)
            for loop in face.loops:
                loop[layer].uv = (loop.vert.co[a], loop.vert.co[b])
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



def around(radius, angle, y=0.0):
    return (math.sin(angle) * radius, y, math.cos(angle) * radius)


def spun(radii, sides=32):
    """Ringe für einen Drehkörper aus (Radius, Höhe)."""
    return [[around(r, 2 * math.pi * i / sides, y) for i in range(sides)] for r, y in radii]


def coil(part, center, radius, wire, height, turns, material, sides=14, around_wire=6):
    """Schraubenfeder um die Hochachse."""
    steps = int(turns * sides)
    loops = []
    for i in range(steps + 1):
        a = 2 * math.pi * i / sides
        middle = Vector((math.sin(a) * radius, height * i / steps, math.cos(a) * radius))
        out, up = Vector((math.sin(a), 0, math.cos(a))), Vector((0, 1, 0))
        loops.append([tuple(Vector(center) + middle + (out * math.cos(b) + up * math.sin(b)) * wire)
                      for b in (2 * math.pi * k / around_wire for k in range(around_wire))])
    part.loft(loops, material)


def torus(part, center, radius, wire, material, turn=None, stretch=(1, 1), sides=28, around_wire=10):
    turn = turn or Matrix.Identity(3)
    loops = []
    for i in range(sides):
        a = 2 * math.pi * i / sides
        out = Vector((math.sin(a), 0, math.cos(a)))
        loops.append([tuple(Vector(center) + turn @ (Vector((out.x * radius * stretch[0], 0, out.z * radius * stretch[1]))
                      + (out * math.cos(b) + Vector((0, 1, 0)) * math.sin(b)) * wire))
                      for b in (2 * math.pi * k / around_wire for k in range(around_wire))])
    part.loft(loops, material, caps=False)


def egg(part, center, size, material, turn=None, rings=16, sides=24, bend=None):
    """Glatte Kugel, gestreckt, verformt und gedreht."""
    shape = bmesh.new()
    bmesh.ops.create_uvsphere(shape, u_segments=sides, v_segments=rings, radius=1)
    shape.transform(Matrix.Rotation(-math.pi / 2, 4, "X"))
    shape.transform(Matrix.Diagonal((*size, 1)))
    part.add(shape, material, center, turn, bend=bend)


def paint(rgb, length=1.0):
    """Farbe 0xRRGGBB für Punktfarben. length ist die Felllänge von 0 bis 1."""
    return (*(((c / 255 + 0.055) / 1.055) ** 2.4 if c > 10 else c / 3294 for c in (rgb >> 16, rgb >> 8 & 255, rgb & 255)), length)


def blend(a, b, t):
    t = min(1.0, max(0.0, t))
    t = t * t * (3 - 2 * t)
    return tuple(x + (y - x) * t for x, y in zip(a, b))


def inside(point, center, size, soft=0.12):
    """1 im Inneren einer gestreckten Kugel, 0 außerhalb, dazwischen weich."""
    d = math.sqrt(sum(((p - c) / s) ** 2 for p, c, s in zip(point, center, size)))
    return min(1.0, max(0.0, (1 + soft - d) / (2 * soft)))


def soft(part, eggs, material, tint=None, voxel=0.035, smooth=6, cuts=(), turn=None, move=(0, 0, 0)):
    """Verschmilzt Kugeln (Mitte, Größe, Drehung) zu einem weichen Körper. cuts sind Schnittebenen (Punkt, Richtung) für scharfe Farbkanten."""
    shape = bmesh.new()
    for center, size, *rotation in eggs:
        one = bmesh.new()
        bmesh.ops.create_uvsphere(one, u_segments=32, v_segments=20, radius=1)
        one.transform(Matrix.Translation(center) @ (rotation[0].to_4x4() if rotation else Matrix()) @ Matrix.Diagonal((*size, 1)))
        temp = bpy.data.meshes.new("temp")
        one.to_mesh(temp)
        shape.from_mesh(temp)
        bpy.data.meshes.remove(temp)
        one.free()
    mesh = bpy.data.meshes.new("soft")
    shape.to_mesh(mesh)
    shape.free()
    thing = bpy.data.objects.new("soft", mesh)
    bpy.context.scene.collection.objects.link(thing)
    remesh = thing.modifiers.new("r", "REMESH")
    remesh.mode, remesh.voxel_size = "VOXEL", voxel
    relax = thing.modifiers.new("s", "SMOOTH")
    relax.factor, relax.iterations = 0.5, smooth
    done = bpy.data.meshes.new_from_object(thing.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bpy.data.objects.remove(thing)
    shape = bmesh.new()
    shape.from_mesh(done)
    bpy.data.meshes.remove(done)
    for point, normal in cuts:
        bmesh.ops.bisect_plane(shape, geom=shape.verts[:] + shape.edges[:] + shape.faces[:], plane_co=point, plane_no=normal)
    part.add(shape, material, move, turn, tint=tint)


def pipe(part, points, radius, material, sides=14, steps=8, caps=True):
    """Rohr durch die Punkte, weich gebogen. radius ist eine Zahl oder je Punkt eine."""
    points = [Vector(p) for p in points]
    radii = radius if isinstance(radius, (list, tuple)) else [radius] * len(points)
    line = []
    for i in range(len(points) - 1):
        a, b, c, d = points[max(0, i - 1)], points[i], points[i + 1], points[min(len(points) - 1, i + 2)]
        for k in range(steps + (i == len(points) - 2)):
            t = k / steps
            place = 0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3)
            line.append((place, radii[i] + (radii[i + 1] - radii[i]) * t))
    loops, side = [], None
    for i, (place, r) in enumerate(line):
        along = (line[min(i + 1, len(line) - 1)][0] - line[max(i - 1, 0)][0]).normalized()
        if side is None:
            side = along.orthogonal().normalized()
        side = (side - along * side.dot(along)).normalized()
        up = along.cross(side)
        loops.append([tuple(place + (side * math.cos(b) + up * math.sin(b)) * r) for b in (2 * math.pi * k / sides for k in range(sides))])
    part.loft(loops, material)


def cap(part, center, radius, angle, direction, material, sides=28, rings=6):
    """Kugelkappe: Iris, Pupille, Glanzpunkt oder Lid auf einem Auge. angle ist der halbe Öffnungswinkel in Grad."""
    along = Vector(direction).normalized()
    side = along.orthogonal().normalized()
    up = along.cross(side)
    shape = bmesh.new()
    rows = []
    for i in range(1, rings + 1):
        a = math.radians(angle) * i / rings
        rows.append([shape.verts.new((along * math.cos(a) + (side * math.cos(b) + up * math.sin(b)) * math.sin(a)) * radius) for b in (2 * math.pi * k / sides for k in range(sides))])
    top = shape.verts.new(along * radius)
    for k in range(sides):
        shape.faces.new((top, rows[0][k], rows[0][(k + 1) % sides]))
        for a, b in zip(rows, rows[1:]):
            shape.faces.new((a[k], b[k], b[(k + 1) % sides], a[(k + 1) % sides]))
    shape.normal_update()
    if rows and next(iter(shape.faces)).normal.dot(along) < 0:
        bmesh.ops.reverse_faces(shape, faces=shape.faces)
    part.add(shape, material, center)


def eye(part, center, size, iris, look=(0, 0.1, 1), outer=36):
    """Großes Kullerauge mit farbiger Iris und Glanzpunkten."""
    look = Vector(look).normalized()
    egg(part, center, (size, size, size), "EyeWhite", rings=20, sides=32)
    cap(part, center, size * 1.008, outer + 3, look, "IrisRim")
    cap(part, center, size * 1.018, outer, look, iris)
    cap(part, center, size * 1.028, outer * 0.66, look, "Pupil")
    cap(part, center, size * 1.042, outer * 0.24, look + Vector((-0.24, 0.27, 0)), "Shine", 18, 3)
    cap(part, center, size * 1.042, outer * 0.12, look + Vector((0.24, -0.2, 0)), "Shine", 12, 2)


def star(radius, inner=0.5):
    return [(math.sin(math.pi * i / 5) * (radius if i % 2 == 0 else radius * inner), math.cos(math.pi * i / 5) * (radius if i % 2 == 0 else radius * inner))
            for i in range(10)]


def rounded(a, b, corner, y=0.0, steps=8):
    """Rechteck mit runden Ecken, halbe Breite a und halbe Tiefe b. corner = a = b ergibt einen Kreis."""
    points = []
    for quarter in range(4):
        cx, cz = ((a - corner, b - corner), (a - corner, corner - b), (corner - a, corner - b), (corner - a, b - corner))[quarter]
        for i in range(steps + 1):
            angle = math.pi / 2 * (quarter + i / steps)
            points.append((cx + math.sin(angle) * corner, y, cz + math.cos(angle) * corner))
    return points


def export(name, parts):
    bpy.ops.object.select_all(action="DESELECT")
    for part in parts:
        part.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, name + ".fbx"), use_selection=True, object_types={"MESH"},
                             apply_scale_options="FBX_SCALE_ALL", bake_space_transform=True, mesh_smooth_type="FACE", bake_anim=False, colors_type="SRGB")
    for part in parts:
        size = part.dimensions
        print(f"MODELL {name:8} {part.name:14} {len(part.data.polygons):6} Flächen  {size.x:.2f} x {size.z:.2f} x {size.y:.2f} m")
