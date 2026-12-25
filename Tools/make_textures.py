"""Rechnet die Texturen für Holzboden, Bauklotzholz und Teppich aus. Aufruf im Projektordner:
blender -b --factory-startup -P Tools/make_textures.py
Alle Bilder lassen sich nahtlos kacheln."""
import os
import bpy
import numpy as np

OUT = os.path.join(os.getcwd(), "Assets", "Trunkd", "Textures")
os.makedirs(OUT, exist_ok=True)
rng = np.random.default_rng(3)


def noise(size, cells_x, cells_y):
    """Weiches, kachelbares Rauschen von 0 bis 1."""
    grid = rng.random((cells_y, cells_x))
    x, y = np.arange(size) * cells_x / size, np.arange(size) * cells_y / size
    ix, iy = x.astype(int), y.astype(int)
    fx, fy = x - ix, y - iy
    fx, fy = fx * fx * (3 - 2 * fx), (fy * fy * (3 - 2 * fy))[:, None]
    a, b = grid[np.ix_(iy, ix)], grid[np.ix_(iy, (ix + 1) % cells_x)]
    c, d = grid[np.ix_((iy + 1) % cells_y, ix)], grid[np.ix_((iy + 1) % cells_y, (ix + 1) % cells_x)]
    return (a * (1 - fx) + b * fx) * (1 - fy) + (c * (1 - fx) + d * fx) * fy


def save(name, rgb):
    height, width = rgb.shape[:2]
    image = bpy.data.images.new(name, width, height)
    pixels = np.ones((height, width, 4), np.float32)
    pixels[..., :3] = np.clip(rgb, 0, 1)
    image.pixels.foreach_set(pixels.ravel())
    image.filepath_raw, image.file_format = os.path.join(OUT, name + ".png"), "PNG"
    image.save()
    print("TEXTUR", name, rgb.shape)


def grain(size, stretch=1):
    wave = noise(size, 3, 14 * stretch) * 5 + noise(size, 6, 60 * stretch) * 1.2
    rings = 0.5 + 0.5 * np.sin(wave * 2 * np.pi)
    return 0.55 * rings + 0.3 * noise(size, 8, 256) + 0.15 * noise(size, 32, 512)


def planks(size=2048, rows=6, joints=2):
    dark, light = np.array([0.50, 0.25, 0.115]), np.array([0.80, 0.48, 0.25])
    fibre = grain(size)
    y, x = np.mgrid[0:size, 0:size]
    row = y * rows // size
    shift = (rng.random(rows) * size).astype(int)[row]
    column = ((x + shift) % size) * joints // size
    tone = rng.random((rows, joints))[row, column]
    wood = np.zeros((size, size))
    for r in range(rows):
        part = slice(r * size // rows, (r + 1) * size // rows)
        wood[part] = np.roll(fibre, int(rng.integers(size)), axis=1)[part]
    mix = (0.42 + 0.42 * tone + 0.26 * (wood - 0.5))[..., None]
    rgb = dark * (1 - mix) + light * mix
    edge_y = np.minimum(y % (size / rows), size / rows - y % (size / rows))
    edge_x = np.minimum((x + shift) % (size / joints), size / joints - (x + shift) % (size / joints))
    gap = np.clip(np.minimum(edge_y, edge_x) / 5.0, 0, 1)[..., None]
    return rgb * (0.25 + 0.75 * gap)


save("Planks", planks())
soft = grain(512)[..., None]
save("Grain", np.array([1.0, 0.98, 0.95]) * (0.80 + 0.20 * soft))
fuzz = 0.45 * noise(512, 256, 256) + 0.35 * noise(512, 90, 90) + 0.2 * noise(512, 12, 12)
save("Fuzz", np.repeat((0.84 + 0.16 * fuzz)[..., None], 3, axis=2))
height = 0.6 * noise(512, 200, 200) + 0.4 * noise(512, 64, 64)
dx, dy = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * 1.4, (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * 1.4
length = np.sqrt(dx ** 2 + dy ** 2 + 1)
save("FuzzNormal", np.stack([-dx / length, -dy / length, 1 / length], 2) * 0.5 + 0.5)


# ---------- Spielfelder ----------

def tiles(size, count, gap, soft=3.0):
    """Fugen zwischen Kacheln: 0 in der Fuge, 1 auf der Kachel."""
    step = size / count
    line = np.arange(size) % step
    edge = np.minimum(line, step - line)
    ramp = np.clip((edge - gap) / soft, 0, 1)
    return np.minimum(ramp[None, :], ramp[:, None])


y, x = np.mgrid[0:512, 0:512]
joint = tiles(512, 2, 2)[..., None]
save("TilesLight", np.array([0.10, 0.46, 0.49]) * joint + np.array([0.72, 0.86, 0.86]) * (1 - joint))
fine, coarse = 1 - tiles(1024, 2, 2, 2.0), 1 - tiles(1024, 10, 0.2, 1.0)
lines = np.clip(fine + 0.16 * coarse, 0, 1)[..., None]
save("Grid", np.array([0.02, 0.33, 0.30]) * (1 - lines) + np.array([0.55, 0.95, 0.78]) * lines)
grit = 0.5 * noise(512, 256, 256) + 0.3 * noise(512, 60, 60) + 0.2 * noise(512, 9, 9)
save("Sand", np.repeat((0.80 + 0.20 * grit)[..., None], 3, axis=2))
height = 1.0 * noise(512, 220, 220) + 1.6 * noise(512, 50, 50) + 2.4 * noise(512, 14, 14)
dx, dy = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * 1.1, (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * 1.1
length = np.sqrt(dx ** 2 + dy ** 2 + 1)
save("SandNormal", np.stack([-dx / length, -dy / length, 1 / length], 2) * 0.5 + 0.5)


# ---------- Zielscheibe für die Rundenpunkte ----------

y, x = (np.mgrid[0:128, 0:128] - 63.5) / 62
r = np.sqrt(x * x + y * y)[..., None]
band = lambda edge: np.clip((edge - r) * 40, 0, 1)
red, cream = np.array([0.88, 0.22, 0.16]), np.array([1.0, 0.95, 0.87])
target = cream * np.ones((128, 128, 3))
for edge, color in ((0.86, red), (0.58, cream), (0.32, red)):
    target = target * (1 - band(edge)) + color * band(edge)
OUT = os.path.join(os.getcwd(), "Assets", "Trunkd", "Icon")
save("Target", target)
