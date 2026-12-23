"""v51: draw the winter skin's 2D menu swords (blue left hand / red right hand).

The menu is a 2D cover.  These sprites replace the plain lightsaber art while the
winter skin is equipped.  The silhouette is deliberately slim (max ~13 px at the
128px texture width) and carries the same design language as the 3D winter weapon:
curved crystal blade, bright raised spine, ragged crystal tongues, gold flower guard,
navy wrapped grip and a short tassel.  Different pivot than the old lightsaber:
the full 640px texture is used with the hand point at y=590 from the top.
"""
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter


S = 4
W, H = 128, 640
TIP, BASE = 22.0, 523.0
PIVOT_Y_FROM_BOTTOM = 50.0 / H  # hand at y=590 from the top

PALETTES = {
    "blue": {
        "edge": (30, 64, 202), "mid": (35, 145, 255), "hot": (124, 230, 255), "white": (222, 250, 255),
        "glow": (45, 170, 255), "shard": (125, 225, 255), "shard_hot": (211, 248, 255),
        "gem": (62, 195, 255), "gem_dark": (13, 55, 140), "gem_hot": (205, 245, 255),
        "grip_gem": (73, 217, 255),
    },
    "red": {
        "edge": (155, 16, 41), "mid": (255, 48, 71), "hot": (255, 147, 152), "white": (255, 240, 224),
        "glow": (255, 66, 92), "shard": (255, 136, 149), "shard_hot": (255, 225, 213),
        "gem": (255, 76, 104), "gem_dark": (110, 10, 36), "gem_hot": (255, 218, 206),
        "grip_gem": (255, 93, 119),
    },
}


def lerp_color_stops(u, stops, colors):
    out = np.zeros(u.shape + (3,), dtype=np.float32)
    for c in range(3):
        out[..., c] = np.interp(u, stops, [col[c] for col in colors])
    return out


def make_blade(pal):
    w, h = W * S, H * S
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    x, y = xx / S, yy / S
    tt = np.clip((y - TIP) / (BASE - TIP), 0, 1)
    centers = [55.5, 60.5, 63.1, 64.0, 64.0]
    cx = np.interp(tt, [0, 0.28, 0.60, 0.83, 1], centers)
    halfw = np.interp(tt, [0, .035, .09, .18, .30, .43, .56, .68, .79, .88, .94, .98, 1],
                      [.25, 1.7, 3.2, 4.6, 5.8, 6.5, 6.7, 6.4, 5.8, 5.0, 4.2, 3.5, 3.1])
    dx = x - cx
    inside = (y >= TIP) & (y <= BASE) & (np.abs(dx) <= halfw)
    u = np.abs(dx) / np.maximum(halfw, .01)
    # bright beveled centre -> saturated mid -> deep rim -> a crystalline lit edge
    stops = [0, .14, .30, .54, .78, .94, 1.0]
    col = lerp_color_stops(u, stops, [pal["white"], pal["hot"], pal["mid"], pal["mid"], pal["edge"], pal["edge"], pal["hot"]])
    side = .86 + .14 * np.clip(dx / np.maximum(halfw, .01), -1, 1)
    col = np.clip(col * side[..., None], 0, 255)
    core = np.zeros((h, w, 4), dtype=np.uint8)
    core[..., :3] = col.astype(np.uint8)
    core[..., 3] = (inside * 255).astype(np.uint8)
    return Image.fromarray(core, "RGBA")


def draw_shards(pal):
    lay = Image.new("RGBA", (W * S, H * S), (0, 0, 0, 0))
    d = ImageDraw.Draw(lay)
    # (position along the blade, side, spike length, outward push)
    specs = [
        (.93, -1, 24, 4), (.89, 1, 33, 5), (.82, -1, 27, 4), (.75, 1, 46, 7),
        (.67, -1, 36, 6), (.59, 1, 55, 8), (.51, -1, 45, 6), (.43, 1, 37, 5),
        (.35, -1, 43, 6), (.27, 1, 28, 4), (.19, -1, 26, 4), (.12, 1, 14, 3),
        (.07, -1, 11, 2),
    ]
    for i, (t0, side, length, out) in enumerate(specs):
        yc = TIP + t0 * (BASE - TIP)
        tt = t0
        cx = float(np.interp(tt, [0, .28, .60, .83, 1], [55.5, 60.5, 63.1, 64.0, 64.0]))
        hw = float(np.interp(tt, [0, .035, .09, .18, .30, .43, .56, .68, .79, .88, .94, .98, 1],
                             [.25, 1.7, 3.2, 4.6, 5.8, 6.5, 6.7, 6.4, 5.8, 5.0, 4.2, 3.5, 3.1]))
        ex = cx + side * hw
        tt_top = max(0, (yc - length - TIP) / (BASE - TIP))
        tipx = float(np.interp(tt_top, [0, .28, .60, .83, 1], [55.5, 60.5, 63.1, 64.0, 64.0]))
        pts = [
            (ex - side * 2.4, yc + 3),
            (ex + side * out * .75, yc - length * .17),
            (tipx + side * (out + hw * .25), yc - length * .57),
            (tipx + side * hw * .25, yc - length),
            (ex - side * 1.1, yc - length * .42),
        ]
        poly = [(px * S, py * S) for px, py in pts]
        c = pal["shard_hot"] if i % 3 == 0 else pal["shard"]
        d.polygon(poly, fill=c + (205,))
        # a narrow brighter spine inside the tongue
        midpts = [pts[0], ((pts[1][0] + pts[4][0]) * .5, yc - length * .24), pts[2], pts[3],
                  ((pts[4][0] + pts[2][0]) * .5, yc - length * .45)]
        d.line([(p[0] * S, p[1] * S) for p in midpts], fill=pal["white"] + (180,), width=max(1, S))
    return lay.resize((W, H), Image.Resampling.LANCZOS)


def scurve(draw, pts, fill, width):
    draw.line([(x * S, y * S) for x, y in pts], fill=fill, width=max(1, int(round(width * S))), joint="curve")


def make_hilt(pal):
    hr = Image.new("RGBA", (W * S, H * S), (0, 0, 0, 0))
    d = ImageDraw.Draw(hr)
    def ell(box, **kw): d.ellipse(tuple(int(v * S) for v in box), **kw)
    def rr(box, r, **kw): d.rounded_rectangle(tuple(int(v * S) for v in box), radius=int(r * S), **kw)
    def pol(pts, **kw): d.polygon([(x * S, y * S) for x, y in pts], **kw)

    ink = (36, 19, 37, 255)
    gold = (214, 151, 47, 255); gold_hi = (255, 220, 130, 255); gold_lo = (139, 78, 24, 255)
    navy = (22, 30, 75, 255); navy_hi = (46, 68, 139, 255); navy_dark = (8, 12, 35, 255)
    # tassel: a thin gold cord, bead, gold collar, then blue/red silk threads
    scurve(d, [(77, 584), (86, 593), (91, 601)], ink, 3.2)
    scurve(d, [(77, 584), (86, 593), (91, 601)], gold_hi, 1.5)
    ell((87.5, 597, 95.5, 606), fill=ink)
    ell((88.5, 598.3, 94.5, 604.8), fill=gold_hi)
    rr((84.5, 604, 100, 611), 2.5, fill=ink)
    rr((86, 605, 98.5, 610), 2, fill=gold)
    for k, ox in enumerate((-4, -1.5, 1, 3.5)):
        c = pal["grip_gem"] if k % 2 == 0 else pal["gem"]
        d.line([((90 + ox) * S, 610 * S), ((87 + ox * 1.5) * S, 631 * S)], fill=c + (235,), width=int(2.3 * S))
    pol([(80, 630), (99, 628), (95, 637), (86, 637)], fill=pal["gem_dark"] + (255,))

    # Navy hand grip (three gold rings and three faceted coloured inlays).
    rr((56.5, 538, 71.5, 586), 3.2, fill=ink)
    rr((58, 539.5, 70, 584.5), 2.4, fill=navy)
    rr((58, 539.5, 63.5, 584.5), 2, fill=navy_hi)
    rr((64, 547, 71.5, 579), 2, fill=navy_dark)
    for gy in (545, 559, 573):
        rr((56, gy - 2, 72, gy + 2.4), 1.8, fill=ink)
        rr((56.8, gy - 1.2, 71.2, gy + 1.6), 1.4, fill=gold)
    for gy in (552, 566, 580):
        pol([(64, gy - 4.8), (69.2, gy), (64, gy + 4.8), (58.8, gy)], fill=ink)
        pol([(64, gy - 3.8), (68.1, gy), (64, gy + 3.8), (59.9, gy)], fill=gold_lo)
        pol([(64, gy - 3.0), (67.2, gy), (64, gy + 3.0), (60.8, gy)], fill=pal["grip_gem"] + (255,))
        pol([(64, gy - 2.2), (65.8, gy - .5), (64, gy + .5), (62.4, gy - .4)], fill=pal["white"] + (245,))
    # Gold pommel cap
    rr((53.5, 580, 76, 592), 3, fill=ink)
    rr((55, 581, 74.5, 589.5), 2.2, fill=gold)
    rr((57, 582.3, 73, 585), 1.2, fill=gold_hi)

    # Flower guard: dark silhouette first, then gold petals, then gold setting and gem.
    for box in ((25, 511, 62, 540), (66, 511, 103, 540), (49, 505, 79, 531), (50, 522, 78, 543)):
        ell(box, fill=ink)
    ell((27.5, 513.2, 60.5, 537.8), fill=gold)
    ell((67.5, 513.2, 100.5, 537.8), fill=gold)
    ell((51, 507.2, 77, 528), fill=gold)
    ell((52, 523.2, 76, 540.5), fill=gold_lo)
    ell((29, 514.6, 59, 535), fill=(247, 191, 82, 255))
    ell((69, 514.6, 99, 535), fill=(247, 191, 82, 255))
    ell((52.8, 509, 75.2, 527), fill=gold_hi)
    # carved petal swirls / gem enamel
    for ex in (40.8, 87.2):
        ell((ex - 8.5, 519.5, ex + 8.5, 529.5), fill=gold_lo)
        ell((ex - 7.2, 520.3, ex + 7.2, 528.3), fill=pal["gem_dark"] + (255,))
        ell((ex - 5.5, 521.2, ex + 5.5, 526.8), fill=pal["gem"] + (255,))
        ell((ex - 3.8, 521.5, ex + 1.5, 524.6), fill=pal["gem_hot"] + (255,))
    ell((54.2, 513.5, 73.8, 536), fill=ink)
    ell((56, 514.7, 72, 534.3), fill=gold_lo)
    ell((58, 516.2, 70, 532), fill=pal["gem_dark"] + (255,))
    ell((59.2, 517.1, 68.8, 531.4), fill=pal["gem"] + (255,))
    ell((60.2, 517.4, 67, 526.8), fill=pal["gem_hot"] + (255,))
    ell((60.8, 518.4, 64.2, 522.3), fill=(255, 255, 255, 238))
    # tiny gold accents on the guard tips and near the emitter
    for gx, gy, r in ((28.5, 524.5, 2.0), (99.5, 524.5, 2.0), (47.5, 531, 1.6), (80.5, 531, 1.6), (64, 512.6, 2.0)):
        ell((gx - r, gy - r, gx + r, gy + r), fill=gold_hi)
    # Gold collar pointing up toward the blade
    pol([(55, 519), (64, 501), (73, 519), (68, 527), (60, 527)], fill=ink)
    pol([(57, 519), (64, 505.8), (71, 519), (67.2, 524), (60.8, 524)], fill=gold_hi)
    pol([(60.5, 518), (64, 511.5), (67.5, 518), (64, 522)], fill=gold_lo)
    return hr.resize((W, H), Image.Resampling.LANCZOS)


def make_sprite(name, pal):
    blade = make_blade(pal).resize((W, H), Image.Resampling.LANCZOS)
    shards = draw_shards(pal)
    hilt = make_hilt(pal)
    body = Image.alpha_composite(blade, shards)
    mask = body.getchannel("A")
    out = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    for radius, strength in ((13, 0.28), (7, 0.52), (2.5, 0.60)):
        m = mask.filter(ImageFilter.GaussianBlur(radius))
        m = m.point(lambda v, s=strength: int(min(255, v * s)))
        g = Image.new("RGBA", (W, H), pal["glow"] + (0,))
        g.putalpha(m)
        out = Image.alpha_composite(out, g)
    out = Image.alpha_composite(out, body)
    out = Image.alpha_composite(out, hilt)
    return out


def main():
    root = Path(__file__).resolve().parents[1]
    dst = root / "Assets" / "Resources" / "Art"
    for name, pal in PALETTES.items():
        im = make_sprite("winter_blade_" + name, pal)
        out = dst / ("winter_blade_" + name + ".png")
        im.save(out)
        print("wrote", out, im.getbbox())


if __name__ == "__main__":
    main()
