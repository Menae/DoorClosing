"""SYS-004. Generate two original, wordless mono loops without recording a voice."""
import array
import math
from pathlib import Path
import random
import wave

RATE = 22050
OUT = Path(__file__).resolve().parents[2] / "Assets/ApartmentVisuals/Audio"


def write(name, samples):
    peak = max(abs(x) for x in samples)
    pcm = array.array("h", (round(x / peak * 23400) for x in samples))
    with wave.open(str(OUT / (name + ".wav")), "wb") as wav:
        wav.setparams((1, 2, RATE, 0, "NONE", ""))
        wav.writeframes(pcm.tobytes())


def television():
    # Two voices taking turns, built from glottal harmonics and changing vowel resonances.
    rng = random.Random(805)
    buf = [0.] * (RATE * 12)
    for start, length, pitch in [(0.34, 3.2, 113), (3.9, 2.15, 178), (6.6, 1.8, 121), (8.9, 2.6, 161)]:
        t = start
        while t < start + length - .35:
            duration = rng.uniform(.12, .29)
            f = pitch * rng.uniform(.92, 1.12)
            f1, f2 = rng.choice([(690, 1190), (400, 1590), (495, 880), (350, 1280)])
            harmonics = [(n, (.80 * math.exp(-((n*f-f1)/170)**2)
                              + .32 * math.exp(-((n*f-f2)/230)**2) + .12) / math.sqrt(n))
                         for n in range(1, 18)]
            phase = 0.
            for i in range(int(duration * RATE)):
                u = i / (duration * RATE)
                phase += math.tau * f * (1.05 - .12 * u) / RATE
                env = math.sin(math.pi * u)**.68
                buf[int(t * RATE) + i] += env * sum(g * math.sin(n*phase) for n, g in harmonics)
            t += duration + rng.uniform(.012, .085)
    return buf


def kitchen():
    # Ceramic and cutlery impacts followed by a few cloth-soled steps on the raised floor.
    rng = random.Random(305)
    buf = [0.] * (RATE * 12)
    for t, f, step in [(1.2, 820, False), (1.43, 1170, False), (2.6, 760, False),
                       (4.65, 92, True), (5.23, 77, True), (5.81, 89, True),
                       (7.6, 1030, False), (7.78, 730, False), (9.68, 81, True), (10.29, 88, True)]:
        noise = 0.
        for i in range(RATE // 2):
            s = i / RATE
            noise = .92 * noise + .08 * rng.uniform(-1, 1)
            if step:
                sound = (.65 * math.sin(math.tau * f * s) + 2.2 * noise) * math.exp(-23 * s)
            else:
                sound = sum(math.sin(math.tau * f * ratio * s) / (j + 1) * math.exp(-(14 + j*6)*s)
                            for j, ratio in enumerate([1, 1.46, 2.37]))
            buf[int(t * RATE) + i] += sound * min(1., s * 580)
    return buf


if __name__ == "__main__":
    write("OtherHomeTV", television())
    write("OtherHomeKitchen", kitchen())
