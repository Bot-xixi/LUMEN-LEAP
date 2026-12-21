# Tools — generators and QA helpers

All commands are run from the project root with Python 3.11+ (tested on Python 3.13 with Pillow and numpy).

| File | Purpose |
|---|---|
| `generate_art.py` | Draws the original PNG assets (sabers, notes, tiles, UI, sky, logo, icon). `make_fish_sprites()` now delegates to `prepare_whale_sprites.build_all()`. |
| `prepare_whale_sprites.py` | Cuts the user-supplied whale-girl sheet into clean 512px sprites: the front view for the menu idle showcase/portrait, and the **back view for the in-game third-person runner** (`fish_back_*.png`), clears enclosed white pockets, derives idle/run/jump/fail frames and builds the portrait badge. |
| `Reference/whale_girl_three_views.jpg` | Archived user-provided reference sheet (1920×1080). |
| `generate_audio.py` | Synthesises the three original songs (WAV) and all sound effects. |
| `generate_charts.py` | Builds the three charts and runs a playability bot over them with the real lateral-speed, jump-arc and nearest-lane rules. |
| `cdp_harness.py` | Dependency-free Chrome DevTools Protocol client (uses the installed Edge) for headless preview QA and screenshots. |
| `window_launcher/create_shortcuts.ps1` | Creates `LumenLeap.lnk` / `鲸跃光轨.lnk` that open the preview in an Edge/Chrome app-mode window (1600×900, no tabs/address bar, `?appwin=1`). |

Regenerate content:

```powershell
python Tools/prepare_whale_sprites.py   # whale-girl cutout sprites + portrait
python Tools/generate_art.py            # remaining art, logo & icon (calls the cutout builder too)
python Tools/generate_audio.py
python Tools/generate_charts.py
```

After changing `Assets/Resources/Charts/*.json`, rebuild the browser preview chart bundle:

```powershell
python -c "import json,pathlib; r=pathlib.Path('.'); ids=['neon-warmup','lumen-leap','overclock-nebula']; cs=[json.loads((r/'Assets/Resources/Charts'/(i+'.json')).read_text(encoding='utf-8')) for i in ids]; (r/'Preview/charts.js').write_text('window.LUMEN_BUILTIN_CHARTS = '+json.dumps(cs,ensure_ascii=False,separators=(',',':'))+';',encoding='utf-8')"
```

The Unity project does **not** need these scripts at build time; they are kept for reproducibility and future maintenance.
