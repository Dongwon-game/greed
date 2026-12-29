"""Rebuild silent preview audio from the same levels, samples and timed events as the lab.

Usage: python score_preview.py <1280x720> <RunAudio> <output directory>
No sound device, player profile, or Unity process is needed.
"""
import csv
import sys
import wave
from pathlib import Path

import numpy as np

RATE, FPS = 24000, 30
STEP = RATE // FPS


def track(folder, audio, name):
    if not (audio / (name + ".wav")).is_file():
        return np.fromfile(folder / "stems" / (name + ".pcm"), "<f4")[:, None]
    with wave.open(str(audio / (name + ".wav"))) as src:
        if src.getsampwidth() != 2:
            raise ValueError(name)
        data = np.frombuffer(src.readframes(src.getnframes()), "<i2").reshape(-1, src.getnchannels())
        ix = np.arange(round(len(data) * RATE / src.getframerate())) * (src.getframerate() / RATE)
        return np.column_stack([np.interp(ix, np.arange(len(data)), side) for side in data.T]) / 32768


def write(dest, data):
    peak = np.max(np.abs(data))
    if not 0.01 < peak < 1:
        raise ValueError(f"Unsafe or silent preview {dest}: peak {peak}")
    fade = np.linspace(0, 1, 480)[:, None]
    data[:480] *= fade
    data[-480:] *= fade[::-1]
    print(dest.name, len(data) / RATE, "seconds, peak", round(float(peak), 4))
    with wave.open(str(dest), "wb") as file:
        file.setparams((2, 2, RATE, len(data), "NONE", "NONE"))
        file.writeframes(np.rint(data * 32767).astype("<i2").tobytes())


def render(folder, audio, output):
    with (folder / "arrangements.tsv").open(encoding="utf-8-sig", newline="") as file:
        rows = csv.reader(file, delimiter="\t")
        names = next(rows)[1:]
        # Same first slot, same risk and backing, different gift families.
        picks = ["g0", "g6", "g12", "g18"]
        levels = {row[0]: list(map(float, row[1:])) for row in rows if row[0] in picks}
    if any(levels[k][:6] != levels[picks[0]][:6] for k in picks):
        raise ValueError("Backing changed")
    comparison = []
    for key in picks:
        piece = np.zeros((8 * RATE, 2))
        for name, volume in zip(names, levels[key]):
            if volume:
                sound = track(folder, audio, name)
                piece += sound[np.arange(len(piece)) % len(sound)] * volume
        piece[-480:] *= np.linspace(1, 0, 480)[:, None]
        comparison.append(piece)
    write(output / "First-Stability.wav", np.vstack(comparison))

    # In this particular scripted run every judgement is either exact or an
    # intentional wrong key at the centre. Add the tap on those frames only.
    rows = [line.split() for line in (folder / "ensemble.txt").read_text(encoding="utf-8-sig").splitlines()]
    if len(rows) != 60 * FPS or any(int(row[0]) != i or len(row) != 6 + len(names) for i, row in enumerate(rows)):
        raise ValueError("Run log mismatch")
    gain = np.array([row[6:] for row in rows], dtype=np.float32)
    song = np.zeros((len(rows) * STEP, 2))
    samples = np.arange(len(song))
    for name, levels in zip(names, gain.T):
        if np.any(levels):
            sound = track(folder, audio, name)
            volume = np.interp(samples, np.arange(len(rows)) * STEP, levels)
            song += sound[samples % len(sound)] * volume[:, None]
    for i, row in enumerate(rows):
        warning, judge, reward = row[1:4]
        direction, _, pickup = warning.partition("+")
        solo = reward.startswith("Gift") and judge != "-"
        grid = "Beat grid" in names
        for part, volume in ((direction, .36 if grid else .27), (pickup or "-", .254),
                             (judge, .26 if grid else .36),
                             ("TimingTap" if judge != "-" else "-", .40 if grid else .31),
                             (reward, .24 * (.56 if solo or reward == "Resonance" else 1))):
            if part == "-":
                continue
            sound = track(folder, audio, part)
            section = song[i * STEP:i * STEP + len(sound)]
            section += sound[:len(section)] * volume
    write(output / "Journey.wav", song)


if __name__ == "__main__":
    render(*map(Path, sys.argv[1:]))
