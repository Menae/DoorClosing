"""Render PLAY-003 from the leader's local manifest. Run with Python, numpy and ffmpeg."""
from dataclasses import dataclass
from pathlib import Path
import re
import shutil
import subprocess
import wave

import numpy as np


ROOT = Path(__file__).resolve().parents[2]
SOURCES = ROOT / "artifacts/audio-sources/PLAY-003"
AUDIO = ROOT / "Assets/ApartmentVisuals/Audio"
OUT = AUDIO / "PLAY003"
REPORT = ROOT / "artifacts/orchestra/PLAY-003-sound"
RATE = 32000
VOICE = {"IntercomAnswer1", "IntercomAnswer2", "IntercomAnswer3"}


@dataclass(frozen=True)
class Layer:
    source: int | str
    start: float
    length: float
    highpass: int = 45
    lowpass: int = 7500
    speed: float = 1
    gain: float = 1
    offset: float = 0


@dataclass(frozen=True)
class Cue:
    id: str
    name: str
    target: str
    intent: str
    layers: tuple
    rms: float
    peak: float
    overlap: float = 0
    channels: int = 1
    tail: float = .035
    duration: float = 0
    reflections: tuple = ()
    transient_drive: float = 0


def recipes():
    L = Layer
    C = Cue
    cues = [
        C("E1", "CarTravel", "ElevatorController.travelLoopAudioSource", "車内録音の定速部。低い駆動音と風を残す。",
          (L(341196, 2.7, 7.8, 37, 1850),), -25, -10, .65),
        C("E2", "CarDoorOpen", "ElevatorController.doorAudioSource", "近接収録の摺動から開き始めの動作を分離。",
          (L(584911, 1.81, 2.38, 55, 3900),), -22, -6),
        C("E2", "CarDoorClose", "ElevatorController.closeSound", "閉じる摺動に同じ実機の戸当たりを小さく重ねる。",
          (L(584911, 8.04, 1.97, 58, 3500, .96), L(584911, 10.64, .36, 65, 2200, 1, .52, 1.98)), -21, -6),
        C("E3", "ArrivalChime", "ElevatorController.arrivalAudioSource", "実機の一打を少し下げ、短い車内反射を加える。",
          (L(588718, 0, .66, 120, 2700, .86),), -20, -7, reflections=((.031, .13), (.067, .06))),
        C("E4", "PanelClick", "Interactable.feedbackSound", "日本のかごボタンの押下の立上りだけを残す。",
          (L(364858, 2.535, .119, 220, 5800),), -26, -9, tail=.02),
        C("E5", "RejectedBuzz", "Interactable.feedbackSound / ElevatorController.rejectionSound", "実機ドアブザーの定常部を下げ、二拍に切る。",
          (L(567317, .48, .043, 95, 2100, .60), L(567317, .66, .041, 95, 2100, .60, .94, .105)), -17, -6, tail=.011),
        C("E6", "BrakeClunk", "ElevatorController.stopImpactSound", "実機停止のアタックに金属の低い胴鳴りを重ね、静寂までに収める。",
          (L(564406, 1.145, .23, 35, 3200), L(697751, .01, .205, 32, 320, .88, .70)), -14, -2.5, duration=.24, tail=.037),
        C("E7", "PowerRelay", "CabinPowerPresentation.blackoutSound", "実ブレーカーの単発の乾いた接点音。",
          (L(130154, .037, .155, 145, 6900),), -23, -6, tail=.022),
        C("E8", "IntercomRing", "CabinPowerPresentation.callSound", "受話器の呼出録音を帯域制限し、0.6秒鳴って0.8秒休む既存の周期に整える。",
          (L(138042, .10, .60, 295, 1800),), -23, -11, duration=1.4),
        C("E9", "ReturnThud", "CabinPowerPresentation.penaltySound", "金属の一撃の低域を残す。回数差は既存の再生音量で付ける。",
          (L(697751, 0, .32, 38, 230),), -20, -6, tail=.10),
        C("E10", "OverloadBuzzer", "OverloadPresentation.buzzerSound", "持続するブザーの約1080 Hzの成分を下げ、機器の唸りを残す。",
          (L(524909, 6.0, 2.45, 95, 1750, .66),), -17, -6, .14),
        C("E11", "RunawayHoist", "HijackAnomaly.motorSound", "実際の巻上機の定常回転。既存の上昇ピッチを適用。",
          (L(498688, 2.1, 7.2, 48, 3900),), -18, -5, .56),
        C("E12", "EmergencyBrake", "ElevatorController.brakeSound", "停止直後の衝撃の後ろに鋼板を短く擦る音。",
          (L(564406, 1.145, .36, 32, 2450), L(530075, .09, .54, 240, 4900, .88, .63, .042)), -14, -2.5, tail=.12),
        C("E13", "RisingCeiling", "SpatialCabinPresentation.riseSpeaker", "構造材がゆっくり軋む持続部を下げ、上昇中だけ循環。",
          (L(172411, 3.2, 6.1, 55, 1700, .74),), -22, -7, .53),
        C("E13", "CeilingStrain", "ElevatorController.ceilingMoveSound", "遅い金属のきしみから一節を取り、天井の揺れに合わせる。",
          (L(172411, 17.68, .47, 53, 3000, .82),), -17, -5, tail=.085),
        C("E13", "CeilingSeat", "ElevatorController.ceilingSeatSound", "着座の鈍い金属音。急ブレーキより高域を抑える。",
          (L(697751, .008, .31, 42, 620),), -17, -5, tail=.065),
        C("E14", "ShaftStop", "EntrapmentPresentation.stopSound", "実機が減速しきる部分に軽く着座音を添える。",
          (L(173012, 33.32, .48, 48, 1100), L(564406, .115, .28, 45, 650, 1, .42, .06)), -21, -7, tail=.092),
        C("E15", "ShaftBangs", "EntrapmentPresentation.approachSound", "中空の配管への二打。距離と音量はシャフトの3段階を使用。",
          (L(486286, .299, .79, 55, 2900, .91),), -17, -3.5, tail=.09),
        C("E16", "HatchKnocks", "EntrapmentPresentation.hatchSound", "薄い金属扉の独立した三打を一組で切り出す。",
          (L(661640, .176, .82, 75, 5100),), -18, -5),
        C("E17", "CableStrain", "WireCreakAnomaly.strainLoop", "張力を受ける係留索の摩擦と、金属線がたわむ軋みを重ねる。",
          (L(145721, 4, 7.2, 96, 2100), L(861827, .29, 1.69, 180, 3800, .76, .4, 1.6),
           L(861827, .48, 1.19, 210, 3000, .84, .31, 4.9)), -21, -5, .52),
        C("E17", "CableSnap", "WireCreakAnomaly.snap", "弦の破断を下げて、少し遅れてかごに伝わる低い衝撃を重ねる。",
          (L(537084, 8.12, .53, 80, 7600, .69), L(697751, .012, .29, 38, 520, .84, .29, .028)), -14, -2),
        C("E17", "RoofDrag", "WireCreakAnomaly.dragLoop", "金属脚を引く録音の摩擦の山と休みを一周にする。",
          (L(753535, 10.2, 5.45, 62, 3200, .84),), -19, -4.5, .36),
    ]
    for i, (tile, concrete) in enumerate(zip((.747, 1.527, 2.385, 3.21), (1.155, 1.904, 2.875, 4.30)), 1):
        cues.append(C("B1", f"TileStep{i}", "ApartmentFootsteps.steps / OverloadPresentation.stepClips",
                      "硬いタイルの異なる一歩。踵からつま先までを含む。",
                      (L(480592, tile, .43, 67, 5900),), -25, -8, tail=.055, transient_drive=1.7))
        cues.append(C("B1", f"ConcreteStep{i}", "ApartmentFootsteps.concreteSteps", "コンクリート上の革靴の異なる一歩。",
                      (L(560478, concrete, .43, 65, 5100),), -25, -8, tail=.055, transient_drive=1.7))
    cues.extend([
        C("B2", "PuddleStep", "ApartmentFootsteps.wetSound", "浅い水の踏み込みと飛沫の一歩分。",
          (L(531566, 1.77, .47, 65, 7100),), -23, -6, transient_drive=1.7),
        C("B3", "BucketSpill", "LureAnomaly.bucketSound", "浴室で一杯の水を空ける録音。こぼれ終わる水滴まで。",
          (L(418417, .064, 1.77, 69, 8100),), -17, -3, tail=.16),
        C("B4", "LockedHandle", "Interactable.feedbackSound", "重い金属ドアの取っ手の短い往復。",
          (L(162069, 3.024, .53, 84, 4600),), -20, -5),
        C("B5", "KeypadBeep", "EntranceAccessController.keySound", "電子錠の最初の単音だけを分離。",
          (L(867650, .069, .14, 550, 3900),), -18, -8, tail=.016),
        C("B5", "GlassDoor", "EntranceAccessController.doorSound", "自動ガラス扉の走行を少し遅くし、軌道の擦れを残す。",
          (L(369500, .022, 1.03, 72, 4700, .84),), -21, -6),
        C("B6", "MailboxLid", "EntranceAccessController.mailboxSound", "共同住宅の郵便受けの金属ふた、留め具と丁番の短い動き。",
          (L(805647, .50, .72, 140, 5600),), -23, -6),
        C("B7", "EntranceAir", "ApartmentRoomTone 入口", "外気の入る階段室の穏やかな後半を使用。",
          (L(371252, 28, 19, 48, 3600),), -28, -13, 1.1, 2),
        C("B7", "HallAir", "ApartmentRoomTone ホール", "コンクリートホールに響く空調。安定した区間を選ぶ。",
          (L(474458, 55.5, 18, 45, 1800),), -28, -13, 1.1, 2),
        C("B7", "CabinFan", "ApartmentRoomTone かご / ApartmentFootsteps.ventilation", "かごの実機換気扇の中盤を短く循環。耳につく高域を落とす。",
          (L(855000, 8, 8.8, 65, 1600),), -27, -13, .72),
        C("B7", "NightLanding", "ApartmentRoomTone 外廊下", "東京の集合住宅6階、午前1時の遠い街音。レベル変動の小さい区間。",
          (L(42195, 61, 19, 55, 4900),), -27, -12, 1.2, 2),
        C("L1", "DistantMachine", "LureCorridorPresentation.drone / LureAnomaly.revealSound", "倉庫の遠い機械の定常部。壁を隔てた低いうなり。",
          (L(642446, 44.5, 13.5, 37, 930, .92),), -21, -8, .82),
        C("O1", "KitchenBehindDoor", "other_home_3.otherHome.domesticLoop", "台所で片付ける録音と靴下で歩く録音を扉越しにまとめる。",
          (L(577485, 27, 15, 75, 1600), L(210770, 9, 13, 50, 790, 1, .5, 1.1)), -22, -6, .85,
          reflections=((.038, .18), (.081, .08)), transient_drive=2.1),
        C("O1", "TelevisionBehindDoor", "other_home_5.otherHome.domesticLoop", "既存の管理室の声を部屋の低い帯域に絞る。5階版の音源として登録。待機中は既存の演出に従い無音。",
          (L(371252, 31, 10, 110, 690, 1, .12), L("IntercomAnswer1", 0, 4, 180, 540, .94, .78, .36),
           L("IntercomAnswer3", 0, 4, 160, 490, 1.04, .64, 3.8), L("IntercomAnswer2", 0, 3, 170, 515, .97, .70, 6.9)),
          -23, -8, .48, reflections=((.041, .34), (.078, .25), (.143, .16), (.228, .09))),
        C("O2", "DoorAjar", "OtherHomePresentation.ajarSound", "鉄扉を少し開ける最初の静かな丁番の動き。",
          (L(429130, .59, .53, 95, 3200, .91),), -25, -9),
        C("O3", "DoorPound", "OtherHomePresentation.warningSound", "拳による一打を分離し、扉の向こうの重さを残す。",
          (L(426618, 1.497, .19, 39, 2100),), -15, -3, reflections=((.034, .18), (.073, .09))),
        C("O4", "ForcedLatch", "OtherHomePresentation.latchSound", "施錠した扉を内側から強く引く音。",
          (L(256606, .965, .58, 67, 3900),), -17, -4),
        C("O5", "HeavyDoorSlam", "OtherHomePresentation.heavySlamSound", "鋼製扉の重い一撃。死の暗転より前に立ち上げる。",
          (L(406197, .292, .74, 38, 4400),), -14, -2),
        C("O5", "SharpDoorSlam", "OtherHomePresentation.sharpSlamSound", "硬く乾いた金属扉の最初の打音。",
          (L(48980, .061, .34, 65, 6400),), -15, -2.5),
    ])
    return cues


def read_manifest():
    entries = {}
    for line in (SOURCES / "manifest.md").read_text(encoding="utf-8-sig").splitlines():
        if not re.match(r"^- \d+ \|", line):
            continue
        number, title, author, url, license_name, _, path = line[2:].split(" | ")[:7]
        if license_name != "Creative Commons 0":
            raise ValueError(f"Unsupported license for {number}")
        entries[int(number)] = (SOURCES / path, author, url)
    return entries


def decode(layer, channels, sources):
    if layer.source in VOICE:
        path = AUDIO / f"{layer.source}.wav"
    else:
        path = sources[layer.source][0]
    filters = (f"aresample={RATE},asetrate={round(RATE * layer.speed)},aresample={RATE},"
               f"highpass=f={layer.highpass},lowpass=f={layer.lowpass}")
    args = [shutil.which("ffmpeg") or "C:/ProgramData/chocolatey/bin/ffmpeg.exe",
            "-v", "error", "-ss", str(layer.start), "-t", str(layer.length), "-i", str(path),
            "-af", filters, "-ac", str(channels), "-ar", str(RATE), "-f", "f32le", "-"]
    samples = np.frombuffer(subprocess.check_output(args), dtype="<f4").reshape(-1, channels).copy()
    samples -= samples.mean(axis=0)
    peak = np.max(np.abs(samples))
    if peak < 1e-8:
        raise ValueError(f"Silent excerpt from {path}")
    return samples * (layer.gain / peak)


def render(cue, sources):
    parts = []
    for layer in cue.layers:
        x = decode(layer, cue.channels, sources)
        # Close each edited excerpt at a zero-valued edge, including layered inserts.
        attack = min(round(RATE * .003), len(x))
        release = min(round(RATE * cue.tail), len(x))
        x[:attack] *= np.linspace(0, 1, attack)[:, None]
        x[-release:] *= np.linspace(1, 0, release)[:, None]
        parts.append((round(layer.offset * RATE), x))
    bus = np.zeros((max(pos + len(x) for pos, x in parts), cue.channels))
    for pos, x in parts:
        bus[pos:pos + len(x)] += x
    if cue.reflections:
        dry = bus
        bus = np.pad(dry, ((0, round(RATE * max(t for t, _ in cue.reflections))), (0, 0)))
        for delay, gain in cue.reflections:
            pos = round(RATE * delay)
            bus[pos:pos + len(dry)] += dry * gain
    if cue.duration:
        frames = round(RATE * cue.duration)
        if len(bus) > frames:
            bus = bus[:frames]
            bus[-round(RATE * cue.tail):] *= np.linspace(1, 0, round(RATE * cue.tail))[:, None]
        else:
            bus = np.pad(bus, ((0, frames - len(bus)), (0, 0)))
    if cue.overlap:
        n = round(RATE * cue.overlap)
        a = (.5 - .5 * np.cos(np.linspace(0, np.pi, n)))[:, None]
        crossfade = bus[-n:] * (1 - a) + bus[:n] * a
        bus = np.concatenate((bus[n:-n], crossfade))
        # Place the wrap on adjacent original samples with a small slope on every channel.
        mid = len(bus) // 2
        cut = mid + 1 + np.argmin(np.max(np.abs(np.diff(bus[mid:mid + 256], axis=0)), axis=1))
        bus = np.roll(bus, -cut, axis=0)
    if cue.transient_drive:
        bus = np.tanh(cue.transient_drive * bus / np.max(np.abs(bus)))
    rms = np.sqrt(np.mean(bus**2))
    gain = min(10**(cue.rms / 20) / rms, 10**(cue.peak / 20) / np.max(np.abs(bus)))
    return np.rint(bus * gain * 32767).astype("<i2")


def db(value):
    return 20 * np.log10(max(value, 1e-12))


def main():
    sources = read_manifest()
    OUT.mkdir(parents=True, exist_ok=True)
    REPORT.mkdir(parents=True, exist_ok=True)
    licenses = ["# PLAY-003 効果音", "",
                "出力先は `Assets/ApartmentVisuals/Audio/PLAY003/`。32 kHz、16-bit PCM。"
                "下表の録音はローカルのFreesound HQプレビューから加工した。"
                "各層の表記は開始秒＋素材秒数、通過帯域 Hz、再生速度、相対ピーク、配置秒。"
                "反射は遅延秒とゲイン。全クリップに短い端フェードと音量調整を適用。", "",
                "|ID / WAV|組み込み先|素材・条件|選択理由と加工|", "|---|---|---|---|"]
    levels = ["# PLAY-003 書き出し後の実測値", "",
              "PCMを読み戻して測定。ピークとRMSは全チャンネルのdBFS。継ぎ目は末尾→先頭の差の最大絶対値（16-bit PCM単位）。"
              "被覆率95%の周波数はHann窓の平均パワースペクトルによる。再生時には各AudioSourceの音量・距離減衰が加わる。", "",
              "|ID|WAV|秒|ch|Peak dBFS|RMS dBFS|継ぎ目 LSB|95% Hz|", "|---|---|---:|---:|---:|---:|---:|---:|"]
    for cue in recipes():
        pcm = render(cue, sources)
        path = OUT / (cue.name + ".wav")
        with wave.open(str(path), "wb") as dest:
            dest.setparams((cue.channels, 2, RATE, 0, "NONE", "not compressed"))
            dest.writeframes(pcm.tobytes())
        with wave.open(str(path), "rb") as src:
            raw = np.frombuffer(src.readframes(src.getnframes()), "<i2").reshape(-1, cue.channels).astype(float)
        x = raw / 32768
        peak = np.max(np.abs(x))
        if peak >= 32767/32768 or not np.any(x):
            raise ValueError(f"Invalid PCM level in {path}")
        blocks = x[:len(x)//1024*1024].reshape(-1, 1024, cue.channels)
        energy = np.sum(abs(np.fft.rfft(blocks * np.hanning(1024)[None, :, None], axis=1))**2, axis=(0, 2))
        hz = np.searchsorted(np.cumsum(energy), .95 * energy.sum()) * RATE / 1024
        seam = str(int(np.max(np.abs(raw[-1] - raw[0])))) if cue.overlap or cue.id == "E8" else "—"
        levels.append(f"|{cue.id}|{path.name}|{len(x)/RATE:.3f}|{cue.channels}|{db(peak):.2f}|"
                      f"{db(np.sqrt(np.mean(x*x))):.2f}|{seam}|{hz:.0f}|")
        provenance = []
        edits = []
        for layer in cue.layers:
            source = layer.source
            if source in VOICE:
                credit = f"{source}.wav（VOICEVOX:白上虎太郎、SYS-003-Entrapment.txt）"
            else:
                _, author, url = sources[source]
                credit = f"[{source} / {author}]({url}) CC0"
            if credit not in provenance:
                provenance.append(credit)
            edits.append(f"{source} {layer.start:g}+{layer.length:g}s, {layer.highpass}–{layer.lowpass} Hz, "
                         f"×{layer.speed:g}, gain {layer.gain:g}, +{layer.offset:g}s")
        if cue.transient_drive:
            edits.append(f"突出したアタックをソフトリミット（tanh ×{cue.transient_drive:g}）")
        if cue.overlap:
            edits.append(f"折返し {cue.overlap:g}秒クロスフェード")
        if cue.reflections:
            edits.append("初期反射 " + ", ".join(f"{t:g}s ×{g:g}" for t, g in cue.reflections))
        licenses.append(f"|{cue.id} / {path.name}|{cue.target}|{'<br>'.join(provenance)}|"
                        f"{cue.intent}<br>{'<br>'.join(edits)}|")
    licenses.extend(["", "電子音も実機の録音を使用。テレビの声には既存の音声生成素材を二次利用した。"
                     "Freesound素材のライセンスは[CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/)。"])
    (ROOT / "docs/licenses/PLAY-003-sfx.md").write_text("\n".join(licenses) + "\n", encoding="utf-8")
    (REPORT / "levels.md").write_text("\n".join(levels) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()
