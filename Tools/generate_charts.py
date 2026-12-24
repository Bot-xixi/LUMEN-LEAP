#!/usr/bin/env python3
"""Build the three hand-authored / motif-generated charts for 鲸跃光轨.

Run after the audio generator. It also drives a bot through every chart using
the real movement speed, jump arc and nearest-lane rules, so an unplayable row
or unreachable note is reported immediately.
"""
from __future__ import annotations

import json
import math
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "Assets" / "Resources" / "Charts"
OUT.mkdir(parents=True, exist_ok=True)

LANE_WIDTH = 2.0
MAX_LANE_SPEED = 6.0  # lanes / second (baseMoveSpeed 12 u/s at sensitivity 1.0)


class Builder:
    def __init__(self, meta, jump_air_beats=2.0, row_step=0.5):
        self.meta = dict(meta)
        self.jump_air_beats = jump_air_beats
        self.row_step = row_step
        self.n_rows = int(round(self.meta["lengthBeats"] / row_step)) + 12
        self.masks = [15] * self.n_rows
        self.fx = [["S", "S", "S", "S"] for _ in range(self.n_rows)]
        self.notes = []
        self.pads = []
        self.seed = self.meta.get("seed", 1)

    def row(self, beat):
        return int(round(beat / self.row_step))

    def clear(self, beat, beat_len, lanes):
        r0 = self.row(beat)
        r1 = self.row(beat + beat_len)
        for r in range(r0, min(r1, self.n_rows - 1)):
            for lane in lanes:
                if not self._ground_note_on_row(r, lane):
                    self.masks[r] &= ~(1 << lane)

    def clear_rows(self, beat, row_count, lanes):
        r0 = self.row(beat)
        for r in range(r0, r0 + row_count):
            if 0 <= r < self.n_rows:
                for lane in lanes:
                    if not self._ground_note_on_row(r, lane):
                        self.masks[r] &= ~(1 << lane)

    def _ground_note_on_row(self, r, lane):
        beat_lo = r * self.row_step - 1e-6
        beat_hi = (r + 1) * self.row_step - 1e-6
        for n in self.notes:
            if n["lane"] == lane and n["height"] < 1.9 and beat_lo <= n["beat"] < beat_hi:
                return True
        return False

    def _has_tile(self, beat, lane):
        return bool(self.masks[self.row(beat)] & (1 << lane))

    def blue(self, beat, lane, air=False):
        self._note(beat, lane, 0, air)

    def red(self, beat, lane, air=False):
        self._note(beat, lane, 1, air)

    def note(self, beat, lane, color, air=False):
        self._note(beat, lane, int(color), air)

    def _note(self, beat, lane, color, air):
        beat = round(float(beat), 4)
        if not (0 <= lane <= 3):
            raise ValueError(f"bad lane {lane}")
        for n in self.notes:
            if abs(n["beat"] - beat) < 1e-6 and n["lane"] == lane and n["color"] == color:
                return
        self.notes.append({"beat": beat, "lane": int(lane), "color": int(color),
                           "height": 2.45 if air else 1.32})

    def chord(self, beat, lane):
        self.blue(beat, lane)
        self.red(beat, lane)

    def pad(self, beat, lane):
        beat = round(float(beat), 4)
        r = self.row(beat)
        if abs(beat - r * self.row_step) > 1e-6:
            raise ValueError("pads must start on a row boundary")
        if not (self.masks[r] & (1 << lane)):
            raise ValueError(f"pad lane {lane} has no tile at beat {beat}")
        if not (self.masks[r + 4] & (1 << lane)):
            raise ValueError(f"pad landing row missing lane {lane} at beat {beat}")
        self.pads.append({"beat": beat, "lane": int(lane)})

    def decorate(self):
        """Add cosmetic drop / sky-fly effects after all tile logic is in place."""
        rows_with_pad = {self.row(p["beat"]) for p in self.pads}
        rows_with_pad |= {r + 4 for r in rows_with_pad}
        for r in range(22, self.n_rows - 2):
            for lane in range(4):
                if not (self.masks[r] & (1 << lane)):
                    continue
                # keep the pad and its landing tile readable; other lanes may animate
                v = (r * 13 + lane * 7 + self.seed * 3) % 37
                if r in rows_with_pad and v % 2 == 0:
                    continue
                if v in (2, 8, 9, 19):
                    self.fx[r][lane] = "D"
                elif v in (5, 15, 26, 27):
                    self.fx[r][lane] = "U"

    def to_json(self):
        meta = dict(self.meta)
        # A ground light must always have a tile to stand on, even if a gap
        # ornament was authored around it earlier.
        for n in self.notes:
            if n["height"] < 1.9:
                self.masks[self.row(n["beat"])] |= (1 << n["lane"])
        rows = []
        for r in range(self.n_rows):
            rows.append({"mask": int(self.masks[r]), "fx": "".join(self.fx[r])})
        self.notes.sort(key=lambda n: (n["beat"], n["lane"], n["color"]))
        padded_cols = self.masks[: int(round(meta["lengthBeats"] / self.row_step)) + 12]
        data = dict(meta)
        data.update({
            "rowStepBeats": self.row_step,
            "jumpAirBeats": self.jump_air_beats,
            "noteCount": len(self.notes),
            "padCount": len(self.pads),
            "rows": rows,
            "notes": self.notes,
            "pads": sorted(self.pads, key=lambda p: (p["beat"], p["lane"])),
        })
        return data


def add_clear_ornaments(b, gap_specs):
    for g in gap_specs:
        b.clear(g[0], g[1], g[2])


def validate_chart(data, verbose=True):
    """Simulate a perfect-timing bot following the chart. Returns (ok, log)."""
    bpm = data["bpm"]
    spb = 60.0 / bpm
    row_step = data["rowStepBeats"]
    length = data["lengthBeats"]
    rows = data["rows"]
    notes = sorted(data["notes"], key=lambda n: (n["beat"], n["lane"], n["color"]))
    pads = sorted(data["pads"], key=lambda p: (p["beat"], p["lane"]))
    jump_air = data["jumpAirBeats"]

    # All targets: every non-air note and each pad's trigger center.
    targets = []
    for n in notes:
        if n["height"] < 1.9:
            targets.append((n["beat"], n["lane"], "note"))
    for p in pads:
        targets.append((p["beat"] + row_step / 2.0, p["lane"], "pad"))
        # hold the pad lane through the air until the landing beat
        targets.append((p["beat"] + row_step / 2.0 + jump_air, p["lane"], "land"))
    targets.sort(key=lambda t: (t[0], t[1]))

    # deduplicate same time/lane (chords are handled separately for hit checks)
    tkeys = []
    seen = set()
    for t in targets:
        key = (round(t[0], 4), t[1])
        if key not in seen:
            seen.add(key)
            tkeys.append(t)

    # note hits: group by beat
    hits = {i: False for i in range(len(notes))}
    notes_by_beat = {}
    for i, n in enumerate(notes):
        notes_by_beat.setdefault(round(n["beat"], 4), []).append(i)
    pad_triggered = {i: False for i in range(len(pads))}
    pad_centers = {round(p["beat"] + row_step / 2.0, 4): i for i, p in enumerate(pads)}

    lane = 1.0  # in lane units (0..3)
    jump_end = -1.0
    jump_start = -1.0
    jump_lane = None
    cur = 0
    ti = 0
    dt = 0.002
    t = 0.0
    log = []
    falls = 0
    missed = 0
    unsafe_events = []
    # ground notes must sit on a tile in their lane
    bad_ground = []
    for n in notes:
        if n["height"] < 1.9:
            r = int(math.floor(n["beat"] / row_step + 1e-6))
            if not (rows[r]["mask"] & (1 << n["lane"])):
                bad_ground.append((n["beat"], n["lane"]))
    while t < length - 1e-6:
        # next target at or after t
        while ti < len(tkeys) and tkeys[ti][0] < t - 0.011:
            ti += 1
        if ti < len(tkeys):
            tb, tlane, tkind = tkeys[ti]
            # move toward target at maximum lateral speed
            remaining = max(0.0, tb - t)
            delta = tlane - lane
            # dt is measured in beats; lateral speed is lanes per SECOND.
            maxstep = MAX_LANE_SPEED * dt * spb
            if abs(delta) <= maxstep or remaining <= dt * 1.01:
                # arrival is checked at the exact target beat below; near arrival snap only at the deadline
                if remaining <= dt * 0.51:
                    lane = tlane if abs(delta) < 0.5 else lane + math.copysign(maxstep, delta)
                else:
                    lane += math.copysign(min(abs(delta), maxstep), delta)
            else:
                lane += math.copysign(min(abs(delta), maxstep), delta)
        lane = min(3.0, max(0.0, lane))
        nearest = int(math.floor(lane + 0.5))

        # check every target whose beat we crossed at this step
        for tb, tlane, tkind in tkeys:
            if abs(tb - t) <= dt * 0.51:
                if int(math.floor(lane + 0.5)) != tlane and abs(lane - tlane) > 0.54:
                    unsafe_events.append((round(t, 3), tlane, tkind, round(lane, 2)))

        # pad trigger at exact row center
        for pt, pi in pad_centers.items():
            if abs(t - pt) <= dt * 0.51:
                p = pads[pi]
                if t >= jump_end - 1e-6 and int(math.floor(lane + 0.5)) == p["lane"] and abs(lane - p["lane"]) <= 0.54:
                    pad_triggered[pi] = True
                    jump_start = t
                    jump_end = t + jump_air
                    jump_lane = p["lane"]

        in_air = jump_start <= t < jump_end - 1e-9
        if not in_air:
            r = int(math.floor((t + 1e-7) / row_step))
            r = min(r, len(rows) - 1)
            if r >= 0 and not (rows[r]["mask"] & (1 << nearest)):
                falls += 1
                if falls <= 6:
                    log.append(f"  FALL at beat {t:.2f} lane {nearest} row {r} (x={lane:.2f})")
                # skip ahead a bit to avoid noise
                for _ in range(8):
                    t += dt
                continue

        # notes whose time is now
        for nb, idxs in notes_by_beat.items():
            if abs(t - nb) <= dt * 0.51:
                for idx in idxs:
                    n = notes[idx]
                    if n["height"] >= 1.9:
                        can_hit = in_air and jump_lane == n["lane"] and int(math.floor(lane + 0.5)) == n["lane"] and abs(lane - n["lane"]) <= 0.54
                    else:
                        can_hit = int(math.floor(lane + 0.5)) == n["lane"] and abs(lane - n["lane"]) <= 0.54
                    if can_hit:
                        hits[idx] = True
                    else:
                        missed += 1
                        if missed <= 8:
                            log.append(f"  MISS note beat {nb:.2f} lane {n['lane']} color {n['color']} h={n['height']} air={in_air} x={lane:.2f}")
        t += dt

    miss_idx = [i for i, h in hits.values() and [] or []]
    missing_notes = [i for i, v in hits.items() if not v]
    missing_pads = [i for i, v in pad_triggered.items() if not v]
    ok = not missing_notes and not missing_pads and falls == 0 and not unsafe_events and not bad_ground
    if verbose or not ok:
        print(f"  validate: notes={len(notes)} pads={len(pads)} hits={sum(hits.values())} "
              f"missed_hits={len(missing_notes)} falls={falls} bad_targets={len(unsafe_events)} pads_ok={sum(pad_triggered.values())}/{len(pads)}")
        for l in log[:14]:
            print(l)
        if bad_ground[:12]:
            print("  ground notes on void:", bad_ground[:12])
        if missing_notes[:10]:
            print("  missing notes idx:", missing_notes[:10])
        if unsafe_events[:10]:
            print("  unsafe target events:", unsafe_events[:10])
    return ok, log


def protect_intended_path(data):
    """Restore tiles that the target-following route needs for support.

    Gap ornaments are cleared by hand/seed. This pass guarantees that a route
    which follows every light / pad (with perfect movement) can never be forced
    over an unmarked hole. Other holes stay in the chart as visual hazards and
    optional shortcuts.
    """
    bpm = data["bpm"]
    spb = 60.0 / bpm
    row_step = data["rowStepBeats"]
    length = data["lengthBeats"]
    rows = data["rows"]
    notes = data["notes"]
    pads = data["pads"]
    jump_air = data["jumpAirBeats"]
    targets = []
    for n in notes:
        if n["height"] < 1.9:
            targets.append((n["beat"], n["lane"], "note"))
    for p in pads:
        targets.append((p["beat"] + row_step / 2.0, p["lane"], "pad"))
        targets.append((p["beat"] + row_step / 2.0 + jump_air, p["lane"], "land"))
    targets.sort(key=lambda t: (t[0], t[1]))
    seen = set()
    tkeys = []
    for t in targets:
        key = (round(t[0], 4), t[1])
        if key not in seen:
            seen.add(key)
            tkeys.append(t)
    pad_centers = {round(p["beat"] + row_step / 2.0, 4): p for p in pads}
    lane = 1.0
    jump_start = -100.0
    jump_end = -100.0
    ti = 0
    dt = 0.002
    t = 0.0
    required = set()
    while t < length - 1e-6:
        while ti < len(tkeys) and tkeys[ti][0] < t - 0.011:
            ti += 1
        if ti < len(tkeys):
            tb, tlane, _ = tkeys[ti]
            remaining = max(0.0, tb - t)
            delta = tlane - lane
            maxstep = MAX_LANE_SPEED * dt * spb
            if remaining <= dt * 1.01 and remaining <= dt * 0.51 and abs(delta) < 0.5:
                lane = tlane
            else:
                lane += math.copysign(min(abs(delta), maxstep), delta) if abs(delta) > 1e-9 else 0.0
        lane = min(3.0, max(0.0, lane))
        for pt, p in pad_centers.items():
            if abs(t - pt) <= dt * 0.51 and t >= jump_end - 1e-6:
                if int(math.floor(lane + 0.5)) == p["lane"] and abs(lane - p["lane"]) <= 0.54:
                    jump_start = t
                    jump_end = t + jump_air
        in_air = jump_start <= t < jump_end - 1e-9
        if not in_air:
            r = int(math.floor((t + 1e-7) / row_step))
            nearest = int(math.floor(lane + 0.5))
            required.add((r, nearest))
        t += dt
    restored = 0
    for r, lane_i in required:
        if 0 <= r < len(rows) and not (rows[r]["mask"] & (1 << lane_i)):
            rows[r]["mask"] |= (1 << lane_i)
            restored += 1
    return restored


# ---------------------------------------------------------------------------
# 1. 霓虹起跑 — Easy, 112 BPM, 104 beats
# ---------------------------------------------------------------------------


def build_easy():
    b = Builder({
        "id": "neon-warmup", "title": "霓虹起跑", "subtitle": "NEON WARM-UP",
        "artist": "Lumen Leap Studio · 原创合成曲", "bpm": 112, "difficulty": "轻松",
        "difficultyKey": "easy", "colorHex": "#3EDCFF", "lengthBeats": 104,
        "audioName": "song_easy", "sourceBpm": 112, "stars": 2, "seed": 11,
        "description": "适应双刃节奏：跟着蓝色与红色的灯光，一步一步跑进星海。",
    })
    # intro — one bright light every two beats
    for beat, lane, c in [(8, 1, 0), (10, 2, 1), (12, 1, 0), (14, 2, 1)]:
        b.note(beat, lane, c)

    # verse A (16..32): slow wave, 2-beat spacing
    for i, (beat, lane) in enumerate(zip(range(16, 32, 2), [0, 1, 2, 3, 2, 1, 0, 1])):
        b.note(beat, lane, i % 2)
    # safe edge holes underneath the flowing route
    b.clear(21.0, 1.0, [0, 1])
    b.clear(27.5, 1.5, [2, 3])
    b.clear(30.0, 1.0, [3])

    # verse B (32..48): walking pace, then the first jump
    seq_b = [(32, 1, 0), (33, 2, 1), (34, 3, 0), (35, 2, 1), (36, 1, 0), (37, 2, 1),
             (38, 3, 0), (39, 2, 1), (40, 2, 0)]
    for beat, lane, c in seq_b:
        b.note(beat, lane, c)
    b.pad(40.0, 2)
    b.clear_rows(40.5, 3, [2])  # the lane becomes a short void while airborne
    for i, beat in enumerate([40.75, 41.25, 41.75]):
        b.note(beat, 2, (i + 1) % 2, air=True)
    for beat, lane, c in [(43, 1, 0), (44, 2, 1), (45, 3, 0), (46, 2, 1), (47, 1, 0)]:
        b.note(beat, lane, c)
    b.clear(33.0, 1.0, [0])
    b.clear(37.0, 1.0, [0])
    b.clear(44.5, 1.5, [0])

    # lift (48..56) — a little breathing room and an airborne double
    for beat, lane, c in [(48, 2, 1), (50, 1, 0), (52, 2, 1), (54, 3, 0), (55, 2, 1)]:
        b.note(beat, lane, c)
    b.clear(48.5, 1.0, [0])
    b.clear(52.5, 1.0, [0, 1] if False else [0])
    b.clear(55.5, 0.5, [0])

    # build (56..64): mild 1-beat run with a second jump
    for i, (beat, lane) in enumerate(zip(range(56, 60), [1, 2, 3, 2])):
        b.note(beat, lane, i % 2)
    b.chord(60.0, 2)  # two-color chord on the pad tile
    b.pad(60.0, 2)
    b.clear_rows(60.5, 3, [2])
    for i, beat in enumerate([60.5, 61.0, 61.5, 62.0]):
        b.note(beat, 2, i % 2, air=True)
    b.note(62.5, 2, 0)
    b.note(63.0, 1, 1)
    b.clear(57.0, 0.5, [0])
    b.clear(63.25, 0.5, [0])

    # chorus (64..96)
    # 64..76 stepwise walking groove, chords every 8 beats
    for i, (beat, lane) in enumerate(zip(range(64, 76), [1, 2, 3, 2, 1, 2, 3, 2, 1, 2, 3, 2])):
        if beat in (72,):
            b.chord(beat, 1)
        else:
            b.note(beat, lane, i % 2)
    b.clear(64.5, 1.0, [0])
    b.clear(67.0, 0.5, [0])
    b.clear(69.0, 1.0, [0])
    b.clear(71.0, 0.5, [0])
    b.clear(73.0, 1.0, [0])
    b.clear(76.5, 2.5, [0, 1])
    # jump 1 in chorus: 76 lane 2 -> landing 78.25, next note 79
    b.chord(76.0, 2)
    b.pad(76.0, 2)
    b.clear_rows(76.5, 3, [2])
    for i, beat in enumerate([76.5, 77.0, 77.5, 78.0]):
        b.note(beat, 2, (i + 1) % 2, air=True)
    for i, (beat, lane) in enumerate(zip([79, 80, 81, 82, 83, 84], [1, 2, 3, 2, 1, 2])):
        if beat == 80:
            b.chord(beat, lane)
        else:
            b.note(beat, lane, i % 2)
    b.clear(82.5, 1.0, [0])
    b.clear(84.0, 0.5, [0])
    # jump 2: 88 lane 2 -> landing 90.25
    for i, (beat, lane, c) in enumerate([(85, 3, 0), (86, 2, 1), (87, 2, 1), (88, 2, 0)]):
        if beat == 88:
            b.chord(88, 2)
        else:
            b.note(beat, lane, c)
    b.pad(88.0, 2)
    b.clear_rows(88.5, 3, [2])
    for i, beat in enumerate([88.5, 89.0, 89.5, 90.0]):
        b.note(beat, 2, i % 2, air=True)
    for i, (beat, lane) in enumerate(zip([91, 92, 93, 94, 95], [1, 2, 3, 2, 1])):
        b.note(beat, lane, i % 2)
    b.chord(95.5, 1)
    b.clear(86.5, 0.5, [0])
    b.clear(91.5, 1.0, [0])
    b.clear(93.5, 1.0, [0])
    b.clear(96.0, 0.5, [0])

    # outro (96..104): release, still reading the lights
    b.chord(96.0, 1)
    for beat, lane, c in [(97.5, 2, 0), (99.0, 1, 1), (100.5, 2, 0), (102.0, 1, 1)]:
        b.note(beat, lane, c)
    b.clear(97.0, 1.0, [3])
    b.clear(100.0, 1.0, [3])
    b.clear(103.0, 0.5, [3])
    b.decorate()
    return b.to_json()


# ---------------------------------------------------------------------------
# 2. 鲸跃光轨 — Normal, 128 BPM, 136 beats
# ---------------------------------------------------------------------------


def build_normal():
    b = Builder({
        "id": "lumen-leap", "title": "鲸跃光轨", "subtitle": "LUMEN LEAP",
        "artist": "Lumen Leap Studio · 原创合成曲", "bpm": 128, "difficulty": "标准",
        "difficultyKey": "normal", "colorHex": "#6F7DFF", "lengthBeats": 136,
        "audioName": "song_normal", "sourceBpm": 128, "stars": 3, "seed": 23,
        "description": "主题曲。蓝红双刃交替、跳板腾空斩击，在 128 BPM 里踏出你的节拍。",
    })
    # intro
    for beat, lane, c in [(8, 2, 0), (10, 1, 1), (12, 2, 0), (14, 1, 1)]:
        b.note(beat, lane, c)

    # verse 16..24: 1-beat walking wave
    for i, (beat, lane) in enumerate(zip(range(16, 24), [1, 2, 3, 2, 1, 2, 3, 2])):
        b.note(beat, lane, i % 2)
    b.clear(17.5, 1.0, [0])
    b.clear(20.5, 1.0, [0])
    b.clear(22.0, 0.5, [0])

    # verse 24..32: two quick 0.5-beat runs
    for i, (beat, lane) in enumerate([(24, 1), (24.5, 2), (25, 3), (25.5, 2),
                                      (28, 2), (28.5, 1), (29, 0), (29.5, 1)]):
        b.note(beat, lane, i % 2)
    b.note(31.5, 1, 0)
    b.clear(26.0, 1.5, [0])
    b.clear(30.0, 1.0, [0])
    b.clear(31.0, 0.5, [0])

    # verse 32..40: climbing wave into the first jump
    for i, (beat, lane) in enumerate(zip(range(32, 40), [0, 1, 2, 3, 2, 1, 2, 3])):
        b.note(beat, lane, i % 2)
    b.clear(34.5, 1.0, [3])
    b.clear(36.0, 0.5, [3])
    b.clear(38.0, 0.5, [0])
    b.pad(39.0, 3)
    b.clear_rows(39.5, 3, [3])
    for i, beat in enumerate([39.5, 40.0, 40.5, 41.0]):
        b.note(beat, 3, (i + 1) % 2, air=True)
    # landing at 41.25; 42.0 is next ground note (0.75 beat to shift from lane 3 to 2)
    b.note(42.0, 2, 1)
    b.note(42.5, 1, 0)
    b.note(43.0, 0, 1)
    b.note(43.5, 1, 0)
    b.note(44.0, 2, 1)
    b.note(45.0, 1, 0)
    b.note(46.0, 2, 1)
    b.note(47.0, 1, 0)
    b.clear(44.5, 0.5, [0])
    b.clear(45.5, 1.0, [0])
    b.clear(46.5, 0.5, [3])

    # build 48..64
    for i, (beat, lane) in enumerate(zip(range(48, 56), [0, 1, 2, 3, 2, 1, 2, 3])):
        b.note(beat, lane, i % 2)
    for i, (beat, lane) in enumerate(zip([56, 56.5, 57, 57.5, 58, 58.5, 59, 59.5], [1, 2, 3, 2, 1, 2, 3, 2])):
        b.note(beat, lane, i % 2)
    b.chord(60.0, 2)
    b.pad(60.0, 2)
    b.clear_rows(60.5, 3, [2])
    for i, beat in enumerate([60.5, 61.0, 61.5, 62.0]):
        b.note(beat, 2, (i + 1) % 2, air=True)
    b.chord(63.0, 2)
    b.clear(52.0, 0.5, [0])
    b.clear(54.0, 0.5, [0])
    b.clear(57.0, 0.5, [0])
    b.clear(59.0, 0.5, [0])
    b.clear(63.5, 0.5, [0])

    # chorus 64..80
    for i, (beat, lane) in enumerate(zip(range(64, 72), [1, 2, 3, 2, 1, 2, 3, 2])):
        b.note(beat, lane, i % 2)
    b.chord(72, 1)
    for i, (beat, lane) in enumerate([(72.5, 2), (73, 3), (73.5, 2)]):
        b.note(beat, lane, (i + 1) % 2)
    b.chord(74, 2)
    for i, (beat, lane) in enumerate([(74.5, 1), (75, 0), (75.5, 1), (76, 2), (77, 3), (78, 2), (79, 1)]):
        b.note(beat, lane, (i + 1) % 2)
    b.clear(68.5, 1.0, [0])
    b.clear(70.5, 1.0, [0])
    b.clear(76.5, 1.5, [0])
    b.clear(78.5, 1.0, [0])

    # chorus 80..96 (with a jump at 84 when moving from 3 -> 2)
    b.chord(80, 1)
    for i, (beat, lane) in enumerate([(80.5, 2), (81, 3), (81.5, 2)]):
        b.note(beat, lane, (i + 1) % 2)
    b.chord(82, 2)
    for i, (beat, lane) in enumerate([(82.5, 1), (83, 2), (83.5, 2), (84, 2)]):
        if beat == 84:
            b.chord(84, 2)
        else:
            b.note(beat, lane, (i + 1) % 2)
    b.pad(84, 2)
    b.clear_rows(84.5, 3, [2])
    for i, beat in enumerate([84.5, 85.0, 85.5, 86.0]):
        b.note(beat, 2, i % 2, air=True)
    b.note(87.0, 1, 0)
    b.chord(88, 1)
    for i, (beat, lane) in enumerate([(89, 2), (90, 3), (91, 2)]):
        b.note(beat, lane, (i + 1) % 2)
    b.chord(92, 2)
    for i, (beat, lane) in enumerate([(92.5, 1), (93, 0), (93.5, 1), (94, 2), (94.5, 3), (95, 3)]):
        if beat == 95:
            b.chord(95, 3)
        else:
            b.note(beat, lane, (i + 1) % 2)
    b.clear(81.0, 0.5, [0])
    b.clear(86.0, 0.5, [0])
    b.clear(88.5, 1.0, [0])
    b.clear(90.5, 0.5, [0, 1] if False else [0])
    b.clear(92.5, 0.5, [0])

    # break 96..104
    b.chord(96, 2)
    for beat, lane, c in [(98, 1, 0), (100, 2, 1), (102, 1, 0)]:
        b.note(beat, lane, c)
    b.clear(97.0, 1.0, [0])
    b.clear(99.0, 1.0, [3])
    b.clear(101.0, 1.0, [3])
    b.clear(102.5, 1.0, [0])

    # final chorus 104..128
    for i, (beat, lane) in enumerate(zip(range(104, 112), [1, 2, 3, 2, 1, 2, 3, 2])):
        b.note(beat, lane, i % 2)
    b.chord(112, 1)
    for i, (beat, lane) in enumerate([(112.5, 2), (113, 3), (113.5, 2), (114, 1), (114.5, 2), (115, 3), (115.5, 2), (116, 1), (117, 2), (118, 3), (119, 2)]):
        if beat == 114:
            b.chord(beat, 1)
        else:
            b.note(beat, lane, (i + 1) % 2)
    # pad at 120 lane 2 with air roll
    b.chord(120, 2)
    b.pad(120, 2)
    b.clear_rows(120.5, 3, [2])
    for i, beat in enumerate([120.5, 121.0, 121.5, 122.0]):
        b.note(beat, 2, i % 2, air=True)
    for beat, lane, c in [(123, 1, 0), (123.5, 2, 1), (124, 3, 0), (125, 2, 1), (126, 1, 0), (126.5, 1, 1), (127, 2, 0), (127.5, 3, 1)]:
        if beat == 124:
            b.chord(beat, 3)
        elif beat == 126:
            b.chord(beat, 1)
        else:
            b.note(beat, lane, c)
    b.clear(105.0, 0.5, [0])
    b.clear(107.0, 0.5, [0])
    b.clear(109.0, 1.0, [0])
    b.clear(112.5, 0.5, [0])
    b.clear(118.5, 0.5, [0])
    b.clear(125.0, 0.5, [0])
    b.clear(128.0, 0.5, [0])

    # outro 128..136
    b.chord(128, 2)
    for beat, lane, c in [(130, 1, 0), (132, 2, 1), (134, 1, 0)]:
        b.note(beat, lane, c)
    b.clear(128.5, 0.5, [0])
    b.clear(130.5, 1.0, [3])
    b.clear(132.5, 1.0, [3])
    b.clear(135.0, 1.0, [3])

    b.decorate()
    return b.to_json()


# ---------------------------------------------------------------------------
# 3. 超频星海 — Hard, 150 BPM, 168 beats
# ---------------------------------------------------------------------------


def run_lanes(b, events, start_color=0, air=False):
    """events: list of (beat, lane) or (beat, lane, 'C') for a chord."""
    for i, ev in enumerate(events):
        beat, lane = ev[0], ev[1]
        if len(ev) > 2 and ev[2] == "C":
            b.chord(beat, lane)
        else:
            b.note(beat, lane, (start_color + i) % 2, air=air)


def build_hard():
    b = Builder({
        "id": "overclock-nebula", "title": "超频星海", "subtitle": "OVERCLOCK NEBULA",
        "artist": "Lumen Leap Studio · 原创合成曲", "bpm": 150, "difficulty": "困难",
        "difficultyKey": "hard", "colorHex": "#FF5B8D", "lengthBeats": 168,
        "audioName": "song_hard", "sourceBpm": 150, "stars": 5, "seed": 37,
        "description": "150 BPM 的高速星域。十六分连击、连续跳板与双色和弦，给反应力上满超频。",
    })
    # intro (0..16): light-speed hand-shake
    run_lanes(b, [(8, 2), (9, 1), (10, 2), (11, 3), (12, 2), (13, 1), (14, 2, "C"), (15, 3)])

    # verse 16..32
    run_lanes(b, [(16 + 0.5 * i, lane) for i, lane in enumerate([1, 2, 3, 2, 1, 2, 3, 2, 1, 2, 3, 2, 1, 2, 3, 2])])
    run_lanes(b, [(24, 1), (24.25, 1), (24.5, 2), (25, 2), (25.25, 2), (25.5, 3), (26, 3), (26.25, 3),
                  (26.5, 2), (27, 2), (27.5, 1), (28, 1), (28.25, 1), (28.5, 2), (29, 3), (30, 2), (30.5, 1),
                  (31, 1), (31.5, 1)])
    b.clear(17.0, 0.5, [0])
    b.clear(19.0, 1.0, [0])
    b.clear(21.5, 0.5, [0])
    b.clear(23.0, 0.5, [0])
    b.clear(26.0, 0.5, [0])
    b.clear(30.0, 0.5, [0])

    # verse 32..48: fast wave -> jump on lane 3 at 40
    run_lanes(b, [(32 + 0.5 * i, lane) for i, lane in enumerate([0, 1, 2, 1, 0, 1, 2, 3, 2, 3, 2, 3, 2, 3, 2, 3])], start_color=1)
    b.clear(33.0, 0.5, [3])
    b.clear(35.0, 0.5, [3])
    b.clear(36.0, 1.0, [0])
    b.clear(38.0, 0.5, [0])
    b.chord(40.0, 3)
    b.pad(40.0, 3)
    b.clear_rows(40.5, 3, [3])
    for i, beat in enumerate([40.5, 40.75, 41.0, 41.25, 41.5, 41.75, 42.0]):
        b.note(beat, 3, i % 2, air=True)
    # landing at 42.25; next at 43.0 on lane 2
    run_lanes(b, [(43, 2), (43.25, 2), (43.5, 1), (44, 1), (44.25, 1), (44.5, 2), (45, 3),
                  (45.5, 2), (46, 1), (46.5, 2), (47, 3), (47.5, 2)], start_color=1)
    b.clear(44.5, 0.5, [0])
    b.clear(45.5, 0.5, [0])
    b.clear(47.0, 0.5, [0])

    # build 48..64
    run_lanes(b, [(48 + 0.5 * i, lane) for i, lane in enumerate([1, 2, 3, 2, 1, 2, 3, 2, 1, 2, 3, 2, 1, 2, 3, 2])])
    run_lanes(b, [(56 + 0.5 * i, lane) for i, lane in enumerate([3, 2, 1, 2, 3, 2, 1, 2])], start_color=1)
    b.chord(60.0, 2)
    b.pad(60.0, 2)
    b.clear_rows(60.5, 3, [2])
    for i, beat in enumerate([60.5, 60.75, 61.0, 61.25, 61.5, 61.75, 62.0]):
        b.note(beat, 2, i % 2, air=True)
    b.chord(63.0, 2)
    b.note(63.5, 1, 0)
    b.clear(49.0, 0.5, [0])
    b.clear(51.0, 0.5, [0])
    b.clear(53.0, 0.5, [0])
    b.clear(55.0, 0.5, [0])
    b.clear(57.0, 0.5, [0])
    b.clear(59.0, 0.5, [0])
    b.clear(63.75, 0.25, [0])

    # drop 64..80
    run_lanes(b, [(64 + 0.5 * i, lane) for i, lane in enumerate([2, 3, 2, 1, 2, 3, 2, 3, 2, 1, 0, 1, 2, 1, 2, 3])])
    run_lanes(b, [(72, 2, "C"), (72.25, 2), (72.5, 1), (73, 1), (73.25, 1), (73.5, 2), (74, 3), (74.5, 2),
                  (75, 1), (75.25, 1), (75.5, 2), (76, 3), (76.5, 2), (77, 1), (77.5, 2), (78, 3), (78.5, 2), (79, 3), (79.5, 2)])
    b.clear(65.0, 0.5, [0])
    b.clear(67.0, 0.5, [0])
    b.clear(69.0, 0.5, [0])
    b.clear(71.0, 0.5, [0])
    b.clear(74.0, 0.5, [0])
    b.clear(76.0, 0.5, [0])
    b.clear(78.0, 0.5, [0])

    # drop 80..96 with pad at 84
    b.chord(80, 1)
    run_lanes(b, [(80.25, 1), (80.5, 2), (81, 3), (81.5, 2)], start_color=0)
    b.chord(82, 2)
    run_lanes(b, [(82.25, 2), (82.5, 1), (83, 2), (83.5, 2)], start_color=1)
    b.chord(84, 2)
    b.pad(84, 2)
    b.clear_rows(84.5, 3, [2])
    for i, beat in enumerate([84.5, 84.75, 85.0, 85.25, 85.5, 85.75, 86.0]):
        b.note(beat, 2, i % 2, air=True)
    b.note(87, 3, 0)
    b.chord(88, 2)
    run_lanes(b, [(88.25, 2), (88.5, 1), (89, 2), (89.5, 3)], start_color=1)
    b.chord(90, 3)
    run_lanes(b, [(90.25, 3), (90.5, 2), (91, 1), (91.5, 2), (92, 3), (92.5, 2), (93, 1), (93.25, 1),
                  (93.5, 2), (94, 3), (94.5, 2)], start_color=0)
    b.chord(95, 1)
    b.clear(81.0, 0.5, [0])
    b.clear(83.0, 0.5, [0])
    b.clear(85.0, 0.5, [0])
    b.clear(87.0, 0.5, [0])
    b.clear(89.0, 0.5, [0])
    b.clear(91.0, 0.5, [0])
    b.clear(93.0, 0.5, [0])

    # break 96..112: slow hands, reading the void
    b.chord(96, 2)
    for beat, lane, c in [(98, 1, 0), (100, 2, 1), (102, 3, 0), (104, 2, 1), (106, 1, 0), (108, 2, 1), (110, 3, 0)]:
        b.note(beat, lane, c)
    b.clear(97, 1, [0]); b.clear(99, 1, [0]); b.clear(101, 1, [0, 1]); b.clear(103, 1, [0, 1]); b.clear(105, 1, [3]); b.clear(107, 1, [3]); b.clear(109, 1, [3, 2])

    # drop2 112..128 (pad at 120 lane3)
    b.chord(112, 1)
    run_lanes(b, [(112.25, 1), (112.5, 2), (113, 3), (113.5, 2), (114, 1), (114.5, 2), (115, 3), (115.5, 2)], start_color=1)
    b.chord(116, 1)
    run_lanes(b, [(116.25, 1), (116.5, 2), (117, 3), (117.5, 2), (118, 1), (118.5, 2), (119, 3), (119.5, 3)], start_color=0)
    b.chord(120, 3)
    b.pad(120, 3)
    b.clear_rows(120.5, 3, [3])
    for i, beat in enumerate([120.5, 121.0, 121.5, 122.0]):
        b.note(beat, 3, i % 2, air=True)
    run_lanes(b, [(123, 2), (123.5, 1), (124, 2, "C"), (124.25, 2), (124.5, 3), (125, 2), (125.5, 1),
                  (126, 1, "C"), (126.25, 1), (126.5, 2), (127, 3), (127.5, 2)], start_color=0)
    b.clear(113, 0.5, [0]); b.clear(115, 0.5, [0]); b.clear(117, 0.5, [0]); b.clear(119, 0.5, [0])
    b.clear(121, 0.5, [0]); b.clear(123, 0.5, [0]); b.clear(125, 0.5, [0]); b.clear(127, 0.5, [0])

    # drop2 128..144 (pad at 136 lane2)
    b.chord(128, 2)
    run_lanes(b, [(128.5, 1), (129, 0), (129.5, 1), (130, 2), (130.5, 3), (131, 2), (131.5, 1),
                  (132, 2), (132.5, 3), (133, 2), (133.5, 1), (134, 2), (134.5, 3), (135, 3, "C")], start_color=1)
    run_lanes(b, [(135.25, 3), (135.5, 2)], start_color=0)
    b.chord(136, 2)
    b.pad(136, 2)
    b.clear_rows(136.5, 3, [2])
    for i, beat in enumerate([136.5, 137.0, 137.5, 138.0]):
        b.note(beat, 2, i % 2, air=True)
    run_lanes(b, [(139, 1), (139.5, 2), (140, 3, "C"), (140.25, 3), (140.5, 2), (141, 1), (141.25, 1),
                  (141.5, 2), (142, 2, "C"), (142.5, 1), (143, 2), (143.5, 3)], start_color=0)
    b.note(144, 2, 0)
    b.clear(129, 0.5, [0]); b.clear(131, 0.5, [0]); b.clear(133, 0.5, [0]); b.clear(135, 0.5, [0])
    b.clear(137, 0.5, [0]); b.clear(139, 0.5, [0]); b.clear(141, 0.5, [0]); b.clear(143, 0.5, [0])

    # final 144..160
    run_lanes(b, [(144.25, 2), (144.5, 1), (144.75, 1), (145, 2), (145.5, 3), (146, 2), (146.5, 1), (147, 2), (147.5, 3)], start_color=1)
    b.chord(148, 2)
    run_lanes(b, [(148.25, 2), (148.5, 1), (149, 0), (149.5, 1), (150, 1, "C"), (150.5, 2), (151, 3), (151.5, 2),
                  (152, 1), (152.5, 2), (153, 3), (153.5, 2), (154, 1), (154.5, 2), (155, 3), (155.5, 2)], start_color=0)
    b.chord(156, 3)
    run_lanes(b, [(156.25, 3), (156.5, 2), (157, 1), (157.5, 2)], start_color=1)
    b.chord(158, 2)
    run_lanes(b, [(158.5, 1), (159, 2), (159.5, 1)], start_color=0)
    b.clear(145, 0.5, [0]); b.clear(147, 0.5, [0]); b.clear(149, 0.5, [0]); b.clear(151, 0.5, [0])
    b.clear(153, 0.5, [0]); b.clear(155, 0.5, [0]); b.clear(157, 0.5, [0]); b.clear(159, 0.5, [0])

    # outro 160..168
    b.chord(160, 2)
    for beat, lane, c in [(162, 1, 0), (164, 2, 1), (166, 1, 0)]:
        b.note(beat, lane, c)
    b.clear(161, 1, [0]); b.clear(163, 1, [3]); b.clear(165, 1, [3]); b.clear(167, 1, [3])

    b.decorate()
    return b.to_json()


def main():
    builders = [("easy", build_easy), ("normal", build_normal), ("hard", build_hard)]
    all_ok = True
    for name, fn in builders:
        print(f"Building chart: {name}")
        data = fn()
        path = OUT / f"{data['id']}.json"
        # Preserve editor-authored v39-v42 layers when regenerating the base note chart.
        if path.exists():
            try:
                old = json.loads(path.read_text(encoding="utf-8-sig"))
                # v67: the eleven built-in charts were extended to twice the old length from
                # the v66 baseline by Tools/extend_builtin_charts.py. Never let this legacy
                # three-template builder silently shrink them back to the short versions.
                if float(old.get("lengthBeats", 0)) > float(data["lengthBeats"]) + 0.01:
                    print(f"  skip {path.name}: v67 extended chart ({old['lengthBeats']} beats) is newer than this legacy builder; use extend_builtin_charts.py instead")
                    continue
                for key in ("yellowNotes", "stageEvents", "bpmChanges", "tileColors"):
                    if key in old:
                        data[key] = old[key]
                if "yellowNotes" in data:
                    data["noteCount"] = len(data.get("notes", [])) + len(data.get("holds", [])) + len(data.get("yellowNotes", []))
                if "stageEvents" in data:
                    data["stageEvents"] = sorted(data["stageEvents"], key=lambda e: float(e.get("beat", 0.0)))
            except Exception as exc:
                print(f"  warning: could not preserve editor layers from {path.name}: {exc}")
        restored = protect_intended_path(data)
        print(f"  protected support tiles restored: {restored}")
        ok, _ = validate_chart(data)
        all_ok = all_ok and ok
        # sanity on notes
        for n in data["notes"]:
            if n["beat"] >= data["lengthBeats"]:
                print("  note beyond length", n)
                all_ok = False
        path.write_text(json.dumps(data, ensure_ascii=False, indent=1), encoding="utf-8")
        print(f"  wrote {path.name} ({path.stat().st_size} bytes) notes={len(data['notes'])} pads={len(data['pads'])}")
    if not all_ok:
        print("!! One or more charts failed validation, inspect and adjust.")
        raise SystemExit(1)
    print("All charts validated OK.")


if __name__ == "__main__":
    main()
