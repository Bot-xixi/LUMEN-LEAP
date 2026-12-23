"""v50: cut the front winter whale-girl out of the user-supplied three-view sheet.

The menu stays 2D (as agreed for the cover); this writes the transparent 512px
front sprite at the same character height as fish_idle_0.png. The blue blade is
attached to the character's anatomical left (screen right) in PlayerAvatar.

Usage: python Tools/prepare_winter_menu_sprite.py
Input:  Tools/Reference/winter_girl_three_views.jpg
Output: Assets/Resources/Art/fish_winter_idle_0.png
"""
from collections import deque
from pathlib import Path

import numpy as np
from PIL import Image


def main():
    root = Path(__file__).resolve().parents[1]
    src = Image.open(root / "Tools" / "Reference" / "winter_girl_three_views.jpg").convert("RGB")
    a = np.asarray(src)[:, :590].copy()  # only the front view (the other views begin at x600)
    h, w = a.shape[:2]
    bright = a.max(axis=2)
    candidates = bright <= 20
    visited = np.zeros((h, w), dtype=bool)
    q = deque()
    for x in range(w):
        for y in (0, h - 1):
            if candidates[y, x] and not visited[y, x]:
                visited[y, x] = True
                q.append((y, x))
    for y in range(h):
        for x in (0, w - 1):
            if candidates[y, x] and not visited[y, x]:
                visited[y, x] = True
                q.append((y, x))
    while q:
        y, x = q.popleft()
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            yy, xx = y + dy, x + dx
            if 0 <= yy < h and 0 <= xx < w and not visited[yy, xx] and candidates[yy, xx]:
                visited[yy, xx] = True
                q.append((yy, xx))
    alpha = np.where(visited, 0, 255).astype(np.uint8)
    alpha[bright <= 4] = 0  # enclosed pure-black gaps between hair tails become see-through
    cut = Image.fromarray(np.dstack([a, alpha]).astype(np.uint8), "RGBA")
    resized = cut.resize((322, 512), Image.Resampling.LANCZOS)
    canvas = Image.new("RGBA", (512, 512), (0, 0, 0, 0))
    canvas.alpha_composite(resized, (95, 0))
    out = root / "Assets" / "Resources" / "Art" / "fish_winter_idle_0.png"
    canvas.save(out)
    print("wrote", out, "bbox", canvas.getbbox())


if __name__ == "__main__":
    main()
