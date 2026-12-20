#!/usr/bin/env python3
"""Original art generator for 鲸跃光轨 / LUMEN LEAP.

Everything in this file is drawn procedurally with Pillow: the Q-style
"DeepSeek big fat fish" runner, sabers, notes, tiles, UI parts, sky and logo.
No third-party art assets are required.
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


def make_fish_sprites():
    print("Drawing Q-style whale runner...")
    save(draw_fish("idle", blink=False), "fish_idle_0.png")
    save(draw_fish("idle", blink=True, bob=3), "fish_idle_1.png")
    for i in range(4):
        save(draw_fish(f"run{i}"), f"fish_run_{i}.png")
    save(draw_fish("jump"), "fish_jump.png")
    save(draw_fish("swing_blue"), "fish_swing_blue.png")
    save(draw_fish("swing_red"), "fish_swing_red.png")
    save(draw_fish("fail"), "fish_fail.png")

    # Portrait badge used in menus and result screens
    S = 2
    sz = 512 * S
    badge = Image.new("RGBA", (sz, sz), (0, 0, 0, 0))
    # outer glow circle
    glow = Image.new("RGBA", (sz, sz), (0, 0, 0, 0))
    ImageDraw.Draw(glow).ellipse((24 * S, 24 * S, 488 * S, 488 * S), fill=rgba(CYAN, 110))
    add_soft_glow(badge, glow, 18 * S, 0.9)
    d = ImageDraw.Draw(badge)
    d.ellipse((18 * S, 18 * S, 494 * S, 494 * S), fill=NAVY)
    # split ring blue and red
    d.arc((27 * S, 27 * S, 485 * S, 485 * S), 90, 270, fill=CYAN, width=12 * S)
    d.arc((27 * S, 27 * S, 485 * S, 485 * S), 270, 450, fill=RED, width=12 * S)
    d.ellipse((46 * S, 46 * S, 466 * S, 466 * S), fill=(20, 32, 90))
    grad = linear_gradient(420 * S, 420 * S, (33, 50, 132), (11, 19, 61))
    mask = Image.new("L", (420 * S, 420 * S), 0)
    ImageDraw.Draw(mask).ellipse((0, 0, 420 * S - 1, 420 * S - 1), fill=255)
    badge.paste(grad, (46 * S, 46 * S), mask)
    fish = draw_fish("idle").resize((430 * S // 2 * 2, 430 * S // 2 * 2), Image.Resampling.LANCZOS)
    badge.alpha_composite(fish, (41 * S, 38 * S))
    # little title tag
    font = ImageFont.truetype(FONT_CN, 32 * S)
    d = ImageDraw.Draw(badge)
    tw = d.textlength("大肥鱼 · 双刃", font=font)
    d.rounded_rectangle(((sz - tw) / 2 - 28 * S, 420 * S, (sz + tw) / 2 + 28 * S, 480 * S), radius=28 * S, fill=(8, 15, 46, 235), outline=(77, 107, 254, 255), width=3 * S)
    d.text(((sz - tw) / 2, 425 * S), "大肥鱼 · 双刃", font=font, fill=WHITE)
    save(downsample(badge, 512), "fish_portrait.png")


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
    # dark plaque behind the text for contrast
    d = ImageDraw.Draw(img)
    d.rounded_rectangle((130 * S, 100 * S, 1350 * S, 472 * S), radius=62 * S, fill=(6, 11, 36, 226), outline=(99, 128, 230, 115), width=4 * S)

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
