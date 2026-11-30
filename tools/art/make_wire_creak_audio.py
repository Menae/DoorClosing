"""Synthesize the SYS-005 wire and roof sounds as 48 kHz mono PCM."""

import math
from pathlib import Path
import random
import struct
import wave

RATE = 48000
OUTPUT = Path(__file__).resolve().parents[2] / "Assets" / "ApartmentVisuals" / "Audio"


def write_pcm(name, samples, peak):
    amplitude = peak * 32767 / max(map(abs, samples))
    with wave.open(str(OUTPUT / name), "wb") as stream:
        stream.setparams((1, 2, RATE, 0, "NONE", "not compressed"))
        stream.writeframes(struct.pack(f"<{len(samples)}h", *(round(x * amplitude) for x in samples)))


def strain():
    duration = 2.8
    partials = [(99, .44), (223, .22), (557, .13), (1171, .07), (2153, .038)]
    samples = []
    for i in range(round(duration * RATE)):
        cycle = math.tau * i / (duration * RATE)
        grip = (.5 + .5 * math.sin(3 * cycle + .5 * math.sin(2 * cycle))) ** 3
        metal = sum(
            gain * math.sin(order * cycle + (2 + band) * math.sin(2 * cycle + band))
            for band, (order, gain) in enumerate(partials)
        )
        friction = math.sin(4971 * cycle + 8 * math.sin(671 * cycle))
        samples.append(metal * (.25 + .75 * grip) + .04 * grip * friction)
    return samples


def snap():
    rng = random.Random(505)
    transients = ((0, 1), (.021, .65), (.047, .32))
    resonances = ((213, .31, .10), (571, .29, .073), (1301, .17, .045), (2493, .12, .025))
    samples = []
    previous_noise = 0
    for i in range(round(.38 * RATE)):
        time = i / RATE
        noise = rng.uniform(-1, 1)
        edge = noise - .72 * previous_noise
        previous_noise = noise
        signal = 0
        for start, strength in transients:
            age = time - start
            if age < 0:
                continue
            ring = sum(
                gain * math.exp(-age / decay) * math.sin(math.tau * hz * age)
                for hz, gain, decay in resonances
            )
            signal += strength * min(1, age * 2500) * (ring + .42 * edge * math.exp(-age / .007))
        samples.append(signal * min(1, (.38 - time) / .035))
    return samples


def roof_drag():
    duration = 4.4
    count = round(duration * RATE)
    rng = random.Random(506)
    grain = [rng.uniform(-1, 1) for _ in range(count)]
    strokes = ((.12, .7, .075), (.31, .42, .041), (.53, 1, .063), (.81, .8, .066))
    samples = []
    for i, noise in enumerate(grain):
        position = i / count
        phase = math.tau * position
        drag = sum(
            strength * math.exp(-((min(abs(position - center), 1 - abs(position - center))) / width) ** 2)
            for center, strength, width in strokes
        )
        grit = .16 * (noise - grain[i - 5]) + .09 * (grain[i - 16] + grain[i - 27])
        scrape = math.sin(1178 * phase + 18 * math.sin(13 * phase))
        weight = math.sin(161 * phase + 4 * math.sin(5 * phase)) + .34 * math.sin(293 * phase)
        samples.append((.065 + drag) * (.46 * weight + .22 * grit + .12 * scrape))
    return samples


if __name__ == "__main__":
    write_pcm("WireCreakStrain.wav", strain(), .72)
    write_pcm("WireCreakSnap.wav", snap(), .82)
    write_pcm("WireCreakRoofDrag.wav", roof_drag(), .78)
