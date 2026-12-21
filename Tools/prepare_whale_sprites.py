"""Turn the supplied Q-style whale girl three-view sheet into game sprites.

The user-provided reference (Tools/Reference/whale_girl_three_views.jpg) is
allowed to be cut out and used directly in the game. This script:

1. crops the front view and extracts it from the white sheet with a
   border-connected background flood (the two other views and the labels are
   not connected to the character and are ignored);
2. clears the few white background pockets enclosed by hair curls;
3. centres the front view on the 512x512 gameplay canvas and places the shoes
   on the same ground line as the previous runner;
4. derives the idle / 4-frame run / jump / left-right swing / fail frames and
   the portrait badge from that clean cutout.

The game's hand anchors were re-measured for this cutout (HandOffsetX=0.40,
HandOffsetY=0.735 in Unity, matching the formulas in Preview/js/world.js).
Run `python Tools/prepare_whale_sprites.py` to rebuild all fish_*.png files.
"""
from __future__ import annotations

import math
from collections import deque
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "Assets" / "Resources" / "Art"
REF = ROOT / "Tools" / "Reference" / "whale_girl_three_views.jpg"

# Region of the front view on the 1920x1080 three-view sheet
ROI = (50, 100, 850, 1045)
FRONT_SEED_GLOBAL = (360, 540)
BACK_ROI = (1180, 70, 1920, 1080)
BACK_SEED_GLOBAL = (1550, 500)

# Front-view cutout (582x834) placement: visible height 474px, feet at y~486
TARGET_H = 474
TOP = 12
AXIS_RAW = 277.3          # face symmetry axis inside the cutout

# White pockets enclosed by hair curls in the 512 canvas (front view)
# top ahoge loop, right hair gaps (upper/lower), left hair gap
HOLE_SEEDS = [(215, 41), (404, 247), (408, 302), (146, 263)]

# Back view (for the third-person camera): the bbox is 520x883.  It is kept at
# the same character scale as the front sprite; its long tail fluke makes the
# figure taller, so it is bottom-aligned to the canvas (feet are slightly above
# the ground; the player code lowers the back sprite by BACK_BODY_DROP world
# units so the shoes touch the ground and the tail hangs below the feet).
BACK_TARGET_H = 474
BACK_TOP = 10
BACK_AXIS_RAW = 260.0
BACK_HOLE_SEEDS = [(142, 243), (360, 240), (126, 296), (377, 297), (241, 439)]
BACK_BODY_DROP_PX = 20       # 20px lower => shoes touch the lane, tail overhangs below
BACK_BODY_DROP_WORLD = 0.104 # 20/512 * BodyScale*5.12 (2.6624)

# leg rectangles on the final 512 canvas (below the petticoat hem)
LEG_L = (201, 254, 440, 512)
LEG_R = (257, 311, 440, 512)


def extract_view(roi_box, seed_global, label) -> Image.Image:
    """Cut one full-body view out of the sheet at native resolution."""
    ref = Image.open(REF).convert("RGB")
    arr = np.asarray(ref).astype(np.int16)
    rx0, ry0, rx1, ry1 = roi_box
    roi = arr[ry0:ry1, rx0:rx1]
    h, w = roi.shape[:2]
    mx, mn = roi.max(2), roi.min(2)
    chroma = mx - mn
    bg_like = ((mn > 172) & (chroma < 46)) | ((mn > 140) & (chroma < 28) & (mx > 195))

    # border-connected background (also removes the dashed guide lines)
    bg = np.zeros((h, w), bool)
    q = deque()
    for x in range(w):
        for y in (0, h - 1):
            if bg_like[y, x] and not bg[y, x]:
                bg[y, x] = True
                q.append((x, y))
    for y in range(h):
        for x in (0, w - 1):
            if bg_like[y, x] and not bg[y, x]:
                bg[y, x] = True
                q.append((x, y))
    while q:
        x, y = q.popleft()
        for nx, ny in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
            if 0 <= nx < w and 0 <= ny < h and bg_like[ny, nx] and not bg[ny, nx]:
                bg[ny, nx] = True
                q.append((nx, ny))

    fg = ~bg
    sx, sy = seed_global[0] - rx0, seed_global[1] - ry0
    if not fg[sy, sx]:
        raise RuntimeError(f"{label}-view seed is not on the character")
    seen = np.zeros((h, w), bool)
    seen[sy, sx] = True
    q = deque([(sx, sy)])
    while q:
        x, y = q.popleft()
        for nx, ny in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
            if 0 <= nx < w and 0 <= ny < h and fg[ny, nx] and not seen[ny, nx]:
                seen[ny, nx] = True
                q.append((nx, ny))
    ys, xs = np.where(seen)
    x0, x1, y0, y1 = xs.min(), xs.max() + 1, ys.min(), ys.max() + 1
    rgba = np.zeros((y1 - y0, x1 - x0, 4), np.uint8)
    rgba[..., :3] = roi[y0:y1, x0:x1]
    rgba[..., 3] = seen[y0:y1, x0:x1].astype(np.uint8) * 255
    print(f"  extracted {label} view from ({x0 + rx0},{y0 + ry0}) to ({x1 + rx0},{y1 + ry0}); {x1 - x0}x{y1 - y0}px")
    return Image.fromarray(rgba, "RGBA")


def extract_front_view() -> Image.Image:
    """Cut the front-view character out of the sheet at native resolution."""
    return extract_view(ROI, FRONT_SEED_GLOBAL, "front")


def clear_enclosed_holes(base: Image.Image, seeds=None) -> Image.Image:
    """Remove white pockets inside hair curls without touching clothing whites."""
    arr = np.asarray(base).copy()
    rgb = arr[..., :3].astype(np.int16)
    mn = rgb.min(2)
    ch = rgb.max(2) - mn
    white = (arr[..., 3] > 80) & (mn > 150) & (ch < 60)
    for sx, sy in (seeds if seeds is not None else HOLE_SEEDS):
        if not white[sy, sx]:
            found = None
            for r in range(1, 9):
                for yy in range(sy - r, sy + r + 1):
                    for xx in range(sx - r, sx + r + 1):
                        if 0 <= xx < 512 and 0 <= yy < 512 and white[yy, xx]:
                            found = (xx, yy)
                            break
                    if found:
                        break
                if found:
                    break
            if not found:
                raise RuntimeError(f"hole seed near {(sx, sy)} is not white")
            sx, sy = found
        seen = {(sx, sy)}
        q = deque([(sx, sy)])
        while q:
            x, y = q.popleft()
            for nx, ny in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
                if 0 <= nx < 512 and 0 <= ny < 512 and white[ny, nx] and (nx, ny) not in seen:
                    seen.add((nx, ny))
                    q.append((nx, ny))
        for x, y in seen:
            arr[y, x] = (0, 0, 0, 0)
        print(f"  cleared background pocket at {(sx, sy)}: {len(seen)}px")
    return Image.fromarray(arr, "RGBA")


def make_base() -> Image.Image:
    cut = extract_front_view()
    scale = TARGET_H / cut.height
    tw = int(round(cut.width * scale))
    small = cut.resize((tw, TARGET_H), Image.Resampling.LANCZOS)
    base = Image.new("RGBA", (512, 512), (0, 0, 0, 0))
    left = int(round(256 - AXIS_RAW * scale))
    base.alpha_composite(small, (left, TOP))
    base = clear_enclosed_holes(base)
    # make sure the silhouette is centred on the face axis
    alpha = np.asarray(base)[..., 3]
    print(f"  base sprite: {int((alpha > 20).sum())}px opaque; placed at left={left}, top={TOP}, scale={scale:.4f}")
    return base


def make_back_base() -> Image.Image:
    """Back-view 512 canvas used by the gameplay third-person camera."""
    cut = extract_view(BACK_ROI, BACK_SEED_GLOBAL, "back")
    # Scale the back view with the same raw-pixel factor as the front view
    # (front raw bbox height = 834px -> 474px).  The back bbox is 883px tall
    # because of the hanging tail, so its bottom aligns to y=512.
    scale = TARGET_H / 834.0
    tw = int(round(cut.width * scale))
    th = int(round(cut.height * scale))
    small = cut.resize((tw, th), Image.Resampling.LANCZOS)
    base = Image.new("RGBA", (512, 512), (0, 0, 0, 0))
    left = int(round(256 - BACK_AXIS_RAW * scale))
    top = 512 - th
    base.alpha_composite(small, (left, top))
    base = clear_enclosed_holes(base, BACK_HOLE_SEEDS)
    alpha = np.asarray(base)[..., 3]
    print(f"  back sprite: {int((alpha > 20).sum())}px opaque; left={left}, top={top}, scale={scale:.4f} (tail bottom at y=512; shoes ~20px above ground before engine drop)")
    return base


def shift_rgba(im: Image.Image, dx: int, dy: int) -> Image.Image:
    """Translate by (dx, dy) px, cropping at canvas edges (supports negatives)."""
    out = Image.new("RGBA", im.size, (0, 0, 0, 0))
    src = (max(0, -dx), max(0, -dy), min(im.width, im.width - dx), min(im.height, im.height - dy))
    if src[2] > src[0] and src[3] > src[1]:
        out.alpha_composite(im.crop(src), (max(0, dx), max(0, dy)))
    return out


def lean(im: Image.Image, deg: float, dy: int = 0, pivot=(256, 470)) -> Image.Image:
    """Small whole-sprite lean/sway used for the rear-view run frames.
    The back-view tail hides most of the legs, so a gentle hair/skirt sway plus
    vertical bob reads better than the front-view leg lifts."""
    out = im.rotate(deg, resample=Image.Resampling.BICUBIC, center=pivot)
    if dy:
        out = shift_rgba(out, 0, dy)
    return out


def back_swing(im: Image.Image, deg: float, cut: int = 432, ramp: int = 18, pivot=(256, 418)) -> Image.Image:
    """Rear-view stride: swing the lower body (both visible legs + tail fluke) around the hip.

    The top edge is feathered over ``ramp`` pixels so the moving legs emerge from under
    the skirt without a cut line.  8 angles per cycle give a fluid, visible leg stride.
    """
    arr = np.array(im.convert("RGBA"))
    h = arr.shape[0]
    w = np.zeros((h, arr.shape[1]), dtype=np.float32)
    w[cut:] = np.clip((np.arange(h)[cut:] - cut) / float(ramp), 0, 1)[:, None]
    lower = arr.copy()
    lower[..., 3] = (lower[..., 3].astype(np.float32) * w).astype(np.uint8)
    lower = Image.fromarray(lower, "RGBA").rotate(deg, resample=Image.Resampling.BICUBIC, center=pivot)
    top = arr.copy()
    top[..., 3] = (top[..., 3].astype(np.float32) * (1 - w)).astype(np.uint8)
    return Image.alpha_composite(Image.fromarray(top, "RGBA"), lower)


def lift_legs(base: Image.Image, lift_l: int, lift_r: int) -> Image.Image:
    """Shorten one/both legs by moving the lower part up under the skirt."""
    im = base.copy()
    for box, lift in ((LEG_L, lift_l), (LEG_R, lift_r)):
        if lift <= 0:
            continue
        x0, y0, x1 = box[0], box[2], box[1]
        leg = im.crop((x0, y0, x1, 512))
        im.paste((0, 0, 0, 0), (x0, y0, x1, 512))
        moved = Image.new("RGBA", leg.size, (0, 0, 0, 0))
        moved.alpha_composite(leg.crop((0, lift, leg.width, leg.height)), (0, 0))
        im.alpha_composite(moved, (x0, y0))
    return im


def make_fail(base: Image.Image) -> Image.Image:
    """Dizzy X eyes, open mouth and a sweat drop over the cutout face."""
    out = base.copy()
    S = 2
    lay = Image.new("RGBA", (512 * S, 512 * S), (0, 0, 0, 0))
    d = ImageDraw.Draw(lay)
    NAVY = (14, 19, 49, 255)
    PALE = (238, 246, 255, 255)
    for ex, ey in ((215.7, 219.9), (295.5, 219.9)):
        for (sxa, sya, sxb, syb) in ((ex - 20, ey - 16, ex + 20, ey + 16), (ex + 20, ey - 16, ex - 20, ey + 16)):
            d.line((sxa * S, sya * S, sxb * S, syb * S), fill=NAVY, width=int(15 * S))
            for px, py in ((sxa, sya), (sxb, syb)):
                r = 7.5 * S
                d.ellipse((px * S - r, py * S - r, px * S + r, py * S + r), fill=NAVY)
        for (sxa, sya, sxb, syb) in ((ex - 17, ey - 13.5, ex + 17, ey + 13.5), (ex + 17, ey - 13.5, ex - 17, ey + 13.5)):
            d.line((sxa * S, sya * S, sxb * S, syb * S), fill=PALE, width=int(6.5 * S))
            for px, py in ((sxa, sya), (sxb, syb)):
                r = 3.25 * S
                d.ellipse((px * S - r, py * S - r, px * S + r, py * S + r), fill=PALE)
    # surprised open mouth
    d.ellipse((244 * S, 231 * S, 266 * S, 249 * S), fill=NAVY)
    d.ellipse((248 * S, 235 * S, 262 * S, 248 * S), fill=(105, 54, 78, 255))
    d.ellipse((252 * S, 240 * S, 260 * S, 247 * S), fill=(255, 133, 154, 255))
    lay = lay.resize((512, 512), Image.Resampling.LANCZOS)
    out.alpha_composite(lay)
    # light-blue sweat / flying tear at the right temple
    lay2 = Image.new("RGBA", (512 * S, 512 * S), (0, 0, 0, 0))
    d2 = ImageDraw.Draw(lay2)
    drop = Image.new("RGBA", (100 * S, 130 * S), (0, 0, 0, 0))
    dd = ImageDraw.Draw(drop)
    dd.polygon([(52 * S, 6 * S), (74 * S, 48 * S), (84 * S, 74 * S), (80 * S, 96 * S), (64 * S, 110 * S), (42 * S, 110 * S), (24 * S, 96 * S), (20 * S, 74 * S), (32 * S, 46 * S)], fill=(175, 239, 255, 245))
    dd.line([(52 * S, 12 * S), (34 * S, 52 * S), (24 * S, 76 * S)], fill=(242, 253, 255, 255), width=int(5 * S))
    dd.line([(84 * S, 76 * S), (80 * S, 96 * S), (64 * S, 110 * S), (42 * S, 110 * S), (24 * S, 96 * S), (20 * S, 76 * S)], fill=NAVY, width=int(4 * S), joint="curve")
    dd.line([(52 * S, 10 * S), (72 * S, 48 * S), (84 * S, 74 * S)], fill=NAVY, width=int(4 * S), joint="curve")
    # keep the sweat drop small and at the temple so both X eyes stay readable
    drop = drop.resize((28 * S, 40 * S), Image.Resampling.LANCZOS)
    lay2.alpha_composite(drop, ((339 - 14) * S, (169 - 20) * S))
    lay2 = lay2.resize((512, 512), Image.Resampling.LANCZOS)
    out.alpha_composite(lay2)
    return out


def make_portrait(base: Image.Image) -> None:
    """Badge used in menu cards, HUD, how-to and the application icon."""
    import generate_art as g

    S = 2
    sz = 512 * S
    badge = Image.new("RGBA", (sz, sz), (0, 0, 0, 0))
    glow = Image.new("RGBA", (sz, sz), (0, 0, 0, 0))
    ImageDraw.Draw(glow).ellipse((24 * S, 24 * S, 488 * S, 488 * S), fill=g.rgba(g.CYAN, 110))
    g.add_soft_glow(badge, glow, 18 * S, 0.9)
    d = ImageDraw.Draw(badge)
    d.ellipse((18 * S, 18 * S, 494 * S, 494 * S), fill=g.NAVY)
    d.arc((27 * S, 27 * S, 485 * S, 485 * S), 90, 270, fill=g.CYAN, width=12 * S)
    d.arc((27 * S, 27 * S, 485 * S, 485 * S), 270, 450, fill=g.RED, width=12 * S)
    d.ellipse((46 * S, 46 * S, 466 * S, 466 * S), fill=(20, 32, 90))
    grad = g.linear_gradient(420 * S, 420 * S, (33, 50, 132), (11, 19, 61))
    mask = Image.new("L", (420 * S, 420 * S), 0)
    ImageDraw.Draw(mask).ellipse((0, 0, 420 * S - 1, 420 * S - 1), fill=255)
    badge.paste(grad, (46 * S, 46 * S), mask)
    figure = base.resize((478 * S, 478 * S), Image.Resampling.LANCZOS)
    badge.alpha_composite(figure, (17 * S, 8 * S))
    font = ImageFont.truetype(g.FONT_CN, 30 * S)
    d = ImageDraw.Draw(badge)
    text = "鲸鱼娘 · 双刃"
    tw = d.textlength(text, font=font)
    d.rounded_rectangle(((sz - tw) / 2 - 28 * S, 420 * S, (sz + tw) / 2 + 28 * S, 480 * S), radius=28 * S, fill=(8, 15, 46, 235), outline=(77, 107, 254, 255), width=3 * S)
    d.text(((sz - tw) / 2, 427 * S), text, font=font, fill=g.WHITE)
    g.downsample(badge, 512).save(OUT / "fish_portrait.png")
    print("  wrote fish_portrait.png (512x512)")


def build_all() -> None:
    print("Preparing whale girl sprites from the user-provided three-view sheet...")
    base = make_base()
    OUT.mkdir(parents=True, exist_ok=True)
    base.save(OUT / "fish_idle_0.png")
    shift_rgba(base, 0, 2).save(OUT / "fish_idle_1.png")
    for i, (ll, lr) in enumerate(((7, 0), (2, 6), (0, 7), (6, 2))):
        lift_legs(base, ll, lr).save(OUT / f"fish_run_{i}.png")
    lift_legs(base, 12, 12).save(OUT / "fish_jump.png")
    base.save(OUT / "fish_swing_blue.png")
    base.save(OUT / "fish_swing_red.png")
    make_fail(base).save(OUT / "fish_fail.png")
    make_portrait(base)
    print("  wrote fish_idle_0/1, fish_run_0..3, fish_jump, fish_swing_blue/red, fish_fail")

    # --- rear-facing sprites for the third-person gameplay camera ---
    back = make_back_base()
    back.save(OUT / "fish_back_idle_0.png")
    shift_rgba(back, 0, 2).save(OUT / "fish_back_idle_1.png")
    # 8-frame rear stride: the visible legs and tail fluke swing around the hip,
    # alternating left/right like a run cycle. (Replaces the old almost-static lean.)
    for i, deg in enumerate((-5.2, -3.4, -0.8, 2.2, 5.2, 3.4, 0.8, -2.2)):
        back_swing(back, deg).save(OUT / f"fish_back_run_{i}.png")
    lean(back, 0.0, -2).save(OUT / "fish_back_jump.png")
    lean(back, -1.1, -1).save(OUT / "fish_back_swing_blue.png")
    lean(back, 1.1, -1).save(OUT / "fish_back_swing_red.png")
    back.save(OUT / "fish_back_fail.png")
    print("  wrote fish_back_idle_0/1, fish_back_run_0..7, fish_back_jump, fish_back_swing_blue/red, fish_back_fail")
    print("  next: python Tools/generate_art.py (logo/icon) or call make_logo_and_icon()")


if __name__ == "__main__":
    build_all()
