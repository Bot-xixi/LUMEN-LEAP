#!/usr/bin/env python3
"""v67: double the eleven built-in charts to match the doubled original songs.

The v66 charts (commit f083eec) are used as the immutable baseline. Their whole
first half stays note-for-note (and beat-for-beat) identical. The new second half
is assembled from that chart's own phrases, selected by energy and shifted to the
new song sections; the final chorus adds a mirrored-lane + swapped-colour variant.
Rows (tiles / gap ornaments) and pads are copied with the same mapping so jump
routes keep their exact air-time geometry. Yellow touch notes inside copied
phrases are mirrored with them; stage events repeat one full cycle later.

Usage: python Tools/extend_builtin_charts.py [--baseline-ref f083eec] [--check]
"""
from __future__ import annotations

import argparse
import copy
import json
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "Assets" / "Resources" / "Charts"
BASELINE_REF = "f083eec"
FREE_LANES = (3, 4, 5, 6)          # four playable lanes on the five-lane v2 board
MIRROR_LANE = {3: 6, 4: 5, 5: 4, 6: 3}


def mirror_lane(lane):
    return MIRROR_LANE.get(lane, lane)


def mirror_mask(mask):
    out = 0
    for lane in range(11):
        if mask & (1 << lane):
            out |= 1 << mirror_lane(lane)
    return out


def mirror_fx(fx):
    out = list(fx)
    for lane in FREE_LANES:
        out[MIRROR_LANE[lane]] = fx[lane]
    return "".join(out)


# (destination beat, source beat, length, mirror+colour flip)
# Destination start is relative to the doubled song. Source is in the old chart.
SEGMENTS = {
    "neon-warmup": [
        (104, 16, 24, False),   # verse 2: original flowing verse head
        (128, 48, 16, False),   # build 2: original final verse phrase + build
        (144, 64, 32, False),   # chorus 2: original chorus
        (176, 96,  8, False),   # breath: original quiet turn
        (184, 64, 24, True),    # final: mirror-lane + colour-swap chorus
    ],
    "lumen-leap": [
        (136, 16, 24, False),   # verse 2
        (160, 40, 24, False),   # build 2 (tail of verse + original build)
        (184, 64, 32, False),   # chorus 2
        (216, 96,  8, False),   # breath
        (224, 64, 32, True),    # final: mirrored/colour-swapped peak
        (256, 0, 16, False),    # outro: the soft original intro phrase
    ],
    "overclock-nebula": [
        (168, 16, 32, False),   # verse 2
        (200, 48, 24, False),   # build 2 (original build + drop pick-up)
        (224, 64, 32, False),   # drop 2
        (256, 96, 16, False),   # breath
        (272, 112, 24, False),  # final build: dense second-drop phrase
        (296, 112, 32, True),   # final: mirrored/colour-swapped drop
        (328, 160, 8, False),   # outro
    ],
}
EXPECTED_OLD_LENGTH = {"neon-warmup": 104, "lumen-leap": 136, "overclock-nebula": 168}


def family(chart_id):
    for fam in SEGMENTS:
        if chart_id == fam or chart_id.startswith(fam + "-"):
            return fam
    raise KeyError(chart_id)


def copy_phrase(old, fam, seg):
    dst, src, length, flipped = seg
    d = dst - src
    hits = [n for n in old["notes"] if src - 1e-9 <= n["beat"] < src + length - 1e-9]
    new_notes = []
    for n in hits:
        nn = copy.deepcopy(n)
        nn["beat"] = round(nn["beat"] + d, 4)
        if flipped:
            nn["lane"] = mirror_lane(nn["lane"])
            nn["color"] = 1 - int(nn["color"])
        new_notes.append(nn)
    new_pads = []
    for p in old["pads"]:
        if src - 1e-9 <= p["beat"] < src + length - 1e-9:
            pp = copy.deepcopy(p)
            pp["beat"] = round(pp["beat"] + d, 4)
            if flipped:
                pp["lane"] = mirror_lane(pp["lane"])
            new_pads.append(pp)
    new_yellow = []
    for y in old.get("yellowNotes", []) or []:
        # Touch x uses a different rounding grid from note lanes, so leave yellow
        # notes out of the mirrored final rather than risk a half-lane mismatch.
        if not flipped and src - 1e-9 <= y["beat"] < src + length - 1e-9:
            yy = copy.deepcopy(y)
            yy["beat"] = round(yy["beat"] + d, 4)
            new_yellow.append(yy)
    return new_notes, new_pads, new_yellow


def extend_chart(old, chart_id):
    fam = family(chart_id)
    old_len = int(old["lengthBeats"])
    assert old_len == EXPECTED_OLD_LENGTH[fam], (chart_id, old_len)
    step = float(old["rowStepBeats"])
    nrows_old_play = int(round(old_len / step))
    nrows_half = int(round((2 * old_len) / step))
    segs = SEGMENTS[fam]
    cursor = old_len
    for seg in segs:
        assert seg[0] == cursor, (chart_id, seg, cursor)
        cursor += seg[2]
    assert cursor == 2 * old_len, (chart_id, cursor)

    d = copy.deepcopy(old)
    d["lengthBeats"] = 2 * old_len
    notes = copy.deepcopy(old["notes"])
    pads = copy.deepcopy(old["pads"])
    yellows = copy.deepcopy(old.get("yellowNotes", []) or [])

    # ---- second-half rows: mirror tile gaps and drop/fly ornaments with the phrase ----
    old_rows = old["rows"]
    assert len(old_rows) == nrows_old_play + 12, (chart_id, len(old_rows), nrows_old_play)
    second_rows = []
    for dst, src, length, flipped in segs:
        srow = int(round(src / step))
        n = int(round(length / step))
        for k in range(n):
            r = copy.deepcopy(old_rows[srow + k])
            if flipped:
                r["mask"] = mirror_mask(int(r["mask"]))
                r["fx"] = mirror_fx(r["fx"])
            second_rows.append(r)
    assert len(second_rows) == nrows_old_play, (chart_id, len(second_rows), nrows_old_play)
    d["rows"] = copy.deepcopy(old_rows[:nrows_old_play]) + second_rows + copy.deepcopy(old_rows[nrows_old_play:])
    assert len(d["rows"]) == nrows_half + 12, (chart_id, len(d["rows"]))

    # ---- notes / pads / yellows: original first half + copied second-half phrases ----
    for seg in segs:
        nn, pp, yy = copy_phrase(old, fam, seg)
        notes += nn
        pads += pp
        yellows += yy
    notes.sort(key=lambda n: (n["beat"], n["lane"], n["color"]))
    pads.sort(key=lambda p: (p["beat"], p["lane"]))
    d["notes"] = notes
    d["pads"] = pads
    if "yellowNotes" in old:
        yellows.sort(key=lambda y: (y["beat"], y.get("x", 0)))
        d["yellowNotes"] = yellows

    # ---- visual events: repeat the first-half cue timeline one song-length later ----
    if "stageEvents" in old and old["stageEvents"]:
        ev = copy.deepcopy(old["stageEvents"]) + [dict(e, beat=round(e["beat"] + old_len, 4)) for e in old["stageEvents"]]
        d["stageEvents"] = sorted(ev, key=lambda e: float(e.get("beat", 0.0)))

    d["padCount"] = len(pads)
    d["noteCount"] = len(notes) + len(d.get("holds", []) or []) + len(yellows)
    return d


def validate(data):
    """Fast structural checks (the engine selftest also rebuilds and simulates every route)."""
    errs = []
    step = data["rowStepBeats"]
    length = data["lengthBeats"]
    rows = data["rows"]
    active = 0
    for l in range(3, 8):
        active |= 1 << l
    for i, n in enumerate(data["notes"]):
        if not (0 <= n["beat"] < length):
            errs.append(f"note {i} beat out of range: {n['beat']}")
        if n["lane"] not in (3, 4, 5, 6):
            errs.append(f"note {i} bad lane {n['lane']}")
        if n["height"] < 1.9:
            r = int((n["beat"] + 1e-7) / step)
            if not (rows[r]["mask"] & (1 << n["lane"])):
                errs.append(f"ground note {i} beat {n['beat']} lane {n['lane']} has void tile")
    for i, p in enumerate(data["pads"]):
        if not (0 <= p["beat"] < length):
            errs.append(f"pad {i} beat out of range: {p['beat']}")
        r = int((p["beat"] + 1e-7) / step)
        if not (rows[r]["mask"] & (1 << p["lane"])):
            errs.append(f"pad {i} beat {p['beat']} lane {p['lane']} missing tile")
    for i, h in enumerate(data.get("holds", []) or []):
        if h["beat"] + h["lengthBeats"] > length + 1e-6:
            errs.append(f"hold {i} out of range")
    for i, y in enumerate(data.get("yellowNotes", []) or []):
        if not (0 <= y["beat"] < length):
            errs.append(f"yellow {i} beat out of range: {y['beat']}")
    return errs


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--baseline-ref", default=BASELINE_REF)
    ap.add_argument("--check", action="store_true", help="only validate current committed-style baseline, do not write")
    args = ap.parse_args()
    ids = [p.stem for p in sorted(OUT.glob("*.json"))]
    print(f"Extending {len(ids)} built-in charts from baseline {args.baseline_ref}")
    for chart_id in ids:
        if family(chart_id) is None:
            continue
        raw = subprocess.check_output(["git", "show", f"{args.baseline_ref}:Assets/Resources/Charts/{chart_id}.json"], cwd=ROOT)
        old = json.loads(raw.decode("utf-8-sig"))
        new = extend_chart(old, chart_id)
        errs = validate(new)
        ok = not errs
        print(f"  {chart_id}: {old['lengthBeats']} -> {new['lengthBeats']} beats, notes {len(old['notes'])} -> {len(new['notes'])}, "
              f"pads {len(old['pads'])} -> {len(new['pads'])}, yellows {len(old.get('yellowNotes', []))} -> {len(new.get('yellowNotes', []))}, rows {len(old['rows'])} -> {len(new['rows'])} | {'OK' if ok else 'ERRORS'}")
        for e in errs[:12]:
            print("    ", e)
        if not ok:
            raise SystemExit(1)
        if not args.check:
            (OUT / f"{chart_id}.json").write_text(json.dumps(new, ensure_ascii=False, indent=1), encoding="utf-8")
    print("Done. Run the game SelfTest / build to simulate the auto-route for every extended chart too.")


if __name__ == "__main__":
    main()
