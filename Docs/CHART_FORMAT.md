# 谱面格式 · ChartData JSON

三首内置谱面及其难度变体位于 `Assets/Resources/Charts/*.json`，由 Unity `JsonUtility.FromJson<ChartData>` 读取。浏览器 Preview 已删除；下文的 4 轨示例是 v1 历史格式，实际运行由 `ChartData.EnsureDefaults()` 升级到 11 槽格式。v39–v42 的当前扩展字段见本页末尾。

## 顶层字段

| 字段 | 类型 | 说明 |
|---|---|---|
| `id` | string | 唯一标识；保存自定义覆盖时也用它作文件名 |
| `title` / `subtitle` / `artist` | string | 显示用曲名、英文副题、作者/谱师 |
| `difficulty` / `difficultyKey` / `colorHex` | string | 难度中文名、枚举 key（easy/normal/hard/custom）、主题色 |
| `description` | string | 选曲卡片描述 |
| `bpm` | number | 第 0 拍基础曲速 |
| `bpmChanges[]` | BpmChangeData[] | v42 分段速度：`{ beat, bpm }`，从该拍起生效直到下个变速点 |
| `sourceBpm` | number | 音频对应曲速；当前会优先播放所附原曲，不因曲速变化回退节拍器 |
| `lengthBeats` | number | 曲目长度（拍）；到达此拍即通关 |
| `rowStepBeats` | number | 一“行”地砖对应的拍数，内置均为 `0.5` |
| `jumpAirBeats` | number | 跳板腾空拍数，内置均为 `2.0` |
| `audioName` | string | `Resources/Audio/` 下的 WAV 名（不含扩展名），也可为空（节拍器谱） |
| `stars` | int | 1–5 星难度 |
| `seed` | int | 生成/装饰种子（记录用） |
| `noteCount` / `padCount` | int | 写入时更新的计数 |
| `rows[]` | RowData[] | 每行地砖数据，下标即行号 |
| `notes[]` | NoteData[] | 光块数据 |
| `pads[]` | PadData[] | 跳板数据 |
| `yellowNotes[]` | YellowData[] | v39 黄色触击：`{ beat, x, height }`，x 为真实世界横坐标 |
| `holds[]` | HoldData[] | 长短条：`{ beat, lane, color, lengthBeats, height }` |
| `tileEffects[]` / `slides[]` | 动效配置 | v34/v17 地砖动效与平移砖 |
| `tileColors[]` | TileColorEntry[] | v58 单块地砖颜色：`{ row, lane, colorHex }` |
| `stageEvents[]` | StageEventData[] | v40 演出事件：`brightness / background / tilecolor` |
| `autoRoute[]` | AutoRoutePoint[] | 自动演示路点 |

### RowData

| 字段 | 类型 | 说明 |
|---|---|---|
| `mask` | int (0–15) | 4 位比特掩码：bit0..bit3 = 轨道 1..4 是否有砖 |
| `fx` | string（4 字符） | 每列效果：`S` 实心、`D` 掉落砖、`U` 飞天砖；仅当对应掩码位为 1 时生效 |

`rows` 末尾自动补 12 行缓冲（默认实心），用于终点后的落脚/装饰/编辑余量。`ChartData.EnsureRowBuffer()` 在编辑或长度变化时补齐。

### NoteData

| 字段 | 类型 | 说明 |
|---|---|---|
| `beat` | number | 光块抵达时刻（拍），可与 0.25/0.125 拍对齐；内置谱面多为 0.5 或 0.25 拍 |
| `lane` | int (0–10) | 当前扩展槽坐标；默认启用 3–7，中心为 5 |
| `color` | int (0/1) | 0=蓝（左键/蓝刃），1=红（右键/红刃） |
| `height` | number | 光块中心世界高度：地面 1.32，空中 2.45（由 `IsAirBeat(beat)` 决定） |

同拍、同轨、不同色 = 双色和弦。同拍、同轨、同色重复会被判重忽略（生成器不产生）。

### PadData

| 字段 | 类型 | 说明 |
|---|---|---|
| `beat` | number | 跳板所在行的起始拍（应为 `rowStepBeats` 的整数倍） |
| `lane` | int (0–10) | 跳板所在的轨道槽 |

## 坐标与时间公式

```
z(beat)            = beat * 2.0 / rowStepBeats          # rowStep=0.5 → z=4*beat
rowOfBeat(beat)    = floor(beat / rowStepBeats)
laneCenterX(lane)  = (lane - 5) * 2.0                  # 11 槽中心为 -10..+10
row center z       = row * 2.0 + 1.0
runSpeed           = 2.0 / (rowStepBeats * 60 / bpm)
SecondsAtBeat(b)   = 对每个速度段累加 (段长拍数 * 60 / 段BPM)
BeatAtSeconds(s)   = SecondsAtBeat 的分段线性逆函数
SecondsPerBeat     = 60 / bpm
```

跳板（起始拍 B、列 l、行 r = round(B / rowStepBeats)）：

```
triggerBeat    = B + rowStepBeats / 2       # 玩家跑过该行中心
landingBeat    = triggerBeat + jumpAirBeats # = B + 2.25（jumpAirBeats=2）
landingRow     = r + 4                      # 2 拍 = 4 行（rowStep=0.5）
y(u)           = 2.7 * 4u(1-u), u=(beat-triggerBeat)/jumpAirBeats
```

因此生成/编辑跳板必须确保 `rows[r]` 和 `rows[r+4]` 在跳板列都有砖，而且在 `[triggerBeat, landingBeat)` 期间玩家最好留在跳板列（自动演示与生成器都这样要求）。空中光块应满足 `triggerBeat < beat < landingBeat`，生成器用 `IsAirBeat(beat)` 自动设置高度 2.45。

## 示例片段

```json
{
  "id": "lumen-leap",
  "title": "鲸跃光轨",
  "subtitle": "LUMEN LEAP",
  "difficulty": "标准",
  "difficultyKey": "normal",
  "bpm": 128,
  "sourceBpm": 128,
  "lengthBeats": 136,
  "rowStepBeats": 0.5,
  "jumpAirBeats": 2.0,
  "audioName": "song_normal",
  "rows": [
    { "mask": 15, "fx": "SSSS" },
    { "mask": 15, "fx": "SDSS" }
  ],
  "notes": [
    { "beat": 8.0,  "lane": 2, "color": 0, "height": 1.32 },
    { "beat": 10.0, "lane": 1, "color": 1, "height": 1.32 },
    { "beat": 39.5, "lane": 3, "color": 1, "height": 2.45 }
  ],
  "pads": [
    { "beat": 39.0, "lane": 3 }
  ]
}
```

（示例仅说明字段，实际谱面见 `Assets/Resources/Charts/`。）

## 验证规则（`Tools/generate_charts.py`）

1. 每条地面光块所在行的对应列必须有砖（`mask & (1<<lane)`）。
2. 每条地面光块/跳板触发点必须能在默认灵敏度 1.20×（6 列/秒）下从上一目标按时到达；误差超过半列即视为不可达。
3. 跳板起点与落点必须有砖；4 个内置跳板全部应被机器人触发。
4. 逐 0.002 拍模拟：0 次坠落、0 个未命中音符、0 个不可达目标。
5. `protect_intended_path()`：在其它“装饰性缺口”清理之后，按目标跟随路径还原必须踩到的支撑砖，防止自动补洞导致正常路线被误伤。

最终统计见 `Docs/chart_validation.json`。

## 编辑器如何写回

- 音符 `beat` = 所点击行的 `row × rowStepBeats`（0.5 拍对齐）；`height` 由 `IsAirBeat` 计算。
- 新建/修改行效果立即更新 `rows[row].fx`；跳板增加/删除后所有音符高度重算，并检查地面光块所在格是否有砖。
- 保存时更新 `noteCount/padCount`、补齐行缓冲。
- Unity 自定义目录：`Application.persistentDataPath/Charts/`（Windows 通常在 `C:\Users\<用户名>\AppData\LocalLow\LumenLeap Studio\鲸跃光轨\Charts\`）。
- 浏览器试玩版：localStorage；导出按钮下载 `<id>.json`，可直接放进 Unity 的 `Assets/Resources/Charts/` 作为内置谱面。
