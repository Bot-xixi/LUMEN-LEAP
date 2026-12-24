#!/usr/bin/env python3
"""Original electronic soundtrack + game SFX generator for 鲸跃光轨.

No samples are lifted from commercial music. Every beat, bassline, arpeggio and
sound effect is synthesized from scratch with numpy and written as 16-bit WAV.
"""
from __future__ import annotations

import math
import os
import random
import wave
from pathlib import Path

import numpy as np


ROOT = Path(__file__).resolve().parents[1]
AUDIO = ROOT / "Assets" / "Resources" / "Audio"
AUDIO.mkdir(parents=True, exist_ok=True)
SR = 44100
TAU = 2 * math.pi


def midi_hz(n):
    return 440.0 * (2.0 ** ((n - 69) / 12.0))


def db(x):
    return 10.0 ** (x / 20.0)


def env_ar(n, attack, release):
    e = np.ones(n, dtype=np.float32)
    a = min(n, int(attack * SR))
    r = min(n, int(release * SR))
    if a > 0:
        e[:a] *= np.linspace(0, 1, a, dtype=np.float32) ** 0.7
    if r > 0:
        e[-r:] *= np.linspace(1, 0, r, dtype=np.float32) ** 1.2
    return e


def fade_in_out(buf, fade_in=0.03, fade_out=1.5):
    n = len(buf)
    ni = min(n, int(fade_in * SR))
    no = min(n, int(fade_out * SR))
    if ni > 0:
        buf[:ni] *= np.linspace(0, 1, ni, dtype=np.float32)[:, None] ** 0.6
    if no > 0:
        buf[-no:] *= np.linspace(1, 0, no, dtype=np.float32)[:, None] ** 1.4
    return buf


def bandpass_noise(n, low, high, seed, order_power=1.0):
    rng = np.random.default_rng(seed)
    x = rng.standard_normal(n).astype(np.float32)
    spec = np.fft.rfft(x)
    freqs = np.fft.rfftfreq(n, 1 / SR)
    w = np.zeros_like(freqs)
    band = (freqs >= low) & (freqs <= high)
    w[band] = 1.0
    # gentle edges
    lo = max(low * 0.55, 1.0)
    hi = min(high * 1.7, SR * 0.49)
    ramp_in = (freqs >= lo) & (freqs < low)
    ramp_out = (freqs > high) & (freqs <= hi)
    w[ramp_in] = ((freqs[ramp_in] - lo) / (low - lo + 1e-9)) ** order_power
    w[ramp_out] = (1 - (freqs[ramp_out] - high) / (hi - high + 1e-9)) ** order_power
    y = np.fft.irfft(spec * w, n).astype(np.float32)
    y /= np.max(np.abs(y)) + 1e-9
    return y


def add_stereo(buf, start_sec, sig, gain=1.0, pan=0.0):
    """Mix a mono signal into a stereo float32 buffer at equal-power pan."""
    start = int(round(start_sec * SR))
    n = len(buf)
    if start >= n:
        return
    if start < 0:
        sig = sig[-start:]
        start = 0
    m = min(len(sig), n - start)
    if m <= 0:
        return
    pan = float(np.clip(pan, -1, 1))
    gl = gain * math.cos((pan + 1) * math.pi / 4)
    gr = gain * math.sin((pan + 1) * math.pi / 4)
    buf[start:start + m, 0] += sig[:m] * gl
    buf[start:start + m, 1] += sig[:m] * gr


# ---------------------------------------------------------------------------
# Instruments
# ---------------------------------------------------------------------------


def make_kick(punch=1.0, decay=8.5):
    n = int(0.42 * SR)
    t = np.arange(n, dtype=np.float32) / SR
    f = 47.0 + 128.0 * np.exp(-t * 33.0)
    phase = TAU * np.cumsum(f) / SR
    amp = np.exp(-t * decay) * (1 - np.exp(-t * 900))
    sig = np.sin(phase) * amp
    click = bandpass_noise(n, 1500, 6500, 12) * np.exp(-t * 170) * 0.28
    sig = np.tanh((sig + click) * (1.35 * punch))
    sig[: int(0.003 * SR)] *= np.linspace(0, 1, int(0.003 * SR))
    return sig.astype(np.float32) * 0.78


def make_clap(seed=3, brightness=1.0):
    n = int(0.32 * SR)
    t = np.arange(n, dtype=np.float32) / SR
    noise = bandpass_noise(n, 850, 3600 * brightness, seed)
    # three micro-bursts followed by a tail
    env = np.zeros(n, dtype=np.float32)
    for k, d in enumerate([0.0, 0.014, 0.030]):
        idx = int(d * SR)
        seg = np.exp(-(t[: n - idx]) * (55 - 10 * k)) * (0.55 + 0.13 * k)
        env[idx:] = np.maximum(env[idx:], seg)
    body = np.sin(TAU * 190 * t) * np.exp(-t * 40) * 0.22
    sig = noise * env * 0.85 + body
    sig /= np.max(np.abs(sig)) + 1e-9
    return sig.astype(np.float32) * 0.58


def make_hat(seed=7, open_=False):
    dur = 0.24 if open_ else 0.07
    n = int(dur * SR)
    t = np.arange(n, dtype=np.float32) / SR
    noise = bandpass_noise(n, 6800, 13500, seed)
    amp = np.exp(-t * (18 if open_ else 82))
    amp[: int(0.002 * SR)] *= np.linspace(0, 1, int(0.002 * SR))
    sig = noise * amp * (0.45 if open_ else 0.33)
    return sig.astype(np.float32)


def make_bass_note(freq, duration, bright=0.55, slide_from=None, detune=0.0):
    n = max(64, int(duration * SR * 1.05))
    t = np.arange(n, dtype=np.float32) / SR
    if slide_from is not None:
        g = 1 - np.exp(-t * 70)
        f = slide_from + (freq - slide_from) * g
        phase = TAU * np.cumsum(f) / SR
    else:
        phase = TAU * freq * (1 + detune * 0.0005) * t
    sig = np.zeros(n, dtype=np.float32)
    # band-limited saw-ish bass with a little square bite
    max_k = max(1, min(10, int(1900 * (0.5 + bright) / max(freq, 30))))
    for k in range(1, max_k + 1):
        amp = (1.0 / k ** (1.0 + 0.45 * (1 - bright)))
        if k % 2 == 0:
            amp *= 0.82 + 0.25 * bright
        sig += amp * np.sin(k * phase + 0.15 * k)
    sig *= (1 - np.exp(-t * 420)) * np.exp(-t * (2.6 + 1.8 * (1 - bright)))
    sig *= env_ar(n, 0.004, min(0.04, duration * 0.25))
    sig /= np.max(np.abs(sig)) + 1e-9
    return sig.astype(np.float32)


def make_pluck(freq, duration, bright=0.6, wave_mix=0.5):
    """A friendly synth pluck: sine body + additive saw harmonics."""
    n = max(64, int(duration * SR * 1.25))
    t = np.arange(n, dtype=np.float32) / SR
    phase = TAU * freq * t
    sig = np.sin(phase) * 0.9
    max_k = max(2, min(9, int((2600 + 2500 * bright) / max(freq, 60))))
    for k in range(2, max_k + 1):
        a = (wave_mix * 0.72 / (k ** (1.15 - 0.25 * bright)))
        sig += a * np.sin(k * phase + 0.08 * k)
    trem = 1.0 + 0.08 * np.sin(TAU * 5.2 * t)
    amp = (1 - np.exp(-t * 500)) * np.exp(-t * (5.0 + 3.5 * (1 - bright)))
    sig = sig * amp * trem * env_ar(n, 0.003, min(0.08, duration * 0.3))
    sig /= np.max(np.abs(sig)) + 1e-9
    return sig.astype(np.float32)


def make_pad_chord(notes, duration, bright=0.35, detune=0.004, wobble=0.5):
    """Wide stereo pad. Returns (n, 2) array."""
    n = int(duration * SR)
    t = np.arange(n, dtype=np.float32) / SR
    out = np.zeros((n, 2), dtype=np.float32)
    for ni, note in enumerate(notes):
        f0 = midi_hz(note)
        for side, dt in [(0, -detune), (1, detune)]:
            f = f0 * (1 + dt * (0.7 + 0.12 * ni))
            phase = TAU * f * t
            sig = np.zeros(n, dtype=np.float32)
            max_k = max(2, min(6, int(1700 / max(f, 80))))
            for k in range(1, max_k + 1):
                sig += (1.0 / (k ** (1.45 - bright * 0.35))) * np.sin(k * phase + 0.21 * k * (side + 1) + ni * 0.4)
            # breathing filter-like tremolo
            trem = 1.0 + wobble * 0.16 * np.sin(TAU * (0.19 + 0.021 * ni) * t + ni * 1.3 + side)
            sig *= trem * (0.55 + 0.45 * np.exp(-t * 0.18))
            out[:, side] += sig.astype(np.float32)
    out *= env_ar(n, 0.55, 0.75)[:, None]
    out /= max(1, len(notes)) ** 0.65
    return out


def make_bell(freq, duration=1.4):
    n = int(duration * SR)
    t = np.arange(n, dtype=np.float32) / SR
    parts = [(1.0, 1.0, 2.5), (2.01, 0.32, 4.0), (3.02, 0.2, 5.5), (4.76, 0.08, 8.0)]
    sig = np.zeros(n, dtype=np.float32)
    for ratio, amp, dec in parts:
        sig += amp * np.sin(TAU * freq * ratio * t + ratio) * np.exp(-t * dec)
    sig *= (1 - np.exp(-t * 400)) * env_ar(n, 0.002, 0.15)
    sig /= np.max(np.abs(sig)) + 1e-9
    return sig.astype(np.float32)


def make_riser(duration, seed=1):
    n = int(duration * SR)
    t = np.arange(n, dtype=np.float32) / SR
    noise = bandpass_noise(n, 900, 9500, seed)
    # sweep emphasis by amplitude modulation
    sig = noise * (t / duration) ** 2.2 * 0.75
    sig += 0.22 * np.sin(TAU * (240 * t + 160 * t * t / duration)) * (t / duration) ** 2
    sig *= env_ar(n, 0.08, 0.09)
    return sig.astype(np.float32)


def make_impact(seed=5, duration=1.2):
    n = int(duration * SR)
    t = np.arange(n, dtype=np.float32) / SR
    noise = bandpass_noise(n, 80, 7000, seed) * np.exp(-t * 3.6) * 0.6
    boom = np.sin(TAU * (45 + 55 * np.exp(-t * 18)) * t) * np.exp(-t * 3.2) * 0.9
    mix = noise + boom
    mix /= np.max(np.abs(mix)) + 1e-9
    return mix.astype(np.float32) * 0.6


# ---------------------------------------------------------------------------
# Song arrangements
# ---------------------------------------------------------------------------

PEAK_LABELS = ("chorus", "drop", "drop2", "drop3", "final")
CH_MAJ7 = (0, 4, 7, 11)
CH_MIN7 = (0, 3, 7, 10)
CH_DOM7 = (0, 4, 7, 10)
CH_MAJ6 = (0, 4, 7, 9)


SONGS = [
    {
        "id": "neon-warmup",
        "file": "song_easy.wav",
        "bpm": 112,
        "beats": 208,
        "seed": 11,
        "key": "C major",
        # v67: the complete original 104-beat journey becomes the first half; an
        # Em/Am colour turn, new build and a third, brighter final chorus extend it to
        # 208 beats. 0..12 = C-Am-F-G x3 + C, then F-G-Em / Am-G / C-G-Am-F / G / F-G-C.
        "roots": [48, 45, 41, 43, 48, 45, 41, 43, 48, 45, 41, 43, 48,
                  41, 43, 40, 45, 43, 48, 43, 45, 41, 43, 41, 43, 48],
        "intervals": ([CH_MAJ7, CH_MIN7, CH_MAJ7, CH_DOM7] * 3 + [CH_MAJ7] +
                      [CH_MAJ7, CH_DOM7, CH_MIN7, CH_MIN7, CH_DOM7, CH_MAJ7, CH_DOM7, CH_MIN7,
                       CH_MAJ7, CH_DOM7, CH_MAJ7, CH_DOM7, CH_MAJ7]),
        "sections": [(0, 16, 0, "intro"), (16, 56, 2, "verse"), (56, 64, 3, "build"),
                     (64, 96, 3, "chorus"), (96, 104, 1, "break"), (104, 128, 2, "verse"),
                     (128, 144, 3, "build"), (144, 176, 3, "chorus"), (176, 184, 1, "break"),
                     (184, 208, 3, "final")],
        "kick_gain": 0.92, "snare_gain": 0.72, "hat_gain": 0.68, "bass_gain": 0.74,
        "pad_gain": 0.25, "arp_gain": 0.42, "lead_gain": 0.26, "bell_gain": 0.28,
        "bright": 0.45,
        "pattern": "easy",
        "arp": [0, -1, 1, 2, -1, 3, 2, 1, 0, -1, 2, 4, 3, -1, 2, 1],
        "hook": [0, -1, 2, 3, 4, -1, 3, 2, -1, 1, 2, -1, 4, 3, 2, 1],
        "hook_final": [4, -1, 5, 6, 5, -1, 4, 5, -1, 4, 5, 6, 5, 4, 3, 4],
        "bass_style": "groove",
    },
    {
        "id": "lumen-leap",
        "file": "song_normal.wav",
        "bpm": 128,
        "beats": 272,
        "seed": 23,
        "key": "D minor → F major lift",
        # v67: the full 136-beat D-minor song stays as the first half; the second half
        # returns through F-C-Dm-Bb and resolves Bb-C into the new F-C-Bb-C final lift.
        "roots": ([38, 34, 41, 36] * 4 + [38, 41, 36, 38, 34, 36, 38, 41, 36, 38, 34, 38, 41, 36, 34, 36, 38, 34]),
        "intervals": ([CH_MIN7, CH_MAJ7, CH_MAJ7, CH_MAJ6] * 4 + [CH_MIN7,
                      CH_MAJ7, CH_MAJ6, CH_MIN7, CH_MAJ7, CH_MAJ6, CH_MIN7, CH_MAJ7, CH_MAJ6, CH_MIN7,
                      CH_MAJ7, CH_MIN7, CH_MAJ7, CH_MAJ6, CH_MAJ7, CH_MAJ6, CH_MIN7, CH_MAJ7]),
        "sections": [(0, 16, 0, "intro"), (16, 48, 2, "verse"), (48, 64, 3, "build"),
                     (64, 96, 3, "chorus"), (96, 104, 1, "break"), (104, 128, 3, "chorus"),
                     (128, 136, 1, "break"), (136, 160, 2, "verse"), (160, 184, 3, "build"),
                     (184, 216, 3, "chorus"), (216, 224, 1, "break"), (224, 256, 3, "final"),
                     (256, 272, 0, "outro")],
        "kick_gain": 1.0, "snare_gain": 0.8, "hat_gain": 0.76, "bass_gain": 0.82,
        "pad_gain": 0.26, "arp_gain": 0.48, "lead_gain": 0.31, "bell_gain": 0.3,
        "bright": 0.62,
        "pattern": "normal",
        "arp": [0, -1, 2, 3, -1, 4, 3, 2, 5, -1, 4, 3, 2, 4, -1, 1],
        "hook": [4, -1, 5, 4, 3, 2, 4, -1, 5, 6, 5, 4, 3, -1, 4, 2],
        "hook_final": [6, -1, 5, 4, 3, 4, 5, -1, 6, 5, 4, 3, 4, -1, 5, 3],
        "bass_style": "octave",
    },
    {
        "id": "overclock-nebula",
        "file": "song_hard.wav",
        "bpm": 150,
        "beats": 336,
        "seed": 37,
        "key": "E minor (harmonic B7 lift)",
        # v67: the original 168-beat first half stays. The second half adds a new
        # C-D-B7→Em build, Am-C reflective break, a G-Am-B7 climb and an extended
        # 32-beat Em-C-G-D final, ending on a quiet Em outro.
        "roots": ([40, 36, 43, 38] * 5 + [40, 40, 36, 43, 38, 36, 38, 47, 40, 36, 43, 38, 45, 36, 43, 45, 47, 40, 36, 43, 38, 40]),
        "intervals": ([CH_MIN7, CH_MAJ7, CH_MAJ7, CH_DOM7] * 5 + [CH_MIN7,
                      CH_MIN7, CH_MAJ7, CH_MAJ7, CH_DOM7, CH_MAJ7, CH_DOM7, CH_DOM7, CH_MIN7,
                      CH_MAJ7, CH_MAJ7, CH_DOM7, CH_MIN7, CH_MAJ7, CH_MAJ7, CH_MIN7, CH_DOM7,
                      CH_MIN7, CH_MAJ7, CH_MAJ7, CH_DOM7, CH_MIN7]),
        "sections": [(0, 16, 0, "intro"), (16, 48, 2, "verse"), (48, 64, 3, "build"),
                     (64, 96, 3, "drop"), (96, 112, 1, "break"), (112, 144, 3, "drop2"),
                     (144, 160, 3, "drop3"), (160, 168, 1, "break"), (168, 200, 2, "verse"),
                     (200, 224, 3, "build"), (224, 256, 3, "drop2"), (256, 272, 1, "break"),
                     (272, 296, 3, "build"), (296, 328, 3, "final"), (328, 336, 0, "outro")],
        "kick_gain": 1.05, "snare_gain": 0.9, "hat_gain": 0.84, "bass_gain": 0.9,
        "pad_gain": 0.23, "arp_gain": 0.5, "lead_gain": 0.34, "bell_gain": 0.26,
        "bright": 0.82,
        "pattern": "hard",
        "arp": [0, 2, 4, 3, 5, 4, 2, 3, 4, 6, 5, 4, 7, 5, 4, 2],
        "hook": [5, 4, 6, 5, 7, -1, 6, 4, 5, 7, 6, 5, 4, 5, 3, 2],
        "hook_final": [7, 6, 5, 7, 6, -1, 5, 4, 5, 6, 7, 5, 6, 4, 5, 3],
        "bass_style": "acid",
    },
]


def section_at(song, beat):
    b = beat % song["beats"] if beat >= song["beats"] else beat
    for (s, e, energy, label) in song["sections"]:
        if s <= b < e:
            return s, e, energy, label
    return song["beats"], song["beats"], 0, "outro"


def chord_at(song, beat):
    count = len(song["roots"])
    idx = int(math.floor(beat / 8.0)) % count
    return song["roots"][idx], song["intervals"][idx], idx


def chord_pool(song, beat):
    root, iv, _ = chord_at(song, beat)
    base = root + 24
    tone = [base + i for i in iv]
    return tone + [t + 12 for t in tone]


def render_song(song):
    bpm = song["bpm"]
    beats = song["beats"]
    spb = 60.0 / bpm
    # v67: the original 2.4 s tail is doubled too, so the WAV's total duration is
    # exactly 2.0x the v66 file while the playable beat clock also doubles.
    tail = 4.8
    total_dur = beats * spb + tail
    n = int(total_dur * SR) + SR
    rng = np.random.default_rng(song["seed"])
    drums = np.zeros((n, 2), dtype=np.float32)
    bass = np.zeros((n, 2), dtype=np.float32)
    arp = np.zeros((n, 2), dtype=np.float32)
    lead = np.zeros((n, 2), dtype=np.float32)
    pads = np.zeros((n, 2), dtype=np.float32)
    bells = np.zeros((n, 2), dtype=np.float32)
    fx = np.zeros((n, 2), dtype=np.float32)

    kick = make_kick(punch=1.0 if song["pattern"] != "easy" else 0.85, decay=8.2 if song["pattern"] != "hard" else 9.5)
    clap = make_clap(seed=song["seed"] + 2, brightness=1.0 + 0.2 * song["bright"])
    hat_c = make_hat(song["seed"] + 3, False)
    hat_o = make_hat(song["seed"] + 4, True)
    hat_c2 = make_hat(song["seed"] + 5, False)

    def drum(sig, beat, gain, pan=0.0):
        add_stereo(drums, beat * spb, sig, gain, pan)

    # -------- Pads: one long chord every 8 beats --------
    pad_cursor = 0
    while pad_cursor < beats:
        root, iv, idx = chord_at(song, pad_cursor)
        _, _, energy, label = section_at(song, pad_cursor)
        d = 8 * spb + 0.35
        notes = [root + 12 + i for i in iv] + [root + 24]
        gain_boost = {"intro": 1.15, "break": 1.35, "outro": 1.25}.get(label, 1.0)
        pad = make_pad_chord(notes, d, bright=0.28 + 0.28 * song["bright"], wobble=0.65)
        start = int(pad_cursor * spb * SR)
        # fade at section boundaries (simply cap at song duration)
        m = min(len(pad), n - start)
        pads[start:start + m] += pad[:m] * song["pad_gain"] * gain_boost
        # small high harmonic shimmer
        if label in PEAK_LABELS or label in ("intro", "break"):
            high = make_pad_chord([notes[1] + 24, notes[2] + 24], d, bright=0.25, detune=0.007, wobble=0.2)
            bells[start:start + m] += high[:m] * 0.035
        pad_cursor += 8

    # a global beat-synchronous "pump" on the pads for a modern electronic feel
    t_all = np.arange(n, dtype=np.float32) / SR
    phase_beat = (t_all / spb) % 1.0
    pump = 1.0 - 0.25 * np.exp(-phase_beat * 9.0)
    pads *= pump[:, None]

    # -------- Drums / bass / arp / lead loop over beats --------
    for b in range(beats):
        _, _, energy, label = section_at(song, b)
        bar_beat = b % 4
        # KICK
        if energy >= 2:
            drum(kick, b, song["kick_gain"] * 0.82)
            if song["pattern"] == "hard" and energy == 3 and label in ("final", "drop2", "drop3"):
                drum(kick, b + 0.5, song["kick_gain"] * 0.46)
            if label == "final" and song["pattern"] != "hard":
                drum(kick, b + 0.5, song["kick_gain"] * 0.30)
        elif energy == 1:
            if bar_beat in (0, 2):
                drum(kick, b, song["kick_gain"] * 0.55)
        else:
            # soft pulse in intro after 2 bars and a heartbeat in outro
            if b >= 8 and bar_beat in (0, 2) and label == "intro":
                drum(kick, b, song["kick_gain"] * 0.44)
            if label == "outro" and bar_beat == 0:
                drum(kick, b, song["kick_gain"] * 0.4)

        # CLAP / SNARE
        if energy >= 2 and bar_beat in (1, 3) and label not in ("build",):
            drum(clap, b, song["snare_gain"] * 0.86, 0.05)
        if label == "build":
            # 8th-note snare build, ending in a 16th-note roll in its final beat
            local_energy = 0.38 + 0.36 * ((b - section_at(song, b)[0]) / 16.0)
            drum(clap, b, song["snare_gain"] * local_energy, -0.05)
            drum(clap, b + 0.5, song["snare_gain"] * local_energy * 0.9, 0.08)
            if b + 1 >= section_at(song, b)[1]:
                for q in (0.25, 0.5, 0.75):
                    drum(clap, b + q, song["snare_gain"] * (0.62 + 0.16 * (q - 0.25) / 0.5), 0.0)
        # HATS
        if energy >= 2:
            drum(hat_c, b + 0.5, song["hat_gain"] * 0.72, 0.15)
            if label == "final" and bar_beat == 0:
                drum(hat_o, b, song["hat_gain"] * 0.28, -0.10)
            if bar_beat in (1, 3):
                drum(hat_o, b + 0.5, song["hat_gain"] * 0.5, -0.18)
            if energy == 3:
                drum(hat_c2, b + 0.25, song["hat_gain"] * 0.38, -0.25)
                drum(hat_c, b + 0.75, song["hat_gain"] * 0.44, 0.25)
                if song["pattern"] == "hard":
                    drum(hat_c2, b + 0.125, song["hat_gain"] * 0.2, -0.3)
                    drum(hat_c2, b + 0.625, song["hat_gain"] * 0.22, 0.3)
        elif energy == 1 or (energy == 0 and b >= 8):
            drum(hat_c, b + 0.5, song["hat_gain"] * (0.32 if energy == 1 else 0.2), 0.2 if b % 2 else -0.2)
            if label == "break":
                drum(hat_c2, b + 0.75, song["hat_gain"] * 0.14, 0.36)

        # BASS
        root, iv, cidx = chord_at(song, b)
        if energy >= 1:
            if energy == 1:
                # long, round bass notes on each beat
                note = root + (12 if b % 4 == 2 else 0)
                sig = make_bass_note(midi_hz(note), spb * 0.92, bright=0.25 + 0.1 * song["bright"])
                add_stereo(bass, b * spb, sig, song["bass_gain"] * 0.58, 0.0)
            else:
                steps = 16
                step_dur = spb / 4.0
                if song["bass_style"] == "groove":
                    pat = [0, None, 0, None, 12, None, 0, None, 7, None, 0, None, 12, None, 7, None] if bar_beat % 2 == 0 else [0, None, 0, 7, None, 0, 12, None, 7, None, 0, None, 12, 7, 0, None]
                elif song["bass_style"] == "octave":
                    pat = [0, None, 0, 12, None, 0, 7, 12, None, 0, 12, None, 7, 12, 0, None] if bar_beat % 2 == 0 else [0, None, 12, 0, 7, None, 12, 0, None, 12, 7, None, 0, 12, 7, None]
                else:  # acid
                    pat = [0, 0, 12, 0, 7, 0, 12, 10, 0, 0, 12, 14, 7, 12, 10, 12] if bar_beat % 2 == 0 else [0, 12, 0, 7, 12, 14, 12, 7, 0, 12, 0, 10, 12, 14, 15, 12]
                for st in range(steps):
                    off = pat[st]
                    if off is None:
                        continue
                    if song["pattern"] == "easy" and st % 2 == 1:
                        continue
                    dur = step_dur * (0.94 if song["pattern"] == "hard" else 1.15)
                    prev_off = pat[st - 1] if st > 0 else None
                    slide = midi_hz(root + prev_off) if (prev_off is not None and song["pattern"] == "hard" and st % 4 == 2) else None
                    sig = make_bass_note(midi_hz(root + off), dur, bright=(0.32 + 0.35 * song["bright"]) if song["pattern"] != "hard" else 0.78, slide_from=slide)
                    vel = 1.0 if st % 4 == 0 else (0.84 if st % 4 == 2 else 0.68)
                    add_stereo(bass, (b + st / 4.0) * spb, sig, song["bass_gain"] * 0.6 * vel, 0.0)

    # -------- Arp / lead line (16th grid over the whole song) --------
    total_steps = beats * 4
    pool = None
    for st in range(total_steps):
        beat = st / 4.0
        bsec, esec, energy, label = section_at(song, beat)
        if energy == 0 and not (beat >= 8 and label == "intro") and label != "outro":
            continue
        step_in_chord = st % 32
        if pool is None or step_in_chord == 0:
            pool = chord_pool(song, beat)
        is_chorus = energy == 3 and label in PEAK_LABELS
        is_build = label == "build"
        is_final = label == "final"
        hook_pattern = song.get("hook_final", song["hook"]) if is_final else song["hook"]
        hook_from = 8 if (is_final and "hook_final" in song) else 16
        if song["pattern"] == "easy":
            if st % 2 == 1:
                continue
            if energy == 0 and beat >= 8:
                pat = [0, 1, 2, 3, 2, 1, 3, 2]
                pidx = pat[(st // 2) % 8]
                gain = song["arp_gain"] * 0.55
                bright = 0.3
                octv = 0
            elif is_chorus:
                pat = hook_pattern if (beat - bsec) >= hook_from else song["arp"]
                pidx = pat[st % 16]
                if pidx < 0:
                    continue
                gain = song["arp_gain"] * (1.0 if st % 4 == 0 else 0.8)
                bright = 0.62
                octv = 12 if (st % 8 == 4) else 0
            elif energy >= 2:
                pidx = song["arp"][st % 16]
                if pidx < 0:
                    continue
                gain = song["arp_gain"] * 0.72
                bright = 0.48
                octv = 0
            else:
                gain = song["arp_gain"] * 0.42
                pidx = [0, 2, 1, 3][(st // 2) % 4]
                bright = 0.25
                octv = 0
            note = pool[pidx % len(pool)] + octv
            dur = spb * (0.8 if energy < 3 else 0.45)
            sig = make_pluck(midi_hz(note), dur, bright=bright, wave_mix=0.38)
            pan = 0.3 * math.sin(st * 0.8)
            add_stereo(arp, beat * spb, sig, gain, pan)
            if is_final and is_chorus and (beat - bsec) >= hook_from:
                add_stereo(lead, beat * spb, make_pluck(midi_hz(note + 12), dur * 0.92, bright=bright, wave_mix=0.34),
                           gain * 0.34, -pan * 1.35)
            # echo
            add_stereo(arp, (beat + 0.5) * spb, make_pluck(midi_hz(note), dur * 0.9, bright=bright * 0.7, wave_mix=0.3), gain * 0.26, -pan)
        else:
            # normal / hard: a 16th-note arpeggio, with a separate hook phrase in choruses
            use_hook = is_chorus and (beat - bsec) >= hook_from and (st % 4 != 3)
            if is_build and energy == 2:
                # sparse pick-up in the first half of build
                if st % 2 == 1:
                    continue
            if is_chorus and use_hook:
                pat = hook_pattern
                pidx = pat[st % 16]
                if pidx < 0:
                    continue
                gain = song["lead_gain"] * (1.2 if st % 4 == 0 else 0.95)
                bright = 0.6 + 0.25 * song["bright"]
                octv = 0
                dest = lead
            else:
                pat = song["arp"]
                pidx = pat[st % 16]
                if pidx < 0:
                    continue
                if song["pattern"] == "hard" and is_chorus and st % 8 in (3, 6):
                    pidx = (pidx + 1) % len(pool)
                gain = song["arp_gain"] * (0.9 if st % 4 == 0 else 0.7)
                bright = 0.48 + 0.25 * song["bright"] + (0.1 if is_chorus else 0.0)
                octv = 12 if (is_chorus and st % 8 == 6) else 0
                dest = arp
            note = pool[pidx % len(pool)] + octv
            dur = spb * (0.48 if energy == 3 else 0.66)
            sig = make_pluck(midi_hz(note), dur, bright=bright, wave_mix=0.52 if dest is lead else 0.38)
            pan = 0.26 * math.sin(st * 0.73 + 0.4)
            add_stereo(dest, beat * spb, sig, gain, pan)
            if is_final and dest is lead:
                add_stereo(lead, beat * spb, make_pluck(midi_hz(note + 12), dur * 0.92, bright=bright, wave_mix=0.34),
                           gain * 0.30, -pan * 1.35)
            # ping-pong echoes (dotted 8th and next 8th)
            add_stereo(dest, (beat + 0.5) * spb, make_pluck(midi_hz(note), dur * 0.8, bright=bright * 0.6, wave_mix=0.3), gain * 0.23, -pan)
            add_stereo(dest, (beat + 0.75) * spb, make_pluck(midi_hz(note), dur * 0.65, bright=bright * 0.45, wave_mix=0.2), gain * 0.10, pan)

    # -------- Bells at phrase starts and sparse glints --------
    for b in range(0, beats, 8):
        root, iv, _ = chord_at(song, b)
        _, _, energy, label = section_at(song, b)
        g = song["bell_gain"] * (1.05 if energy <= 1 else 0.62)
        top = root + 36
        for k, off in enumerate([iv[0], iv[2], iv[1] + 12]):
            note = top + off
            sig = make_bell(midi_hz(note), 1.6 if k == 0 else 1.2)
            add_stereo(bells, b * spb + k * 0.11, sig, g * (0.85 if k == 0 else 0.55), -0.35 + k * 0.35)
    # sporadic high twinkles in the intro and break
    for b in range(0, beats, 4):
        _, _, energy, label = section_at(song, b)
        if label == "intro" or label == "break":
            for k in range(4):
                beat2 = b + 0.75 + k * 0.75
                if beat2 >= beats:
                    break
                if rng.random() < 0.6:
                    _, iv, _ = chord_at(song, beat2)
                    root, _, _ = chord_at(song, beat2)
                    note = root + 48 + rng.choice(iv) + 12
                    add_stereo(bells, beat2 * spb, make_bell(midi_hz(note), 0.9), song["bell_gain"] * 0.32, rng.uniform(-0.6, 0.6))

    # -------- Section transitions: risers and impacts --------
    for i, (s, e, energy, label) in enumerate(song["sections"]):
        if i + 1 < len(song["sections"]):
            ns, ne, ne_energy, nlabel = song["sections"][i + 1]
            if ne_energy == 3 and nlabel in PEAK_LABELS:
                riser_dur = 4 * spb if label != "build" else 8 * spb
                ris = make_riser(riser_dur, seed=song["seed"] + i)
                add_stereo(fx, (ns * spb - riser_dur), ris, 0.27 if label != "build" else 0.32, 0.0)
                # stereo wide noise sweep for the final two beats
                imp = make_impact(seed=song["seed"] + 20 + i)
                add_stereo(fx, ns * spb, imp, 0.48, 0.0)
            elif ne_energy == 0:
                # gentle downlift whoosh
                nwh = int(2.0 * spb * SR)
                tw = np.arange(nwh, dtype=np.float32) / SR
                sweep = bandpass_noise(nwh, 300, 5500, song["seed"] + 40 + i) * np.exp(-tw * 2.0) * 0.35
                add_stereo(fx, e * spb, sweep, 0.16, 0.0)

    # -------- Mix --------
    # sidechain the bass and pads gently so the kick punches through
    duck = 1.0 - 0.16 * np.exp(-phase_beat * 14.0)
    bass_mix = bass * duck[:, None]
    mix = drums * 0.88 + bass_mix + arp + lead + pads + bells + fx
    # gentle bus saturation (adds loudness and glue without sounding harsh)
    mix = np.tanh(mix * 1.28) / 1.28
    # v67 emotional dynamics: verse and breakdown pull back, builds crescendo, and
    # the last drop/final sit above the chorus. The level curve is smoothed by two
    # short box filters so section changes have no audible steps.
    dyn = np.ones(n, dtype=np.float32)
    last_level = 1.0
    for (ds, de, de_energy, dlabel) in song["sections"]:
        da = max(0, int(round(ds * spb * SR)))
        db = min(n, int(round(de * spb * SR)))
        if db <= da:
            continue
        if dlabel == "build":
            dyn[da:db] = np.linspace(0.84, 1.02, db - da, dtype=np.float32)
            last_level = 1.02
        else:
            if dlabel == "final":
                level = 1.08
            elif dlabel == "drop3":
                level = 1.05
            elif dlabel == "drop2":
                level = 1.03
            elif de_energy == 3:
                level = 1.0
            elif de_energy == 2:
                level = 0.84
            elif de_energy == 1:
                level = 0.78
            else:
                level = 0.82
            dyn[da:db] = level
            last_level = level
    dyn[int(round(beats * spb * SR)):] = last_level
    smooth_w = max(3, int(0.16 * SR))
    for _ in range(2):
        padw = smooth_w // 2
        cs = np.cumsum(np.pad(dyn, (padw, padw), mode="edge"), dtype=np.float64)
        dyn = ((cs[smooth_w:] - cs[:-smooth_w]) / smooth_w).astype(np.float32)
    mix *= dyn[:n, None]
    # remove subsonic rumble / DC
    mix -= mix.mean(axis=0, keepdims=True)
    # trim to exact duration
    mix = mix[: int(total_dur * SR)]
    fade_in_out(mix, 0.05, tail * 0.9)
    peak = float(np.max(np.abs(mix))) + 1e-9
    mix = mix / peak * 0.92
    rms = float(np.sqrt(np.mean(mix ** 2)))
    print(f"  {song['file']}: {total_dur:.2f}s peak={np.max(np.abs(mix)):.3f} rms={rms:.3f}")
    return mix.astype(np.float32)


def write_wav(path, stereo, mono=False):
    arr = np.asarray(stereo)
    if arr.ndim == 1:
        arr = np.stack([arr, arr], axis=1)
    if mono:
        arr = arr.mean(axis=1, keepdims=True)
    arr = np.clip(arr, -0.99, 0.99)
    pcm = (arr * 32767.0).astype("<i2")
    channels = 1 if mono else 2
    with wave.open(str(path), "wb") as w:
        w.setnchannels(channels)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(pcm.reshape(-1).tobytes())
    print("  wrote", path.name, f"{len(arr) / SR:.2f}s", f"{path.stat().st_size / 1048576:.1f} MB")


# ---------------------------------------------------------------------------
# Sound effects
# ---------------------------------------------------------------------------


def make_sfx():
    print("Synthesizing sound effects...")
    rng = np.random.default_rng(7)

    def save(name, mono, peak=0.82):
        mono = np.asarray(mono, dtype=np.float32)
        mono = mono / (np.max(np.abs(mono)) + 1e-9) * peak
        write_wav(AUDIO / name, mono, mono=True)

    # UI click
    n = int(0.095 * SR)
    t = np.arange(n) / SR
    f = 880 + 380 * np.exp(-t * 50)
    sig = np.sin(TAU * np.cumsum(f) / SR * 1.0) * np.exp(-t * 30)
    sig += 0.25 * np.sin(TAU * 1760 * t) * np.exp(-t * 55)
    save("sfx_click.wav", sig, 0.62)

    # soft hover confirm (shorter, lower)
    n = int(0.055 * SR)
    t = np.arange(n) / SR
    save("sfx_back.wav", np.sin(TAU * (520 - 1400 * t) * t) * np.exp(-t * 45), 0.42)

    # Saber swings. Blue is brighter and higher than red; both have a brief whoosh.
    for name, base, top, noise_hi, dur, seed in [("sfx_slash_blue.wav", 520, 1850, 7000, 0.21, 11),
                                                  ("sfx_slash_red.wav", 310, 1120, 5200, 0.24, 17)]:
        n = int(dur * SR)
        t = np.arange(n) / SR
        u = t / dur
        f = base + (top - base) * u ** 0.65
        ph = TAU * np.cumsum(f) / SR
        hum = np.sin(ph) * 0.6 + np.sin(ph * 2.01) * 0.22 + np.sin(ph * 3.03) * 0.1
        whoosh = bandpass_noise(n, base * 0.8, noise_hi, seed) * np.exp(-((u - 0.36) / 0.27) ** 2) * 0.85
        snap = np.exp(-t * 90) * 0.35
        env = np.clip(np.sin(np.pi * np.clip(u * 1.08, 0, 1)) ** 0.65, 0, 1)
        # final bright transient tick
        click = np.sin(TAU * (noise_hi * 0.35) * t) * np.exp(-((u - 0.93) / 0.04) ** 2) * 0.28
        sig = (hum * 0.52 + whoosh + snap) * env + click
        save(name, sig, 0.78)

    # Hit chimes: bright but short, so rapid notes don't smear.
    def chime(freqs, dur, decay, seed=0):
        n = int(dur * SR)
        t = np.arange(n) / SR
        sig = np.zeros(n, dtype=np.float32)
        for i, f in enumerate(freqs):
            sig += (0.9 / (1 + 0.45 * i)) * np.sin(TAU * f * t + i) * np.exp(-t * (decay + 2.5 * i))
            sig += 0.22 * np.sin(TAU * f * 2.0 * t) * np.exp(-t * (decay * 1.9 + 2.5 * i))
        sig *= (1 - np.exp(-t * 700))
        sparkle = bandpass_noise(n, 5000, 12000, seed + 33) * np.exp(-t * 55) * 0.18
        return sig / (np.max(np.abs(sig)) + 1e-9) * 0.82 + sparkle

    save("sfx_hit_perfect.wav", chime([1046.5, 1318.5, 1568.0, 2093.0], 0.36, 10.5, 1), 0.8)
    save("sfx_hit_great.wav", chime([783.99, 1046.5, 1568.0], 0.30, 13.5, 2), 0.72)
    save("sfx_hit_good.wav", chime([659.25, 880.0], 0.24, 17.0, 3), 0.6)

    # Miss: a soft, non-punishing "thup" rather than an alarm.
    n = int(0.28 * SR)
    t = np.arange(n) / SR
    sig = np.sin(TAU * np.cumsum(150 * np.exp(-t * 6) + 58) / SR) * np.exp(-t * 16)
    sig += bandpass_noise(n, 180, 1100, 22) * np.exp(-t * 35) * 0.35
    save("sfx_miss.wav", sig, 0.48)

    # Jump spring
    n = int(0.32 * SR)
    t = np.arange(n) / SR
    u = t / 0.32
    f = 280 + 760 * u ** 1.35
    sig = np.sin(TAU * np.cumsum(f) / SR) * (1 - u) ** 0.6 * 0.8
    sig += np.sin(TAU * np.cumsum(f * 1.5) / SR) * (1 - u) ** 1.2 * 0.25
    sig += bandpass_noise(n, 1500, 7500, 30) * np.exp(-((u - 0.25) / 0.22) ** 2) * 0.34
    save("sfx_jump.wav", sig, 0.7)

    # Landing tick
    n = int(0.14 * SR)
    t = np.arange(n) / SR
    sig = np.sin(TAU * (95 * np.exp(-t * 20) + 48) * t) * np.exp(-t * 26)
    save("sfx_land.wav", sig, 0.5)

    # Void fall: descending detuned whistle + airy dissolve
    n = int(1.15 * SR)
    t = np.arange(n) / SR
    u = t / 1.15
    f = 720 * np.exp(-u * 3.0) + 65
    ph = TAU * np.cumsum(f) / SR
    sig = (np.sin(ph) * 0.6 + np.sin(ph * 1.012) * 0.35 + np.sin(ph * 2.0) * 0.12) * (1 - u) ** 1.25
    sig += bandpass_noise(n, 350, 6000, 48) * (1 - u) ** 2 * 0.3 * (0.6 + 0.4 * np.sin(TAU * 11 * t))
    save("sfx_fall.wav", sig, 0.72)

    # Countdown and start
    n = int(0.17 * SR)
    t = np.arange(n) / SR
    sig = np.sin(TAU * 880 * t) * np.exp(-t * 32) + 0.3 * np.sin(TAU * 1760 * t) * np.exp(-t * 50)
    save("sfx_count.wav", sig, 0.56)
    n = int(0.55 * SR)
    t = np.arange(n) / SR
    sig = np.zeros(n, dtype=np.float32)
    for i, f in enumerate([523.25, 659.25, 783.99, 1046.5]):
        sig += (0.7 - 0.08 * i) * np.sin(TAU * f * t + i * 0.3) * np.exp(-t * (6.5 + i * 0.8))
    sig += bandpass_noise(n, 2000, 9000, 55) * np.exp(-t * 16) * 0.2
    save("sfx_start.wav", sig, 0.78)

    # Tiny chart editor metronome sounds (low and high accent)
    for name, freq in [("sfx_metro_low.wav", 660.0), ("sfx_metro_high.wav", 990.0)]:
        n = int(0.06 * SR)
        t = np.arange(n) / SR
        save(name, np.sin(TAU * freq * t) * np.exp(-t * 72), 0.55)


if __name__ == "__main__":
    print(f"Writing audio to {AUDIO}")
    for song in SONGS:
        print("Rendering", song["id"], song["bpm"], "BPM")
        mix = render_song(song)
        write_wav(AUDIO / song["file"], mix)
    make_sfx()
    print("Audio done.")
