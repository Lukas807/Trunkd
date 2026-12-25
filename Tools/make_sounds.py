"""Erzeugt alle Spielsounds rein rechnerisch, ohne fremde Aufnahmen. Braucht numpy.
Aufruf im Projektordner: python Tools/make_sounds.py"""
import os
import wave
import numpy as np

RATE = 44100
OUT = os.path.join("Assets", "Trunkd", "Audio")
rng = np.random.default_rng(4)


def t(sec):
    return np.arange(int(RATE * sec)) / RATE


def sweep(sec, start, end, shape=1.0):
    """Sinus, dessen Tonhöhe von start nach end gleitet."""
    x = t(sec)
    freq = start + (end - start) * (x / sec) ** shape
    return np.sin(2 * np.pi * np.cumsum(freq) / RATE)


def decay(sec, speed):
    return np.exp(-speed * t(sec))


def noise(sec, low, high):
    """Rauschen, begrenzt auf einen Frequenzbereich."""
    n = int(RATE * sec)
    spectrum = np.fft.rfft(rng.standard_normal(n))
    freqs = np.fft.rfftfreq(n, 1 / RATE)
    spectrum[(freqs < low) | (freqs > high)] = 0
    signal = np.fft.irfft(spectrum, n)
    return signal / np.max(np.abs(signal))


def mix(sec, *layers):
    """layers: (Startzeit, Lautstärke, Signal)"""
    out = np.zeros(int(RATE * sec))
    for start, volume, signal in layers:
        i = int(RATE * start)
        n = min(len(signal), len(out) - i)
        out[i:i + n] += volume * signal[:n]
    return out


def tone(freq, sec, speed=6.0):
    """Runder Spielzeug-Ton mit etwas Obertönen."""
    x = t(sec)
    wave_ = sum(np.sin(2 * np.pi * freq * k * x) / k ** 2 for k in (1, 2, 3, 5))
    return wave_ * np.exp(-speed * x)


def save(name, signal, peak=0.85):
    signal = np.tanh(1.4 * signal / np.max(np.abs(signal)))
    signal *= peak / np.max(np.abs(signal))
    fade = min(len(signal) // 4, int(RATE * 0.012))
    signal[-fade:] *= np.linspace(1, 0, fade)
    signal[:60] *= np.linspace(0, 1, 60)
    with wave.open(os.path.join(OUT, name + ".wav"), "wb") as f:
        f.setnchannels(1)
        f.setsampwidth(2)
        f.setframerate(RATE)
        f.writeframes((signal * 32767).astype("<i2").tobytes())


os.makedirs(OUT, exist_ok=True)

save("Bump", mix(0.3, (0, 1, sweep(0.3, 170, 55) * decay(0.3, 16)), (0, 0.5, noise(0.12, 300, 3000) * decay(0.12, 40))))
save("Boing", mix(0.5, (0, 1, np.sin(2 * np.pi * np.cumsum(230 + 190 * t(0.5) + 45 * np.sin(2 * np.pi * 17 * t(0.5))) / RATE) * decay(0.5, 7))))
save("Crash", mix(0.9, (0, 1, sweep(0.5, 130, 38) * decay(0.5, 8)), (0, 0.9, noise(0.6, 200, 6000) * decay(0.6, 11)),
                  *[(0.02 + i * 0.035, 0.25, tone(f, 0.4, 14)) for i, f in enumerate((1310, 1730, 990, 2210))]))
save("Pop", mix(0.22, (0, 1, sweep(0.12, 280, 1150, 0.6) * decay(0.12, 14)), (0, 0.35, noise(0.03, 1500, 9000) * decay(0.03, 90))))
rise = np.linspace(0, 1, int(RATE * 0.42)) ** 1.6
save("Suck", mix(0.45, (0, 0.8, noise(0.42, 500, 5000) * rise), (0, 0.6, sweep(0.42, 180, 1300, 1.8) * rise)))
save("Slam", mix(0.55, (0, 1, sweep(0.35, 210, 48) * decay(0.35, 14)), (0, 0.8, noise(0.2, 400, 7000) * decay(0.2, 30)),
                 (0.01, 0.35, tone(415, 0.5, 9)), (0.01, 0.25, tone(633, 0.5, 11))))
save("Thump", mix(0.24, (0, 1, sweep(0.22, 240, 80) * decay(0.22, 18)), (0, 0.3, tone(520, 0.2, 25))))
save("Explosion", mix(1.7, (0, 1, sweep(1.2, 120, 26, 0.5) * decay(1.2, 3.5)), (0, 1, noise(1.6, 40, 2600) * decay(1.6, 4)),
                      (0, 0.6, noise(0.12, 1500, 12000) * decay(0.12, 35)),
                      *[(0.25 + 0.09 * i, 0.16, tone(f, 0.5, 9)) for i, f in enumerate((1047, 1319, 1568, 2093, 1760, 2637))]))
save("Land", mix(0.35, (0, 1, sweep(0.3, 150, 45) * decay(0.3, 13)), (0, 0.4, noise(0.15, 200, 2500) * decay(0.15, 25))))
# Jubel: viele Stimmen, die leicht versetzt "wooo" rufen, dazu Rauschen als Menge
crowd = [(0, 0.5, noise(2.6, 500, 2600) * np.sin(np.pi * np.linspace(0, 1, int(RATE * 2.6)) ** 0.5) ** 2)]
for _ in range(45):
    length = rng.uniform(0.8, 1.9)
    x = t(length)
    pitch = rng.uniform(190, 520) * (1 + 0.25 * np.sin(np.pi * x / length)) * (1 + 0.012 * np.sin(2 * np.pi * rng.uniform(4, 7) * x))
    phase = 2 * np.pi * np.cumsum(pitch) / RATE
    voice = sum(np.sin(k * phase) / k ** 1.5 for k in range(1, 6))
    crowd.append((rng.uniform(0, 0.6), 0.055, voice * np.sin(np.pi * x / length) ** 0.7))
save("Cheer", mix(2.7, *crowd), 0.6)
save("Beep", tone(523.25, 0.28, 12), 0.6)
save("Go", mix(0.6, (0, 1, tone(1046.5, 0.6, 6)), (0, 0.6, tone(1318.5, 0.6, 6))), 0.7)
save("Point", mix(0.9, *[(i * 0.09, 0.8, tone(f, 0.6, 6)) for i, f in enumerate((523.25, 659.25, 783.99, 1046.5))]), 0.7)
save("Victory", mix(2.2, *[(s, 0.7, tone(f, d, 3.5)) for s, f, d in (
    (0, 523.25, .4), (.14, 523.25, .4), (.28, 523.25, .4), (.42, 783.99, .9), (.42, 659.25, .9), (.8, 698.46, .5),
    (.98, 783.99, .5), (1.16, 1046.5, 1.0), (1.16, 783.99, 1.0), (1.16, 659.25, 1.0))]), 0.75)

for file in sorted(os.listdir(OUT)):
    if file.endswith(".wav"):
        with wave.open(os.path.join(OUT, file)) as f:
            data = np.frombuffer(f.readframes(f.getnframes()), "<i2") / 32768
            print(f"{file:14} {len(data) / RATE:4.2f}s  Spitze {np.max(np.abs(data)):.2f}  RMS {np.sqrt(np.mean(data ** 2)):.2f}")
