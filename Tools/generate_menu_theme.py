#!/usr/bin/env python3
"""v22: original, seamless 32-second loop for the main menu ("Lumen Overture").

Everything is synthesized from scratch with numpy; no external samples.
120 BPM, 16 bars, D major (Dmaj9 - Bm9 - Gmaj7 - A6/9), each chord 4 bars.
All note tails / echoes wrap around the loop boundary, so the last sample flows
directly back into the first one.
"""
from __future__ import annotations

import math
from pathlib import Path

import numpy as np

import generate_audio as ga

SR = ga.SR
TAU = ga.TAU
ROOT = ga.ROOT
OUT = ga.AUDIO / "menu_lumen_overture.wav"

BPM = 120.0
BEAT = 60.0 / BPM
BAR = BEAT * 4.0
BARS = 16
LENGTH = BAR * BARS
N = int(round(LENGTH * SR))


def add_mono(buf, start_sec, sig, gain=1.0, pan=0.0):
    """Add a mono note into the circular loop buffer (negative start wraps)."""
    start = int(round(start_sec * SR))
    idx = (start + np.arange(len(sig))) % N
    p = float(np.clip(pan, -1.0, 1.0))
    gl = math.cos((p + 1.0) * math.pi / 4.0)
    gr = math.sin((p + 1.0) * math.pi / 4.0)
    buf[idx, 0] += sig.astype(np.float32) * (gain * gl)
    buf[idx, 1] += sig.astype(np.float32) * (gain * gr)


def add_stereo_wrap(buf, start_sec, sig, gain=1.0):
    start = int(round(start_sec * SR))
    idx = (start + np.arange(len(sig))) % N
    buf[idx, 0] += sig[:, 0].astype(np.float32) * gain
    buf[idx, 1] += sig[:, 1].astype(np.float32) * gain


def echo(buf, delay_sec, feedback=0.34, taps=4, ping_pong=True):
    """Circular ping-pong echo. np.roll wraps the tail into the loop start."""
    out = buf.copy()
    shift = int(round(delay_sec * SR))
    for k in range(1, taps + 1):
        part = np.roll(buf, shift * k, axis=0) * (feedback ** k)
        if ping_pong and (k % 2 == 1):
            part = part[:, ::-1]
        out += part
    return out


CHORDS = [
    # root for bass, pad voicing, 8-step arpeggio, named colour
    dict(name="Dmaj9", bass=38, pad=[50, 57, 62, 66, 69, 76],
         arp=[74, 78, 81, 85, 88, 85, 81, 78]),
    dict(name="Bm9", bass=35, pad=[47, 54, 59, 62, 66, 69, 73],
         arp=[71, 74, 78, 83, 86, 83, 78, 74]),
    dict(name="Gmaj7", bass=31, pad=[43, 50, 55, 59, 62, 66, 69],
         arp=[67, 71, 74, 78, 83, 78, 74, 71]),
    dict(name="A6/9", bass=33, pad=[45, 52, 57, 61, 64, 69, 71],
         arp=[69, 73, 76, 81, 85, 81, 76, 73]),
]

# A light, lifting original lead. (bar-in-group, beat-in-bar, MIDI, duration)
MELODY = [
    (0, 0.0, 78, 0.9), (0, 1.5, 81, 0.8), (0, 2.5, 85, 1.4),
    (1, 0.0, 81, 0.8), (1, 1.0, 83, 0.8), (1, 2.0, 85, 1.5),
    (2, 0.0, 86, 1.0), (2, 1.5, 85, 0.8), (2, 2.5, 81, 1.2),
    (3, 0.0, 78, 0.9), (3, 1.0, 76, 0.8), (3, 2.0, 74, 1.5),
    (0, 0.0, 74, 0.9), (0, 1.5, 78, 0.8), (0, 2.5, 83, 1.2),
    (1, 0.0, 86, 1.0), (1, 1.5, 83, 0.8), (1, 2.5, 81, 1.2),
    (2, 0.0, 78, 0.8), (2, 1.0, 81, 0.8), (2, 2.0, 83, 1.2),
    (3, 0.0, 86, 1.0), (3, 1.5, 81, 0.8), (3, 2.5, 78, 1.6),
    (0, 0.0, 79, 0.8), (0, 1.5, 83, 0.8), (0, 2.5, 86, 1.2),
    (1, 0.0, 88, 1.0), (1, 1.5, 86, 0.8), (1, 2.5, 83, 1.2),
    (2, 0.0, 81, 0.8), (2, 1.0, 83, 0.8), (2, 2.0, 86, 1.2),
    (3, 0.0, 83, 1.0), (3, 1.5, 81, 0.8), (3, 2.5, 78, 1.6),
    (0, 0.0, 76, 0.8), (0, 1.5, 81, 0.8), (0, 2.5, 85, 1.2),
    (1, 0.0, 88, 1.0), (1, 1.5, 86, 0.8), (1, 2.5, 83, 1.2),
    (2, 0.0, 81, 0.8), (2, 1.0, 85, 0.8), (2, 2.0, 88, 1.2),
    (3, 0.0, 86, 1.0), (3, 1.5, 85, 0.8), (3, 2.5, 81, 1.6),
]


def render():
    main = np.zeros((N, 2), dtype=np.float32)
    arp = np.zeros((N, 2), dtype=np.float32)
    bells = np.zeros((N, 2), dtype=np.float32)

    # ---- warm, wide pads: start slightly early so releases overlap the next chord ----
    for gi, chord in enumerate(CHORDS):
        start = gi * 4 * BAR - 0.32
        pad = ga.make_pad_chord(chord["pad"], 4 * BAR + 0.75, bright=0.38, detune=0.0035, wobble=0.42)
        add_stereo_wrap(main, start, pad, 0.40)

    # ---- sub bass: a soft, syncopated heartbeat on each bar ----
    for bar in range(BARS):
        root = CHORDS[(bar // 4) % 4]["bass"]
        opt = [(0.0, 0.46, 1.0, 0), (1.5, 0.30, 0.62, 0), (2.0, 0.42, 0.88, 0),
               (3.0, 0.32, 0.70, 0), (3.5, 0.22, 0.50, 12 if bar % 4 == 3 else 0)]
        for beat, dur, vel, octave in opt:
            # leave a little air in the very first bar of the loop
            g = 0.34 if bar < 4 else 0.40
            sig = ga.make_bass_note(ga.midi_hz(root + octave), dur, bright=0.46)
            add_mono(main, bar * BAR + beat * BEAT, sig, g * vel, 0.0)

    # ---- glassy 8th-note arpeggio; first 4 bars are quarter-note light, then it opens up ----
    for gi, chord in enumerate(CHORDS):
        for bi in range(4):
            bar = gi * 4 + bi
            pattern = chord["arp"]
            if bar < 4:
                steps = [0, 2, 4, 6]
                vel = 0.11
            else:
                steps = [0, 1, 2, 3, 4, 5, 6, 7]
                vel = 0.145 + (0.02 if bar >= 8 else 0.0)
            for j in range(8):
                if j not in steps:
                    continue
                t0 = bar * BAR + j * BEAT * 0.5
                # tiny melodic lift in the final four bars of each section
                note = pattern[j] + (12 if (bar >= 8 and bi == 3 and j in (4, 5, 6, 7)) else 0)
                sig = ga.make_pluck(ga.midi_hz(note), 0.55, bright=0.58, wave_mix=0.52)
                pan = -0.36 if j % 2 == 0 else 0.36
                add_mono(arp, t0, sig, vel * (1.0 + 0.10 * math.sin((bar + j) * 0.9)), pan)

    # ---- bell lead ----
    # MELODY is laid out as four consecutive 12-entry (4 bars x 3 notes) blocks.
    for gi in range(4):
        block = MELODY[gi * 12:(gi + 1) * 12]
        for bi, beat, midi, dur in block:
            bar = gi * 4 + bi
            t0 = bar * BAR + beat * BEAT
            sig = ga.make_bell(ga.midi_hz(midi), max(1.2, dur + 0.6))
            # Soften the bell and give the second half of the loop a little more air.
            vel = 0.155 if bar < 4 else (0.19 if bar < 8 else 0.17)
            add_mono(bells, t0, sig, vel, 0.2 if bar % 2 == 0 else -0.2)

    # ---- airy ocean wash (already circular via FFT) ----
    rng = np.random.default_rng(2202)
    noise = rng.standard_normal(N).astype(np.float32)
    spec = np.fft.rfft(noise)
    freqs = np.fft.rfftfreq(N, 1.0 / SR)
    center, width = 1100.0, 680.0
    shape = np.exp(-0.5 * ((freqs - center) / width) ** 2)
    wash = np.fft.irfft(spec * shape, N).astype(np.float32)
    wash /= (np.max(np.abs(wash)) + 1e-9)
    # four gentle tides across the 32-second loop; integer cycles for a seamless wrap
    tide = 0.55 + 0.45 * np.sin(TAU * 4.0 * np.arange(N) / N - 1.1)
    tide2 = 0.62 + 0.38 * np.sin(TAU * 3.0 * np.arange(N) / N + 0.4)
    wet = wash * tide
    wet2 = np.roll(wash, N // 9) * tide2
    main[:, 0] += wet * 0.030
    main[:, 1] += wet2 * 0.030

    # ---- drums: soft and spacious, opening up from bar 5 ----
    kick_soft = ga.make_kick(punch=0.72, decay=8.5)
    kick_full = ga.make_kick(punch=0.92, decay=7.5)
    clap = ga.make_clap(seed=17, brightness=0.9)
    for bar in range(BARS):
        base = bar * BAR
        if bar < 4:
            # opening: a distant heartbeat
            add_mono(main, base, kick_soft, 0.26)
            add_mono(main, base + 2 * BEAT, kick_soft, 0.18)
        else:
            add_mono(main, base, kick_full, 0.34)
            add_mono(main, base + 2 * BEAT, kick_full, 0.28)
            if bar >= 8:
                add_mono(main, base + 3.5 * BEAT, kick_soft, 0.20)
            add_mono(main, base + BEAT, clap, 0.16)
            add_mono(main, base + 3 * BEAT, clap, 0.18)
            for j in range(8):
                h = ga.make_hat(seed=100 + bar * 8 + j, open_=(j == 7 and bar % 2 == 1))
                add_mono(main, base + j * BEAT * 0.5, h, 0.120 if j % 2 == 0 else 0.070, -0.15)

    # open hi-hat / riser lift into the loop repeat and the mid-point
    add_mono(main, 7 * BAR + 3.25 * BEAT, ga.make_hat(seed=501, open_=True), 0.16, 0.15)
    add_mono(main, 15 * BAR + 3.25 * BEAT, ga.make_hat(seed=502, open_=True), 0.17, -0.15)
    add_mono(main, 30.0, ga.make_riser(2.0, seed=61), 0.20, 0.0)
    add_mono(main, 14.0, ga.make_riser(2.0, seed=62), 0.14, 0.0)
    add_mono(main, 0.0, ga.make_impact(seed=71, duration=1.0), 0.19, 0.0)
    add_mono(main, 16.0, ga.make_impact(seed=72, duration=1.0), 0.15, 0.0)

    # ---- send arps and bells into the circular ping-pong delay ----
    arp_wet = echo(arp, BEAT * 0.75, feedback=0.36, taps=5, ping_pong=True)
    bell_wet = echo(bells, BEAT * 1.5, feedback=0.26, taps=3, ping_pong=True)
    mix = main + arp_wet * 1.15 + bell_wet * 1.1

    # A very gentle, smooth low-pass glue to soften the brightest generated harmonics.
    # (Circular convolution keeps the loop boundary intact.)
    mix_r = np.fft.rfft(mix, axis=0)
    fr = np.fft.rfftfreq(N, 1.0 / SR)
    lp = 1.0 / np.sqrt(1.0 + (fr / 15500.0) ** 4)
    mix = np.fft.irfft(mix_r * lp[:, None], n=N, axis=0).astype(np.float32)

    # remove DC, then gentle bus compression + peak safety
    mix -= mix.mean(axis=0, keepdims=True)
    peak = float(np.max(np.abs(mix)))
    rms = float(np.sqrt(np.mean(mix ** 2)))
    drive = 1.35
    mix = np.tanh(mix / max(peak, 1e-9) * drive) / np.tanh(drive)
    mix /= (np.max(np.abs(mix)) + 1e-9)
    # target a comfortable -15 dBFS RMS, leaving plenty of room under dialogue/SFX
    mix *= min(0.86, 10 ** (-15.0 / 20.0) / max(rms / max(peak, 1e-9), 1e-9))
    mix = np.clip(mix, -0.89, 0.89)
    return mix


def main():
    mix = render()
    ga.write_wav(OUT, mix)
    print("menu theme:", OUT, f"{len(mix)/SR:.3f}s", f"peak={np.max(np.abs(mix)):.3f}", f"rms={np.sqrt(np.mean(mix**2)):.4f}")


if __name__ == "__main__":
    main()
