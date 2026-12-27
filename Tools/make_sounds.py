"""Baut aus den ElevenLabs-Aufnahmen in Tools/SoundSources alle Geräusche des Spiels.

Aufruf:  blender -b --factory-startup -P Tools/make_sounds.py -- Tools/SoundSources Assets/Trunkd/Audio
(Blender bringt das Einlesen von MP3 und numpy schon mit.)

Leitidee: Alles klingt nach Aufziehspielzeug. Das Erkennungszeichen ist ein Zweiklang für "Trunk'd!":
DONK (Gummiball, tiefes C) - HÖNK (Clownshupe, zwei Oktaven höher). Alle Töne liegen in C-Dur.
"""
import functools
import sys
import wave

import aud
import numpy as np

SOURCE, TARGET = sys.argv[sys.argv.index("--") + 1:]
RATE = 44100
C3, C5, G5, C6, E6, G6, C7 = 130.81, 523.25, 783.99, 1046.5, 1318.5, 1568.0, 2093.0
rng = np.random.default_rng(7)


# ---------- Werkzeug ----------

def load(name, start=0.0, end=None, low=40, high=16000):
    sound = aud.Sound(f"{SOURCE}/{name}.mp3")
    data = np.asarray(sound.data()).astype(np.float64)
    data = data.mean(1) if data.ndim > 1 else data
    if sound.specs[0] != RATE:
        data = np.interp(np.arange(int(len(data) * RATE / sound.specs[0])) * sound.specs[0] / RATE, np.arange(len(data)), data)
    data = band(data, low, high)[int(start * RATE):int(end * RATE) if end else None]
    return data / np.abs(data).max()


def fast(count):
    """Nächste Zweierpotenz, dafür ist die Fouriertransformation am schnellsten."""
    return 1 << int(np.ceil(np.log2(count)))


def band(data, low, high):
    size = fast(len(data) + 2000)
    f = np.fft.rfftfreq(size, 1 / RATE)
    return np.fft.irfft(np.fft.rfft(data, size) * (1 / (1 + (f / high) ** 6)) * ((f / low) ** 4 / (1 + (f / low) ** 4)), size)[:len(data)]


def fade(data, attack=0.002, release=0.05):
    data = data.copy()
    a, r = max(1, int(attack * RATE)), min(len(data) // 2, int(release * RATE))
    data[:a] *= np.linspace(0, 1, a)
    data[-r:] *= np.cos(np.linspace(0, np.pi / 2, r)) ** 2
    return data


def cut(data, threshold=0.06, release=0.05):
    """Schneidet Stille am Anfang und Ende weg."""
    first = max(0, np.argmax(np.abs(data) > threshold * np.abs(data).max()) - int(0.004 * RATE))
    data = data[first:]
    level = np.sqrt(np.convolve(data ** 2, np.ones(882) / 882, "same"))
    return fade(data[:len(data) - np.argmax(level[::-1] > 0.012 * level.max())], release=release)


def pitched(data, ratio):
    """Spielt schneller oder langsamer ab; ratio ist eine Zahl oder eine Funktion der Zeit in Sekunden."""
    size = fast(len(data) + 200)
    fine = np.fft.irfft(np.fft.rfft(data, size), size * 4)[:len(data) * 4] * 4
    if callable(ratio):
        steps = ratio(np.arange(int(8 * RATE)) / RATE)
        position = np.concatenate([[0], np.cumsum(steps)[:-1]])
    else:
        position = np.arange(int(len(data) / ratio)) * ratio
    position = position[position < len(data) - 2]
    return np.interp(position * 4, np.arange(len(fine)), fine)


def tone_of(data, low, high):
    """Grundton in Hz, auf Bruchteile genau."""
    size = 1 << 19
    spectrum = np.abs(np.fft.rfft(data * np.hanning(len(data)), size))
    f = np.fft.rfftfreq(size, 1 / RATE)
    inside = (f > low) & (f < high)
    return f[inside][np.argmax(spectrum[inside])]


def mix(*parts):
    """Teile als (Sekunde, Lautstärke, Daten)."""
    out = np.zeros(max(int(t * RATE) + len(d) for t, _, d in parts))
    for t, gain, d in parts:
        out[int(t * RATE):int(t * RATE) + len(d)] += gain * d
    return out


def loudness(data):
    """Lauteste 100 ms, tiefe Töne schwächer gewichtet, weil man sie leiser hört."""
    heard = band(np.pad(data, 4410), 180, 14000)
    return np.sqrt(np.convolve(heard ** 2, np.ones(4410) / 4410, "same").max())


def save(name, data, peak=0.9, level=None):
    """Bringt den Klang auf die gewünschte Lautheit; Spitzen über peak werden weich begrenzt."""
    data = data / np.abs(data).max()
    gain = peak if level is None else level / loudness(data)
    data = data * gain
    if np.abs(data).max() > peak:
        knee = 0.6 * peak
        over = np.abs(data) > knee
        data[over] = np.sign(data[over]) * (knee + (peak - knee) * np.tanh((np.abs(data[over]) - knee) / (peak - knee)))
    with wave.open(f"{TARGET}/{name}.wav", "wb") as file:
        file.setnchannels(1)
        file.setsampwidth(2)
        file.setframerate(RATE)
        file.writeframes((data * 32767).astype("<i2").tobytes())
    print(f"SND {name:9} {len(data) / RATE:5.2f}s  spitze {np.abs(data).max():.2f}  laut {loudness(data):.3f}")


def even(data, window=0.2):
    """Gleicht Lautstärkeschwankungen aus."""
    k = int(window * RATE)
    shape = np.hanning(k) / np.hanning(k).sum()
    level = np.sqrt(np.convolve(np.pad(data ** 2, k, "reflect"), shape, "same")[k:-k])
    return data / (level + 0.05 * level.max())


def seamless(data, overlap=0.08, shortest=0.5):
    """Endlosschleife: sucht die Stelle, an der sich die Schwingung am besten wiederholt, und blendet dort über."""
    x = int(overlap * RATE)
    head = data[:x]
    size = fast(len(data) + x)
    match = np.fft.irfft(np.fft.rfft(data, size) * np.conj(np.fft.rfft(head, size)))[:len(data) - x]
    energy = np.sqrt(np.convolve(data ** 2, np.ones(x), "valid"))[:len(match)] * np.sqrt((head ** 2).sum())
    match = match / (energy + 1e-9)
    match[:int(shortest * RATE)] = -1
    length = int(np.argmax(match))
    alike = max(0.0, match[length])
    t = np.linspace(0, 1, x)
    blend = data[length:length + x] * (1 - t) + head * t
    blend /= np.sqrt((1 - t) ** 2 + t ** 2 + 2 * alike * t * (1 - t))
    out = data[:length].copy()
    out[:x] = blend
    print(f"SND   Schleife {length / RATE:.2f}s, Naht passt zu {alike:.2f}")
    return out


def texture(data, length, grain=0.16):
    """Endloses Geräusch ohne hörbare Wiederholung: setzt zufällige Schnipsel phasenrichtig aneinander."""
    size = int(grain * RATE)
    half = size // 2
    rise = np.sin(np.linspace(0, np.pi / 2, half)) ** 2
    out = data[:size].copy()
    while len(out) < (length + 1) * RATE:
        tail = out[-half:]
        start = int(rng.integers(0, len(data) - size - 1200))
        window = data[start:start + 1200 + half]
        match = np.correlate(window, tail, "valid")
        start += int(np.argmax(match))
        out[-half:] = tail * (1 - rise) + data[start:start + half] * rise
        out = np.concatenate([out, data[start + half:start + size]])
    return seamless(out, 0.1, length)


# ---------- Instrumente ----------

piano_raw = load("piano_0", low=600)
piano_tone = tone_of(piano_raw, 900, 1200)
honk_raw = load("honk_1", 0.20, 0.88, low=300)
honk_tone = tone_of(honk_raw, 850, 1100)
kazoo_raw = load("kazoo_2", 0.15, 1.25, low=150)
kazoo_tone = tone_of(kazoo_raw, 250, 340)
donk_raw = load("donk_3", low=50)
donk_tone = tone_of(donk_raw[:int(0.3 * RATE)], 90, 170)
ball = cut(load("boink_3", low=60))
squeak = cut(load("dog_0", 0.0, 0.5, low=500))
tick_raw = load("wind_2", low=700)
print(f"SND Grundtöne: Klavier {piano_tone:.1f}, Hupe {honk_tone:.1f}, Kazoo {kazoo_tone:.1f}, Donk {donk_tone:.1f}")


def pluck(freq, length=0.6):
    note = pitched(piano_raw, freq / piano_tone)[:int(length * RATE)]
    return fade(note / np.abs(note).max(), 0.0008, length * 0.6)


@functools.lru_cache
def honk(freq, length=0.45, scoop=3.0, droop=1.5):
    """Hupe mit Kazoo darunter: rutscht von unten in den Ton und sackt am Ende ab, darum klingt sie frech."""
    def bend(t):
        return 2 ** ((-scoop * np.exp(-t / 0.03) - droop * np.clip((t - length + 0.12) / 0.12, 0, 1.5) ** 2) / 12)
    parts = []
    for raw, tone, gain in ((honk_raw, honk_tone, 1.0), (kazoo_raw, kazoo_tone, 0.55)):
        note = pitched(raw, lambda t: bend(t) * freq / tone)
        if len(note) < length * RATE:  # hohe Töne sind sonst zu kurz
            note = pitched(texture(raw, 2.0), lambda t: bend(t) * freq / tone)
        note = note[:int(length * RATE)]
        parts.append((0, gain, fade(note / np.abs(note).max(), 0.006, 0.09)))
    out = mix(*parts)
    return out / np.abs(out).max()


@functools.lru_cache
def donk(freq=C3):
    low = fade(pitched(donk_raw, freq / donk_tone)[:int(0.42 * RATE)], 0.001, 0.2)
    out = mix((0, 1.0, low), (0, 0.55, ball))
    return out / np.abs(out).max()


def tick(index=0, ratio=1.0):
    """Ein einzelner Zahnradklick aus der Aufnahme des Aufziehschlüssels."""
    return fade(pitched(ticks[index % len(ticks)], ratio), 0.0005, 0.02)


def find_ticks():
    level = np.convolve(np.abs(tick_raw), np.ones(220) / 220, "same")
    found = []
    limit = 0.25 * level.max()
    while level.max() > limit:
        i = int(np.argmax(level))
        found.append(i)
        level[max(0, i - 1800):i + 1800] = 0
    found.sort()
    return [t / np.abs(t).max() for t in (tick_raw[max(0, i - 300):i + 1500] for i in found)]


ticks = find_ticks()


def ratchet(length, first, last, ratio=1.0):
    """Aufziehen: Klicks mit wachsendem oder fallendem Tempo (Klicks pro Sekunde)."""
    parts, t, i = [], 0.0, 0
    while t < length:
        parts.append((t, 0.75 + 0.25 * rng.random(), tick(i, ratio * (1 + 0.12 * t / length))))
        t += 1 / (first + (last - first) * t / length)
        i += 1
    return mix(*parts)


# ---------- Erkennungszeichen ----------

def signature(gap=0.24, length=0.5):
    """DONK - HÖNK."""
    return mix((0, 1.0, donk()), (gap, 0.8, honk(C5, length)))


save("Logo", mix(
    (0.0, 0.35, ratchet(0.55, 14, 30)),
    (0.55, 0.40, pluck(C5)), (0.65, 0.42, pluck(659.3)), (0.75, 0.44, pluck(G5)), (0.85, 0.50, pluck(C6, 0.9)),
    (1.12, 1.0, signature(0.26, 0.62)),
    (1.38, 0.28, pluck(E6)), (1.38, 0.28, pluck(G6)), (1.47, 0.30, pluck(C7, 0.9))), level=0.20)
save("Point", mix((0, 1.0, signature(0.22, 0.42)), (0.22, 0.30, pluck(C6)), (0.30, 0.30, pluck(E6)), (0.38, 0.32, pluck(G6, 0.8))), level=0.20)
beat = 0.21
fanfare = [(0, 392.0, .8), (1, C5, .8), (2, 659.3, .8), (3, G5, 1.7), (5, 659.3, .8), (6, G5, 2.2)]
save("Victory", mix(
    *[(b * beat, 0.62, honk(f, n * beat, 1.5, 0.6)) for b, f, n in fanfare],
    *[(b * beat, 0.45, donk(f)) for b, f in ((0, 98.0), (3, C3), (6, 98.0))],
    *[(b * beat, 0.22, pluck(f * 2)) for b, f, _ in fanfare],
    (9.4 * beat, 1.0, donk()), (10.6 * beat, 0.7, honk(C5, 0.85)), (10.6 * beat, 0.4, honk(659.3, 0.85)), (10.6 * beat, 0.35, honk(G5, 0.85)),
    *[((10.6 + 0.35 * i) * beat, 0.24, pluck(f, 0.9)) for i, f in enumerate((C6, E6, G6, C7))],
    (0, 0.15, ratchet(0.5, 20, 26))), level=0.20)

# ---------- Menü und Ablauf ----------

save("Select", mix((0, 1.0, pluck(C5, 0.28)), (0, 0.25, tick(1))), peak=0.7, level=0.12)
save("Confirm", mix((0, 0.8, donk(C3 * 2)), (0, 0.25, pluck(G5)), (0.09, 0.75, pluck(C6, 0.5))), peak=0.8, level=0.14)
save("Beep", mix((0, 1.0, pluck(G5, 0.5)), (0, 0.5, donk(196.0)), (0, 0.3, tick(2)), (0.12, 0.2, tick(3)), (0.24, 0.15, tick(4))), level=0.17)
save("Go", mix((0, 0.40, cut(load("nitro_1", low=300))), (0.02, 0.8, donk()), (0.06, 0.8, honk(C5, 0.5)), (0.06, 0.3, pluck(C6, 0.8))), level=0.20)
save("Key", mix((0, 0.55, ratchet(0.42, 18, 40)), *[(0.12 + 0.085 * i, 0.55, pluck(f, 0.7)) for i, f in enumerate((C5 * 2, E6, G6, C7))]), level=0.15)

# ---------- Treffer ----------

boom = cut(load("crash_2"))
save("Crash", mix((0, 1.0, boom), (0.0, 0.75, cut(load("crash_1", low=60))), (0.01, 0.9, donk()), (0.03, 0.22, pitched(squeak, 0.8))), level=0.26)
whistle = cut(load("fly_1", 0.2, low=300))
save("Fly", mix((0, 0.9, honk(C5, 0.55, 4.0, 2.5)), (0.05, 0.6, whistle), (0.0, 0.35, cut(load("nitro_2", low=200)))), level=0.20)
for i, (hit, ratio) in enumerate((("boink_3", 1.0), ("boink_2", 1.0), ("thud_1", 0.9))):
    chirp = fade(pitched(squeak, (1.0, 1.18, 0.86)[i])[:int(0.13 * RATE)], 0.004, 0.08)
    save(f"Thud{i}", mix((0, 1.0, pitched(cut(load(hit, low=55)), ratio)), (0, 0.45, fade(pitched(donk_raw, 0.9 + 0.1 * i)[:int(0.25 * RATE)], 0.001, 0.15)), (0.02, 0.20, chirp)), level=0.19)
for i, name in enumerate(("graze_0", "graze_2", "graze_1")):
    save(f"Graze{i}", cut(load(name, low=150), 0.1), peak=0.8, level=0.15)
for i, name in enumerate(("blocks_0", "blocks_1", "blocks_3")):
    save(f"Blocks{i}", mix((0, 1.0, cut(load(name, low=200), 0.12)), (0, 0.35, donk(165.0))), level=0.17)

# ---------- Gegenstände ----------

save("Boing", mix((0, 1.0, cut(load("boing_1", low=70))), (0, 0.3, donk(165.0))), level=0.19)
save("Toast", mix((0, 1.0, cut(load("toast_3", low=120))), (0.05, 0.5, pluck(C6, 0.7)), (0.05, 0.25, pluck(E6, 0.7))), level=0.17)
for i, name in enumerate(("foam_1", "foam_0", "foam_3")):
    save(f"Foam{i}", cut(load(name, low=200), 0.1), peak=0.7, level=0.11)
toot = load("toot_1", 0.12, 1.2, low=200)
toot_tone = tone_of(toot, 700, 850)
def whistle_chord(length):
    """Spielzeuglok: C-Dur aus einer einzigen Pfeife."""
    return mix(*[(0, gain, fade(pitched(toot, f / toot_tone)[:int(length * RATE)], 0.012, 0.09)) for f, gain in ((C5, 0.7), (659.3, 0.6), (G5, 0.8))])
save("Toot", mix((0, 0.9, whistle_chord(0.16)), (0.24, 1.0, whistle_chord(0.52))), level=0.16)
for i, (name, note) in enumerate((("ding_3", C6), ("ding_2", E6), ("ding_3", G6))):
    save(f"Ding{i}", mix((0, 0.8, cut(load(name, low=200))), (0, 0.7, pluck(note, 0.6)), (0, 0.35, pluck(note * 2, 0.4)), (0, 0.4, donk(196.0))), level=0.17)
for i, ratio in enumerate((2.1, 2.4)):
    knock = fade(pitched(cut(load("blocks_3", low=250), 0.12), ratio)[:int(0.09 * RATE)], 0.0005, 0.07)
    save(f"Clack{i}", mix((0, 1.0, knock), (0, 0.5, tick(i, 1.3))), peak=0.8, level=0.13)
save("Scratch", mix((0, 1.0, cut(load("scratch_1", low=200), 0.1)), (0.02, 0.25, pitched(squeak, 0.9))), peak=0.8, level=0.14)
down = cut(load("fall_3", 0.0, 1.45, low=300))
save("Fall", mix((0, 0.8, down), (len(down) / RATE - 0.05, 0.9, cut(load("land_3", low=60))), (len(down) / RATE - 0.05, 0.6, donk()), (len(down) / RATE + 0.02, 0.2, squeak)), level=0.18)
for i, name in enumerate(("cheer_1", "cheer_0")):
    save(f"Cheer{i}", cut(load(name, low=180), release=0.3), peak=0.85, level=0.19)

# ---------- Figuren: erschrocken und siegesfroh, in der Reihenfolge der Spieler ----------

voices = (("bullO_0", 0, None, 80), ("pengO_2", 0, 0.55, 250), ("frogO_2", 0, None, 200), ("duckO_3", 0, None, 200))
for i, (name, a, b, low) in enumerate(voices):
    save(f"Ouch{i}", cut(load(name, a, b, low), 0.08, 0.12), level=0.20)
for i, (name, low) in enumerate((("bullY_1", 80), ("pengY_0", 250), ("frogY_3", 200), ("duckY_0", 200))):
    save(f"Laugh{i}", cut(load(name, low=low), 0.08, 0.12), level=0.20)

# ---------- Auto ----------

save("Nitro", mix((0, 1.0, cut(load("nitro_2", low=60))), (0.03, 0.55, fade(load("jet_1", 0.6, 1.3, low=80), 0.01, 0.5)), (0, 0.4, donk(98.0))), level=0.19)
save("Land", mix((0, 1.0, cut(load("land_3", low=60))), (0, 0.4, donk(110.0)), (0.03, 0.16, fade(pitched(squeak, 1.1)[:int(0.12 * RATE)], 0.004, 0.08))), level=0.16)
save("Splash", mix((0, 1.0, cut(load("splash_1", low=160))), (0.02, 0.7, cut(load("splash_3", low=160)))), peak=0.8, level=0.16)

# Motor: tief gebrummtes Kazoo ("brumm, brumm"), darüber das Uhrwerk mit 12 Klicks pro Sekunde
hum = seamless(pitched(even(kazoo_raw), 98.0 / kazoo_tone), 0.15, 1.8)
motor_length = len(hum)
clicks = np.zeros(motor_length)
count = int(round(12 * motor_length / RATE))
for i in range(count):
    at = int(i * motor_length / count)
    t = band(np.pad(tick(i, 0.7), 400), 300, 5000)
    clicks[(at + np.arange(len(t))) % motor_length] += t * (1.0 if i % 4 == 0 else 0.6)
wobble = 1 + 0.18 * np.sin(2 * np.pi * np.arange(motor_length) * (count // 4) / motor_length)
save("Motor", band(np.tile(hum / np.abs(hum).max(), 3), 60, 2600)[motor_length:2 * motor_length] * wobble + 0.45 * clicks / np.abs(clicks).max(), 0.8, 0.24)

save("Skid", texture(even(load("skid_2", 0.04, 0.94, low=500, high=7000), 0.12), 2.6), 0.8, 0.30)
save("Jet", texture(even(load("jet_1", 0.2, 2.9, low=70, high=6000), 0.35), 2.6, 0.4), 0.8, 0.28)
save("Sand", texture(even(load("sand_2", 0.1, 1.95, low=350, high=9000), 0.25), 2.6, 0.3), 0.8, 0.28)
