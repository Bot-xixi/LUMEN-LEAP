# Tools — generators and QA helpers

All commands are run from the project root with Python 3.11+ (tested on Python 3.13 with Pillow and numpy).

| File | Purpose |
|---|---|
| `generate_art.py` | Draws every original PNG asset (fish runner, sabers, notes, tiles, UI, sky, logo, icon). |
| `generate_audio.py` | Synthesises the three original songs (WAV) and all sound effects. |
| `generate_charts.py` | Builds the three charts and runs a playability bot over them with the real lateral-speed, jump-arc and nearest-lane rules. |
| `cdp_harness.py` | Dependency-free Chrome DevTools Protocol client (uses the installed Edge) for headless preview QA and screenshots. |

Regenerate content:

```powershell
python Tools/generate_art.py
python Tools/generate_audio.py
python Tools/generate_charts.py
```

After changing `Assets/Resources/Charts/*.json`, rebuild the browser preview chart bundle:

```powershell
python -c "import json,pathlib; r=pathlib.Path('.'); ids=['neon-warmup','lumen-leap','overclock-nebula']; cs=[json.loads((r/'Assets/Resources/Charts'/(i+'.json')).read_text(encoding='utf-8')) for i in ids]; (r/'Preview/charts.js').write_text('window.LUMEN_BUILTIN_CHARTS = '+json.dumps(cs,ensure_ascii=False,separators=(',',':'))+';',encoding='utf-8')"
```

The Unity project does **not** need these scripts at build time; they are kept for reproducibility and future maintenance.
