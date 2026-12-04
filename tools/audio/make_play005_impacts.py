"""Render two one-shot cues using only Python's standard library and the project's CC0 edits."""
import array
import math
from pathlib import Path
import sys
import wave

ROOT = Path(__file__).resolve().parents[2]
BANK = ROOT / "Assets/ApartmentVisuals/Audio/PLAY003"
OUT = ROOT / "Assets/Audio"
RATE = 32000


def layer(name, speed, cutoff):
    with wave.open(str(BANK / (name + ".wav")), "rb") as src:
        assert src.getnchannels() == 1 and src.getsampwidth() == 2 and src.getframerate() == RATE
        samples = array.array("h", src.readframes(src.getnframes()))
    if sys.byteorder != "little":
        samples.byteswap()
    result = []
    state = 0.0
    alpha = 1 - math.exp(-2 * math.pi * cutoff / RATE)
    for i in range(int((len(samples) - 1) / speed)):
        p = i * speed
        j = int(p)
        value = samples[j] + (p - j) * (samples[j + 1] - samples[j])
        state += alpha * (value - state)
        result.append(state)
    peak = max(map(abs, result))
    return [v / peak for v in result]


def render(name, layers, seconds, bass):
    bus = [0.] * int(RATE * seconds)
    for source, speed, cutoff, offset, gain in layers:
        for i, value in enumerate(layer(source, speed, cutoff), int(offset * RATE)):
            if i >= len(bus):
                break
            bus[i] += value * gain
    for i in range(len(bus)):
        t = i / RATE
        body = .48 * math.exp(-t * 8) * math.sin(2 * math.pi * (bass * t + .55 * (1 - math.exp(-t * 20))))
        bus[i] = (bus[i] + body) * min(1, t / .023) * min(1, (seconds - t) / .065)
    # Limit both peak and mean-square level before the authored source gain.
    rms = math.sqrt(sum(v * v for v in bus) / len(bus))
    gain = min(.48 / max(map(abs, bus)), .105 / rms)
    pcm = array.array("h", (round(v * gain * 32767) for v in bus))
    if sys.byteorder != "little":
        pcm.byteswap()
    with wave.open(str(OUT / (name + ".wav")), "wb") as dest:
        dest.setparams((1, 2, RATE, 0, "NONE", "not compressed"))
        dest.writeframes(pcm.tobytes())


if __name__ == "__main__":
    render("PillarImpact", [("ReturnThud", .72, 550, 0, .8),
                           ("ConcreteStep3", .68, 640, .02, .21)], .65, 61)
    render("RunawayClunk", [("BrakeClunk", .73, 920, 0, .84),
                           ("CeilingStrain", .8, 660, .055, .26)], .72, 78)
