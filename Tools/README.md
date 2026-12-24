# Tools — generators and Unity shortcut helper

All Python commands are run from the project root with Python 3.11+ (tested on Python 3.13 with Pillow and numpy).

| File | Purpose |
|---|---|
| `generate_art.py` | Draws the original PNG assets (sabers, notes, tiles, UI, sky, logo, icon). `make_fish_sprites()` delegates to `prepare_whale_sprites.build_all()`. |
| `prepare_whale_sprites.py` | Cuts the user-supplied whale-girl sheet into clean 512px sprites: the front view for the menu idle showcase/portrait, and the **back view for the in-game third-person runner** (`fish_back_*.png`), including the 8-frame `fish_back_run_0..7` cycle. |
| `Reference/whale_girl_three_views.jpg` | Archived user-provided reference sheet (1920×1080). |
| `Reference/winter_girl_three_views.jpg` | User-provided winter outfit three-view reference (1665×937); source for the 2D winter menu sprite and skin-card portrait. |
| `generate_winter_menu_blades.py` | Draws the winter 2D menu swords `winter_blade_blue.png` / `winter_blade_red.png` (128×640 RGBA, ornate crystal blade + gold flower guard + tassel). |
| `prepare_winter_menu_sprite.py` | Flood-cuts the winter front view onto transparency and writes `Assets/Resources/Art/fish_winter_idle_0.png` at the same 512px scale as the original menu sprite. |
| `add_winter_outfit_glb.py` | Appends the CC0 DeepFish3D winter wardrobe (7 skinned parts from upstream `src/winter.js` builders, exported as `winter_geometry.json`) to the pruned dafeiyu GLB. Usage: `python Tools/add_winter_outfit_glb.py base.glb winter_geometry.json out.glb`. |
| `generate_audio.py` | Synthesises the three original songs (WAV) and all sound effects. |
| `generate_result_music.py` | Synthesises the v63 Complete-result fanfare loop `result_lumen_anthem.wav` (136 BPM D major, 32 bars) using the same numpy instruments. Run with `python Tools/generate_result_music.py`. |
| `generate_charts.py` | Builds the three charts and runs a playability bot over them with the real lateral-speed, jump-arc and nearest-lane rules. |
| `window_launcher/create_shortcuts.ps1` | Creates `LumenLeap.lnk` / `鲸跃光轨.lnk` in the project root, both pointing at `Build\Windows\LumenLeap.exe` (Unity v2 player). |

Regenerate content:

```powershell
python Tools/prepare_whale_sprites.py   # whale-girl cutout sprites + portrait
python Tools/generate_art.py            # remaining art, logo & icon (calls the cutout builder too)
python Tools/generate_audio.py
python Tools/generate_result_music.py   # Complete-result fanfare (optional; WAV is committed)
python Tools/generate_charts.py
```

The Unity project does **not** need these scripts at build time; they are kept for reproducibility and future maintenance.
The earlier browser `Preview/` build and its CDP QA harness (`cdp_harness.py`) were removed when the project was consolidated on Unity v2.
