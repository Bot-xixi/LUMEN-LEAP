#!/usr/bin/env python3
"""v63: original Complete-result fanfare, "Lumen Anthem" (鲸跃凯歌).

This is a separate, purpose-built 32-bar loop for the successful settlement
screen. It is deliberately brighter and more celebratory than the degraded
run-music heard after falling: D major, 136 BPM, heroic brass melody, lively
plucks, bells, octave bass, four-on-the-floor drums and layered pads.

Everything is synthesized from scratch with numpy; no external samples are
used. The returned file is an exact-length, end-to-start loop (AudioSource.loop).
"""
from __future__ import annotations

import math
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
from generate_audio import (  # noqa: E402
    AUDIO, SR, TAU, midi_hz, bandpass_noise, env_ar, add_stereo,
    make_kick, make_clap, make_hat, make_bass_note, make_pluck,
    make_pad_chord, make_bell, make_riser, make_impact, write_wav,
)


BPM = 136
BEATS = 128                      # 32 bars in 4/4
SPB = 60.0 / BPM
SECONDS = BEATS * SPB            # 56.470588...
N = int(round(SECONDS * SR))

# Chord voicings are kept in a comfortable bright register (MIDI notes).
CHORDS = {
    "D":  {"bass": 38, "pad": [50, 54, 57, 62, 66, 69], "arp": [74, 78, 81, 86]},
    "Bm": {"bass": 35, "pad": [47, 54, 59, 62, 66, 71], "arp": [71, 74, 78, 83]},
    "G":  {"bass": 43, "pad": [55, 59, 62, 67, 71, 74], "arp": [74, 79, 83, 86]},
    "A":  {"bass": 45, "pad": [57, 61, 64, 69, 73, 76], "arp": [73, 76, 81, 85]},
}
PROG = ["D", "Bm", "G", "A"] * 8

# Dynamics by four-bar phrase: [A call] x2 -> [B anthem] x2 -> [lighter call] -> [A call] -> [B anthem] x2.
# Value 4 adds octave doubling and brighter top layers; 2 is the breathing bridge.
PHRASE_LEVELS = [3, 3, 4, 4, 2, 3, 4, 4]


def bsec(beat: float) -> float:
    return beat * SPB


def lerp_vel(a: float, b: float, x: float) -> float:
    x = float(np.clip(x, 0.0, 1.0))
    return a + (b - a) * x


def make_brass(freq: float, duration: float, bright: float = 0.8, detune: float = 0.0035):
    """A warm, bright three-voice synth-brass for the hero melody."""
    n = max(128, int(duration * SR * 1.28))
    t = np.arange(n, dtype=np.float32) / SR
    vib = 1.0 + 0.0028 * np.sin(TAU * 5.4 * t + 0.3) * (1.0 - np.exp(-t * 8.0))
    phase = np.cumsum(vib) / SR
    sig = np.zeros(n, dtype=np.float32)
    max_k = max(2, min(15, int(7800.0 / max(freq, 80.0))))
    for di, dt in enumerate((-detune, 0.0, detune)):
        pp = TAU * freq * (1.0 + dt) * phase
        for k in range(1, max_k + 1):
            amp = 1.0 / (k ** (1.38 - 0.50 * bright))
            sig += (amp / 3.0) * np.sin(k * pp + 0.11 * k + di * 0.37)
    env = (1.0 - np.exp(-t * 115.0)) * (0.78 + 0.22 * np.exp(-t * 7.4))
    env *= env_ar(n, 0.022, min(0.16, duration * 0.40))
    sig *= env
    sig /= np.max(np.abs(sig)) + 1e-9
    return sig.astype(np.float32)


def make_crash(duration: float = 1.8, seed: int = 1):
    n = int(duration * SR)
    t = np.arange(n, dtype=np.float32) / SR
    noise = bandpass_noise(n, 4200, 13900, seed)
    sig = noise * (1.0 - np.exp(-t * 90.0)) * np.exp(-t * 3.5)
    sig /= np.max(np.abs(sig)) + 1e-9
    return (sig * 0.40).astype(np.float32)


def make_tom(freq: float = 120.0, duration: float = 0.24):
    n = int(duration * SR)
    t = np.arange(n, dtype=np.float32) / SR
    f = freq * (0.72 + 0.52 * np.exp(-t * 22.0))
    ph = TAU * np.cumsum(f) / SR
    sig = np.sin(ph) * np.exp(-t * 18.0) * (1.0 - np.exp(-t * 900.0))
    sig += bandpass_noise(n, 120, 1600, int(freq * 7) + 3) * np.exp(-t * 28.0) * 0.16
    sig /= np.max(np.abs(sig)) + 1e-9
    return sig.astype(np.float32)


# Call motif: broad and open, in D major. Each tuple is (local beat, MIDI note, length in beats).
MOTIF_CALL = [
    (0.00, 74, 1.00), (1.00, 78, 0.80), (2.00, 81, 0.90), (3.00, 78, 0.80),
    (4.00, 71, 1.10), (5.00, 74, 0.80), (6.00, 78, 1.00), (7.00, 81, 0.80),
    (8.00, 79, 1.00), (9.00, 83, 0.80), (10.00, 86, 1.20), (11.50, 81, 0.50),
    (12.00, 81, 0.90), (13.00, 85, 0.70), (14.00, 88, 1.40), (15.50, 81, 0.50),
]

# Anthem motif: quicker, rising fanfare for the big chorus blocks.
MOTIF_ANTHEM = [
    (0.00, 74, 0.65), (0.75, 78, 0.35), (1.25, 81, 0.60), (2.00, 78, 0.35),
    (2.50, 81, 0.35), (3.00, 86, 0.80),
    (4.00, 83, 0.75), (4.75, 81, 0.35), (5.25, 78, 0.55), (6.00, 74, 0.35),
    (6.50, 78, 0.35), (7.00, 81, 0.85),
    (8.00, 83, 0.65), (8.75, 86, 0.45), (9.25, 83, 0.35), (9.75, 79, 0.40),
    (10.25, 83, 0.35), (10.75, 86, 0.60), (11.50, 81, 0.40),
    (12.00, 81, 0.70), (12.75, 85, 0.45), (13.25, 88, 0.65), (14.00, 85, 0.40),
    (14.50, 83, 0.40), (15.00, 81, 0.85),
]


def render_result_anthem():
    rng = np.random.default_rng(6301)
    drums = np.zeros((N, 2), dtype=np.float32)
    bass = np.zeros((N, 2), dtype=np.float32)
    pluck = np.zeros((N, 2), dtype=np.float32)
    brass = np.zeros((N, 2), dtype=np.float32)
    pads = np.zeros((N, 2), dtype=np.float32)
    bells = np.zeros((N, 2), dtype=np.float32)
    fx = np.zeros((N, 2), dtype=np.float32)

    kick = make_kick(punch=1.08, decay=8.8)
    clap = make_clap(seed=6302, brightness=1.20)
    hat_c = make_hat(6303, False)
    hat_o = make_hat(6304, True)

    for bar in range(32):
        phrase = bar // 4
        lvl = PHRASE_LEVELS[phrase]
        bar_beat = bar * 4
        chord = CHORDS[PROG[bar]]

        # -------- drums --------
        for q in range(4):
            b = bar_beat + q
            # galloping four-on-the-floor; lighter bridge still pulses on 1/3
            if lvl >= 3 or q in (0, 2):
                add_stereo(drums, bsec(b), kick, 0.62 if lvl >= 3 else 0.46, 0.0)
            if lvl >= 4 and q in (1, 3):
                add_stereo(drums, bsec(b + 0.5), kick, 0.25, 0.0)
            if q in (1, 3) and lvl >= 3:
                add_stereo(drums, bsec(b), clap, 0.47 if lvl >= 4 else 0.40, 0.04)
            if lvl == 2 and q in (1, 3):
                add_stereo(drums, bsec(b), clap, 0.22, 0.04)
            # hats: upbeat 8ths plus sparkling 16ths on the peaks
            if q != 3 or lvl >= 2:
                add_stereo(drums, bsec(b + 0.5), hat_o if q in (1, 3) and lvl >= 3 else hat_c,
                           0.24 if lvl >= 3 else 0.14, -0.20 if q % 2 else 0.20)
            if lvl >= 3:
                add_stereo(drums, bsec(b + 0.25), hat_c, 0.13, -0.28)
                add_stereo(drums, bsec(b + 0.75), hat_c, 0.14, 0.28)
            if lvl >= 4:
                add_stereo(drums, bsec(b + 0.125), hat_c, 0.07, -0.36)
                add_stereo(drums, bsec(b + 0.625), hat_c, 0.07, 0.36)
        # snare roll / pick-up on the last beat of a phrase going into a high block
        if bar in (7, 19, 23, 27, 31):
            for k in range(4):
                add_stereo(drums, bsec(bar_beat + 3 + 0.25 * k), clap, 0.20 + .045 * k, -0.08 + .05 * k)

        # -------- bass: octave-shifted 16th-note groove --------
        if lvl >= 4:
            pat = [0, None, 0, 12, 0, None, 7, 12, None, 0, 12, None, 7, 12, 7, 12]
        elif lvl == 3:
            pat = [0, None, 0, 12, None, 0, 7, 12, None, 0, 12, None, 7, 12, 0, None]
        else:
            pat = [0, None, None, None, 12, None, None, None, 0, None, None, None, 12, None, 7, None]
        for st, off in enumerate(pat):
            if off is None:
                continue
            b = bar_beat + st / 4.0
            note = chord["bass"] + off
            dur = SPB * (0.23 if lvl >= 3 else 0.43)
            sig = make_bass_note(midi_hz(note), dur, bright=0.56 if lvl >= 3 else 0.34)
            vel = 1.0 if st % 4 == 0 else (0.82 if st % 4 == 2 else 0.62)
            g = (0.42 if lvl >= 4 else 0.36 if lvl == 3 else 0.24) * vel
            add_stereo(bass, bsec(b), sig, g, 0.0)

        # -------- rolling pluck arpeggio --------
        arp = chord["arp"]
        apat = [0, 1, 2, 3, 2, 1, 2, 3, 1, 2, 3, 2, 1, 2, 1, 0]
        for st in range(16 if lvl >= 3 else 8):
            idx = apat[st * (1 if lvl >= 3 else 2)] % len(arp)
            b = bar_beat + st / (4.0 if lvl >= 3 else 2.0)
            dur = SPB * (0.42 if lvl >= 3 else 0.58)
            sig = make_pluck(midi_hz(arp[idx]), dur, bright=0.74 if lvl >= 4 else 0.62, wave_mix=0.45)
            g = (0.25 if lvl >= 4 else 0.20 if lvl >= 3 else 0.15)
            pan = 0.34 * math.sin(st * 0.8 + bar * 0.2)
            add_stereo(pluck, bsec(b), sig, g, pan)
            add_stereo(pluck, bsec(b + 0.5), sig, g * 0.23, -pan)
            add_stereo(pluck, bsec(b + 0.75), sig, g * 0.10, pan)

        # -------- warm wide pad, chord changes each bar --------
        pad_dur = bsec(4.0) + 0.12
        pad = make_pad_chord(chord["pad"], pad_dur, bright=0.44 if lvl < 4 else 0.52, detune=0.005, wobble=0.8)
        st0 = int(round(bsec(bar_beat) * SR))
        m = min(len(pad), N - st0)
        pads[st0:st0 + m] += pad[:m] * (0.19 if lvl == 2 else 0.24 if lvl == 3 else 0.28)
        if lvl >= 4:
            high = make_pad_chord([chord["arp"][2] + 12, chord["arp"][3] + 12], pad_dur, bright=0.35, detune=0.006, wobble=0.6)
            bells[st0:st0 + m] += high[:m] * 0.085

        # -------- short brass/pluck chord stabs accent the downbeat --------
        stab_gain = 0.11 if lvl >= 3 else 0.055
        for j, note in enumerate(chord["pad"][2:]):
            add_stereo(pluck, bsec(bar_beat), make_pluck(midi_hz(note + 12), SPB * 0.50, bright=0.64, wave_mix=0.55), stab_gain, -0.28 + 0.16 * j)

        # -------- bells / sparkle --------
        if lvl >= 3:
            for k, off in enumerate((0.0, 1.5, 2.5)):
                note = arp[(k + bar) % len(arp)] + 12
                add_stereo(bells, bsec(bar_beat + off), make_bell(midi_hz(note), 1.25), 0.11 if lvl < 4 else 0.145, -0.36 + 0.36 * k)
        elif lvl == 2:
            for q in range(4):
                note = arp[(q + bar) % len(arp)] + 12
                add_stereo(bells, bsec(bar_beat + q + 0.5), make_bell(midi_hz(note), 1.25), 0.17, 0.35 if q % 2 else -0.35)

    # -------- hero melodies: pluck always, brass on strong sections, octave as lift --------
    for phrase in range(8):
        lvl = PHRASE_LEVELS[phrase]
        start_beat = phrase * 16.0
        motif = MOTIF_ANTHEM if lvl >= 4 else MOTIF_CALL
        if phrase in (2, 3, 6, 7):
            motif = MOTIF_ANTHEM
        for beat, note, dur in motif:
            absolute = start_beat + beat
            freq = midi_hz(note)
            dur_s = dur * SPB
            # singing lead: all sections; softer during the bridge
            lead_gain = 0.25 if lvl >= 4 else 0.21 if lvl == 3 else 0.12
            sigp = make_pluck(freq, dur_s, bright=0.74 if lvl >= 4 else 0.62, wave_mix=0.48)
            add_stereo(pluck, bsec(absolute), sigp, lead_gain, 0.04 * math.sin(beat))
            if lvl >= 3:
                sigb = make_brass(freq, dur_s, bright=0.82 if lvl >= 4 else 0.70, detune=0.0032)
                add_stereo(brass, bsec(absolute), sigb, 0.205 if lvl >= 4 else 0.165, 0.0)
                if lvl >= 4:
                    # octave-below horn makes the chorus bigger, plus a quiet bell glint up high.
                    add_stereo(brass, bsec(absolute), make_brass(midi_hz(note - 12), dur_s, bright=0.62), 0.085, 0.22)
                    add_stereo(bells, bsec(absolute), make_bell(midi_hz(note + 12), 0.9), 0.085, -0.26)
        # pickup run into the next section on high-energy phrase ends
        if lvl >= 3:
            tail_notes = [78, 81, 83, 86] if phrase in (0, 4) else [81, 83, 85, 88]
            for k, note in enumerate(tail_notes):
                add_stereo(bells, bsec(start_beat + 15.0 + 0.25 * k), make_bell(midi_hz(note + 12), 0.55), 0.085, -0.4 + 0.26 * k)

    # -------- toms / cymbal swells / impacts --------
    for target_bar in (8, 20, 24, 28):
        tb = target_bar * 4
        for k, freq in enumerate((145.0, 125.0, 105.0, 88.0)):
            add_stereo(drums, bsec(tb - 0.25 * (4 - k)), make_tom(freq), 0.30 + 0.035 * k, -0.28 + 0.18 * k)

    for target_bar, dur_beats, seed in ((8, 4.0, 6310), (20, 4.0, 6311), (24, 4.0, 6312), (28, 4.0, 6313)):
        tb = target_bar * 4
        ris = make_riser(dur_beats * SPB, seed=seed)
        add_stereo(fx, bsec(tb - dur_beats), ris, 0.27, 0.0)

    for bar, seed in ((0, 6320), (8, 6321), (20, 6322), (24, 6323), (28, 6324)):
        b = bar * 4
        if bar == 0:
            add_stereo(fx, 0.0, make_impact(seed=seed, duration=1.25), 0.36, 0.0)
        add_stereo(fx, bsec(b), make_crash(1.8, seed), 0.38, -0.36)
        add_stereo(fx, bsec(b), make_crash(1.8, seed + 17), 0.30, 0.36)

    # -------- gentle sidechain pump on pads/bells --------
    t_all = np.arange(N, dtype=np.float32) / SR
    phase_beat = (t_all / SPB) % 1.0
    pump = 1.0 - 0.18 * np.exp(-phase_beat * 11.0)
    pads *= pump[:, None]
    bells *= (0.87 + 0.13 * pump)[:, None]

    # -------- mix --------
    mix = drums * 0.88 + bass + pluck + brass + pads + bells + fx
    # glue + soft clipping; keeps the fanfare dense but avoids hard clipping
    mix = np.tanh(mix * 1.30) / 1.30
    mix -= mix.mean(axis=0, keepdims=True)
    # A tiny edge fade avoids a sample-pop while keeping the loop downbeat immediate.
    n_in = int(0.004 * SR); n_out = int(0.028 * SR)
    mix[:n_in] *= np.linspace(0, 1, n_in, dtype=np.float32)[:, None]
    mix[-n_out:] *= np.linspace(1, 0, n_out, dtype=np.float32)[:, None]
    peak = float(np.max(np.abs(mix))) + 1e-9
    mix = mix / peak * 0.92
    rms = float(np.sqrt(np.mean(mix ** 2)))
    print(f"  result_lumen_anthem.wav: {len(mix)/SR:.3f}s peak={np.max(np.abs(mix)):.3f} rms={20*np.log10(rms+1e-9):.2f} dBFS")
    return mix.astype(np.float32)


if __name__ == "__main__":
    print("Synthesizing original Complete-result anthem ...")
    mix = render_result_anthem()
    write_wav(AUDIO / "result_lumen_anthem.wav", mix)
    print("Done.")
