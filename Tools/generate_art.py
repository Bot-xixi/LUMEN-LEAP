#!/usr/bin/env python3
"""Original art generator for 鲸跃光轨 / LUMEN LEAP.

Everything here is drawn procedurally with Pillow: sabers, notes, tiles, UI
parts, sky, logo and icon. The final whale-girl gameplay sprites are cut out
from the user-provided three-view sheet by Tools/prepare_whale_sprites.py
(make_fish_sprites() delegates to that script); the old procedural character
painters remain in this file only as an unused art-direction fallback.
"""
from __future__ import annotations

import math
import os
import random
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont


ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "Assets" / "Resources" / "Art"
OUT.mkdir(parents=True, exist_ok=True)

NAVY = (8, 15, 46, 255)
NAVY_2 = (15, 27, 71, 255)
BLUE = (77, 107, 254)
CYAN = (64, 220, 255)
RED = (255, 76, 110)
GOLD = (255, 213, 92)
WHITE = (244, 248, 255)
MUTED = (139, 157, 207)
PURPLE = (158, 112, 255)

FONT_CN = r"C:\Windows\Fonts\msyhbd.ttc"
FONT_CN_REG = r"C:\Windows\Fonts\msyh.ttc"
FONT_EN = r"C:\Windows\Fonts\bahnschrift.ttf"
FONT_EN_BOLD = r"C:\Windows\Fonts\segoeuib.ttf"


def rgba(color, alpha=255):
    if len(color) == 4:
        return (color[0], color[1], color[2], int(color[3] * alpha / 255))
    return (color[0], color[1], color[2], alpha)


def lerp(a, b, t):
    return tuple(int(round(a[i] + (b[i] - a[i]) * t)) for i in range(len(a)))


def linear_gradient(w, h, top, bottom, direction="v"):
    t = np.linspace(0, 1, h if direction == "v" else w, dtype=np.float32)
    if direction == "h":
        t = t[None, :, None]
    else:
        t = t[:, None, None]
    a = np.array(top[:3], dtype=np.float32)
    b = np.array(bottom[:3], dtype=np.float32)
    arr = a + (b - a) * t
    if direction == "h":
        arr = np.repeat(arr, h, axis=0)
    else:
        arr = np.repeat(arr, w, axis=1)
    return Image.fromarray(np.uint8(np.clip(arr, 0, 255))).convert("RGBA")


def put_ellipse(base, box, top, bottom, outline=None, width=0, alpha=255, direction="v"):
    """Draw a gradient-filled ellipse on an RGBA image, supersampling friendly."""
    x0, y0, x1, y1 = [int(round(v)) for v in box]
    w, h = max(1, x1 - x0), max(1, y1 - y0)
    grad = linear_gradient(w, h, top, bottom, direction)
    if alpha < 255:
        grad.putalpha(int(255 * alpha / 255))
    mask = Image.new("L", (w, h), 0)
    ImageDraw.Draw(mask).ellipse((0, 0, w - 1, h - 1), fill=alpha)
    base.paste(grad, (x0, y0), mask)
    if outline and width:
        ImageDraw.Draw(base).ellipse((x0, y0, x1, y1), outline=outline, width=int(round(width)))


def put_round_rect(base, box, radius, top, bottom, outline=None, width=0, alpha=255):
    x0, y0, x1, y1 = [int(round(v)) for v in box]
    w, h = max(1, x1 - x0), max(1, y1 - y0)
    grad = linear_gradient(w, h, top, bottom, "v")
    if alpha < 255:
        grad.putalpha(alpha)
    mask = Image.new("L", (w, h), 0)
    ImageDraw.Draw(mask).rounded_rectangle((0, 0, w - 1, h - 1), radius=int(radius), fill=alpha)
    base.paste(grad, (x0, y0), mask)
    if outline and width:
        ImageDraw.Draw(base).rounded_rectangle(
            (x0, y0, x1, y1), radius=int(radius), outline=outline, width=int(round(width))
        )


def add_soft_glow(img, layer, blur, strength=1.0, tint=None):
    """Add blurred additive glow from an RGBA or L layer."""
    if layer.mode == "L":
        layer = Image.merge("RGBA", (layer, layer, layer, layer))
    glow = layer.filter(ImageFilter.GaussianBlur(blur))
    if tint is not None:
        a = glow.getchannel("A")
        glow = Image.merge("RGBA", (Image.new("L", glow.size, tint[0]), Image.new("L", glow.size, tint[1]), Image.new("L", glow.size, tint[2]), a))
    if strength != 1.0:
        r, g, b, a = glow.split()
        a = a.point(lambda v: min(255, int(v * strength)))
        glow = Image.merge("RGBA", (r, g, b, a))
    img.alpha_composite(glow)


def downsample(img, size):
    return img.resize((size, size), Image.Resampling.LANCZOS) if isinstance(size, int) else img.resize(size, Image.Resampling.LANCZOS)


def save(img, name):
    path = OUT / name
    img.save(path, "PNG", optimize=True)
    print("  wrote", path.name, img.size)


# ---------------------------------------------------------------------------
# Q-style whale runner
# ---------------------------------------------------------------------------


def draw_fish(pose="idle", bob=0.0, swing=0.0, blink=False):
    """Draw the chibi blue whale-humanoid at 2x (1024px), return 512px RGBA."""
    S = 2
    C = 512
    W = C * S
    img = Image.new("RGBA", (W, W), (0, 0, 0, 0))

    def sc(*vals):
        return tuple(int(round(v * S)) for v in vals)

    # Pose parameters (all in 512-space)
    by = bob
    shift = 0.0
    leg_tuck = 0.0
    eye_h = 0.60
    happy_eyes = False
    x_eyes = False
    mouth_open = False
    left_hand = [128.0, 398.0 + by]
    right_hand = [384.0, 398.0 + by]
    if pose.startswith("run"):
        i = int(pose[-1])
        phase = [(0, 0), (1, -7), (2, 0), (3, -7)][i]
        by += [0, -6, 0, -6][i]
        left_hand[1] = 398 + by
        right_hand[1] = 398 + by
        leg_tuck = [0, 1, 0, 1][i] * 0.2
    elif pose == "jump":
        by -= 4
        leg_tuck = 1.0
        happy_eyes = True
        mouth_open = True
        left_hand = [112.0, 368.0 + by]
        right_hand = [400.0, 368.0 + by]
    elif pose == "swing_blue":
        swing = -1.0
        shift = -14
        eye_h = 0.48
        mouth_open = True
        left_hand = [92.0, 364.0 + by]
    elif pose == "swing_red":
        swing = 1.0
        shift = 14
        eye_h = 0.48
        mouth_open = True
        right_hand = [420.0, 364.0 + by]
    elif pose == "fail":
        by += 2
        x_eyes = True
        mouth_open = True
        left_hand = [108.0, 360.0 + by]
        right_hand = [404.0, 360.0 + by]
    elif pose == "idle":
        eye_h = 0.22 if blink else 0.64
        leg_tuck = 0.15

    # Local drawing helpers that apply the global body shift and vertical bob.
    def X(v):
        return (v + shift) * S

    def Y(v):
        return (v + by) * S

    def E(x0, y0, x1, y1, top, bottom=None, outline=NAVY, width=7.0, alpha=255, direction="v"):
        if bottom is None:
            bottom = top
        put_ellipse(img, (X(x0), Y(y0), X(x1), Y(y1)), top, bottom, outline, width * S, alpha, direction)

    def RR(x0, y0, x1, y1, rad, top, bottom=None, outline=NAVY, width=6.0, alpha=255):
        if bottom is None:
            bottom = top
        put_round_rect(img, (X(x0), Y(y0), X(x1), Y(y1)), rad * S, top, bottom, outline, width * S, alpha)

    d = ImageDraw.Draw(img)

    def line(pts, fill, width):
        d.line([(X(x), Y(y)) for x, y in pts], fill=fill, width=int(width * S), joint="curve")

    def poly(pts, fill, outline=None):
        p = [(X(x), Y(y)) for x, y in pts]
        d.polygon(p, fill=fill)
        if outline:
            d.line(p + [p[0]], fill=outline, width=int(5.5 * S), joint="curve")

    # --- tail (peeks out to the right and curves upward) ---
    tail_pts = [(354, 360), (410, 352), (450, 318), (466, 280), (480, 300), (466, 348),
                (487, 372), (464, 393), (432, 371), (382, 400)]
    poly([(x + 4, y + 8) for x, y in tail_pts], NAVY)
    tail_fill = lerp((85, 121, 255), (48, 77, 220), 0.2)
    poly(tail_pts, rgba(tail_fill), NAVY)
    poly([(398, 364), (446, 327), (462, 294), (465, 327), (452, 358), (426, 366)], lerp((111, 150, 255), (70, 110, 255), 0.5), None)
    # cyan stripe on the tail
    line([(386, 376), (432, 357), (458, 332)], rgba((70, 222, 255), 180), 7)

    # --- legs / sneakers ---
    def draw_leg(foot_x, foot_y, leg_x, accent, raised=False):
        # outline leg
        line([(leg_x, 400 + bob * 0.0), ((leg_x + foot_x) / 2, (408 + foot_y) / 2), (foot_x, foot_y - 4)], NAVY, 48)
        line([(leg_x, 400), ((leg_x + foot_x) / 2, (408 + foot_y) / 2), (foot_x, foot_y - 4)], lerp((76, 107, 252), (44, 70, 203), 0.3), 34)
        # highlight on leg
        line([(leg_x - 6, 412), ((leg_x + foot_x) / 2 - 5, (416 + foot_y) / 2)], rgba((140, 172, 255), 140), 7)
        # shoe
        sb = (foot_x - 34, foot_y - 22, foot_x + 36, foot_y + 16)
        put_ellipse(img, (X(sb[0]), Y(sb[1]) + 7 * S, X(sb[2]), Y(sb[3]) + 7 * S), NAVY, NAVY, None, 0)
        put_ellipse(img, (X(sb[0]), Y(sb[1]), X(sb[2]), Y(sb[3])), WHITE, (198, 218, 255), NAVY, 7 * S)
        # sole
        put_ellipse(img, (X(sb[0] + 2), Y(sb[3] - 11), X(sb[2] - 2), Y(sb[3] + 9)), accent, lerp(accent, (10, 20, 60), 0.25), NAVY, 5.5 * S)
        # toe cap shine
        put_ellipse(img, (X(foot_x - 20), Y(foot_y - 13), X(foot_x - 2), Y(foot_y - 5)), (255, 255, 255), (255, 255, 255), None, 0, 150)

    if leg_tuck >= 0.9:
        # legs tucked under the body for a jump
        draw_leg(188, 444, 193, CYAN)
        draw_leg(318, 444, 317, RED)
    elif leg_tuck >= 0.15 and pose == "idle":
        draw_leg(190, 464, 194, CYAN)
        draw_leg(316, 464, 318, RED)
    elif pose == "fail":
        draw_leg(160, 452, 194, CYAN)
        draw_leg(350, 448, 316, RED)
    else:
        i = int(pose[-1]) if pose.startswith("run") else 0
        # foot positions per run frame: a lively, readable jog cycle
        foot_sets = [
            ((174, 460), (336, 469)),
            ((194, 470), (316, 470)),
            ((180, 468), (340, 459)),
            ((194, 470), (316, 470)),
        ]
        (lf, rf) = foot_sets[i]
        draw_leg(lf[0], lf[1], 196, CYAN)
        draw_leg(rf[0], rf[1], 314, RED)

    # --- little top fin / cowlick ---
    fin_pts = [(226, 152), (238, 112), (270, 129), (288, 100), (314, 150)]
    poly([(x, y + 5) for x, y in fin_pts], NAVY)
    poly(fin_pts, lerp((119, 151, 255), (82, 115, 252), 0.4), NAVY)
    line([(244, 128), (262, 140)], rgba((214, 229, 255), 160), 6)

    # --- spout droplets (whale identity) ---
    for (cx, cy, r, a) in [(262, 88, 11, 170), (238, 92, 8, 130), (288, 87, 8, 130)]:
        put_ellipse(img, (X(cx - r), Y(cy - r * 1.25), X(cx + r), Y(cy + r * 1.25)), (190, 248, 255), (61, 210, 255), None, 0, a)

    # --- main round whale body ---
    # dark silhouette slightly bigger
    E(82, 158, 430, 456, NAVY, NAVY, None, 0)
    E(90, 146, 422, 444, (112, 148, 255), (43, 70, 214), NAVY, 8.0)
    # soft highlight cap
    E(124, 168, 338, 265, (172, 199, 255), (112, 148, 255), None, 0, 90)
    # lower body shading
    E(108, 360, 404, 440, (70, 102, 250), (37, 61, 190), None, 0, 90)
    # specular rim light
    line([(132, 210), (154, 178), (192, 162)], rgba((195, 227, 255), 190), 9)
    line([(398, 246), (409, 280), (409, 316)], rgba((100, 228, 255), 100), 7)

    # --- pale belly / muzzle patch ---
    E(161, 244, 351, 436, (248, 252, 255), (212, 231, 255), NAVY, 6.5)
    # belly shading on the right
    E(280, 310, 349, 432, (199, 224, 255), (172, 207, 255), None, 0, 150)
    # tiny chest star badge
    star = []
    for k in range(10):
        ang = -math.pi / 2 + k * math.pi / 5
        rad = 16 if k % 2 == 0 else 7
        star.append((256 + math.cos(ang) * rad, 407 + math.sin(ang) * rad))
    poly([(x, y + 2) for x, y in star], NAVY)
    poly(star, (255, 202, 92), (128, 86, 20))

    # --- arms and mitten hands ---
    def draw_arm(shoulder, hand, accent, side):
        sx, sy = shoulder
        hx, hy = hand
        elbow = ((sx + hx) / 2 + (9 if side < 0 else -9), (sy + hy) / 2 + 14)
        line([(sx, sy + by), (elbow[0], elbow[1] + by), (hx, hy)], NAVY, 43)
        line([(sx, sy + by), (elbow[0], elbow[1] + by), (hx, hy)], (65, 98, 250), 30)
        line([(sx - 2, sy + by + 1), (elbow[0], elbow[1] + by - 3)], rgba((141, 172, 255), 150), 6)
        # cuff
        E(hx - 23, hy - 16, hx + 23, hy + 26, WHITE, (195, 218, 255), NAVY, 6.5)
        E(hx - 11, hy + 2, hx + 11, hy + 20, accent, lerp(accent, NAVY[0:3], 0.25), None, 0, 170)
        # glow on cuff accent
        add_soft_glow(img, _accent_layer(C, S, hx, hy + 11, accent), 10 * S, 0.7)

    def _accent_layer(size, scale, cx, cy, accent):
        lay = Image.new("RGBA", (size * scale, size * scale), (0, 0, 0, 0))
        dd = ImageDraw.Draw(lay)
        dd.ellipse(((cx - 7 + shift) * scale, (cy - 4 + by) * scale, (cx + 7 + shift) * scale, (cy + 5 + by) * scale), fill=rgba(accent, 210))
        return lay

    draw_arm((143, 344), left_hand, CYAN, -1)
    draw_arm((369, 344), right_hand, RED, +1)

    # --- headphones ---
    # band (behind face but above body)
    band_box = (X(102), Y(136), X(410), Y(386))
    d.arc(band_box, 192, 348, fill=NAVY, width=int(23 * S))
    d.arc(band_box, 192, 348, fill=(55, 214, 255), width=int(13 * S))
    d.arc((X(111), Y(146), X(401), Y(377)), 202, 338, fill=rgba((212, 250, 255), 160), width=int(4 * S))
    # earcups
    for (cx, sign) in [(107, -1), (405, +1)]:
        RR(cx - 24, 244 + by, cx + 24, 330 + by, 21, (26, 39, 98), (11, 19, 57), NAVY, 7)
        RR(cx - 12, 259 + by, cx + 12, 314 + by, 10, (62, 226, 255), (41, 122, 248), None, 0)
        RR(cx - 4, 269 + by, cx + 4, 300 + by, 4, rgba((230, 252, 255), 200), rgba((133, 223, 255), 130), None, 0, 200)
        if sign < 0:
            RR(cx - 22, 288 + by, cx - 16, 312 + by, 3, RED, (159, 41, 73), None, 0)
        else:
            RR(cx + 16, 288 + by, cx + 22, 312 + by, 3, CYAN, (24, 113, 170), None, 0)
    # subtle headphone glow
    glow = Image.new("RGBA", (W, W), (0, 0, 0, 0))
    gd = ImageDraw.Draw(glow)
    gd.arc(band_box, 195, 345, fill=rgba(CYAN, 110), width=int(27 * S))
    add_soft_glow(img, glow, 15 * S, 0.8)

    # --- face ---
    eye_y = 278 + by
    eyes = [(207, eye_y), (307, eye_y)]
    if x_eyes:
        for ex, ey in eyes:
            for sgn in (-1, 1):
                line([(ex - 20, ey - 22), (ex + 20, ey + 22)], NAVY, 11)
                line([(ex + 20, ey - 22), (ex - 20, ey + 22)], NAVY, 11)
        mouth_box = (X(236), Y(326), X(278), Y(360))
        d.ellipse(mouth_box, fill=(14, 24, 64), outline=NAVY, width=int(6 * S))
        d.ellipse((X(245), Y(342), X(270), Y(357)), fill=(255, 116, 140), outline=None)
        # sweat drop
        put_ellipse(img, (X(340), Y(214), X(362), Y(248)), (172, 235, 255), (64, 182, 255), NAVY, 5 * S)
    else:
        for idx, (ex, ey) in enumerate(eyes):
            if happy_eyes:
                # big sparkling open eyes still work for jumping; just a little smaller
                hh = 0.52
            else:
                hh = eye_h
            ew = 34
            eh = 58 * hh
            # outer eye white
            put_ellipse(img, (X(ex - ew), Y(ey - eh), X(ex + ew), Y(ey + eh)), NAVY, NAVY, None, 0)
            put_ellipse(img, (X(ex - ew + 6), Y(ey - eh + 6), X(ex + ew - 6), Y(ey + eh - 6)), (244, 250, 255), (192, 219, 255), None, 0)
            # iris
            ir = max(8, 21 * min(1.0, hh + 0.15))
            put_ellipse(img, (X(ex - ir), Y(ey - ir * 1.25), X(ex + ir), Y(ey + ir * 1.25)), (36, 48, 126), (62, 210, 255), None, 0)
            put_ellipse(img, (X(ex - ir * 0.55), Y(ey - ir * 1.15), X(ex + ir * 0.55), Y(ey - ir * 0.1)), (9, 17, 55), (22, 33, 80), None, 0)
            # catch lights
            put_ellipse(img, (X(ex - 10), Y(ey - ir * 1.25), X(ex - 1), Y(ey - ir * 1.25 + 11)), (255, 255, 255), (255, 255, 255), None, 0)
            put_ellipse(img, (X(ex + 5), Y(ey + 2), X(ex + 12), Y(ey + 10)), (230, 252, 255), (230, 252, 255), None, 0, 230)
        # blush
        put_ellipse(img, (X(150), Y(318), X(196), Y(340)), (255, 117, 157), (255, 117, 157), None, 0, 120)
        put_ellipse(img, (X(318), Y(318), X(364), Y(340)), (255, 117, 157), (255, 117, 157), None, 0, 120)
        # tiny eyebrows
        line([(190, 239 + by), (213, 234 + by)], NAVY, 5)
        line([(300, 234 + by), (323, 239 + by)], NAVY, 5)
        # mouth
        if mouth_open:
            d.ellipse((X(236), Y(320), X(276), Y(352)), fill=(30, 18, 61), outline=NAVY, width=int(5.5 * S))
            d.ellipse((X(243), Y(337), X(269), Y(350)), fill=(255, 105, 137), outline=None)
        else:
            d.arc((X(233), Y(310), X(279), Y(350)), start=16, end=164, fill=NAVY, width=int(7 * S))
            d.arc((X(246), Y(331), X(266), Y(350)), start=10, end=170, fill=(255, 127, 152), width=int(4 * S))

    # --- neon speed lines for swings / run accent ---
    if pose in ("swing_blue", "swing_red"):
        accent = CYAN if swing < 0 else RED
        lay = Image.new("RGBA", (W, W), (0, 0, 0, 0))
        ld = ImageDraw.Draw(lay)
        if swing < 0:
            ld.arc((20 * S, 120 * S, 420 * S, 500 * S), 140, 235, fill=rgba(accent, 190), width=10 * S)
        else:
            ld.arc((90 * S, 120 * S, 492 * S, 500 * S), -55, 40, fill=rgba(accent, 190), width=10 * S)
        add_soft_glow(img, lay, 9 * S, 0.8)
        img.alpha_composite(lay)

    return downsample(img, C)


# ---------------------------------------------------------------------------
# Q-style whale girl (redesigned from the user's front/side/back reference)
# ---------------------------------------------------------------------------


def draw_whale_girl(pose="idle", blink=False):
    """Draw the chibi blue-haired whale girl runner at 3x and return 512px RGBA.

    Reference traits kept from the supplied three-view sheet:
    - deep blue long wavy hair with a curled ahoge, blue gradient eyes
    - white ruffled maid headdress, light-blue ribbon bow on her left side
    - navy maid dress with white frilled apron, gold trim and bow ornaments
    - little blue whale emblem on the apron, whale-fin ears and a whale tail
    - white lace socks and navy Mary Jane shoes
    Hands sit at the same sprite anchors as the previous runner so the
    separately rendered sabers still line up with the hands.
    """
    S, C = 3, 512
    W = C * S
    img = Image.new("RGBA", (W, W), (0, 0, 0, 0))

    # ---- palette -----------------------------------------------------------
    SKIN_T, SKIN_B = (255, 239, 234), (255, 218, 216)
    HAIR_HI = (176, 207, 255)
    HAIR_SHINE = (126, 160, 247)
    HAIR_TOP = (91, 122, 217)
    HAIR_MID = (73, 102, 196)
    HAIR_BOT = (52, 76, 164)
    HAIR_DEEP = (40, 58, 131)
    LASH = (16, 21, 50)
    WHITE_T, WHITE_B = (252, 253, 255), (215, 225, 247)
    LAV = (184, 197, 235)
    DRESS_T, DRESS_B = (36, 55, 116), (19, 30, 70)
    DRESS_L, DRESS_M = (47, 71, 143), (27, 43, 94)
    BOW_L, BOW_M, BOW_D = (117, 207, 255), (63, 151, 234), (32, 94, 186)
    GOLD, GOLD_D = (236, 197, 108), (150, 108, 48)
    SKIRT_T, SKIRT_B = (38, 58, 124), (17, 29, 71)
    TAIL_T, TAIL_B = (91, 139, 235), (45, 78, 176)

    # ---- pose parameters ---------------------------------------------------
    is_run = pose.startswith("run")
    run_i = int(pose[-1]) if is_run else 0
    flying = pose == "jump"
    failing = pose == "fail"
    swinging = 1 if pose == "swing_red" else (-1 if pose == "swing_blue" else 0)
    closed_eyes = blink and pose == "idle"
    x_eyes = failing
    smile = pose == "idle" and not blink
    mouth_open = flying or failing or swinging != 0 or (is_run and run_i in (1, 3))
    sway = [0, -4, 0, 4][run_i] if is_run else (4 if swinging < 0 else (-4 if swinging > 0 else 0))
    body_bob = [0, 5, 0, 5][run_i] if is_run else (2 if blink else 0)
    body_bob = -body_bob if is_run else body_bob
    # foot offsets (from hip centre) and lift amounts
    if is_run:
        feet = {0: ((-11, 8), (10, 0)), 1: ((-4, 1), (5, 7)), 2: ((9, 0), (-12, 8)), 3: ((4, 7), (-4, 1))}[run_i]
    elif flying:
        feet = ((-5, 11), (5, 10))
    elif failing:
        feet = ((-16, 1), (16, 3))
    elif swinging < 0:
        feet = ((-7, 3), (7, 0))
    elif swinging > 0:
        feet = ((-7, 0), (7, 3))
    else:
        feet = ((-1, 0), (1, 0))

    def E(x0, y0, x1, y1, top, bottom=None, outline=NAVY, width=7.0, alpha=255):
        put_ellipse(img, (x0 * S, y0 * S, x1 * S, y1 * S), top, bottom if bottom is not None else top, outline, int(round(width * S)), alpha)

    def RR(x0, y0, x1, y1, radius, top, bottom=None, outline=NAVY, width=6.0, alpha=255):
        put_round_rect(img, (x0 * S, y0 * S, x1 * S, y1 * S), int(radius * S), top, bottom if bottom is not None else top, outline, int(round(width * S)), alpha)

    def sc(pts):
        return [(p[0] * S, p[1] * S) for p in pts]

    def smooth_pts(pts, closed=False, steps=9):
        pts = [tuple(map(float, p)) for p in pts]
        if len(pts) < 3:
            return pts
        out = []
        n = len(pts)
        segs = n if closed else n - 1
        for i in range(segs):
            p0 = pts[(i - 1) % n] if closed else pts[max(i - 1, 0)]
            p1 = pts[i % n]
            p2 = pts[(i + 1) % n]
            p3 = pts[(i + 2) % n] if closed else pts[min(i + 2, n - 1)]
            for k in range(steps):
                t = k / steps
                t2, t3 = t * t, t * t * t
                x = 0.5 * ((2 * p1[0]) + (-p0[0] + p2[0]) * t + (2 * p0[0] - 5 * p1[0] + 4 * p2[0] - p3[0]) * t2 + (-p0[0] + 3 * p1[0] - 3 * p2[0] + p3[0]) * t3)
                y = 0.5 * ((2 * p1[1]) + (-p0[1] + p2[1]) * t + (2 * p0[1] - 5 * p1[1] + 4 * p2[1] - p3[1]) * t2 + (-p0[1] + 3 * p1[1] - 3 * p2[1] + p3[1]) * t3)
                out.append((x, y))
        if not closed:
            out.append(pts[-1])
        return out

    def comp_gradient(mask, top, bottom, alpha=255):
        grad = linear_gradient(W, W, top, bottom)
        if alpha < 255:
            mask = mask.point(lambda v: int(v * alpha / 255))
        img.paste(grad, (0, 0), mask)

    def shape(pts, top, bottom=None, outline=NAVY, ow=7.0, smooth_it=True, closed=True, steps=9):
        sp = smooth_pts(pts, closed, steps) if smooth_it else list(pts)
        if outline and ow > 0:
            q = sc(sp)
            ImageDraw.Draw(img).line(q + ([q[0]] if closed else []), fill=outline, width=int(round(ow * 2 * S)), joint="curve")
        mask = Image.new("L", (W, W), 0)
        ImageDraw.Draw(mask).polygon(sc(sp), fill=255)
        comp_gradient(mask, top, bottom if bottom is not None else top)
        return sp

    def stroke(pts, width, top, bottom=None, outline=NAVY, ow=7.0, smooth_it=True, cap=True, steps=10, closed=False):
        sp = smooth_pts(pts, closed, steps) if smooth_it else list(pts)
        q = sc(sp)
        if outline and ow > 0:
            d0 = ImageDraw.Draw(img)
            d0.line(q, fill=outline, width=int(round((width + 2 * ow) * S)), joint="curve")
            if cap:
                for pp in (q[0], q[-1]):
                    rr = (width / 2 + ow) * S
                    d0.ellipse((pp[0] - rr, pp[1] - rr, pp[0] + rr, pp[1] + rr), fill=outline)
        mask = Image.new("L", (W, W), 0)
        dm = ImageDraw.Draw(mask)
        dm.line(q, fill=255, width=int(round(width * S)), joint="curve")
        if cap:
            for pp in (q[0], q[-1]):
                rr = width * 0.5 * S
                dm.ellipse((pp[0] - rr, pp[1] - rr, pp[0] + rr, pp[1] + rr), fill=255)
        comp_gradient(mask, top, bottom if bottom is not None else top)
        return sp

    def overlay_line(pts, color, width, alpha=150, smooth_it=True, steps=10, closed=False):
        sp = smooth_pts(pts, closed, steps) if smooth_it else list(pts)
        lay = Image.new("RGBA", (W, W), (0, 0, 0, 0))
        ld = ImageDraw.Draw(lay)
        ld.line(sc(sp), fill=rgba(color, alpha), width=max(1, int(round(width * S))), joint="curve")
        img.alpha_composite(lay)

    def overlay_ellipse(box, color, alpha=120):
        lay = Image.new("RGBA", (W, W), (0, 0, 0, 0))
        ImageDraw.Draw(lay).ellipse((box[0] * S, box[1] * S, box[2] * S, box[3] * S), fill=rgba(color, alpha))
        img.alpha_composite(lay)

    def overlay_poly(pts, color, alpha=220, outline=None, ow=4.0, smooth_it=False):
        sp = smooth_pts(pts, True, 8) if smooth_it else list(pts)
        lay = Image.new("RGBA", (W, W), (0, 0, 0, 0))
        ld = ImageDraw.Draw(lay)
        ld.polygon(sc(sp), fill=rgba(color, alpha))
        if outline:
            q = sc(sp)
            ld.line(q + [q[0]], fill=outline, width=max(1, int(round(ow * S))), joint="curve")
        img.alpha_composite(lay)

    def arc(cx, cy, rx, ry, a0, a1, n=28):
        return [(cx + rx * math.cos(math.radians(a0 + (a1 - a0) * k / n)), cy + ry * math.sin(math.radians(a0 + (a1 - a0) * k / n))) for k in range(n + 1)]

    def wind(pts, factor=1.0):
        out = [list(p) for p in pts]
        for j in range(max(1, len(out) - 3), len(out)):
            out[j][0] += sway * factor
        return [tuple(p) for p in out]

    def mirror(pts):
        return [(512 - x, y) for x, y in pts]

    def rot(pts, cx, cy, deg):
        a = math.radians(deg)
        ca, sa = math.cos(a), math.sin(a)
        return [(cx + x * ca - y * sa, cy + x * sa + y * ca) for x, y in pts]

    def bow(cx, cy, bw, bh, ang, light, mid, dark, gold_gem=True, ow=3.8, tails=True):
        def R(pts):
            return rot([(x, y) for x, y in pts], cx, cy, ang)
        if tails:
            shape(R([(-bw * 0.13, bh * 0.10), (-bw * 0.26, bh * 0.74), (-bw * 0.08, bh * 0.58), (0, bh * 0.18)]), mid, dark, NAVY, ow, steps=4)
            shape(R([(bw * 0.13, bh * 0.10), (bw * 0.26, bh * 0.74), (bw * 0.08, bh * 0.58), (0, bh * 0.18)]), mid, dark, NAVY, ow, steps=4)
        for sg in (-1, 1):
            loop = [(sg * bw * 0.07, -bh * 0.14), (sg * bw * 0.30, -bh * 0.55), (sg * bw * 0.57, -bh * 0.38),
                    (sg * bw * 0.60, bh * 0.15), (sg * bw * 0.36, bh * 0.50), (sg * bw * 0.08, bh * 0.16)]
            shape(R(loop), light, mid, NAVY, ow, steps=6)
            overlay_line(R([(sg * bw * 0.19, -bh * 0.20), (sg * bw * 0.34, -bh * 0.32), (sg * bw * 0.45, -bh * 0.20)]), (210, 241, 255), max(1.5, bw * 0.035), 180, steps=5)
        k = max(4.0, bw * 0.15)
        # gold knot (use polygons so tiny bows don't rely on ellipse outlines)
        shape(R([(-k, -k * 0.9), (k, -k * 0.9), (k * 1.05, k * 0.9), (-k, k * 0.9)]), GOLD, GOLD_D, NAVY, ow * 0.72, smooth_it=False)
        if gold_gem:
            E(cx - k * 0.52, cy - k * 0.52, cx + k * 0.52, cy + k * 0.52, (172, 242, 255), (53, 168, 237), NAVY, ow * 0.5)
            overlay_ellipse((cx - k * 0.3, cy - k * 0.35, cx - k * 0.05, cy - k * 0.08), (255, 255, 255), 220)

    # ======================================================================
    # 1. BACK HAIR + WHALE TAIL
    # ======================================================================
    E(124, 102, 388, 382, (93, 123, 218), (48, 70, 151), NAVY, 8.5)
    # outer wavy locks behind the body
    lb1 = wind([(150, 244), (128, 292), (102, 344), (81, 393), (65, 435), (49, 461), (61, 478), (80, 469)], 1.0)
    lb2 = wind([(169, 298), (142, 352), (123, 402), (111, 443), (88, 472), (98, 485)], 0.8)
    rb1 = wind([(362, 244), (384, 292), (410, 344), (431, 393), (447, 435), (463, 461), (451, 478), (432, 469)], 0.9)
    rb2 = wind([(343, 298), (370, 352), (389, 402), (401, 443), (424, 472), (414, 485)], 0.8)
    stroke(lb1, 45, HAIR_TOP, HAIR_DEEP, NAVY, 8.0)
    stroke(lb2, 29, HAIR_MID, HAIR_BOT, NAVY, 7.0)
    stroke(rb1, 45, HAIR_TOP, HAIR_DEEP, NAVY, 8.0)
    stroke(rb2, 29, HAIR_MID, HAIR_BOT, NAVY, 7.0)
    # light ribbons on the outer locks
    overlay_line(wind([(137, 268), (112, 321), (89, 374), (72, 420), (58, 449)], 1.0), HAIR_HI, 5.0, 120)
    overlay_line(wind([(374, 268), (399, 321), (421, 374), (438, 420), (452, 449)], 1.0), HAIR_HI, 5.0, 120)
    overlay_line(wind([(158, 320), (134, 371), (117, 418), (100, 453)], 0.8), HAIR_SHINE, 3.0, 110)
    overlay_line(wind([(354, 320), (378, 371), (395, 418), (412, 453)], 0.8), HAIR_SHINE, 3.0, 110)

    # whale tail peeking out behind the skirt on the viewer's right
    tx = 4 if is_run else 0
    tail_path = [(368, 428), (408, 420), (441, 399), (459 + tx, 368), (465 + tx, 345)]
    stroke(tail_path, 30, TAIL_T, TAIL_B, NAVY, 7.0)
    fluke_pts = [(460 + tx, 360), (447 + tx, 340), (438 + tx, 317), (454 + tx, 331), (466 + tx, 351),
                 (478 + tx, 343), (490 + tx, 316), (499 + tx, 329), (497 + tx, 352), (482 + tx, 373), (466 + tx, 376)]
    shape(fluke_pts, (106, 161, 246), (48, 84, 183), NAVY, 7.0, steps=7)
    overlay_line([(464 + tx, 348), (480 + tx, 333), (490 + tx, 323)], HAIR_HI, 4.0, 140)
    overlay_line([(463 + tx, 352), (450 + tx, 335), (443 + tx, 324)], HAIR_SHINE, 3.2, 120)
    overlay_line([(384, 423), (417, 413), (442, 396)], HAIR_SHINE, 3.2, 110)

    # ======================================================================
    # 2. LEGS, LACE SOCKS, MARY JANE SHOES
    # ======================================================================
    def draw_leg(bx, dx, lift, left_side):
        ax = bx + dx * 0.80
        ay = 453 - lift
        stroke([(bx, 423), (bx + dx * 0.42, 438 - lift * 0.5), (ax, ay)], 25, SKIN_T, SKIN_B, NAVY, 6.5, smooth_it=True, steps=7)
        # sock body
        sx = ax
        top = 438 - lift
        bot = 470 - lift
        for cxx in (sx - 11, sx, sx + 11):
            E(cxx - 9, top - 5, cxx + 9, top + 12, (252, 252, 255), (213, 224, 247), NAVY, 4.3)
        RR(sx - 18, top + 2, sx + 18, bot, 7, (252, 252, 255), (211, 223, 247), NAVY, 6.2)
        d = ImageDraw.Draw(img)
        d.line(sc([(sx - 15, top + 17), (sx - 5, top + 14), (sx + 6, top + 17), (sx + 15, top + 14)]), fill=(169, 188, 230, 255), width=int(3.2 * S), joint="curve")
        d.line(sc([(sx - 15, bot - 10), (sx, bot - 6), (sx + 15, bot - 10)]), fill=(169, 188, 230, 255), width=int(2.6 * S), joint="curve")
        # shoe
        E(sx - 25, bot - 8, sx + 25, bot + 17, (43, 61, 128), (16, 28, 72), NAVY, 7.0)
        RR(sx - 22, bot + 8, sx + 23, bot + 18, 6, (24, 38, 86), (10, 18, 48), NAVY, 5.2)
        RR(sx - 20, bot - 5, sx + 20, bot + 4, 5, (65, 89, 167), (25, 42, 102), NAVY, 4.5)
        ec = sx + (5 if not left_side else -5)
        E(ec - 4.2, bot - 1, ec + 4.2, bot + 5.6, GOLD, GOLD_D, NAVY, 2.6)
        overlay_ellipse((sx - 16, bot - 4, sx - 3, bot + 2), (156, 191, 255), 150)

    draw_leg(208, feet[0][0], feet[0][1], True)
    draw_leg(304, feet[1][0], feet[1][1], False)

    # ======================================================================
    # 3. WHITE RUFFLED PETTICOAT + NAVY BELL SKIRT + GOLD / BOWS
    # ======================================================================
    # petticoat scallops (drawn first so the skirt hem overlaps its top)
    under_pts = [(112, 434), (398, 434), (401, 447)]
    x = 401.0
    k = 0
    while x > 112.0:
        cx = x - 8.6
        drop = 18.0 if k % 2 == 0 else 14.0
        under_pts += [(cx + 8.0, 446 + drop * 0.55), (cx + 3.2, 446 + drop), (cx - 3.2, 446 + drop), (cx - 8.0, 446 + drop * 0.55), (cx - 8.6, 445)]
        x -= 17.2
        k += 1
    shape(under_pts, WHITE_T, (213, 223, 246), NAVY, 7.2, smooth_it=False)
    # subtle ruffle fold lines and gold hem stitch
    for fx in range(142, 391, 23):
        overlay_line([(fx, 447), (fx + 2, 455), (fx, 460)], LAV, 2.2, 140, smooth_it=False)
    overlay_line([(126, 449), (190, 454), (256, 456), (322, 454), (386, 449)], GOLD, 2.6, 190)

    skirt_pts = [(207, 343), (193, 364), (163, 391), (128, 422), (119, 436), (145, 443), (256, 447), (367, 443), (393, 436), (384, 422), (349, 391), (319, 364), (305, 343)]
    shape(skirt_pts, SKIRT_T, SKIRT_B, NAVY, 8.2, steps=9)
    # skirt panel shading and gold hem ornaments
    overlay_line([(137, 425), (157, 431), (187, 436), (256, 439), (325, 436), (355, 431), (375, 425)], (101, 133, 215), 4.5, 95)
    overlay_line([(139, 430), (172, 435), (256, 441), (340, 435), (373, 430)], GOLD, 2.8, 205)
    dsk = ImageDraw.Draw(img)
    for xc in (170, 342):
        # curly gold embroidery
        dsk.arc(((xc - 26) * S, 399 * S, (xc + 14) * S, 424 * S), 170, 350, fill=GOLD, width=int(3.2 * S))
        dsk.arc(((xc - 12) * S, 405 * S, (xc + 28) * S, 430 * S), 90, 270, fill=GOLD, width=int(3.2 * S))
        overlay_ellipse((xc - 5, 398, xc + 6, 409), GOLD, 190)
    # gold little bows on the skirt
    bow(171, 411, 32, 26, -13, GOLD, (207, 163, 81), GOLD_D, gold_gem=False, ow=3.2, tails=True)
    bow(341, 411, 32, 26, 13, GOLD, (207, 163, 81), GOLD_D, gold_gem=False, ow=3.2, tails=True)
    # small blue accents beside those bows
    overlay_poly([(161, 419), (155, 435), (166, 429), (171, 418)], (85, 184, 239), 245, NAVY, 2.6)
    overlay_poly([(351, 419), (357, 435), (346, 429), (341, 418)], (85, 184, 239), 245, NAVY, 2.6)
    # centre gold pendant
    E(248, 418, 264, 434, GOLD, GOLD_D, NAVY, 3.2)
    overlay_ellipse((251, 421, 257, 427), (255, 244, 200), 230)
    for sgn in (-1, 1):
        overlay_line([(256 + sgn * 11, 426), (256 + sgn * 22, 429), (256 + sgn * 28, 423)], GOLD, 2.6, 190)

    # ======================================================================
    # 4. BODICE, WHITE APRON, WHALE EMBLEM, COLLAR & BOW
    # ======================================================================
    torso = [(204, 326), (192, 342), (199, 359), (313, 359), (320, 342), (308, 326)]
    shape(torso, DRESS_L, DRESS_B, NAVY, 7.5, smooth_it=False)
    overlay_line([(199, 350), (256, 353), (313, 350)], (105, 138, 220), 3.0, 95, smooth_it=False)
    # apron straps (over the shoulders, tucked under the collar)
    stroke([(222, 327), (217, 315), (212, 307)], 12, WHITE_T, WHITE_B, NAVY, 5.0, smooth_it=False)
    stroke([(290, 327), (295, 315), (300, 307)], 12, WHITE_T, WHITE_B, NAVY, 5.0, smooth_it=False)
    # apron upper bib
    bib = [(222, 325), (217, 341), (224, 360), (288, 360), (295, 341), (290, 325)]
    shape(bib, WHITE_T, (225, 235, 250), NAVY, 6.2, steps=7)
    # lace edging beside the bib
    for yy in range(333, 356, 8):
        E(204, yy, 214, yy + 10, WHITE_T, LAV, NAVY, 3.2)
        E(298, yy, 308, yy + 10, WHITE_T, LAV, NAVY, 3.2)
    # apron lower frill + main panel + waistband
    outer_apron = [(214, 360), (188, 384), (179, 406), (185, 427), (204, 442), (229, 449), (256, 452), (283, 449), (308, 442), (327, 427), (333, 406), (324, 384), (298, 360)]
    shape(outer_apron, WHITE_T, (207, 219, 245), NAVY, 7.2, steps=9)
    inner_apron = [(218, 362), (198, 386), (191, 405), (197, 422), (214, 434), (235, 440), (256, 443), (277, 440), (298, 434), (315, 422), (321, 405), (314, 386), (294, 362)]
    shape(inner_apron, (254, 255, 255), (228, 236, 252), NAVY, 5.6, steps=9)
    # small ruffle fold lines on the apron border
    for ang in range(20, 161, 20):
        xx = 256 + 74 * math.cos(math.radians(ang))
        yy = 409 + 40 * math.sin(math.radians(ang))
        overlay_line([(xx, yy), (256 + (xx - 256) * 0.93, 409 + (yy - 409) * 0.90)], LAV, 2.2, 160, smooth_it=False)
    # apron waistband
    RR(205, 354, 307, 368, 7, WHITE_T, (216, 226, 248), NAVY, 6.0)
    for bx in range(220, 298, 12):
        overlay_ellipse((bx - 2.2, 359.6, bx + 2.2, 364.0), (166, 184, 226), 210)
    # little blue whale emblem printed on the apron
    E(230, 393, 278, 419, (112, 185, 250), (36, 111, 215), (27, 51, 116), 3.6)
    E(235, 407, 267, 421, (240, 249, 255), (204, 226, 251), None, 0)
    overlay_poly([(274, 405), (287, 394), (289, 404), (282, 411), (294, 413), (286, 421), (274, 415)], (74, 151, 238), 255, (27, 51, 116), 3.0, True)
    E(263, 398, 268, 403.5, (16, 31, 78), (16, 31, 78), None, 0)
    overlay_ellipse((264.2, 399, 266.0, 400.8), (255, 255, 255), 240)
    overlay_line([(260, 410), (267, 413), (272, 411)], (28, 57, 125), 2.0, 210, steps=5)
    # water spout droplets above the emblem whale
    for (wx, wy, wr) in [(246, 388, 4.0), (238, 392, 2.6), (255, 392, 2.6)]:
        E(wx - wr, wy - wr, wx + wr, wy + wr, (143, 227, 255), (57, 163, 238), (27, 51, 116), 1.8)
    overlay_line([(249, 396), (247, 391)], (27, 51, 116), 2.0, 210, smooth_it=False)
    # ======================================================================
    # 5. HEAD, FACE, HAIR CAP, BANGS, FRONT LOCKS, FIN EARS & HEADDRESS
    # ======================================================================
    # hair cap / crown behind the face
    E(118, 102, 394, 322, (94, 126, 223), (57, 83, 177), NAVY, 8.5)
    # face
    E(164, 180, 348, 340, (255, 241, 236), (255, 220, 218), NAVY, 8.6)
    # soft cheek blush
    overlay_ellipse((168, 294, 204, 311), (255, 138, 161), 115)
    overlay_ellipse((308, 294, 344, 311), (255, 138, 161), 115)
    # tiny nose and mouth
    overlay_ellipse((252.5, 300, 259.5, 305.5), (201, 131, 143), 160)
    if failing:
        # wobbly open mouth
        E(239, 311, 273, 333, (86, 34, 64), (55, 23, 54), NAVY, 4.8)
        E(248, 323, 266, 333, (255, 125, 148), (255, 125, 148), None, 0)
    elif mouth_open:
        hgt = 20 if flying else 15
        E(256 - 11, 312, 256 + 11, 312 + hgt, (83, 32, 62), (56, 23, 52), NAVY, 4.5)
        E(256 - 7, 312 + hgt - 8, 256 + 7, 312 + hgt - 1, (255, 128, 148), (255, 128, 148), None, 0)
    elif smile:
        d = ImageDraw.Draw(img)
        d.arc((243 * S, 306 * S, 269 * S, 325 * S), 22, 158, fill=NAVY, width=int(4.2 * S))
    else:
        # small neutral mouth (like the reference sheet)
        overlay_line([(249, 317), (256, 319), (263, 317)], (59, 38, 65), 3.3, 245, steps=6)
    # eyes
    eye_centres = [(208, 270), (304, 270)]
    for idx, (ex, ey) in enumerate(eye_centres):
        outer_x = -1 if idx == 0 else 1   # outer corner direction
        if x_eyes:
            stroke([(ex - 19, ey - 20), (ex + 19, ey + 20)], 5.0, LASH, LASH, None, 0, smooth_it=False, cap=True)
            stroke([(ex + 19, ey - 20), (ex - 19, ey + 20)], 5.0, LASH, LASH, None, 0, smooth_it=False, cap=True)
            continue
        if closed_eyes:
            stroke(arc(ex, ey - 2, 25, 13, 16, 164), 5.6, LASH, LASH, None, 0, smooth_it=True, steps=8)
            # lash flicks
            overlay_line([(ex + outer_x * 22, ey + 5), (ex + outer_x * 31, ey - 1), (ex + outer_x * 35, ey - 8)], LASH, 4.0, 255, steps=5)
            continue
        # dark eye contour / lashes
        E(ex - 30, ey - 35, ex + 30, ey + 36, LASH, LASH, None, 0)
        # warm white sclera
        E(ex - 25.5, ey - 29, ex + 25.5, ey + 32, (255, 255, 255), (222, 235, 253), None, 0)
        # iris: navy above, bright sea-cyan below
        E(ex - 22, ey - 25, ex + 22, ey + 32, (22, 46, 132), (70, 189, 255), (19, 37, 96), 2.8)
        E(ex - 20, ey + 3, ex + 20, ey + 29, (70, 173, 249), (112, 233, 255), None, 0, 215)
        # pupil
        E(ex - 10.5, ey - 19, ex + 10.5, ey + 5, (7, 14, 46), (12, 24, 66), None, 0)
        # crescent glow at the bottom of the iris
        overlay_ellipse((ex - 13, ey + 13, ex + 13, ey + 25), (177, 247, 255), 170)
        # glossy catchlights
        E(ex - 16, ey - 18, ex - 4.5, ey - 5.5, (255, 255, 255), (255, 255, 255), None, 0)
        E(ex + 7, ey + 6, ex + 14, ey + 13, (255, 255, 255), (238, 253, 255), None, 0)
        E(ex + 11, ey - 15, ex + 15.5, ey - 10, (255, 255, 255), (255, 255, 255), None, 0)
        if flying:
            overlay_ellipse((ex + 13, ey + 16, ex + 18, ey + 21), (255, 255, 255), 220)
            overlay_ellipse((ex - 22, ey + 18, ex - 17, ey + 23), (255, 255, 255), 190)
        # thick upper lash line with an outer wing
        lash = arc(ex, ey - 7, 29, 25, 203, 337, 22)
        stroke(lash, 4.2, LASH, LASH, None, 0, smooth_it=True, steps=4)
        overlay_line([(ex + outer_x * 27, ey - 15), (ex + outer_x * 37, ey - 10), (ex + outer_x * 41, ey - 18)], LASH, 4.8, 255, steps=5)
        overlay_line([(ex + outer_x * 35, ey - 13), (ex + outer_x * 42, ey - 8)], LASH, 3.4, 255, smooth_it=False)
        # light lower lash accent
        overlay_line(arc(ex, ey + 1, 23, 29, 52, 128, 12), (92, 49, 74), 2.0, 125, steps=2)

    if failing:
        # sweat drop / flying tear
        shape([(331, 214), (339, 229), (332, 240), (322, 232)], (190, 240, 255), (64, 180, 243), NAVY, 4.2, steps=6)
        overlay_ellipse((326, 225, 331, 231), (255, 255, 255), 200)
    # eyebrows very subtle (mostly hidden under bangs)
    overlay_line([(187, 228), (201, 224), (215, 226)], (61, 72, 120), 3.2, 120, steps=5)
    overlay_line([(297, 226), (311, 224), (325, 228)], (61, 72, 120), 3.2, 120, steps=5)

    # front hair locks along the cheeks and shoulders (drawn before arms/hands)
    lf1 = wind([(151, 202), (131, 252), (116, 310), (106, 363), (93, 410), (74, 443), (52, 463), (65, 477)], 0.55)
    lf2 = wind([(175, 244), (157, 287), (147, 330), (140, 368), (128, 400), (113, 432), (119, 447)], 0.35)
    rf1 = wind([(361, 202), (381, 252), (396, 310), (406, 363), (419, 410), (438, 443), (460, 463), (447, 477)], 0.50)
    rf2 = wind([(337, 244), (355, 287), (365, 330), (372, 368), (384, 400), (399, 432), (393, 447)], 0.35)
    stroke(lf1, 29, (87, 117, 212), (57, 83, 178), NAVY, 7.0, steps=10)
    stroke(lf2, 19, (98, 132, 228), (66, 95, 191), NAVY, 6.2, steps=10)
    stroke(rf1, 29, (87, 117, 212), (57, 83, 178), NAVY, 7.0, steps=10)
    stroke(rf2, 19, (98, 132, 228), (66, 95, 191), NAVY, 6.2, steps=10)
    overlay_line(wind([(143, 226), (124, 274), (110, 326), (101, 370)], 1.0)[:4] if False else [(139, 224), (122, 268), (109, 318), (101, 361)], HAIR_HI, 4.2, 140)
    overlay_line([(373, 224), (390, 268), (403, 318), (411, 361)], HAIR_HI, 4.2, 140)
    overlay_line([(168, 270), (153, 312), (148, 347), (140, 378)], HAIR_SHINE, 3.0, 120)
    overlay_line([(344, 270), (359, 312), (364, 347), (372, 378)], HAIR_SHINE, 3.0, 120)

    # layered bangs
    left_bang = [(151, 186), (159, 154), (185, 130), (222, 121), (242, 122), (247, 151), (232, 180), (224, 204), (209, 225), (196, 213), (180, 216), (159, 205)]
    mid_bang = [(232, 121), (271, 120), (286, 145), (285, 169), (272, 192), (263, 212), (256, 238), (246, 214), (229, 196), (222, 169), (223, 145)]
    right_bang = [(273, 121), (318, 125), (351, 151), (362, 185), (356, 204), (338, 217), (321, 215), (308, 231), (298, 208), (282, 185), (275, 160)]
    shape(left_bang, (92, 125, 223), (60, 86, 181), NAVY, 7.2, steps=8)
    shape(mid_bang, (99, 131, 228), (66, 94, 190), NAVY, 7.2, steps=8)
    shape(right_bang, (91, 124, 222), (60, 86, 181), NAVY, 7.2, steps=7)
    # a little overlapping strand in the centre
    shape([(244, 127), (258, 133), (266, 159), (261, 185), (251, 207), (241, 193), (236, 169), (237, 145)], (115, 149, 239), (74, 104, 203), NAVY, 5.6, steps=7)
    # glossy highlights on the crown and bangs
    overlay_line([(179, 161), (201, 143), (223, 138)], HAIR_HI, 7.0, 150, steps=8)
    overlay_line([(286, 136), (310, 144), (328, 160)], HAIR_HI, 7.0, 150, steps=8)
    overlay_line([(253, 137), (259, 154), (258, 171)], (190, 219, 255), 5.0, 170, steps=7)
    overlay_line([(234, 144), (230, 160), (231, 175)], (173, 204, 255), 3.8, 150, steps=6)
    overlay_ellipse((196, 147, 207, 167), (191, 219, 255), 130)
    overlay_ellipse((294, 147, 304, 165), (191, 219, 255), 130)
    overlay_ellipse((247, 141, 257, 156), (188, 217, 255), 125)
    # rounded shadow at the bangs' tips
    overlay_line([(176, 200), (191, 208), (207, 212)], (37, 57, 129), 3.0, 100, steps=6)
    overlay_line([(336, 200), (321, 208), (307, 212)], (37, 57, 129), 3.0, 100, steps=6)

    # whale-fin ears
    lfin = [(144, 210), (121, 207), (91, 217), (66, 235), (82, 246), (104, 252), (134, 249), (150, 232)]
    rfin = mirror(lfin)
    shape(lfin, (101, 136, 231), (55, 82, 177), NAVY, 7.4, steps=8)
    shape(rfin, (101, 136, 231), (55, 82, 177), NAVY, 7.4, steps=8)
    lwhite = [(68, 236), (85, 228), (108, 232), (132, 238), (143, 246), (122, 253), (100, 255), (80, 248)]
    rwhite = mirror(lwhite)
    shape(lwhite, (252, 253, 255), (209, 223, 248), NAVY, 5.2, steps=7)
    shape(rwhite, (252, 253, 255), (209, 223, 248), NAVY, 5.2, steps=7)
    overlay_line([(88, 236), (103, 240), (118, 242)], LAV, 2.2, 170, steps=5)
    overlay_line([(424, 236), (409, 240), (394, 242)], LAV, 2.2, 170, steps=5)
    overlay_line([(102, 222), (118, 216), (132, 216)], HAIR_HI, 4.0, 150, steps=5)
    overlay_line([(410, 222), (394, 216), (380, 216)], HAIR_HI, 4.0, 150, steps=5)

    # ahoge (curled hair antenna) behind the headdress
    stroke([(253, 107), (250, 83), (238, 62), (219, 45), (201, 45), (188, 55), (183, 69), (191, 77)], 10.5, (101, 132, 228), (63, 91, 186), NAVY, 6.4, steps=10)
    overlay_line([(244, 76), (230, 56), (211, 46)], HAIR_HI, 3.4, 160, steps=8)

    # ruffled maid headdress: outer scallops then continuous white band
    hcx, hcy, hrx, hry = 256, 205, 150, 122
    n_sc = 17
    for k in range(n_sc):
        ang = 188 + k * (164.0 / (n_sc - 1))
        px = hcx + (hrx + 10.5) * math.cos(math.radians(ang))
        py = hcy + (hry + 10.5) * math.sin(math.radians(ang))
        E(px - 16.5, py - 16.5, px + 16.5, py + 16.5, (252, 253, 255), (211, 222, 247), NAVY, 5.2)
        overlay_ellipse((px - 7, py + 1, px + 3, py + 8), LAV, 120)
    band_pts = []
    for ang in range(186, 357, 3):
        band_pts.append((hcx + hrx * math.cos(math.radians(ang)), hcy + hry * math.sin(math.radians(ang))))
    stroke(band_pts, 23, (253, 253, 255), (222, 230, 249), NAVY, 6.8, smooth_it=False, steps=1)
    # inner frill line and tiny pearls
    for ang in range(196, 349, 8):
        px = hcx + (hrx - 2) * math.cos(math.radians(ang))
        py = hcy + (hry - 2) * math.sin(math.radians(ang))
        overlay_ellipse((px - 2.0, py - 2.0, px + 2.0, py + 2.0), (178, 194, 237), 230)
    overlay_line(arc(hcx, hcy, hrx + 4, hry + 4, 190, 352, 40), (164, 184, 232), 2.4, 170, smooth_it=False)

    # small light-blue ribbon on the left fin + larger bow on her left side
    bow(125, 220, 23, 18, -10, BOW_L, BOW_M, BOW_D, gold_gem=True, ow=2.8, tails=False)
    bow(357, 211, 47, 37, -12, BOW_L, BOW_M, BOW_D, gold_gem=True, ow=4.2, tails=True)

    # white peter-pan collar and navy jewel bow sit just below the chin,
    # in front of the hair cap so they stay readable under the face
    E(219, 332, 258, 355, WHITE_T, (220, 230, 250), NAVY, 6.0)
    E(254, 332, 293, 355, WHITE_T, (220, 230, 250), NAVY, 6.0)
    overlay_line([(237, 342), (249, 351), (256, 352)], LAV, 2.6, 180, steps=5)
    overlay_line([(275, 342), (263, 351), (256, 352)], LAV, 2.6, 180, steps=5)
    bow(256, 350, 76, 36, 0, (72, 106, 199), (37, 63, 144), (17, 31, 78), gold_gem=True, ow=4.0, tails=True)

    # ======================================================================
    # 6. ARMS, PUFF SLEEVES, LACE CUFFS, HANDS (drawn over hair & torso)
    # ======================================================================
    hand_y = 392 - (3 if flying else 0)
    elbow_y = 361 - (3 if flying else 0)
    lw = (132, elbow_y + 19); rw = (380, elbow_y + 19)
    lh = (128, hand_y); rh = (384, hand_y)
    if swinging < 0:
        lw = (119, elbow_y + 14); lh = (116, hand_y - 2)
    elif swinging > 0:
        rw = (393, elbow_y + 14); rh = (396, hand_y - 2)
    if failing:
        lw = (120, elbow_y + 8); lh = (112, hand_y - 8); rw = (392, elbow_y + 8); rh = (400, hand_y - 8)
    # sleeves (puffed shoulders + tapered navy tubes)
    for sx, exx, wy in [(192, 158, lw), (320, 354, rw)]:
        stroke([(sx, 343 - (3 if flying else 0)), (exx, elbow_y + 2), wy], 29, DRESS_L, DRESS_B, NAVY, 7.2, steps=9)
        E(sx - 26, 320 - (3 if flying else 0), sx + 26, 363 - (3 if flying else 0), (57, 81, 157), (26, 42, 92), NAVY, 7.6)
        overlay_line([(sx - 14, 333 - (3 if flying else 0)), (sx, 328 - (3 if flying else 0)), (sx + 13, 334 - (3 if flying else 0))], (137, 167, 238), 4.0, 130, steps=6)
    # white lace cuffs and hands
    for hx, hy, wy, sign in [(lh[0], lh[1], lw, -1), (rh[0], rh[1], rw, 1)]:
        # cuff ruffle around the wrist
        for off in (-10, 0, 10):
            E(wy[0] - 12 + off - 1, wy[1] - 8, wy[0] + 12 + off - 1, wy[1] + 10, WHITE_T, WHITE_B, NAVY, 4.4)
        RR(wy[0] - 17, wy[1] - 12, wy[0] + 17, wy[1] + 8, 7, WHITE_T, WHITE_B, NAVY, 5.4)
        # hand
        E(hx - 14, hy - 12, hx + 14, hy + 14, (255, 240, 235), (255, 216, 215), NAVY, 6.2)
        overlay_line([(hx - 5 + sign * 2, hy + 2), (hx - 1 + sign * 2, hy + 7), (hx + 4 + sign * 2, hy + 8)], (203, 145, 151), 2.4, 170, steps=5)
        overlay_ellipse((hx - 8, hy - 8, hx - 2, hy - 2), (255, 255, 255), 135)
        # gold wrist button
        E(wy[0] - 3.4, wy[1] - 8, wy[0] + 3.4, wy[1] - 1.2, GOLD, GOLD_D, NAVY, 2.2)

    # assemble, downscale and apply pose offset
    out = downsample(img, C)
    dx = -7 if swinging < 0 else (7 if swinging > 0 else 0)
    dy = -4 if (is_run and run_i in (1, 3)) else (-2 if blink else (2 if flying else 0))
    if dx or dy:
        canvas = Image.new("RGBA", (C, C), (0, 0, 0, 0))
        src = (max(0, -dx), max(0, -dy), min(C, C - dx), min(C, C - dy))
        dst = (max(0, dx), max(0, dy))
        canvas.alpha_composite(out.crop(src), dst)
        out = canvas
    return out


def make_fish_sprites():
    # The final sprites are cut out from the user-provided whale girl
    # three-view sheet (with animated pose derivatives).  The procedural
    # draw_whale_girl() above is kept only as an unused art-direction fallback.
    import prepare_whale_sprites
    prepare_whale_sprites.build_all()


# ---------------------------------------------------------------------------
# Blades, notes, tiles, glows
# ---------------------------------------------------------------------------


def make_blade(name, color, core=(240, 252, 255)):
    W, H, S = 128, 640, 2
    w, h = W * S, H * S
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    arr = np.zeros((h, w, 4), dtype=np.float32)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    cx = w / 2
    # blade occupies y from 26*S to 562*S, tapered rounded tip
    top = 30 * S
    bottom = 566 * S
    t = np.clip((yy - top) / (bottom - top), 0, 1)
    half = (11.0 + 3.5 * t) * S
    half = np.where(yy < top + 34 * S, half * np.sqrt(np.clip((yy - top) / (34 * S), 0, 1)), half)
    dist = np.abs(xx - cx)
    core_a = np.clip(1.0 - dist / np.maximum(half, 1), 0, 1) ** 0.7
    glow = np.exp(-(dist / (27 * S)) ** 1.35) * 0.95 + np.exp(-(dist / (48 * S)) ** 2) * 0.42
    inside = ((yy >= top) & (yy <= bottom)).astype(np.float32)
    aa = np.clip((bottom - yy) / (3 * S), 0, 1) * np.clip((yy - top) / (2 * S), 0, 1)
    alpha = np.clip((glow * 0.62 + core_a * 0.85) * inside * aa, 0, 1)
    col = np.zeros((h, w, 3), dtype=np.float32)
    cc = np.array(color, dtype=np.float32)
    co = np.array(core, dtype=np.float32)
    mix = np.clip(core_a ** 1.6, 0, 1) * 0.95
    col[:] = cc[None, None, :] * (0.95 + 0.25 * inside[..., None]) + (co - cc) * mix[..., None]
    # fade brightness in the far glow
    col *= (0.6 + 0.4 * np.clip(core_a + 0.25 * inside, 0, 1))[..., None]
    arr[..., :3] = np.clip(col, 0, 255)
    arr[..., 3] = alpha * 255
    layer = Image.fromarray(np.uint8(arr))
    img.alpha_composite(layer)
    d = ImageDraw.Draw(img)
    # hilt (metal, grip and glowing emitter)
    hx0, hy0, hx1, hy1 = 40 * S, 560 * S, 88 * S, 628 * S
    d.rounded_rectangle((hx0 - 4 * S, hy0, hx1 + 4 * S, hy1 + 2 * S), radius=12 * S, fill=NAVY)
    d.rounded_rectangle((hx0, hy0 + 4 * S, hx1, hy1 - 3 * S), radius=10 * S, fill=(190, 206, 241), outline=(50, 67, 118), width=3 * S)
    for gy in range(int(hy0 + 20 * S), int(hy1 - 12 * S), int(9 * S)):
        d.line((hx0 + 6 * S, gy, hx1 - 6 * S, gy), fill=(66, 82, 133), width=3 * S)
    d.rounded_rectangle((hx0 - 8 * S, hy0 - 10 * S, hx1 + 9 * S, hy0 + 12 * S), radius=9 * S, fill=color, outline=NAVY, width=4 * S)
    d.rounded_rectangle((hx0 - 4 * S, hy1 - 23 * S, hx1 + 5 * S, hy1 - 9 * S), radius=4 * S, fill=color, outline=NAVY, width=3 * S)
    # soft bloom around the hilt emitter
    glow_layer = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    ImageDraw.Draw(glow_layer).ellipse((28 * S, 542 * S, 100 * S, 598 * S), fill=rgba(color, 100))
    add_soft_glow(img, glow_layer, 12 * S, 0.8)
    save(downsample(img, (W, H)), name)


def make_glows_and_sprites():
    print("Drawing glow, notes and tile textures...")
    S = 2
    n = 256 * S
    yy, xx = np.mgrid[0:n, 0:n].astype(np.float32)
    u = (xx - n / 2) / (n / 2)
    v = (yy - n / 2) / (n / 2)
    r = np.sqrt(u * u + v * v)
    a = np.clip(1 - r, 0, 1) ** 2.2
    arr = np.zeros((n, n, 4), dtype=np.uint8)
    arr[..., :3] = 255
    arr[..., 3] = np.uint8(a * 255)
    save(downsample(Image.fromarray(arr), 256), "glow_soft.png")

    # sparkle / four-point star
    n = 128 * S
    img = Image.new("RGBA", (n, n), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    cx = cy = n / 2
    pts = []
    for k in range(8):
        ang = k * math.pi / 4 - math.pi / 2
        rad = (58 if k % 2 == 0 else 10) * S
        pts.append((cx + math.cos(ang) * rad, cy + math.sin(ang) * rad))
    for dr, col, blur in [(0, (255, 255, 255, 255), 0), (0, rgba(CYAN, 130), 12 * S)]:
        layer = Image.new("RGBA", (n, n), (0, 0, 0, 0))
        ImageDraw.Draw(layer).polygon(pts, fill=col)
        if blur:
            img.alpha_composite(layer.filter(ImageFilter.GaussianBlur(blur)))
        else:
            img.alpha_composite(layer)
    save(downsample(img, 128), "spark.png")

    # ring
    n = 256 * S
    img = Image.new("RGBA", (n, n), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    d.ellipse((30 * S, 30 * S, 226 * S, 226 * S), outline=(255, 255, 255, 255), width=9 * S)
    d.ellipse((16 * S, 16 * S, 240 * S, 240 * S), outline=(255, 255, 255, 95), width=18 * S)
    img = img.filter(ImageFilter.GaussianBlur(2.2 * S))
    save(downsample(img, 256), "ring.png")

    # radial icons: circular badge used by buttons
    save(make_circle("ui_circle.png", 96, fill=True), "ui_circle.png")
    save(make_circle("ui_circle_outline.png", 96, fill=False), "ui_circle_outline.png")

    # Note crystal sprites
    for cname, color, lightc in [("blue", (62, 145, 255), (155, 236, 255)), ("red", (255, 72, 112), (255, 190, 196))]:
        n = 192 * S
        img = Image.new("RGBA", (n, n), (0, 0, 0, 0))
        glow = Image.new("RGBA", (n, n), (0, 0, 0, 0))
        ImageDraw.Draw(glow).ellipse((24 * S, 24 * S, 168 * S, 168 * S), fill=rgba(color, 135))
        add_soft_glow(img, glow, 14 * S, 0.9)
        d = ImageDraw.Draw(img)
        # outer dark hexagonal frame
        def hexpts(scale=1.0, rot=0):
            pts = []
            for k in range(6):
                ang = k * math.pi / 3 + rot
                rx, ry = 74 * scale * S, 86 * scale * S
                pts.append((n / 2 + math.cos(ang) * rx, n / 2 + math.sin(ang) * ry))
            return pts
        d.polygon(hexpts(1.02), fill=NAVY)
        d.polygon(hexpts(0.92), fill=lerp(color, (12, 22, 72), 0.52), outline=color)
        d.line(hexpts(0.92) + [hexpts(0.92)[0]], fill=lerp(color, (255, 255, 255), 0.32), width=5 * S, joint="curve")
        # facets
        d.polygon([(n / 2, 22 * S), (n / 2 + 53 * S, n / 2 - 26 * S), (n / 2, n / 2 + 10 * S)], fill=lerp(color, (255, 255, 255), 0.52))
        d.polygon([(n / 2, 22 * S), (n / 2 - 53 * S, n / 2 - 26 * S), (n / 2, n / 2 + 10 * S)], fill=lerp(color, lightc, 0.35))
        d.polygon([(n / 2, 170 * S), (n / 2 + 53 * S, n / 2 + 26 * S), (n / 2, n / 2 + 10 * S)], fill=lerp(color, NAVY[0:3], 0.42))
        d.polygon([(n / 2, 170 * S), (n / 2 - 53 * S, n / 2 + 26 * S), (n / 2, n / 2 + 10 * S)], fill=lerp(color, NAVY[0:3], 0.2))
        # white diamond core
        core = [(n / 2, 62 * S), (n / 2 + 25 * S, n / 2), (n / 2, 130 * S), (n / 2 - 25 * S, n / 2)]
        d.polygon(core, fill=lerp(lightc, (255, 255, 255), 0.68), outline=(255, 255, 255, 220))
        d.line(core + [core[0]], fill=(255, 255, 255, 240), width=3 * S, joint="curve")
        # tiny sparkle
        cx, cy = n / 2 - 37 * S, 52 * S
        d.line((cx - 10 * S, cy, cx + 10 * S, cy), fill=(255, 255, 255, 235), width=4 * S)
        d.line((cx, cy - 10 * S, cx, cy + 10 * S), fill=(255, 255, 255, 235), width=4 * S)
        save(downsample(img, 192), f"note_{cname}.png")

    # mouse button hints
    for cname, color, side in [("blue", CYAN, "left"), ("red", RED, "right")]:
        W, H = 96, 128
        S2 = 3
        img = Image.new("RGBA", (W * S2, H * S2), (0, 0, 0, 0))
        d = ImageDraw.Draw(img)
        # outer mouse shape
        d.rounded_rectangle((14 * S2, 6 * S2, 82 * S2, 122 * S2), radius=33 * S2, fill=(16, 26, 68, 255), outline=(199, 215, 255, 255), width=4 * S2)
        if side == "left":
            d.pieslice((18 * S2, 10 * S2, 78 * S2, 122 * S2), 180, 270, fill=color)
            d.rounded_rectangle((18 * S2, 10 * S2, 48 * S2, 54 * S2), radius=14 * S2, fill=color)
            d.rectangle((18 * S2, 54 * S2, 48 * S2, 62 * S2), fill=color)
        else:
            d.pieslice((18 * S2, 10 * S2, 78 * S2, 122 * S2), 270, 360, fill=color)
            d.rounded_rectangle((48 * S2, 10 * S2, 78 * S2, 54 * S2), radius=14 * S2, fill=color)
            d.rectangle((48 * S2, 54 * S2, 78 * S2, 62 * S2), fill=color)
        d.rounded_rectangle((14 * S2, 6 * S2, 82 * S2, 122 * S2), radius=33 * S2, outline=(199, 215, 255, 255), width=4 * S2)
        d.line((48 * S2, 54 * S2, 48 * S2, 74 * S2), fill=(128, 148, 202, 255), width=4 * S2)
        # scroll wheel
        d.rounded_rectangle((42 * S2, 22 * S2, 54 * S2, 46 * S2), radius=6 * S2, fill=(222, 234, 255, 255))
        save(downsample(img, (W, H)), f"mouse_{cname}.png")

    # jump pad top
    S3 = 2
    n = 256 * S3
    img = Image.new("RGBA", (n, n), (0, 0, 0, 0))
    glow = Image.new("RGBA", (n, n), (0, 0, 0, 0))
    ImageDraw.Draw(glow).rounded_rectangle((28 * S3, 28 * S3, 228 * S3, 228 * S3), radius=20 * S3, fill=rgba(GOLD, 90))
    add_soft_glow(img, glow, 11 * S3, 0.8)
    d = ImageDraw.Draw(img)
    d.rounded_rectangle((22 * S3, 22 * S3, 234 * S3, 234 * S3), radius=22 * S3, fill=(21, 37, 84, 230), outline=(255, 213, 92, 255), width=7 * S3)
    d.rounded_rectangle((37 * S3, 37 * S3, 219 * S3, 219 * S3), radius=14 * S3, outline=(255, 213, 92, 95), width=3 * S3)
    for k, off in enumerate([-26, 20, 66]):
        a = 255 if k == 0 else 255 - k * 50
        pts = [(128 * S3, (64 + off) * S3), (186 * S3, (114 + off) * S3), (160 * S3, (114 + off) * S3),
               (128 * S3, (87 + off) * S3), (96 * S3, (114 + off) * S3), (70 * S3, (114 + off) * S3)]
        d.polygon(pts, fill=(255, 222, 112, a))
    save(downsample(img, 256), "jump_pad.png")


def make_circle(name, size, fill=True):
    S = 2
    n = size * S
    img = Image.new("RGBA", (n, n), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    if fill:
        d.ellipse((4 * S, 4 * S, n - 4 * S, n - 4 * S), fill=(255, 255, 255, 255))
    else:
        d.ellipse((8 * S, 8 * S, n - 8 * S, n - 8 * S), outline=(255, 255, 255, 255), width=8 * S)
    return downsample(img, size)


def make_ui_parts():
    print("Drawing UI atlas textures...")
    S = 3
    n = 72
    img = Image.new("RGBA", (n * S, n * S), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    d.rounded_rectangle((2 * S, 2 * S, (n - 2) * S, (n - 2) * S), radius=20 * S, fill=(255, 255, 255, 255))
    save(downsample(img, n), "ui_rounded.png")

    img = Image.new("RGBA", (n * S, n * S), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    d.rounded_rectangle((5 * S, 5 * S, (n - 5) * S, (n - 5) * S), radius=19 * S, outline=(255, 255, 255, 255), width=5 * S)
    save(downsample(img, n), "ui_outline.png")

    # horizontal fade strip (for HUD backing and button glows)
    w, h = 256, 32
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    alpha = np.exp(-((yy - h / 2) / (h * 0.28)) ** 2) * np.exp(-((xx - w / 2) / (w * 0.49)) ** 4)
    arr = np.zeros((h, w, 4), dtype=np.uint8)
    arr[..., :3] = 255
    arr[..., 3] = np.uint8(alpha * 255)
    save(Image.fromarray(arr), "ui_glow_strip.png")

    # vertical gradient panel fill (transparent to tinted)
    w, h = 16, 256
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    arr = np.zeros((h, w, 4), dtype=np.uint8)
    arr[..., :3] = 255
    arr[..., 3] = np.uint8((0.55 + 0.45 * yy / h) * 255)
    save(Image.fromarray(arr), "ui_vertical_fade.png")


def make_tile_top():
    print("Drawing tile tops...")
    S = 2
    n = 256 * S
    img = Image.new("RGBA", (n, n), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    # base panel
    d.rounded_rectangle((8 * S, 8 * S, 248 * S, 248 * S), radius=20 * S, fill=(23, 42, 99, 242), outline=(127, 185, 255, 200), width=5 * S)
    d.rounded_rectangle((19 * S, 19 * S, 237 * S, 237 * S), radius=14 * S, outline=(72, 121, 220, 90), width=3 * S)
    # inner diagonal sheen
    sheen = Image.new("RGBA", (n, n), (0, 0, 0, 0))
    sd = ImageDraw.Draw(sheen)
    sd.polygon([(28 * S, 184 * S), (184 * S, 28 * S), (225 * S, 28 * S), (28 * S, 225 * S)], fill=(255, 255, 255, 26))
    mask = Image.new("L", (n, n), 0)
    ImageDraw.Draw(mask).rounded_rectangle((10 * S, 10 * S, 246 * S, 246 * S), radius=18 * S, fill=255)
    img.alpha_composite(Image.composite(sheen, Image.new("RGBA", (n, n), (0, 0, 0, 0)), mask))
    # small corner brackets
    for (x, y, sx, sy) in [(32, 32, 1, 1), (224, 32, -1, 1), (32, 224, 1, -1), (224, 224, -1, -1)]:
        d.line([(x * S, (y + sy * 20) * S), (x * S, y * S), ((x + sx * 20) * S, y * S)], fill=(212, 241, 255, 190), width=5 * S, joint="curve")
    # center diamond motif
    d.polygon([(128 * S, 103 * S), (153 * S, 128 * S), (128 * S, 153 * S), (103 * S, 128 * S)], outline=(165, 212, 255, 90))
    d.line([(128 * S, 117 * S), (128 * S, 139 * S)], fill=(205, 238, 255, 100), width=4 * S)
    d.line([(117 * S, 128 * S), (139 * S, 128 * S)], fill=(205, 238, 255, 100), width=4 * S)
    save(downsample(img, 256), "tile_top.png")


def make_sky():
    print("Drawing 2:1 starfield sky panorama...")
    W, H = 2048, 1024
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    v = yy / H
    # vertical palette: deep space at top, indigo horizon at 55%, abyss below
    top = np.array([4, 7, 25], dtype=np.float32)
    mid = np.array([23, 21, 83], dtype=np.float32)
    hor = np.array([57, 35, 121], dtype=np.float32)
    bot = np.array([6, 9, 30], dtype=np.float32)
    col = np.zeros((H, W, 3), dtype=np.float32)
    t1 = np.clip(v / 0.45, 0, 1)[..., None]
    t2 = np.clip((v - 0.45) / 0.12, 0, 1)[..., None]
    t3 = np.clip((v - 0.57) / 0.43, 0, 1)[..., None]
    col[:] = top
    col = col * (1 - t1) + mid * t1
    col = col * (1 - t2) + hor * t2
    col = col * (1 - t3) + bot * t3
    # seamless-ish nebulae created with periodic x distance
    rng = random.Random(20261220)
    for (cx, cy, rx, ry, color, strength) in [
        (0.20, 0.43, 0.16, 0.11, (55, 70, 230), 0.55),
        (0.35, 0.47, 0.13, 0.07, (127, 70, 237), 0.45),
        (0.62, 0.38, 0.18, 0.12, (28, 150, 230), 0.40),
        (0.82, 0.46, 0.16, 0.09, (205, 59, 146), 0.34),
        (0.50, 0.52, 0.25, 0.05, (76, 125, 255), 0.30),
        (0.05, 0.50, 0.15, 0.06, (182, 72, 230), 0.28),
    ]:
        dx = np.abs(xx / W - cx)
        dx = np.minimum(dx, 1 - dx)
        e = ((dx / rx) ** 2 + ((yy / H - cy) / ry) ** 2)
        cloud = np.exp(-e * 1.6) * strength
        # noise modulated wisps
        noise = 0.72 + 0.28 * np.sin(xx * 0.011 + yy * 0.021) * np.sin(yy * 0.017 + xx * 0.004)
        col += cloud[..., None] * noise[..., None] * np.array(color, dtype=np.float32)
    # horizon haze band
    hz = np.exp(-((v - 0.56) / 0.035) ** 2)
    col += hz[..., None] * np.array([45, 68, 190], dtype=np.float32) * 0.5
    img = Image.fromarray(np.uint8(np.clip(col, 0, 255))).convert("RGBA")
    # stars — weighted toward the upper 60%
    stars = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    sd = ImageDraw.Draw(stars)
    palette = [(255, 255, 255), (169, 222, 255), (255, 216, 193), (180, 177, 255), (157, 250, 255)]
    for _ in range(1150):
        x = rng.randrange(0, W)
        y = int((rng.random() ** 1.2) * H * 0.76)
        r = rng.choice([0.8, 0.8, 1.0, 1.2, 1.6, 2.2, 3.0])
        a = int(90 + 165 * rng.random())
        c = rng.choice(palette)
        sd.ellipse((x - r, y - r, x + r, y + r), fill=rgba(c, min(255, a)))
        if r >= 2.2:
            sd.line((x - r * 3, y, x + r * 3, y), fill=rgba(c, 70), width=1)
            sd.line((x, y - r * 3, x, y + r * 3), fill=rgba(c, 70), width=1)
    img.alpha_composite(stars)
    glow = stars.filter(ImageFilter.GaussianBlur(3))
    img.alpha_composite(glow)

    # big moon / ringed planet on the right side of the horizon
    planet = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    px, py, pr = 1560, 360, 148
    pg = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    ImageDraw.Draw(pg).ellipse((px - pr * 1.25, py - pr * 1.25, px + pr * 1.25, py + pr * 1.25), fill=(91, 103, 255, 75))
    planet.alpha_composite(pg.filter(ImageFilter.GaussianBlur(34)))
    pd = ImageDraw.Draw(planet)
    pd.ellipse((px - pr, py - pr, px + pr, py + pr), fill=(157, 170, 255, 255))
    # shadow side
    shade = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    ImageDraw.Draw(shade).ellipse((px - pr + 62, py - pr - 16, px + pr + 64, py + pr + 12), fill=(29, 27, 88, 255))
    pmask = Image.new("L", (W, H), 0)
    ImageDraw.Draw(pmask).ellipse((px - pr, py - pr, px + pr, py + pr), fill=255)
    planet.alpha_composite(Image.composite(shade, Image.new("RGBA", (W, H), (0, 0, 0, 0)), pmask))
    # craters / bands
    for (dx, dy, rw, rh) in [(-55, -46, 36, 15), (-16, 28, 46, 16), (-94, 42, 22, 9), (22, -66, 26, 10)]:
        ImageDraw.Draw(planet).ellipse((px + dx - rw, py + dy - rh, px + dx + rw, py + dy + rh), fill=(124, 141, 239, 110))
    pd = ImageDraw.Draw(planet)
    pd.arc((px - pr, py - pr, px + pr, py + pr), 150, 305, fill=(227, 233, 255, 170), width=5)
    # planet ring
    ring_layer = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    rd = ImageDraw.Draw(ring_layer)
    rd.ellipse((px - pr * 1.75, py - pr * 0.28, px + pr * 1.75, py + pr * 0.30), outline=(164, 146, 255, 200), width=13)
    rd.ellipse((px - pr * 1.5, py - pr * 0.20, px + pr * 1.5, py + pr * 0.20), outline=(109, 224, 255, 130), width=5)
    planet.alpha_composite(ring_layer.filter(ImageFilter.GaussianBlur(1.2)))
    # redraw planet front half over the ring so it appears to pass behind the planet
    front = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    ImageDraw.Draw(front).pieslice((px - pr, py - pr, px + pr, py + pr), 0, 180, fill=(0, 0, 0, 0))
    img.alpha_composite(planet)
    # soft horizon clouds/silhouette city on far left and right (wrap-safe)
    city = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    cd = ImageDraw.Draw(city)
    base_y = int(H * 0.555)
    for band_x, band_w, count in [(0, 360, 14), (570, 280, 11), (1730, 318, 12)]:
        x = band_x
        for k in range(count):
            bw = rng.randint(18, 48)
            bh = rng.randint(25, 120)
            colr = (10, 13, 43, 235)
            cd.rectangle((x, base_y - bh, x + bw, base_y + 10), fill=colr)
            for wy in range(base_y - bh + 12, base_y - 10, 15):
                for wx in range(x + 7, x + bw - 5, 11):
                    if rng.random() < 0.34:
                        cd.rectangle((wx, wy, wx + 4, wy + 6), fill=rng.choice([(72, 216, 255, 170), (255, 150, 187, 150), (255, 214, 114, 160)]))
            x += bw + rng.randint(5, 15)
    img.alpha_composite(city.filter(ImageFilter.GaussianBlur(0.5)))
    # stars reflected below horizon for an abyss feeling
    refl = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    rd2 = ImageDraw.Draw(refl)
    for _ in range(180):
        x = rng.randrange(0, W)
        y = rng.randrange(int(H * 0.62), H)
        r = rng.choice([1, 1, 1.5, 2])
        rd2.ellipse((x - r, y - r, x + r, y + r), fill=rgba(rng.choice(palette), rng.randint(40, 130)))
    img.alpha_composite(refl.filter(ImageFilter.GaussianBlur(0.6)))
    save(img.convert("RGB").convert("RGBA"), "sky_panorama.png")


def make_logo_and_icon():
    print("Drawing logo and game icon...")
    W, H, S = 1480, 620, 2
    img = Image.new("RGBA", (W * S, H * S), (0, 0, 0, 0))
    # background glows and saber strokes
    glow = Image.new("RGBA", (W * S, H * S), (0, 0, 0, 0))
    gd = ImageDraw.Draw(glow)
    gd.ellipse((70 * S, 120 * S, 620 * S, 520 * S), fill=rgba(BLUE, 95))
    gd.ellipse((780 * S, 110 * S, 1400 * S, 520 * S), fill=rgba(RED, 65))
    img.alpha_composite(glow.filter(ImageFilter.GaussianBlur(70 * S)))

    strokes = Image.new("RGBA", (W * S, H * S), (0, 0, 0, 0))
    sd = ImageDraw.Draw(strokes)
    # left blue and right red blades crossing behind the wordmark
    for pts, color in [(((88, 488), (884, 48)), (60, 190, 255)), (((1392, 488), (596, 48)), (255, 70, 108))]:
        scaled = [(x * S, y * S) for x, y in pts]
        sd.line(scaled, fill=NAVY, width=48 * S)
        sd.line(scaled, fill=lerp(color, (10, 16, 48), 0.25), width=34 * S)
        sd.line(scaled, fill=color, width=22 * S)
        sd.line(scaled, fill=(245, 252, 255), width=8 * S)
    bloom = strokes.filter(ImageFilter.GaussianBlur(14 * S))
    img.alpha_composite(bloom)
    img.alpha_composite(bloom)
    img.alpha_composite(strokes)
    # v25: no dark plaque behind the wordmark. The main menu already has a dark left shade;
    # the title keeps its cyan glow, drop shadow, crossed blades and subtitle lines on transparency.
    d = ImageDraw.Draw(img)

    f_cn = ImageFont.truetype(FONT_CN, 206 * S)
    f_en = ImageFont.truetype(FONT_EN, 68 * S)
    title = "鲸跃光轨"
    # letterspacing
    def draw_spaced(draw, text, font, x0, y0, spacing, fill, stroke=None, stroke_w=0):
        x = x0
        for ch in text:
            draw.text((x, y0), ch, font=font, fill=fill, stroke_width=stroke_w, stroke_fill=stroke)
            x += draw.textlength(ch, font=font) + spacing
        return x

    title_w = sum(d.textlength(ch, font=f_cn) for ch in title) + 20 * S * 3
    tx = (W * S - title_w) / 2
    # cyan glow behind text
    shadow = Image.new("RGBA", (W * S, H * S), (0, 0, 0, 0))
    sdw = ImageDraw.Draw(shadow)
    x = tx
    for ch in title:
        sdw.text((x, 132 * S), ch, font=f_cn, fill=(73, 130, 255, 185), stroke_width=14 * S, stroke_fill=(73, 130, 255, 185))
        x += d.textlength(ch, font=f_cn) + 20 * S
    img.alpha_composite(shadow.filter(ImageFilter.GaussianBlur(24 * S)))
    x = tx
    for i, ch in enumerate(title):
        # offset colored drop shadow first
        d.text((x + 9 * S, 144 * S), ch, font=f_cn, fill=(5, 11, 42, 255), stroke_width=10 * S, stroke_fill=(5, 11, 42, 255))
        d.text((x + 9 * S, 144 * S), ch, font=f_cn, fill=(5, 11, 42, 255), stroke_width=4 * S, stroke_fill=(5, 11, 42, 255))
        # gradient fill via mask
        bbox = tuple(int(v) for v in d.textbbox((x, 130 * S), ch, font=f_cn))
        wch, hch = bbox[2] - bbox[0], bbox[3] - bbox[1]
        grad = linear_gradient(wch + 8, hch + 8, (255, 255, 255), lerp((192, 232, 255), (255, 255, 255), 0.25 + 0.1 * i))
        mask = Image.new("L", (wch + 8, hch + 8), 0)
        ImageDraw.Draw(mask).text((4 - (bbox[0] - x), 4 - (bbox[1] - 130 * S)), ch, font=f_cn, fill=255)
        img.paste(grad, (int(bbox[0] - 4), int(bbox[1] - 4)), mask)
        d = ImageDraw.Draw(img)
        # The gradient fill was composited above with an opaque alpha mask; no
        # transparent re-stroke here, otherwise it would punch a hole in the fill.
        x += d.textlength(ch, font=f_cn) + 20 * S
    # English subtitle
    en = "L U M E N   L E A P"
    ew = d.textlength(en, font=f_en)
    ex = (W * S - ew) / 2
    d.text((ex, 394 * S), en, font=f_en, fill=(112, 228, 255, 255), stroke_width=3 * S, stroke_fill=(6, 16, 50, 255))
    # divider lines
    d.line((ex - 150 * S, 446 * S, ex - 26 * S, 446 * S), fill=(91, 217, 255, 190), width=5 * S)
    d.line((ex + ew + 26 * S, 446 * S, ex + ew + 150 * S, 446 * S), fill=(255, 93, 129, 190), width=5 * S)
    f_tag = ImageFont.truetype(FONT_CN_REG, 42 * S)
    tag = "双刃音游  ·  踏光而行"
    tw = d.textlength(tag, font=f_tag)
    d.text(((W * S - tw) / 2, 506 * S), tag, font=f_tag, fill=(237, 243, 255, 235), stroke_width=3 * S, stroke_fill=(7, 15, 44, 255))
    out = downsample(img, (W, H))
    save(out, "logo.png")

    # App icon: portrait over luminous blue/purple background
    S2 = 2
    n = 512 * S2
    icon = Image.new("RGBA", (n, n), (0, 0, 0, 0))
    mask = Image.new("L", (n, n), 0)
    ImageDraw.Draw(mask).rounded_rectangle((0, 0, n - 1, n - 1), radius=108 * S2, fill=255)
    bg = linear_gradient(n, n, (24, 35, 125), (9, 12, 47), "v")
    # radial glow
    yy, xx = np.mgrid[0:n, 0:n].astype(np.float32)
    rr = np.sqrt(((xx - n / 2) / (n / 2)) ** 2 + ((yy - n * 0.46) / (n / 2)) ** 2)
    glow = np.clip(1 - rr, 0, 1) ** 2 * 125
    arr = np.array(bg, dtype=np.float32)
    arr[..., 0] += glow * 0.24
    arr[..., 1] += glow * 0.58
    arr[..., 2] += glow * 1.0
    bg = Image.fromarray(np.uint8(np.clip(arr, 0, 255)))
    icon.paste(bg, (0, 0), mask)
    # diagonal neon stripes
    stripes = Image.new("RGBA", (n, n), (0, 0, 0, 0))
    sd = ImageDraw.Draw(stripes)
    sd.line((50 * S2, 470 * S2, 236 * S2, 52 * S2), fill=rgba(CYAN, 130), width=36 * S2)
    sd.line((464 * S2, 470 * S2, 282 * S2, 52 * S2), fill=rgba(RED, 120), width=36 * S2)
    icon.alpha_composite(stripes.filter(ImageFilter.GaussianBlur(15 * S2)))
    icon.alpha_composite(stripes.filter(ImageFilter.GaussianBlur(3 * S2)))
    badge = Image.open(OUT / "fish_portrait.png").convert("RGBA").resize((480 * S2, 480 * S2), Image.Resampling.LANCZOS)
    # fish shadow outline
    sil = Image.new("RGBA", badge.size, (0, 0, 0, 0))
    sil.paste((4, 9, 35, 210), (0, 0), badge.getchannel("A"))
    icon.alpha_composite(sil.filter(ImageFilter.GaussianBlur(8 * S2)), (24 * S2, 26 * S2))
    icon.alpha_composite(badge, (16 * S2, 12 * S2))
    # bottom slanted band with title
    band = Image.new("RGBA", (n, n), (0, 0, 0, 0))
    bd = ImageDraw.Draw(band)
    bd.rectangle((0, 408 * S2, n, 512 * S2), fill=(6, 12, 43, 232))
    bd.line((0, 410 * S2, n, 410 * S2), fill=(86, 222, 255, 220), width=5 * S2)
    icon.alpha_composite(Image.composite(band, Image.new("RGBA", (n, n), (0, 0, 0, 0)), mask))
    f = ImageFont.truetype(FONT_CN, 58 * S2)
    d2 = ImageDraw.Draw(icon)
    text = "鲸跃光轨"
    tw = d2.textlength(text, font=f)
    d2.text(((n - tw) / 2, 421 * S2), text, font=f, fill=WHITE, stroke_width=3 * S2, stroke_fill=(5, 12, 45, 255))
    save(downsample(icon, 512), "icon.png")
    # Also save icon copies where Unity expects them
    icon_dir = ROOT / "Assets" / "Icon"
    icon_dir.mkdir(parents=True, exist_ok=True)
    downsample(icon, 512).save(icon_dir / "GameIcon.png")


def make_favicon_like_extras():
    # A little "VS" divider / tutorial diagrams can be composed at runtime in Unity.
    # Here we make a clean menu preview backdrop strip with a subtle dark fade.
    print("Done art.")


if __name__ == "__main__":
    random.seed(20261220)
    make_fish_sprites()
    make_blade("blade_blue.png", (55, 205, 255))
    make_blade("blade_red.png", (255, 62, 104))
    make_glows_and_sprites()
    make_ui_parts()
    make_tile_top()
    make_sky()
    make_logo_and_icon()
    make_favicon_like_extras()
