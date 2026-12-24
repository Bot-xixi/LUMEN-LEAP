# Unity v2 移植 · 完成记录（2026-12-21 晚）

状态：**已完成并重建验证**。C# 已按 `Preview/js/app.js`、`Preview/js/world.js` 的 v2 实际行为移植；
`Unity 2022.3.56f1c1` 重新构建 `Build\Windows\LumenLeap.exe`，并在真实窗口跑通全部三首内置曲目的 Autoplay 与结算，
另有规则自检与手动输入实窗测试（见下）。

> **清理（2026-12-21 晚）**：用户要求只保留 Unity v2 后，`Preview/`、`StartPreview.bat`、`.window_profile`、`Tools/cdp_harness.py`
> 已删除；`LumenLeap.lnk` 与 `鲸跃光轨.lnk` 现在都指向 `Build\Windows\LumenLeap.exe`（`Tools/window_launcher/create_shortcuts.ps1` 已改写）。
> 下文提到 `Preview/js/*` 的地方是移植阶段的来源记录，相关文件已不存在。

## 追加改动（同日晚 · 用户反馈）

- **相机只平移不旋转**：`RunnerGame` 的 `_camLook.x` 改为与 `_camPos.x` 使用同一系数 `playerX * 0.42`
  （`UpdateCamera` 中 `lx = pxc`）；左右移动时相机 x 跟随平移、朝向不变（forward.x 始终 0）。
  `Preview/js/app.js` 的 `createGame` / `updateCamera` 同步改为 `camLook.x = playerX * 0.42`。
- **设置里可改移动键位**：每个方向两枚键（主 / 副），默认 左 = A / ←，右 = D / →；设置页新增 4 个键位按钮，
  点击后按新键盘键（Esc 取消，Backspace 清除；重复键自动对调）。`SettingsData.leftKey1/leftKey2/rightKey1/rightKey2`
  ↔ PlayerPrefs `ll_key_l1/l2/r1/r2`；`RunnerGame.LoadMoveKeys()` + `MoveLeftHeld/MoveRightHeld` 取代硬编码 A/D/方向键，
  `ApplyLiveSettings` 会热加载。例：左移 1=D、左移 2=A、右移 1=O、右移 2=P 即 **ADOP**。
  `Preview/js/app.js` 同步支持（存 `keyLeft1/keyLeft2/keyRight1/keyRight2` 的 `ev.code`），预览版本升为 `?v=20261221j`
  并已重新生成桌面快捷方式。
- **追加验证（最终 exe）**：`Logs/player_v2_selftest.log` → `SelfTest PASS 38/38`（新增 MoveKeys 解析/Label/mouse 排除检查）；
  `Logs/player_v2_run.log` → lumen-leap 仍 168/168 Perfect、1,000,000、S；`Screenshots/unity_v2/shot_04_settings.png` 可见新键位区。
  真实窗口用鼠标点设置把键位改成 ADOP（截图 `keybind_settings_adop_desktop.png`），之后按 **D 向左**滑出：
  `player_v2_keybind_d.log` 的 `camPan` 行 `playerX=-1..-6`，`Runfailed ... failReason=滑出光轨边缘，坠入虚空`；
  重开（键位已持久化）按 **O 向右**滑出：`player_v2_keybind_o.log` 的 `camPan` 行 `playerX=+1..+6`；`Runfailed` 同上。
  所有 `camPan` 采样 `forward=(0.000000, ...)` 且 `camPosX == camLookX`（如 `playerX=-4 → camPosX=-1.101 camLookX=-1.101`），
  证明横向移动时相机平移无 yaw。验证后已删除 `ll_key_*`，键位恢复默认 A/← D/→（截图 `keybind_settings_default_desktop.png` 为默认界面）。
  Preview 侧用 headless Edge 脚本验证：重新绑定 ADOP 后 O 使 playerX 正向、D/A 使负向，`camLook[0]==camPos[0]`，无 JS 异常。
  新截图 `keybind_adop_fail_desktop.png` / `keybind_adop_o_fail_desktop.png` 为真实桌面窗口的 F 结算。

## 追加改动 2（同日晚 · 用户反馈：鼠标移动模式 / 实时 ACC / 歌名左下）

- **两种操作模式**（设置页「操作模式」A/B 按钮，`SettingsData.controlMode`，PlayerPrefs `ll_control_mode`，默认 0）：
  - **A（默认）**：键盘横移 + 鼠标左右键挥刃（原行为）。
  - **B**：**鼠标左右移动横移 + 键盘两键挥刃**。进游戏后 `Cursor.lockState = Locked`，用 `Input.GetAxisRaw("Mouse X")` 的相对位移
    驱动 `_playerX`（`* 0.1 * sensitivity`，约 100px ≈ 1 世界单位），仍夹在原来的外列 ±1.15 列宽内并共用 5 列坠落阈值；
    鼠标左右键在 B 模式下不触发挥刃。挥砍键默认 **Q = 蓝刃、E = 红刃**（`SettingsData.slashBlue/slashRed` → `ll_key_sb/ll_key_sr`），
    可在设置页「挥砍键位（鼠标模式）」两槽位改键；HOLD 仍要求按住起手的那枚键（B 模式下是 Q/E）不松且留在列容差内。
    A 模式整组「左/右移 ×2」与 B 模式「蓝/红挥砍」各自独立（各组内重复键互换，跨组允许同键）。
  - `RunnerGame.LoadMoveKeys()` 同时加载 controlMode / slashBlue / slashRed；`ApplyLiveSettings` 热加载并在 B 模式每帧锁定指针。
- **右上 ACC 改为实时 ACC**：`RunnerGame.AccuracyLive` 的分母由 `TotalNotes` 改为 `JudgedCount = P+G+Good+Bad+Miss`
  （`ComputeLiveAccuracy(perfect,great,good,judged)`；尚未有判定时显示 0.00%）。`AccuracyFinal`（整曲音符数加权，用于结算/分数）
  保持原样。`HudUi.Refresh` 的 ACC 缓存键加入 `MaxCombo`（否则全 Perfect 时 100% 不变会不刷新「连击分」文本——修复后
  19s 截图里 `ACC 100.00% · 连击分 10,417`）。
  Preview `updateHud` 改用新 `liveAccOf(g)`（已判定音符分母），`gameAcc`/`computeScore`/结算仍用整曲分母。
- **歌曲名称放左下角**：Unity HUD 的歌曲身份卡（头像 + 歌名 + 难度/BPM/副标题）从 `TL(32,84)` 改为 `BL(32,28)`；
  Preview `hud-identity` 内联样式改 `top:auto; bottom:28px`。顶部只留时间，左下不再被操作提示占用。
- **额外验证（最终 exe，1536×864）**：
  - `Logs/player_v2_selftest.log` → `SelfTest PASS 42/42`（新增 4 条实时 ACC 公式检查 + 之前 key 检查；上一轮是 38）。
  - `Logs/player_v2_run.log` → 默认 A 模式全曲 autoplay 仍 `168/168 Perfect · 1,000,000 · S`；
    `Screenshots/unity_v2/shot_08_gameplay_b.png` 可见右上 `ACC 100.00% · 连击分 10,417`、左下歌名卡、右下计数。
  - `Logs/player_v2_modeb.log`：真实窗口鼠标点设置 → 点「B · 鼠标移动 / 键盘挥刃」→ 完成 → Enter 开始 →
    按 Q 得 `modeB slash blue key=Q`、按 E 得 `modeB slash red key=E` → 注入 6 次真实相对鼠标移动 →
    `camPan playerX=1.32 → 2.64 → 3.96 → 5.28`（`camPosX==camLookX`, `forward.x=0`）→ 超过 +6 阈值 →
    `Runfailed ... miss=2 ... failReason=滑出光轨边缘，坠入虚空`。截图 `Screenshots/unity_v2/modeb_settings_desktop.png`
    （B 高亮）与 `modeb_fail_desktop.png`。验证后已删除 `ll_control_mode*` / `ll_key_*` 恢复默认 A 模式。
  - Preview headless Edge/CDP：`_unity_v2_preview_check2.py` PASS — 点 mode B 按钮后 controlMode=1；合成 `movementX=150`
    使 playerX 0→1.8；Q 后 `attack[0]≥0`、B 模式 mouse click 不再挥刃；HUD `ACC 64.5%`（5P+1G+1Good+1Bad+2Miss）
    与 5 Perfect → `ACC 100.0%`；`.hud-identity` 计算 bottom=28px。Preview 版本再升 `?v=20261221k`，快捷方式已重建。
    （顺带修 Preview `.set-label` 固定宽度导致「挥砍键位」标题折行：加 `width:640px`。）

## 追加改动 3（同日晚 · 用户反馈：静音挥砍 / 键位区随模式显示 / 偏移测试）

- **挥砍静音**：移除了 `RunnerGame.cs` 中 3 处 `sfx_slash_*` 播放（ProcessHand 每次挥刃、StartHold、HOLD 每 0.19s 连砍）。
  现在空挥 / 连砍完全无声；只有音符被判定时才有 `sfx_hit_perfect/great/good`（BAD 用 `sfx_miss`）；MISS/跳板/倒计时等原音效保留。
- **移动灵敏度**：对 A/B 两个模式同时生效（键盘乘 sensitivity、鼠标 Mouse X 乘 sensitivity）；设置提示改为「横移速度（A/B 模式通用）」。
- **键位区随模式二选一显示**：A 只显示「移动键位（键盘模式）」4 槽，B 只显示「挥砍键位（鼠标模式：蓝刃 / 红刃）」2 槽。
  不再同时展示两组（`GameUi.ShowSettings` 中按 `s.controlMode` 分支）。
- **判定偏移 · 偏移测试**（设置页判定偏移滑条右下的「偏移测试 ▸」按钮）：
  - 说明页 → 「开始测试」→ `GameApp.StartOffsetCalibration()` 用**正式 RunnerGame / 相机 / 3D 赛道 / 光块 / HUD**跑临时校准谱：
    `BuildOffsetCalibrationChart()`（id `offset-calibration`，80 BPM，`lengthBeats=16`，无 audioName → 80 BPM 节拍器，1 个中心列蓝块
    `beat=2` = 第 3 次滴声，1.5s）。HUD 左下歌名「偏移测试 · 第 3 拍挥刃 / 校准 · 80 BPM · OFFSET TEST」。
    `RunnerGame._offsetProbeActive` 期间 `_playerX` 锁在中心列（不会坠落/失败）；Esc 取消；beat>4.5 超时 → 回说明页提示。
  - `RunnerGame.ProcessHand` 开头记录首次手动挥刃原始时刻：`offsetProbe rawDelta = round((judgeNow + settings.OffsetSec − 2*spb)*1000)`。
    A 模式鼠标左/右键、B 模式 Q/E 走正常输入路径都有效（`BeginOffsetProbe(2f)` 后在 StartGame 后调用）。
    `GameApp.Update` 轮询 `Runner.OffsetProbeHit` → `FinishOffsetCalibration(ms)` → `EnterMenu()` 后 `State=SettingsOverlay,
    _overlayReturn=Menu` → `Ui.ShowOffsetTestResult(ms)`（测得 δ、`RecommendOffsetMs`=取整 5ms / 夹 ±120、采用/再测一次/返回设置）。
    `--diag` 日志：`offsetProbe rawDelta=-7ms` / `offsetTest measured=-7ms recommend=-5ms` / `offsetTest applied=-5ms`。
  - 实窗验证：`Logs/player_v2_offsetcal.log` — 模式 B 下真实窗口：设置→偏移测试→开始测试→（中途截图可见正式游玩同款 3D 场景/HUD）
    →超时回说明页→再测，约 1.48s 按 Q → 测得 -7ms、建议 -5ms → 采用 → 重启后设置仍为 -5ms（持久化）；验证后删除
    `ll_offset` 恢复 0（用户已有的 B 模式/1.44× 灵敏度保持原样）。截图：`Screenshots/unity_v2/offsetcal_*.png`
    （intro / gameplay / timeout / result / applied_settings / relaunch_settings）。
  - `--selftest` 现在 **47/47**（新增 5 条 OffsetDeltaMs / RecommendOffsetMs 断言）。
  - `player_v2_run.log`：当前选曲 overclock-nebula 全曲 autoplay 331/331 Perfect、1,000,000、S；
    `shot_04_settings.png` 中 B 模式仅显示挥砍键位一组。
  - 注意：旧的「自绘竖条轨道」偏移测试 UI 已删除；现在测试画面 = 正式游玩画面（仅临时 HUD 曲名/单音符/中心锁位不同）。

## 追加改动 4（v4 · 用户 21:35 的大清单）

### 数据 / UI
- `GameModels.cs`: `ChartData` 新增 `songId,difficultyValue,jacket,songOrder`（`EnsureDefaults` 补 songId/difficultyValue）；
  `SettingsData` 四模式 bit 语义 + `MoveByMouse/SlashByKeyboard`；`ResultData.RankFromScore`（分数评级，替换 RankFromAccuracy）。
- `ResultData.RankLetter`: V+ / V / S / A / B / C / D / F。`GameUi.RankColor(rank,fullCombo)`：FC=紫；否则 V+=蓝，其余白。
  所有 rank 显示（主菜单/选曲卡/详情/结算）已改用该 helper。
- `controlMode` 0..3 枚举：A=0（键移+鼠刃）、B=1（鼠移+键刃）、C=2（键移+键刃）、D=3（鼠移+鼠刃）。`RunnerGame`：
  `MouseMoveMode = mode==1||mode==3`，`KeyboardSlashMode = mode==1||mode==2`；手动挥刃/长条按住用 KeyboardSlashMode；设置页 4 个模式按钮（SetControlMode clamp 0..3）；
  `ShowSettings` 键位区按 `!MoveByMouse`、`SlashByKeyboard` 条件显示（C 两组都显示，D 显示无需键位）。
- **菜单**：主按钮合并「选曲 / 开始演奏 ▶」→ OpenSongSelect；Menu Enter → OpenSongSelect；`PlaySelected()` 必须 State==SongSelect。
  新增主菜单「新手教程」；HeroTag 改成 Button（Round raycastTarget=true，否则点不到）→ OpenSkinPicker。
  `ShowSkinPicker`（1/1 套 whale_default，PlayerPrefs `ll_skin`）；`ShowTutorial(page)` 4 页 + `StartTutorialPractice(mode)`；
  教程谱 `BuildTutorialChart()`（100 BPM/24 拍/15 notes/2 holds/1 pad，安全无虚空）。文字与截图见 QA_REPORT 8.9。
- **选曲** `ShowSongSelect` 重写：`RectMask2D` viewport + content 滚动（maxScroll 122）；`ScrollSongList`（滚轮在 GameApp.Update SongSelect case），
  `_songSortMode` 0 顺序/1 难度/2 曲名 + `_songSortDesc` 升降序，`SetSongSortMode/ToggleSongSortDir`；行含 128px 曲绘缩略图；
  右侧详情 400px 曲绘、数值、最佳成绩；难度按钮为当前歌曲的各变体。`ResetSongSelectPage` 只把 `_songScroll=0`。
- **难度谱**：原 3 个 JSON 都升级到 v2 format2 并成为最高难度：neon-warmup=High（3: Off/Low/High），lumen-leap=Max（4: Off/Low/High/Max），
  overclock-nebula=Max（4）。新增 8 个 JSON：neon-warmup-off/-low、lumen-leap-off/-low/-high、overclock-nebula-off/-low/-high。
  `SaveSystem.BuiltInIds` & `LumenLeapBuild.BuiltInChartIds` 扩为 11。数值：neon 1.0/2.5/4.5；lumen 2.0/4.0/6.5/9.0；overclock 3.0/5.5/8.0/11.5。
  子集通过按 index stride 2/3/4 取 notes，pads 保留，holds 保留；`LumenLeapBuild.ValidateContent` 已通过（118.1MB）。
  **重要**：8 张生成变体（除 3 张 base 最高难度外）地砖全部 `mask=248`(3..7 五列) 且 `fx='S'*11` 全实心——初始子集沿用 base 的缺列/fx 后
  多张 autoplay 踩空（overclock-high / lumen-low / overclock-low / lumen-off / overclock-off 实测失败），改成全实心后重跑 11 张；
  最高难度保留独木桥，high 保留额外连续跳板。
- **曲绘**：`Tools/generate_jackets.py`（Pillow，原创合成）→ `Assets/Resources/Art/jacket-neon-warmup.png`、`jacket-lumen-leap.png`、
  `jacket-overclock-nebula.png`（512²）；`LumenLeapBuild` 必需 art 列表已加 3 个名字。
- **地形**：3 张最高难度（原 base id 文件）rows 0..11 改成仅 `1<<5` 中列地砖（桥）；rows 12..15 恢复全五列（否则自动跑者在 hold 结尾提前去 lane4 会踩空）。
  `lumen-leap-high` pads + (98.25,4),(100.5,4)；`overclock-nebula-high` pads + (102.25,6),(104.5,6)。
  （曾把腾空区 note height 改2.45，但 autoplay 的 autoTargets 只收录 height<1.9 的音符 → overclock-high 会漏 lane4 beat106；
  最终把 lumen beat102 / overclock beat106 的 height 恢复 1.32，重跑分别 85/85 与167/167 V+。）
- **手感**：runSpeed 范围 0.5–3.0（LoadSettings + RunnerGame.Initialize）；地砖/顶面/落点标记/跳板箭头 z 尺寸 × `_runMul`（1.0×=1.94 方形）；
  一次性迁移 `ll_v4_runbase`：旧值 <1.0（用户旧方形手感约0.88）→新1.00×方形基准（确保打开就是1.00×）。
  StartHold 立即 `nv.go.SetActive(false)`；ResumeGame→`Runner.BeginResumeCountdown()` 3秒→3/2/1（sfx_count）+GO（sfx_start）→ResumeAudio；
  跳板宽度改为 `|dx| <= 1.94*1.2*0.5=1.164`（去掉 nearest==lane 限制）。
- **光剑** PlayerAvatar：背面 HandOffsetXBack=0.88（正面仍0.64），BladeScale 0.24（原0.20），BackRest=32，背面 swing 目标 ±72（正面 -34/34 不变）；
  每把剑子物体 Glow（Glow shader 新 Material，_Intensity=1.65，scale1.08–1.10）；背面 blade order18/19、glow19/20、trail16/17 < body20；
  FrontShowcase 时 blade21/22/glow22/23/trail24/25。`ApplyBladeSorting()` 每帧。`saber_check_idle.png` 为实窗证据。

### 验证（v4）
- `Logs/player_v4_selftest.log`: SelfTest PASS **62/62**；`Logs/player_v4_demo_neon.log`: neon-warmup 96/96 FC 1,000,000 rank V+；
  `Logs/v4_autoplay_summary.txt` 11 张难度批量 autoplay 结果（见最终交接/QA）。
- `Logs/player_v4_ui_tour*.log`（教程页/皮肤/选曲滚动排序/选难度）、`player_v4_tutorial_pause.log`（modeC 教程 + resumeCountdown tick 3/2/1/go）。
- 截图新目录 `Screenshots/unity_v4/`（最终 shots 另行重拍，shot_01…shot_09 覆盖 v2 旧名；tutorial_*、skin_picker_v4、songselect_*、saber_check_idle、tutorial_resume_*）。
- 测试时曾把 controlMode 改 2（教程模式 C）、SelectedChart 改 neon-warmup-off、ll_skin 写 whale_default；**最终收尾需恢复用户原 controlMode=1 / SelectedChart=neon-warmup（或用户最后设定）**，
  并在 `ll_skin` 留有 whale_default（仅占位无害）。

## 追加改动 5（v5 · 用户 23:51 的 5 点）

- `UiKit.MakeIconButton`: 取 `Label` 子 Rect，offsetMin/offsetMax 归零后 anchoredPosition=(0,6) 使其光学居中；
  `unity_v5/tutorial_00_modepicker.png` 实测 glyph centre (1240.5,97) vs button centre(1240.5,96.5) = 0.5px。
- `ShowTutorial` 重写为单页4整卡（无小按钮、无翻页），`UiKit.Round(card,...,true)` + Button + UiButtonFx，点整卡开始 `StartTutorialPractice(i)`。
- C 模式默认 J/L：`SettingsData.slashBlueC/slashRedC`、`SlashBlueKey/SlashRedKey`；SaveSystem ll_key_sb_c/ll_key_sr_c；
  GameUi SlotKeyLabel/GetSlotKey/SetSlotKey 按 controlMode==2 取 C 键；RunnerGame.LoadMoveKeys 用 SlashBlueKey/RedKey；B 仍 Q/E。selftest检查。
- **新互动教程**（取代旧4页）：
  - `BuildTutorialChart`: tutorial-basic, 128BPM*, 140拍, audioName="song_normal"(真实歌, 全程不中断), 18 note + 3 hold + 5 pads.
    holes: rows32..43 mask lanes6,7；rows52..63 mask lanes3,4,5；rows20..29 lane3='X',lane7='D'；rows64..69 lane3='U',lane7='X'。
    pads beats 45,49.5,52,54.5,57 lane5；notes 蓝68/70/72/74，红82/84/86/88，chords97/99/101（同格蓝+红），综合127双押/129蓝lane4/130.5红lane6；
    holds 111 len2 blue,115 len2.5 red,132 len1.5 blue。首 note beat68 → 开场/移动/地形/跳板说明时无音符。
  - `BuildTutorialCaptions()` 24 段（0..140 无空档），step/text 根据 `TutMoveHint()/TutBlueAction()/TutRedAction()` 动态
    （C=按 J/L 蓝/红刃）；`GameApp.Update` 在 State Playing 时 `UpdateTutorialCaptions()` 按 `Runner.Beat` 去重显示
    `Ui.Hud.ShowTutorialCaption(step,text)`；非Playing会隐藏并重置 index；`StartGame` 对非 tutorial chart 清 captions。
    `HudUi` 添加 `_tutRt` bottom-center 1520x136 (anchored bottom +108) 的字幕带（非 raycast）。
  - dev QA：`--tutorialshots=<dir>` → `_devTutorialShotsDir` + `_autoPlay=true`；`TutorialShotsRoutine` 内部
    `OpenTutorial()` 拍 modepicker → `StartTutorialPractice(2)` → 按 Runner.Beat 采样23拍点（Capture） → Result capture → Quit。
    `StartTutorialPractice` 现在用 `_autoPlay` 启动（正常无参数仍 false）；教程 autoplay guide 目标在 `BuildAutoTargets`
    （Chart.id tutorial-basic：beat1/21.9 lane7, beat24/31.8 lane4, beat34 lane5）。
    日志 `Logs/player_v5_tutorialshots.log`: caption 0..23 全到；`Runfinished chart=tutorial-basic ... perfect=21/21 ... rank=V+`。
- **平移砖**：fx 'X'：`TileView.Tick` 新分支（0.12s小抖 → sin平移 ±2.0 约1.8s → 缩到.62 消失）；ArtLib X颜色；RunnerGame 容许 'X'、
  ShiftMark quad、fx触发 beat 0.70*rowStep；编辑器第12工具「⇄ 平移砖/左右滑动」、计数 slide、青绿格与「↔ 平移」badge、tool==11分支。
  和 D/U 一样纯视觉（不动 Chart mask/HasTile）。
- 验证：`Logs/player_v5_selftest.log` **71/71**；`Screenshots/unity_v5/`(24张)；`--shots`旧流程与11张常规 autoplay 仍有效（这些改动不触及普通谱面路径）。
- 注意：测试 `--tutorialshots` 把 controlMode 设为2并存盘；已用注册表把它恢复 1(B)，SelectedChart 保持用户的 overclock-nebula。
  桌面自动化在本轮一度把焦点留在用户的 Edge 上 → 不要再用 `_unity_v2_key_check.ps1` 的桌面鼠标/键盘脚本；只用内部 `--tutorialshots`/`--shots`/logs。

## 追加改动 6（v6 · 用户 00:30 的 6 点）

- **选曲 UI**：`ShowSongSelect` 重写——title右同排排序（384.., y30）；上/下滚按钮改「▲回到顶部」「▼回到底部」并由 `ScrollSongList(±100000)` 到顶/底；
  viewport 56,200,848×628、rowH260/rowInner240、曲绘150；`ScrollSongList` 提示「滚轮位置…（左半屏任意位置）」；
  `GameApp.Update` wheel 仅在 `Input.mousePosition.x < Screen.width*.5f` 时触发（左半屏任意位置可滚）。
  底部：BackMenu 左下 (anchor0,0 x60,y32,240×64)；StartSelected 右下 (anchor1,0,-60,32,380×78)；Edit 在左上一点 (-460,34,270×70)。
  Detail 面板 x922,w952；cover 946,170,380²；info1350；难度按钮946,602,224步长/212宽62。旧右半边整体左移/右移重新排过，经 `unity_v6/shot_02_songselect.png` 验证。
- **颜色**：`RankColor` 优先级 V+蓝 > fullCombo→紫 > 白（V+=AP 1,000,000 蓝；全连但非AP 紫）。selftest 调整。
- **制谱器下落式 + 11轨**：`RedrawGrid` row=`viewRowStart + visibleRows-1-vr`；`LocateCell` 同；`UpdatePlayheadVisual` y 反算。
  最终 `ChangeZoom/SetViewToPlayhead` 用 viewStart=playRow-1；`EnsurePlayheadInView` 与预览跟随改为每次 desired=Clamp(playRow-1)
  有变化就 set+RedrawGrid（逐拍行向下滚，播放行固定在下数第二行附近）；新增 const EditorLaneCount=11，DrawGrid 固定画11列；表头1..11，中心6青标；默认 active lanes3..7，
  外6列「未启用」暗格，`ApplyToolAt` 检测 lane 超出当前 LaneMin/LaneMax 时 `EnsureLaneActive` 自动设 leftExtra/rightExtra；
  `_countsTop` 回退短文本，GridSub 长提示已放好。编辑器截图 `unity_v6/shot_03_editor.png`（top beat6→bottom0，11列）。
- **相机**：RunnerGame 初始化+跟随 ty `6.95f→7.40f`（+0.45）；look 仍1.32。
- **双押提示**：SettingsData.chordGlow default true、PlayerPrefs ll_chord_glow；UI按钮(x590,y606,272×30,font15)；
  `HasChordPartner` 同拍同列异色→ NoteView.chord/chordAura(glow_soft additive,5.4,order9)，Update 中按 chordGlow&&!holding SetActive，
  scale/颜色/alpha 脉动；关闭隐藏。selftest新增2。
- **验证**：`Logs/player_v6_selftest.log` 71/71；`Logs/player_v6_shots.log` overclock-high autoplay 167/167 1M FC V+，shot 在 unity_v6；
  `Logs/player_v6_tutorialshots.log` tutorial 21/21 V+ 蓝色，截图 unity_v6_tutorial；三者皆为内部截图/自动化，无桌面注入。
- 设置保存：本次测试用 `--tutorialshots` 暂时改 controlMode=2 → 之后已按测试前状态恢复 **controlMode=0 (A)**；
  chordGlow=1 写入（默认新设置）；SelectedChart 保持用户的 overclock-nebula-high。

## 追加改动 7（v7 · 用户 00:45 的 4 点）

- `HudUi`: TutorialCaption anchor/pivot center 0.5/0.5, pos(0,0),1520×136。字幕中心改到屏幕正中。
- 教程塌陷：`BuildTutorialChart` 不再预先挖掉 rows32..43 /52..63；开局全实心。`RunnerGame.UpdateTutorialCollapse()`（在 Update 算出 `_beat`/`_z` 后调用）：
  beat>=16 → CollapseTutorialTiles(32,44,3,5); beat>=26 → (52,64,6,7)。方法清 row.mask 位并复用 TileView 'D' Trigger (kind D, state0…)，有下坠翻转特效。
  `UpdateTutorialCollapse` 挂于 Update 主流程 `_z=…;`之后。字段 `_tutTilesCollapse1/2`。
- 教程练习配置延后：`TutorialRevealBeat(beat)` → 68/82/97/beat(111,115)/127；NoteView.revealBeat: root 初始 inactive，UpdateNotesVisuals 按 beat SetActive；
  UpdateHoldRibbon show 也检查 revealBeat。PadVisual.revealBeat=45；Build 里 arrow/halo SetActive(false)，UpdatePadVisuals 每帧按 beat 启用。
  （`RunnerViews.cs` NoteView/PadVisual 加 revealBeat 字段）。
- 加载：AppModels enum AppState.Loading (between SongSelect and Playing); GameApp.PlaySelected→StartCoroutine(LoadingThenStart)；
  GameUi.ShowLoading/UpdateLoading 实现全屏加载动画（曲绘、旋转点、进度条 760×12→fill、百分比、淡入淡出）；3.0s unscaled；Update case Loading break。
  New ParseArgs `--v7shots=` and `V7ShotsRoutine` (QA only) 捕获选曲居中/轮播/加载/倒计时/游戏共 11 张并 Quit。
- 选曲轮播：viewY=226（中心540），padY=314-rowInner/2=194，contentH=max(628,padY*2+(N-1)*260+rowInner)（n=3 ->1148, maxScroll520）；
  targetScroll=selIndex*260；`_songGroupsView`/`_songScrollTarget`；`UpdateSongScroll(dt)` exp平滑（GameApp.Update 每帧调）；
  ScrollSongList(delta)=上下切换选曲 StepSongSelection(±1)；SelectSongAtEdge(top) 首/尾曲绑定原 top/bottom 按钮；
  点击邻近卡片走 old Button onClick -> SelectChart → 新 ShowSongSelect target→平滑居中；排序后不重置 scroll。
- 验证：logs/player_v7_selftest.log 71/71；logs/player_v7_tutorialshots.log 有 tutorialCollapse x2 + tutorial 21/21 V+；logs/player_v7_shots.log v7 auto shots complete state=Playing；
  Screenshots/unity_v7/(11 shots), unity_v7_tutorial/(25 shots)。已恢复 selected=overclock-nebula-high、control_mode=0(A)；chordGlow=1。
  若要复测：`--v7shots=<dir> --diag`（会真的走 PlaySelected 3s 加载+自动开局；结束时改变选中曲目，测后恢复注册表）。

## 追加改动 8（v8 · 用户 09:41）

- `GameUi.PickChartPreservingDifficulty(groupCharts, current)` 保留换歌前难度；仅 current 为 Max 且目标无 Max → High；
  `DefaultChartForGroup` 变为它的 current=null 版本。已替换 `StepSongSelection`、`SelectSongAtEdge`、`ShowSongSelect` 的邻近卡片 picked。
  难度按钮 `SelectChart(dc)` 不变。
- selftest 71→76：使用 `SaveSystem.LoadAllCharts(true)` 按 songId 分组测 5 条（Max→有 Max 保持 / Max→无 Max→High / Low / High / Off 保持）。
  `Logs/player_v8_selftest.log` 76/76；新 dev `--v8shots=<dir>` + `V8ShotsRoutine`（6张图，实际调用 SelectChart/ScrollSongList/SongRow_0 Button.onClick.Invoke）：
  `Logs/player_v8_shots.log` 全部如预期；Screenshots/unity_v8/。
- 测后恢复 selected=overclock-nebula-high、control_mode=0、chordGlow=1。构建 errors=0 warnings=4。
- 注意：`--v8shots` 会改变选中难度并最终停在 neon-warmup-off，跑完要改回注册表 selected。 

## 追加改动 9（v9 · 用户 12:27 的 9 点）

- **倒计时**：`RunnerGame` `_countdownLeft=4f` (seconds) 不再 `4*_spb`; UpdateCountdown `remaining=_countdownLeft`, phase=floor(remaining) => 3/2/1/GO each 1s.
  DemoShots 计时改为 `4.0-.35+.5`, then `3.5`; V7Shots after loading `4.2s`.
- **设置文案**：`GameUi.ShowSettings` ModeHint 动态 “当前 X：...” ；移动键位标签 A/C共用；挥砍标签按 B/C (独立键位)；D 无需键盘。无逻辑变更。
- **结算**：`ShowResult` 整函数重写，fullscreen; 左侧 cover+title+diff; score/max combo; rank circle caption moved above (y148); 5 judgement cards TL x620+i243 y486 224x142；
  移除 accuracy百分比/combo score/notes total/msg；dim alpha1；`ResultData.isAutoplay` badge priority after isTest。
- **教程**：`GameApp.BuildTutorialChart` notes: blue69/71/73/75 red83/85/87/89 chord98/100/102 mix131(chord),133L4,134.5L6 hold114(2),118(2.5),136(1.5)；
  captions 新窗口见 `BuildTutorialCaptions`。`RunnerGame`: collapse at13 (rows38..49 lanes3..5), at23 (rows58..69 lanes6..7); reveal 66/80/95/110/128; padReveal38;
  tutorial guide 1→lane7,24.7→lane7,25.4→lane5; fx demo second loop rows74..79.
  验证日志 `tutorialCollapse beat=13` & `beat=23`, tutorial V+ 21/21.
- **平移砖**：`TileView.slideDir`；BuildWorld 按 mask 左右邻居决定；无空侧=0不动；dx=slideDir*(1-cos(t*4.8))；warn shake 0.024。说明文本已改。
- **谱面库**：AppState.ChartLibrary; GameApp.OpenChartLibrary/EditChartFromLibrary/NewChartFromLibrary/CloseChartLibrary; Ui.ShowChartLibrary/ScrollChartLibrary(state wheel & Esc);
  LabButton & EditSelected → OpenChartLibrary; ChartEditorController.BackToMenu → EnterMenu 后 OpenChartLibrary；`shot_03_library.png`。
- **导入**：new Assets/Scripts/Core/FilePicker.cs (GetOpenFileName), Assets/csc.rsp (2 absolute Unity module refs D:/Unity/2022.3.56f1/...), AudioManager.LoadAudioFileRoutine/IsFileAudio/HasClip, ArtLib.Spr file path;
  ChartEditor fields `_importAudioText/_importCoverText`; BuildLeftBar StatsBox 更小字(16)并加两个按钮 y86； `ImportSong/Routine`, `ImportCover`, `CustomAssetDir`, SafeAssetPart。
  调用外置 file dialog 无法无桌面自动点，UI/编译/路径已验，音频解码需用户人工点“导入歌曲”验证。
- **试听平滑**：`_previewFrac`, `PreviewLineRowsFromBottom=2`, `SetPreviewScroll(beat)`; RedrawGrid extra vr=-1 & `_gridVisuals.anchoredPosition`; clamp允许负行；SetViewToPlayhead/Ensure etc unchanged edit;
  `UpdatePlayheadVisual` includes frac & uses Palette.Cyan; StopPreview resets frac, start row=floor(playBeat/step)-1 & Redraw; StartPreview calls SetPreviewScroll; `RectMask2D` on gridContent。
  QA hooks `DevStartPreviewForQA/DevStopPreviewForQA/DevPreviewProbe`; logs lineY682.0 both / gridY moves。
- **AutoPlay**：model AutoRoutePoint [Serializable] class beat/lane/kind; ChartData.autoRoute/Valid/Error; RunnerGame.BuildAutoRoute/RebuildAutoRoute/ValidateAutoRoute; BuildAutoRoutePoints (was renamed via replace) uses stored route then static fallback.
  Fixed speed 12u/s when IsAutoplay; Remove old hardcoded tutorial guides replaced in builder. ChartEditor save rebuild+validate, button CheckAutoRoute, `_routeBtnText`.
  GameApp.AutoplaySelected validates before starting; LoadingThenStart(chart,bool); `_lastRunAutoplay` tracked; RetryRun uses it. ResultData.isAutoplay. SaveSystem.RecordBest guards. Selftest count 79.
- **QA**：`--shots` now covers library->editor->preview probes->settings->OpenSongSelect→AutoplaySelected→Loading→countdown→run→result; shots 12张 at unity_v9.
  `--tutorialshots` new run screenshots unity_v9_tutorial (25); logs player_v9_* ; tests run with user's prior selected lumen-leap-off, control=2 etc left intact.

## 追加改动 10（v10 · 设置页随模式显示键位）

- `GameUi.ShowSettings`：sliders y 增量 86→80；模式按钮 210×56 两行（A/B/C/D + 移动/挥刃设备说明）x=158+mi*219 top670；
  ModeLabel 636 / ModeHint730 动态「当前 X」；`needMoveKeys=!s.MoveByMouse`, `needSlashKeys=s.SlashByKeyboard`；
  KeyBindHint 仅在需要键盘键位时显示；keyY=758，KeyBindLabel / SlashBindLabel 动态模式名；鼠标功能显示「鼠标…· 无需自定义键位」；
  D仅 NoKeyNeeded。未改 SettingsData 存储：移动键 A/C 共用、挥刃 B/C 各自独立（现有功能）。
- 新增 dev `--settingsshots=<dir>` → `SettingsShotsRoutine()`（点击 Mode0..3 截图 + settingsProbe 日志 + 还原 originalMode，CloseOverlay 保存/退出）。
  证据 `Screenshots/unity_v10_settings/settings_mode*.png`、`Logs/player_v10_settingsshots.log`；`Logs/player_v10_selftest.log` 79/79。

## 追加改动 11（v11 · 导入修复先推 1af077b，随后剑/挥砍）

- FilePicker 重写为 PowerShell STA/WinForms helper（System.Diagnostics.Process, -EncodedCommand, stdout UTF8, filter 不改'|'），彻底绕开 Unity Mono GetOpenFileNameW 的 stack overflow/无窗口问题；
  dev `--filepicktest` + `FilePickTestRoutine`（1.5s 后调用 OpenFile 并打日志）；实际由外部 EnumWindows 找到 #32770 title LumenLeapFilePickTest 后 WM_CLOSE 验证。
- PlayerAvatar：根节点scale=.52/pos y1.2 被之前误当“无缩放”。手部像素 left178,338/right332,338→root-local x -.78/right+.76、y-.82；常量 HandOffsetXLeft .78,Right .76,Y -.82；
  BladeScale .30；ApplyBladeSorting always above body 24..29；trail Tip y5.72, startWidth1.45,time.22.
  new `slash_arc.png` + `_slashArcL/R`, `_slashArcTimeL/R`, `SlashArcDuration=.28`; `TriggerHand` sets timer0; `UpdateSlashArc` with glow; `ResetPose` clears; moved arc local to (0,.05) (root-local because root scaled).
  Autoplay: in TryJudgeCandidate successful branch call `_avatar.TriggerHand(nv.data.color)` before HitNote.
  `RunnerGame.DevTriggerSlash(color)` public QA hook; dev `--swingshots=<dir>` + `SwingShotsRoutine` captures menu hold, gameplay idle, blue a/b, red a/b.
  Screens `Screenshots/unity_v11_avatar/`; log `Logs/player_v11_swingshots.log`.
- Did NOT adopt DeepFish3D 3D model; repo/model only inspected outside git (workspace/_deepfish_ref/dafeiyu.glb), no current 2D/3D source removed. Can revert avatar file from git if effect judged poor.

## 追加改动 12（v12 · 编辑器上下滚动方向）

- `ChartEditorController.EditorScroll` step flipped (+3 on wheel up -> later/top); ScrollUp button ScrollRows(4), ScrollDown(-4); PageUp(+visible), PageDown(-visible).
  ToStartRow(0) / ToEndRow(MaxViewStart) unchanged.
- `EnsurePlayheadInView` now edge-follow for editing: if row > viewStart+visibleRows-1 -> viewStart=row-(visibleRows-1); else if row<viewStart -> viewStart=row; else return (blue line moves one row).
  Preview fixed-line SetPreviewScroll unchanged. Added `DevScrollProbe()` returning viewStart/topRow/playRow/lineY/beat.
- New dev `--scrollshots=<dir>` + `ScrollShotsRoutine`: opens editor, wheel up/down via EditorScroll, 15× NextBeat button clicks (captures at 1,5,13,14,15).
  Logs `player_v12_scrollshots.log`: initial lineY806→next1 744→next5 496→next13 0 (viewStart0 topRow13) →next14 viewStart1 topRow14→next15 viewStart2; wheelUp viewStart3 topRow16; wheelDown0 topRow13.
  Screens `Screenshots/unity_v12_scroll/`. Selftest79; build errors0.

## 追加改动 13（v13 · 本地素材目录 + 谱面包 .llchart）

- SaveSystem.CustomAssetsDir (persistentDataPath/CustomAssets, Directory.CreateDirectory)，GameApp.Start 调用 → 本地导入音频/曲绘的实体文件夹；ChartEditor.CustomAssetDir delegates.
- ChartPackage.cs: portable .llchart ZIP = manifest.json + chart.json (ChartData) + audio.<ext> + cover.<ext>; Export uses chart.Clone() and `package:` markers for custom file assets; builtin names unchanged. Import: validates, new `imported-<time>-<rand>` id/songId, extracts to CustomAssets (unique dest names), rewrites audioName/jacket absolute paths, RebuildAutoRoute, SaveCustom, no overwrite.
- UI: editor top right re-laid out: Undo(1380) Save(1450) Export(1520,w100) New(1624) Test(1694,w130) Back(1830,w66); Export button calls SaveChart(true), FilePicker.SaveFile, ChartPackage.Export, status message.
  Library: LibNew at -70; LibImport at -336 w234 (到 `_app.ImportChartPackageFromDialog`); LibBack at -582 w230; LibSub width1000. GameUi.SetChartLibraryInfo().
  GameApp.ImportChartPackageFromDialog: OpenFile `.llchart`, ChartPackage.Import, preload audio, reload library, show message.
- FilePicker refactored RunPowerShellDialog; SaveFile (SaveFileDialog). `--savepicktest` dev hook verified visible #32770 `LumenLeapSaveFilePickTest` at 5.7s, closed → empty, exit0.
- QA: `--packagetest=<dir>` dev hook. Log Logs/player_v13_packagetest.log: custom WAV+PNG roundtrip info=True audioRebased=True coverRebased=True decoded=True clipLength1.00 autoRoute=True count11→12; builtin exports audioRef=song_normal jacketRef=jacket-lumen-leap same=True. Cleaned imported QA chart & assets; CustomAssets folder exists empty; user's overclock-nebula.json untouched.
- `--shots` v13 → 12 screenshots unity_v13_package; only shot_03_library & shot_04_editor kept (new buttons visible). Selftest79; build errors0 warnings4 size119.2MB.

## 追加改动 14（v14 · 蓝线固定 / 滚轮只滚谱面）

- `ChartEditorController`: removed `PreviewLineRowsFromBottom`; add `FixedLineY=682f`, `MinViewStart`, `MaxViewStart`(derived from last valid beat alignment), `MaxPlayheadBeat`, `RowAtLine`, `SnapScrollToPlayhead()`, `JumpToBeat()`.
  `UpdatePlayheadVisual()` always anchor at -682 (no visibility calc). `SetViewRow` updates beat from RowAtLine; Nudge -> Snap+Redraw; ChangeZoom -> Snap+Redraw+UpdatePositionInfo; ToStart/End buttons -> JumpToBeat; EditorClick no longer sets `_playheadBeat` (uses clickedBeat for message); click/hover `LocateCell` compensates `_previewFrac*rowHeight`.
  `SetPreviewScroll` uses FixedLineY formula, clamps base to Min/Max; `StopPreview` resets frac only if was previewing, rounds beat, Snap; Init/LoadChart set viewStart=MinViewStart; Undo/Extend use Snap; RedrawGrid clamp Min..Max.
- QA extended ScrollShotsRoutine to add preview/idle start/run/stop, ZoomOut via button, ZoomIn restore. Logs player_v14_scrollshots.log: every lineY=682.0 from initial through wheel/next/preview/zoom; viewStart changes -2→1 (wheelUp playRow3) etc.
- Selftest: route check now skips notes+holds==0 blank user charts (route selftest skip); passes79/79 with user's Desultory Signals blank custom in Charts. User process (pid16676) was not closed; QA run from copy Logs/qa_v14_build with same data and no writes to their open chart.
- New screenshots unity_v14_fixedline. Build errors0 warnings4 119.2MB. 

## 追加改动 15（v15 · BPM 修改后仍放原曲）

- `ChartEditor.StartPreview`: useSong = !empty(audioName) (remove |bpm-sourceBpm| guard). `RunnerGame.SetupAudio`: same guard removal.
- `ChartEditor.ChangeBpm`: oldBpm/newBpm; StopPreview; set bpm; if audio: newLength from Audio.Clip.length*newBpm/60 else oldLength*ratio; round to rowStep; protect HighestAuthoredBeat()+4 step; update length/sourceBpm/EnsureRowBuffer; clamp beat/Snap; status text says继续原曲; else metronome.
- `SaveSystem.LoadFromFile`: for !builtIn call private NormalizeBpmChangedAudioChart: if audio and bpm!=sourceBpm, scale length by bpm/sourceBpm (min step*4, protect authored), sourceBpm=bpm, EnsureRowBuffer; logs `bpm auto-audio sync ...`. No disk mutation.
- QA probes additions: DevPreviewProbe `metro`, bpm, sourceBpm, lengthBeats, clip; DevScrollProbe bpm/sourceBpm/lengthBeats. ScrollShotsRoutine clicks BpmPlus1 at end.
- Log player_v15_scrollshots.log: sync 313.5→527.5; previewStart/Run metro=False; bpmPlus1 203 len530.5; all lineY682. user chart file unchanged (lastWrite18:50:18). selftest79. screenshots unity_v15_bpm_audio two kept.

## 追加改动 16（v16 · 跳板腾空时长自定义）

- PadData.airBeats; ChartData.PadAirBeats(p) fallback; IsAirBeat.
- RunnerGame BuildAutoRoute/ValidateAutoRoute/StartJump accept per-pad; removed _jumpAir.
- ChartEditor: `_padAirRoot`, `_padAirText`, `_selectedPadBeat/Lane`, FindPadAt/SelectedPad/ClearPadSelection/RefreshPadAirUI/AdjustPadAir/TrySelectPadAt/DevClickPadForQA/DevPadAirProbe.
  tool4 info box switches to pad airtime control (−/+ each .5; default .5–12), no selection edits jumpAirBeats default, selected pad edits p.airBeats only; placement selects new pad; right click/eraser removes; badge shows duration; landing tile auto ensure; autoRoute invalid flag set; Active toggled in RefreshToolInfo.
- GameApp `--padairshots=<dir>` + PadAirShotsRoutine drives real Tool_4 click, actual EditorClick via DevClickPadForQA, PadAirPlus clicks, tool clear, default +; log player_v16_padair.log values as QA report. Selftest PASS83/83 with 4 new checks. Screens unity_v16_padair (3 kept).

## 追加改动 17（v17 · 七项反馈）

- See README v17 section and QA 8.22 for details. Code touched: GameModels (musicOffsetMs, SlideData, slides, SlideAt, EnsureDefaults); RunnerGame (tutorial reveal show predicate, camera runMul removal + direct z-lock + AvatarBackViewOffset=.55, _musicOffsetSec clock/seek, UpdateTiles custom slide animation, DevCameraProbe/DevNoteStateProbe); ChartEditorController (preview speed/offset UI & logic, concise ToolDescs/font changes, slide control/fields/callbacks, hold two-click anchor & covering deletion, StartTestPlay noteCount includes holds, QA hooks/probes); RunnerViews TileView.slide.
- QA flags --v17shots=<dir> covers preview speed/offset, slide create/edit/delete, hold place/delete, hold-only test play, camera runSpeed1 vs2, tutorial post-hit states. `Logs/player_v17_qa.log`; selftest83/83; build errors0. Screens `Screenshots/unity_v17_all/` keep key frames.
- Known scope limits: hold is vertical same-lane only (start/end beat & lane of start; no diagonal end lane); slide per config is visual animation only (collision mask still initial lane, as legacy slide design). 

## 追加改动 18（v18 · 导入曲绘裁剪1:1）

- ArtLib: custom-file Sprite uses center square rect (legacy fix); added WriteSquareCover (center crop + bilinear resample to 512 PNG) and Forget(name). ChartEditor.ImportCover uses WriteSquareCover(src, CustomAssets/<id>_cover.png,512), Forget then Spr; status shows cropped dimensions. 
- QA `--coverqa=<dir>` + CoverQARoutine: logs legacy 680x633→sprite633x633, writes qa_cover_square.png 512x512 (520547 bytes), screenshot kept only `Screenshots/unity_v18_cover/coverqa_01_songselect_legacy_cropped.png`. selftest83/83. 
- No user data overwritten by QA; user reimports will overwrite only their own destination cover png via UI. 

## 追加改动 19（v19 · 预览时段/循环淡入淡出）

- ChartData.previewStartBeat/previewEndBeat + NormalizePreviewRange; EnsureDefaults/ChangeBpm/ImportSongRoutine/ChartEditor inputs; AudioManager manual range loop & envelope & DevPreviewProbe; GameApp `--rangeqa` RangeQARoutine.
- Default is full song [0,lengthBeats] when unspecified; ChartData stored in JSON and included in portable packages. Preview conversion includes musicOffsetMs.
- Fade in=min(.45s,30%len), fade out=min(.65s,30%len), base volume music*.52.
- QA log player_v19_rangeqa.log confirms editor values, invalid rejection, loop reset to start and volumes 0.062→0.437→0.296→0.166→0.437; selftest83/83; screenshots unity_v19_range 2.

## 追加改动 20（v20 · 金框外扩圈住曲绘）

- UiKit.AddOuterOutline(pad): calls existing AddOutline then expands rectTransform offsetMin/offsetMax by -pad/+pad. GameUi replaces cover outlines at loading/list-thumb/selected-jacket/result. pad 9 / 7. Fixes visible gold line inset issue after v18 square fill. QA coverqa screenshot unity_v20_coverframe; pixel check gold 753..1064/133..443 vs image756..1061/136..440. 

## 追加改动 21（v21 · 制谱器窄栏排版/缩放上限）

- ChartEditorController: RowHeights extended with88/104; left BuildLeftBar removed ScrollUp/ScrollDown & ZoomInfo and compacted all lower sections (see README v21); PositionInfo shortened+font16; SlideHint x224 w114; no-selection title "未选中". DevPreviewProbe now logs zoom/rowH/visibleRows. GameApp RangeQARoutine includes previewAt53 screenshot, ZoomIn×3 max check and no-selection slide screenshot (v19 audio-envelope assertions unchanged).
- QA screenshots `Screenshots/unity_v21_layout/` 3 key frames; logs `player_v21_rangeqa.log`, `player_v21_selftest.log` 83/83. 

## 追加改动 22（v22 · 开场曲/主菜单曲绘/编辑该谱面）

- New menu theme `menu_lumen_overture.wav` (32s seamless 120bpm) + Tools/generate_menu_theme.py. AudioManager menu theme source/route/probes (see README v22). 
- GameUi main menu: removed HowToButton, full-width Settings, CardJacket on selected card. GameUi song select: EditSelected -> "编辑该谱面", calls EditSelectedChartFromSongSelect. GameApp flag `_editorOpenedFromSongSelect` & property EditorOpenedFromSongSelect; EnterEditor resets; DestroyEditorAndEnterMenu routes ReturnToSongSelect when set. ChartEditor.BackToMenu only OpenChartLibrary when not returning to select.
- QA `--v22shots=<dir>` V22ShotsRoutine logs BGM routing/round-trip; selftest83/83; screenshots 5 unity_v22_menu_edit.

## 追加改动 23（v23 · 主菜单歌曲卡片更正移除）

- v22 添加的 ShowMainMenu CardJacket 及整张 SelectedChartCard 已删除（主菜单左下不再显示当前曲目卡片）。其它 v22 开场曲/无玩法说明/编辑该谱面流程不变。QA v23 log songCard=False cardJacket=False；selftest83/83；截图 unity_v23_no_card。

## 追加改动 24（v24 · 主菜单按键下移居中）

- ShowMainMenu 左侧按钮统一 y +170：Play -560、Tutorial/Lab -662、Settings -744、Quit -822；其余不变。QA logs player_v24；截图 unity_v24_menu_centered；selftest83/83。 

## 追加改动 25（v25 · 按钮与标题对齐 / 去标题底块）

- generate_art.py make_logo_and_icon no longer draws plaque; regenerated logo.png (1480×620) keeps glows/strokes/wordmark. GameUi ShowMainMenu x/width: BuildTag x194, Play x194 w428, Tutorial x194 w206, Lab x416 w206, Settings x194 w428, Quit x194 w428; y positions from v24 unchanged. QA v25 screenshot unity_v25_menu_align; selftest83/83.

## 追加改动 26（v26 · 预览时间段按秒）

- ChartData previewStartSec/previewEndSec replaces active beat fields; legacy beat fields migration in NormalizePreviewRange; PreviewDurationSec=lengthBeats*60/bpm. ChartEditor seconds inputs (74px font13; unit秒), callbacks renamed; AudioManager uses seconds directly (no BPM, no musicOffset). ChangeBpm/ImportSong full-range detection now seconds-based. QA logs player_v26_rangeqa; screenshots unity_v26_preview_seconds; selftest83/83.

## 追加改动 27（v27 · 位置显示整数拍+时间）

- UpdatePositionInfo: `第 {round(beat)} 拍 · {mm:ss.ff}` (audio time includes music offset; no row/试听中). DevPreviewProbe adds pos. RangeQA now jumps to row49 beat24.5 and logs pos; screenshots unity_v27_beat_time; selftest83/83.

## 追加改动 28（v28 · 去左右扩按钮/统计框 + 纵向进度条）

- ChartEditorController: removed ExtendLeft/ExtendRight buttons + `_extendLeftText/_extendRightText`; removed StatsBox/Stats/_infoStats; imports directly left panel y250; compacted sections up52. GridWidth1070; new ProgressRail x1086/y56/w20/h868 with Fill+Knob; UpdateProgressVisual hooked in UpdatePositionInfo; EditorProgressInput IPointerDown/IDrag → AcceptProgressPointer → JumpToBeat row snap. GameApp RangeQA logs layoutRemoved + DevProgressClickForQA(.25/.80). Screenshots unity_v28_progress; selftest83/83 errors0 warnings4.

## 追加改动 29（v29 · 拖动框选砖格）

- EditorGridInput IBeginDrag/IDrag/IEndDrag → EditorDragBegin/Update/End in controller; gold selection rect overlay; selection state rows/lane bounds, cleared on load/undo/preview/Esc; Delete/Backspace and right-click inside selection batch clear (single undo); click guards both drag-active and drag-end frame. QA v29 log selection 7x3=21 cells, injected clicks suppressed, right-click batch deleted 1 note (56→55) undo1; screenshots unity_v29_dragselect; selftest83/83.

## 追加改动 30（v30 · 选区批量应用笔刷）

- EditorClick left inside selection → ApplyToolToSelection; ApplyToolAt guarded by `_batchApplyingTool` so batch uses one PushUndo and one AfterChartEdited; pre-clear pads/slides/holds; eraser→DeleteSelectedCells. Selection persists after apply/delete for chaining brushes. Tool5 always resets fx S (+ClearSlideAt), tool6 ClearSlideAt. QA v30: blue notes 55→65 on 10 cells undo2; void region10→0gap6 notes59 undo3; solid same selection present6 undo4; screenshots unity_v30_batchapply; selftest83/83 errors0 warnings4.

## 追加改动 31（v31 · 主菜单按键放大/对齐）

- GameUi main menu: widths 520 centered x408; heights Play96 / Tutorial76 / Lab76 / Settings72 / Quit62; fonts 35/29/29/28/24; vertical tops unchanged. UiButtonFx hoverScale flag false on all 5 menu buttons. QA log size/center; screenshot unity_v31_menu_large; selftest83/83.

- v37: remove camera-ray sword push (true hand bone depth, no hair/body penetration); arms abducted ±55° in procedural run pose so hands/grips clear hair; constant-width sword prism; outward slash angles to ±128° instead of inward; HOLD emits SpawnShatter at start and on every 0.19s hold tick via HoldShatterPos; new FxManager.ActiveShardCount, RunnerGame.DevV37HoldProbe, GameApp --v37qa. QA logs v37 deepfishqa/swings/holdqa + screenshots v37; selftest83/83 errors0 warnings4.

- v36: Sword3D.cs + Blade3D shader replace sprite swords in gameplay with real 3D mesh swords, halo, grip/guard and TrailRenderer; PlayerAvatar LateUpdate drives windup→slash→return animation (AttackDuration .30) and camera-ray foreground placement; old SlashArc disabled in gameplay. DeepFish3DModel prewarms one shared GltfImport at GameApp.Start and adds ApplyProceduralPose run cycle (thighs ±35°, knees 8+56°, feet compensation, arms ±34°, spine7°, RunPhaseSpeed12.5) called after animation eval; rest local rotations restored when leaving Run. Cover = 2D only (FrontShowcase skipped in 3D Start); gameplay = 3D only, body2D disabled from first frame, no 2D flash. QA logs v36 deepfishqa/swings + screenshots; selftest83/83 errors0 warnings4.

- v35 PlayerAvatar.LateUpdate hand-bone attachment: blade blue/red follow DeepFish3D hand_l/hand_r after animation eval; FrontShowcase swaps targets to keep screen-left blue/right red. PushBladeInFront moves blade/slash-arc 1.45 world along camera ray to hand projection (same screen point) and scales by distance ratio so 3D depth doesn't occlude them. HudUi.ShowHold now clears previous judgement (no HOLD word; tail verdict unchanged). QA logs player_v35_deepfishqa/swings/judgeqa + screenshots unity_v35_*; selftest83/83 errors0 warnings4.

- v34 ChartEditorController two modes (SetEditMode; Tiles tools 5/6/4, Notes 0/1/2/3/9/10), TrySelectTileForFx + TileFxPanel (move/flyup/fall/flyin), TileEffectData[] tileEffects in ChartData, RunnerGame.ApplyCustomTileFx per-beat evaluation, notes per-2-beat divisions 4..48 with subgrid/snap/auto zoom and exact-beat tap/chord/hold clicks. QA player_v34_qa.log + Screenshots/unity_v34_editor; selftest83/83 errors0 warnings4. Tile effects visual only.

- v33: PlayerAvatar now attaches DeepFish3DModel; runtime GltfImport.LoadGltfBinary from StreamingAssets/DeepFish3D/dafeiyu_cc0.glb (CC0 base6 clips only, non-CC0 4 pruned by Tools/prune_deepfish_glb.py). glTFast material generator unusable in player build → remap 13 skinned meshes to DeepFishAvatar unlit shader + 9 extracted CC0 texture Resources by renderer.name. Sprite fallback until Ready; front yaw180, front scale3.885/localY-2.308, back4.08/-2.56; Sync maps Idle/Run→idle, Jump→jump, Fall→tilt, AnimSpeed freeze respected. No run clip (idle+bob/sway). Docs/DeepFish3D_NOTICE.md; QA unity_v33_deepfishqa; selftest83/83.

## 追加改动 32（v32 · 判定弹字去副标题）

- HudUi: removed _judgePoints and ApplyJudgementWord subtitle params; ShowJudgement(Great/Perfect/Good/Bad/Miss) and ShowHold display only the word, centered y=0. DevJudgementProbe + GameApp `--judgeqa` routine verifies all; screenshot unity_v32_judge; selftest83/83 errors0 warnings4.

1. **判定 / 计分**：`RunnerGame.V2Tier`（同格 ±60/100/160/180ms；相邻格内侧 1/3 线性收窄到 ±40/80/120ms，BAD 恒 ±180ms；
   超过 1+1/3 列宽拒绝；错色 `V2Demote` 降一级）；`RegisterJudgement` 统一计分（BAD 入 `_bad`、combo=0、acc=0 权重）；
   `ComputeV2Score = round(50000*maxCombo/total + 950000*acc)`，上限 1,000,000；HUD 每次判定重算。
   顺带修复：`Beat/Score/Combo/MaxCombo/PerfectCount/...` 这些对外属性原来没有绑定到私有计数字段（HUD 会读 0）。
2. **HOLD 状态机**：`state=3 holding`；起手键保持 + 1+1/3 列宽容差；松手/移开/坠空 → `FailHold` 只记一次 MISS；
   到 `beat+lengthBeats` → `CompleteHold` 结算一次；每 0.19s 单手续砍（`_avatar.TriggerHand`）；autoplay 自动按住；
   长条光带 `HoldRibbon` 在 `UpdateNotesVisuals/UpdateHoldRibbon` 里按 `passed..end` 收缩；长条起手只显示 HOLD 提示。
3. **HUD**：`HudUi.cs` 重写为 v2 版式 — 左上时间 + 曲目卡、右上 SCORE 卡、ACC + 连击分、进度条、顶中连击、
   右下计数含 **BAD**，删除左下操作提示；结算页 3 列统计（P/GREAT/GOOD、BAD/MISS/NOTES）+ 最大连击 / 连击分 / 50,000。
4. **设置**：新增「奔跑速度」滑条 0.60–1.60×（`SettingsData.runSpeed` → `ll_runspeed`，开局采样 `runMul`，不改判定）；
   删除镜头震动开关与全部 `_shake` 视觉；相机只做平滑跟随。
5. **倒计时 / 场景**：倒计时冻结 beat/camera/stageTime/角色动画（`PlayerAvatar.AnimSpeed=0`），只递减数字与 GO 音效；
   初始相机 = 起跑机位（不再摆动、GO 时无切镜）；倒计时开始前补 `IntroDeck`（r=-10..-1 的出发地砖，JS skipCountdown 时不补）；
   全局 z 乘 `runMul`（地砖/音符/长条/终点/相机 z/FOV）；统一 `V2OutOfTrack`（|x−最外列中心| > 1 列宽才掉）+
   坠落向外横移（地面 ±3.4、落点 ±3.1，`fallVx` 指数加速），角色按方向侧倒；`beginFall` 时先 `FailHold`。
6. **奔跑 8 帧**：`PlayerAvatar` 切 `fish_back_run_0..7`，16fps（`& 7`），`AnimSpeed` 可冻结。
7. **特效**：`FxManager.SpawnHit`（ring+闪+爆发粒子）删除，改 `SpawnShatter`：恰好 9 片碎晶（随机速度/旋转），
   重力 10.5、y<0.04 弹地衰减、0.56s 生命按 `life/maxLife` 淡出；命中仍保留光剑拖尾（沿用原细拖尾，未放大）。
8. **制谱器**：`ChartEditorController` 动态 `LaneMin..LaneMax` 11 列网格/表头/命中定位/悬停；顶栏「左扩 / 右扩 n/3」按钮
   （各 0..3，扩列给新列所有行补实心砖 & fx='S'）；新增蓝/红长条笔刷（`tool 9/10`，1 拍），`EnsureSolid` 覆盖长条全程，
   `RemoveNotesInCell` 同步删长条；统计/长条色条/撤销/保存（`noteCount` 含长条）与 JSON 导出一致。
   新建空白谱面 `format=2 / leftExtra=0 / rightExtra=0 / holds=[]`，行用 `ActiveMask/DefaultFx`；旧谱面仍由 `EnsureDefaults` 升级。
9. **重建 / 验证**：`Logs\build.log`: `Build result: Succeeded | errors=0`；`AdditiveFace.shader` 的 `v.uv` 编译错误修为 `v.texcoord`
   （否则出发箭头/终点光幕 shader 在 D3D11 下报错）。新增 `--selftest`（纯规则检查）用于构建后自检。

## 实窗验证证据（最终 exe，1536×864 窗口）

- `Logs\player_v2_run.log`：`--shots=...` 全流程 + 全曲 autoplay：
  `Runfinished chart=lumen-leap autoplay=True ... score=1000000 acc=1.0000 perfect=168 great=0 good=0 bad=0 miss=0 total=168 maxCombo=168 fullCombo=True rank=S`
- `Logs\player_v2_neon-warmup.log`：`perfect=96 ... total=96 ... score=1000000 fullCombo=True rank=S`
- `Logs\player_v2_overclock-nebula.log`：`perfect=331 ... total=331 ... score=1000000 fullCombo=True rank=S`
- `Logs\player_v2_selftest.log`：`[LumenLeap] SelfTest PASS 33/33`（判定窗口/相邻格收窄/错色/边缘阈值/分数公式）
- `Logs\player_v2_manual.log`：真实键盘 Enter → 开始 → 按住 D 滑出边缘：
  `Runfailed ... perfect=0 ... miss=1 total=168 ... rank=F failReason=滑出光轨边缘，坠入虚空`（miss 来自坠空时正在进行的 HOLD 一次 MISS）
- 截图 `Screenshots\unity_v2\`：`shot_01_menu / 02_songselect / 03_editor / 04_settings / 05_countdown / 06_hold /
  07_gameplay_a / 08_gameplay_b / 09_result`，以及真实桌面窗口截图 `manual_edge_fail_desktop.png`（标题「鲸跃光轨」、F 结算）。

## 复验命令

```powershell
# 重建（Unity 2022.3.56f1c1）
cmd /c D:\github\鲸跃光轨\BuildWindows.bat

# 纯规则自检（退出码 0 = PASS）
D:\github\鲸跃光轨\Build\Windows\LumenLeap.exe --selftest -logFile D:\github\鲸跃光轨\Logs\player_v2_selftest.log

# 全流程截图（自动退出；依次 menu→songs→editor→settings→countdown→hold→gameplay→result）
D:\github\鲸跃光轨\Build\Windows\LumenLeap.exe --shots=D:\github\鲸跃光轨\Screenshots\unity_v2 -logFile D:\github\鲸跃光轨\Logs\player_v2_run.log -screen-width 1536 -screen-height 864 -screen-fullscreen 0

# 指定曲目整曲 autoplay（出结果后手动结束进程）
D:\github\鲸跃光轨\Build\Windows\LumenLeap.exe --demo=overclock-nebula -logFile D:\github\鲸跃光轨\Logs\player_v2_overclock-nebula.log
```

## 已知事项

- `Build\Windows\LumenLeap.exe` 的文件时间戳不一定变（exe 壳内容相同），每轮重建更新的是 `LumenLeap_Data\...`；
  以 `Logs\build.log` 的 `Build result: Succeeded | errors=0` 与 `player_v2_*.log` 为准。
- `PlayerPrefs` 旧 `ll_shake` 键不再读取（无害残留）；`ll_runspeed` 默认 1.0。
- 三首内置谱面 JSON 仍是旧 4 轨源文件，加载时 `ChartData.EnsureDefaults()` 升级为 v2（notes+3、补 lane7、加 2 条教学长条），
  build 日志会打印 `notes=166 holds=2 ... lanes=5` 等升级后数字。

## v38 追加（2026-12-23）

### v39 追加
- Yellow Drag-like touch notes: ChartData.yellowNotes/YellowData {beat,x,height}; gold half-size views; no click → auto PERFECT if IsAutoplay or |playerX-x|<=1.15 at beat (till BadWindow), else MISS. _totalNotes and score include them; autoplay route adds nearest lane. Editor tool12 with compact 4-column note tools; click snaps to lane centre or seam; toggle/right-click/eraser removal; undo via PushUndo. Built-in test segments: lumen-leap-low 8.5..13.5, neon-warmup 48.5..66, overclock-nebula-low 8.5..13.5 (10 each, noteCount updated). QA --v39qa logs/player_v39_yellowqa.log + screenshots/unity_v39.
- Next queued ideas still pending: #2 multi-select copy/paste/mirror/repeat, #3 timeline light/background/tile-colour events, #4 triplet/quintuplet snap + BPM events, #5 waveform/A-B preview, #6 static chart validator, #7 batch tile FX. Git history blob rewrite still separately pending user approval.

### v40 追加（效率工具集）
- New partial ChartEditorAdvanced.cs (AdvancedPanel topbar button) + ChartValidator.cs + StageEventData[] stageEvents. Note drag selection now allowed at any subdivision; Ctrl+C/V/M, shift/rotate/repeat with full clip types (note, yellow, hold, pad, slide, tileFx, stage events) and undo.
- Snap modes (grid/prev-note/off), triplet=divisions6, quintuplet=10. Preview A-B loop, PlayCurrentBar, metro volume persisted. Waveform 340x62 drawn from AudioClip samples with beat lines and energy peak markers in Advanced panel.
- Stage events brightness/background/tilecolor applied in RunnerGame via ArtLib.ApplyStageLook / ResetStageLook. Showcase events added to lumen-leap-high (9), neon-warmup (7), overclock-nebula-low (9). durations saved/validated but no easing yet. Segmented BPM still not implemented.
- Validator with row numbers; v40qa covers valid+injected faults. Batch tile FX copy/jitter/reverse/clear on drag selection. QA logs player_v40_advancedqa.log; screenshots unity_v40; selftest89/89; build errors0 warnings1 size153.7MB.

### v41 追加
- Jacket rounded clip: ArtLib.RoundedCover + UiKit.AddRoundedCover; all four GameUi jacket frames use clipped cached sprite (selected 18/380, thumb24/150, load18/320, result18/420). Prevents square cover vertices leaking beyond 9-slice rounded outline. QA unity_v41 + v22shots, build errors0 warnings0 size153.7MB.

- ResultData: `IsComplete = finished && !failed` / `OutcomeLabel`; `RankFromScore(score)` only depends on score even when the run fell. GameUi.ShowResult adds gold `Complete` / red `Failed` status pill and keeps the score grade independent.
- Audio/custom chart transactions: `DecodeAudioFileRoutine` -> `SaveSystem.ReplaceFileAtomically` -> `AudioManager.CacheFileClip`; `CacheFileClip` releases the replaced AudioClip and `ForgetClip` removes QA/deleted entries. Failed imports leave the previous song/JSON untouched.
- ChartPackage hardened: bounded entries/uncompressed bytes/text/JSON/arrays and validates chart coordinates; failed imports delete created custom assets. PackageTest includes invalid-BPM and 33-entry rejection cases.
- DeepFish3D retries failed prewarm and PlayerAvatar falls back to the rear-view 2D body/blades in gameplay if the model fails. Owned runtime Materials/Sprites are destroyed in DeepFish3DModel/PlayerAvatar/Sword3D. LumenLeapBuild validates the GLB, 3D textures and 3D shaders.
- Portability: removed `Assets/csc.rsp`; `Packages/manifest.json` directly declares `com.unity.modules.unitywebrequest` and `com.unity.modules.unitywebrequestaudio`. P now resumes from pause just like Escape.
- QA flags: `--v38qa=<dir>` captures Complete+F and Failed+C results; `--packagetest` logs the guards; v37 QA doubles as 3D-missing fallback check when the built GLB is temporarily renamed. Selftest now covers outcome/grade separation, status colors, clip-cache replacement and atomic file replacement.

## v42 追加（2026-12-23）

- Tempo map: `ChartData.bpmChanges: BpmChangeData[]`; `NormalizeBpmChanges`, `TempoAtBeat`, `SecondsPerBeatAt`, `SecondsAtBeat`, `BeatAtSeconds`. All Runner timing and editor preview/wave/A-B/metronome paths use it. Advanced panel Card 6 edits base/segment BPM at the current playhead.
- Editor preview: `StartAutoPreview` calls `GameApp.StartEditorTest(chart, beat, autoplay=true)`, preserving test/no-score/return-to-editor behavior while autoplay drives movement and hits.
- Grid: integer beat labels are positioned at the actual note-icon slot centre for the active subdivision.
- Robustness: readable built-in covers for RoundedCover and cache eviction; yellow reachability/tile/selection/undo/batch; advanced active-lane/support/atomic shift/flyin reverse; validator Floor rows + yellow checks; wave texture cleanup; metronome last-bar loop; generator preserves yellow/stage/BPM layers.
- QA: selftest93/93; `player_v42_qa.log` verifies 120→180 tempo at beat8=4.000s and autoplay preview 2/2 perfect; package roundtrip includes bpmChanges; v39/v40 QA rerun passes.

## v56 追加（2026-12-24）

- Removed the top-bar `NewButton` and `TestButton`; right-panel manual test, Auto preview and F5 shortcut remain.
- Note icon Y centre is now the exact stored beat coordinate (`rowHeight * frac`) for normal and yellow notes. Beat labels share the same Y, hover is a short exact-target line. This removes the prior half-subdivision display/actual offset.
- `DeleteSelectedCells` filters notes/yellow/holds directly by selection beat interval × lane interval before handling pads/slides, so batch clearing cannot miss subdivided or free-snap notes.
- QA: `player_v56_qa.log` hover/icon centers 26/52/78 equal and notes4→0; v52/v54 regression logs pass; selftest94/94, build0/0.

## v58 追加（2026-12-24）

- Removed the jump pad's automatic `_avatar.TriggerHand(0)`; jumping has Jump pose/jump SFX/particles only, no attack unless a note is actually hit.
- `ChartData.tileColors` stores row/lane/colorHex overrides. Tile panel includes a draggable HSV spectrum picker; RunnerGame applies per-tile color via MaterialPropertyBlock to Body/TopFace. Package validation/roundtrip and chart generator preserve the layer.
- QA: spectrum active 168x110; #FF0000 applied/persisted and runtime body/emission/face red; jump `inAir=True attacking=False`; packageTest pass; selftest94/94 build0/0.

## v59 追加（2026-12-24）

- Result page: NEW BEST removed from left status badge and rendered as a dedicated gold `NewBestBadge` beside the large total score. Test/autoplay/full-combo badge behavior unchanged.
- QA: `player_v59_resultqa.log` newBest=True screen completes without exception; build0/0.

## v60 追加（2026-12-24）

- Added `ResultRevealAnimator`: full-screen transition immediately shows the final state (Complete / Full Combo / All Perfect / Failed) with no intermediate upgrade; after fade-out, result modules stagger in and score rolls from 0000000 to a zero-padded 7-digit target with cubic ease-out.
- Combo label changed to `MAX COMBO`. QA `player_v60_qa.log` verifies all four transition states and exact final scores; selftest94/94 build0/0.

## v61 追加（2026-12-24）

- Removed intermediate Complete→FC/AP upgrade state; Full Combo and All Perfect are shown directly from transition start. QA reads FC/AP already at t=.25.

### v43
- SongSelect declutter: row Counts label removed; SelBpm only BPM + duration; removed SelDiffLabel/SelDiffName (difficulty value kept, moved to left).
- GameUi.DifficultyColor: Off steel #93A6CB, Low green #58E6B2, High amber #FFB454, Max pink #FF5BAE; deterministic fallback for custom. Used for row/detail frames, stripes, covers, accents, difficulty buttons; unselected rows use same difficulty via PickChartPreservingDifficulty. Does not depend on song colorHex.
- Result: OutcomeColor(false) bright blue (0.30,0.66,1.00), OutcomeColor(true) Palette.Text white; ResultStatus moved to centre-top (780,40,360x68) with larger font32; accent-driven result elements use new colors. Selftest94/94, v43qa captures color states for four difficulties; screenshots unity_v43_*.

### v44
- DifficultyColor swap: High -> Palette.HotPink (1.0,.357,.682); Max -> #FFB454 (1.0,.706,.329). Off/Low unchanged.
- SongSelect header: replaced 3 mode buttons + text direction + current-sort hint with SortBy dropdown + SortDir rich-text ↑↓ button. SortBy opens SortMenuRoot with dismiss layer and three option buttons (默认顺序/按难度/按曲名, ✓ current); clicking option calls SetSongSortMode, closing by rebuild. SortDir toggles direction, active arrow cyan (#3EDCFF), inactive #7E90BA still visible. Desc line only groups.Count + " 首曲目". DevV44SortMenu/PickSort/ToggleSortDir/Probe QA hooks.
- QA: player_v44_colors.log: rgb high pink/max amber confirmed; UI sort mode title and desc tests via V43QARoutine; screenshots unity_v44_colors includes menu_open, sort_by_title, sort_by_title_desc; selftest94/94; build errors0 warnings0 size153.7MB.

### v45
- SortDir now shows exactly one arrow: cyan ↑ for asc, cyan ↓ for desc; same button click toggles via ToggleSongSortDir. SortBy dropdown unchanged. QA screenshots unity_v45_sort crop_up/crop_down; build 0/0, selftest94/94.

### v46
- GameUi partial EditDifficultyDialog.cs adds ShowEditChartPrompt (two cards: EditCurrentDifficultyButton, CreateNewDifficultyButton; Esc/Cancel/backdrop dismiss) and ShowNewDifficultyForm (name/value inputs, template summary, color preview, inline error, Back/Confirm). AppState remains SongSelect; GameApp.Update gates SongSelect input while IsEditChartPromptOpen.
- GameApp.EditSelectedChartFromSongSelect now opens prompt. EditCurrentDifficultyFromSongSelect preserves prior direct edit flow. TryCreateNewDifficultyFromSelected validates name 1-24 no control, value .1-99.9, duplicate per song group; clones current chart (copies songId/title/audio/jacket/BPM/notes/holds/yellow/pads/tiles/fx/events/tempo), new unique difficultyKey/id, stars, saves separate custom JSON, selects it, enters editor (_editorOpenedFromSongSelect true). Original unchanged, new best empty. Custom name colors deterministic and disjoint from builtin palette. Song-select chips/difficulty buttons wrap+bss-fit for 5+ difficulties.
- QA: --v46qa logs/player_v46_qa.log and screenshots/unity_v46; prompt open true SongSelect, form default 新难度 7.5, duplicate High rejected, QA 新难度 222333 value 9.8 created id lumen-leap-qa-222333 count13→14 in ChartEditor fromSelect true; source High still 6.5; back returns SongSelect selected new; test file cleaned true finalCount13. --v22shots updated to click EditCurrentDifficultyButton; selftest94/94, build0/0 size153.7MB.

### v47
- SongSelect difficulty buttons now solid fills using DifficultyColor (selected slightly lighter 8%, pale rim, bold dark label; unselected full difficulty color). Removed DiffHint small caption entirely. 5+ difficulty wrapping kept. QA screenshots unity_v47_colors; selftest94/94.

### v48
- Skin picker now two clickable cards (whale_default / whale_winter) with fish_portrait/fish_winter_portrait; EquipSkin persists ll_skin. Card/button clicks tested in --winterqa.
- Upstream winter wardrobe ported: DeepFish3D @5dd8e5e CC0 src/winter.js + winter-parts.js; 7 skinned parts (sweater, skirt, hat, bag, strap, bootL/R) baked into dafeiyu_cc0.glb via Tools/add_winter_outfit_glb.py on top of pruned base; new 2K JPGs tex_winter_{sweater,skirt,hat,bag,shoes}; same skin[0] 25 bones; DeepFish3DModel.ApplyAvatarMaterials maps them, SetOutfit hides original dress/hat/shoe_l/shoe_r + shows 7 winter renderers. Skirt COLOR_0 dye preserved. Main-menu cover still 2D initial by v33 convention.
- Winter weapon: Sword3D winterStyle=true -> BuildWinter (curved leaf-tip ice blade, blue-white core + aura, gold petal guard/blue gems/navy grip/gold tassel/ice fangs, ice-blue trail), both hands; default red/blue prism sabers unchanged. Reference image2 has no ready mesh; procedural approximation only.
- WinterSlashFx + Shaders/WinterSlash.shader: per-hand layered additive crescent (deep-blue outer/main/cyan-white inner/flecks), ~0.3s scale/rotate/fade, triggered by TriggerHand via PlayerAvatar; ticked each Update, reset in ResetPose; scene mesh bounds fixed (clamp sin, jitter). QA no NaN warning.
- QA: --winterqa screenshots unity_v48_winter; log v48 skinPicker clicks roundtrip, winterParts7, winterOutfit True, swordWinter True, slash L/R active; skin restored. --deepfishqa default regression exit0; SelfTest94/94; build 0/0 size173.4MB.

### v49
- Winter skin card portrait re-cropped from the user concept sheet as 590x590 -> 512x512 with padding (ink bbox x15..491 y22..511), all of the whale hat / pom-poms / bows now inside the rounded frame. Card titles no longer include the middle-dot separator: `冬装鲸鱼娘` / `初始造型 蓝发鲸鱼娘`. QA screenshots unity_v49_winter, player_v49_winterqa.log, selftest94/94, build0/0.

### v50
- Equipped winter now refreshes the 2D menu immediately: new transparent `fish_winter_idle_0.png` (from user three-view via Tools/prepare_winter_menu_sprite.py), PlayerAvatar `_winterLook` selects it in FrontShowcase, skips default swing frames, EquipSkin updates TagText via Ui.RefreshHeroSkinLabel. Menu stays 2D based on v33 convention. Label no middle dot.
- Front showcase handedness fixed for both skins: `_bladeL` blue is anatomical left (screen right in front, screen left from rear). Front rest/swing/2D slash arcs mirrored; default front blue +.760 red -.780; winter blue +.846 y-1.230 red -.922. Rear gameplay unchanged.
- Winter Sword3D: left #38ADFF right #FF425C; warm right aura/gems/ridge/trail and WinterSlashFx warm palette; max halfwidth .150→.072, thickness .050→.025; raised ridge mesh + 12 leaf-shaped shards + guard jewels/rim; trail start .45/time .29. BuildWinter is no longer double-blue.
- QA unity_v50_winter incl menu default/winter + cropped; player_v50_winterqa.log: menu probes positions/sprite/tag, tints=38ADFF/FF425C, slashWarm=False/True, parts7, slash active; build0/0 size174.4MB; selftest94/94. Default deepfish regression under temporary playerpref default passes & whale_winter restored.

### v51
- Menu winter 2D weapon art: new Resources/Art/winter_blade_{blue,red}.png 128x640 (Tools/generate_winter_menu_blades.py), full-height pivot 50/640; PlayerAvatar.ApplyMenuBladeSprites swaps _bladeL/R sprite + _glow sprite/mainTexture + trail tip on Awake and on _winterLook change, restores original blade_blue/red when back to default. Both still screen-right blue (character left) screen-left red (character right).
- Skin picker portrait really inside border: frame SkinPortraitFrame 330x330 at (85,14) holds outline; child SkinPortrait inset12 306x306 RoundedCover radius16. Old full 330 rect let black background peek beyond visible 9-slice border. v50 long desc shortened to two lines so it does not collide with equip button. QA unity_v51_winter; log menuAfterClickedWinter/default blueArt/redArt roundtrip; build0/0 size175.1MB; selftest94/94.

### v52
- ChartEditorController.NoteBeatAtLocal: grid snap `Mathf.Floor(raw/step + 0.00001f)*step` (was Round). Icons are centered in each slot; rounding at the icon centre returned adjacent beat (built-in beat8.0 row16 lane5 center raw8.07386 → 8.125) so visible notes could not clear. Applies to hover/placement/right-click/eraser.
- Added TryHitExistingNoteIcon(local,row,vr,lane,out beat) (matches drawn icon y, incl div<=4 legacy formula). Right-click notes: fallback after exact miss, remove stored beat, update exactBeat/shownBeat. Eraser tool3: use hitBeat as applyBeat before ApplyToolAt. Free-snap notes17.15 now clear.
- QA --v52qa: 56→55 after icon center; four slots 15.0/.125/.25/.375 add to59 then remove 4→55; eraser16.125; free17.15. v34 regression pass, selftest94/94, build0/0 size175.1MB. Screenshots unity_v52_clear. QA clones chart; user data untouched.

### v53
- Unified arms for both skins: DeepFish3DModel captures rest world quats and ApplyProceduralPose(mode,time,leftDirWorld,rightDirWorld) overrides arm/forearm/hand after clip (GLTFast local X flipped: left axis left, right axis right). Idle arms down/back/outward; sword aligned to actual shoulder-hand via FromToRotation. PlayerAvatar.HandSwingDirection: idle left232/right-52 z-.25; atk .30s u<=.10 raise left32/right148 z-.02 (instant), .10-.52 chop to left235/right-55 z-.48, .52-.62 hold, .62-1 recover. Drive & trail phases correspond. Logs verify directions.
- WinterSlashFx now moves in LateUpdate via Tick(dt, Sword3D.TipWorldPosition) after sword pose; Apply sets transform.position=_anchorWorld; no fixed torso position. Tip and anchor equal in frozen QA lines. TrailRenderer already tip-located.
- FxManager.SpawnShatter size .24+rand*.22 (was .14+.16); 9 shards. Realtime v53 screenshot shows larger stars.
- QA --v53qa freezes Time.timeScale=0 and uses DevV53SetAttackPhase (same HandSwingDirection) for both skins; screenshots unity_v53_combat; log player_v53_combat.log. Normal dynamic winterQA also exits0 clean. Selftest94/94, build0/0 175.1MB. skin restored whale_winter.

### v54
- Editor placement is now WYSIWYG. ChartEditorController stores pointer/hover exact beat after EditorPointerMove. RefreshPointerHover() recomputes from remembered local at RedrawGrid end, drag end, CycleSnapMode/DevV40SnapMode. EditorClick uses cached hover beat when active in same row/lane/vr. This fixes stale cyan slot after zoom/scroll/snap redraw.
- Selected-area note brush in Notes mode >4 divisions now preserves sub-slot: EditorClick passes subOffset=exactBeat-BeatOfRow(row) to ApplyToolToSelection(float); its loop calls ApplyToolAt(r,l,BeatOfRow(r)+subOffset). Previously selection branch bypassed exactBeat and wrote row-start notes (picture: highlight bottom -> note at top). Other tools unchanged. v30/v40 batch counts still work.
- QA --v54qa logs in Logs/player_v54_qa.log: zoom5 rowH104 div16 blank chart. hover centers 13/39/65/91, icons 15/40/65/90; beats15/.125/.25/.375 after click. After scroll active hover row30beat15.375->row27beat13.875 same topAbs761. Snap to previous:16.375 bottom ->16 bottom683 -> restore16.375. Selected single cell row31 lane8 click bottom now writes15.875 iconCenter90 vs hoverCenter91, selection retained counts5->6. selftest94/94, rangeQA +10 notes batch still, v52 clear59→55. Build0/0 175.1MB. No save changes.

### v55
- PlayerAvatar.HandSwingDirection is now 3D camera-aware: upRight from cam.right/up diagonal, sweep theta=pi*SmoothStep over u .10-.52 with dir=upRight*cos(theta)-cam.forward*sin(theta). Uses real depth toward rear camera at midpoint so visible over hat; rear projection near straight diagonal. Left upper-right->lower-left, right mirror. Idle/recovery unchanged. DevV55SwingProbe returns tip viewports. QA samples .10.. .52 at1536x864: L chord233px maxDev18.8px(8.1%), R chord235 maxDev25.8px(11.0%), vs old 203deg circle sagitta/chord~61%.
- WinterSlashFx reshaped from face-on crescent to straight tapered multi-layer afterimage aligned to swing diagonal (cam right*(sign)*.70 - cam.up*.714), still at live tip. Geometry AddStreak straight X axis symmetric taper; StreakAxisWorld logged. Winter screenshots unity_v55_planar_swing.
- Editor Auto speed: StartEditorTest(..., playbackSpeed); GameApp.StartGame optional playbackSpeed stored _lastRunPlaybackSpeed and passed Runner.Initialize; Retry preserves. RunnerGame._playbackSpeed clamps.1..1.2; dt*=speed; _speed=base*runMul*speed; music pitch= speed (StartMusicNow/Setup, fall multiplied); avatar.AnimSpeed=speed. Manual test/formal play default1. QA half .5 vs full1: pitch/anim/playback .5 vs1, worldRunSpeed4.254 vs8.508; 1.516s sampling beat rates1.080 vs2.131 ratio.507, z rates4.309 vs8.498 ratio.507. Logs/player_v55_qa.log. selftest94/94 build 0/0 175.1MB.

### v57
- Two root causes of editor click/visual mismatch after v56. (A) SnapScrollToPlayhead sets _previewFrac fractional in static editing (e.g .558) but RedrawGrid only shifted _gridVisuals when _previewing; hover/LocateCell always added previewFrac. Fix RedrawGrid anchoredPosition=(0,-_previewFrac*_rowHeight) unconditionally. (B) free-snap clamp hi-.0001 equals strict upper limit in NotesInRow -> excluded and drawn next row top. Fix NotesInRow canonical RowOfBeat(n.beat)==row; also RedrawGrid yellow filter, TryHitExistingNoteIcon, RemoveNotesInCell. Beat stored is unchanged/gameplay same.
- QA screen-space via WorldToScreenPoint transform centers (old numeric formulas were in mismatched frames): v57 Logs/player_v57_qa.log shows static frac.558 gridY-58; free clicks hover y175.7/159/142.4/125.8/109.1 equal new icon y; boundary hover100.8 ->14.4999 icon100.8; grid17.375 ->121.6 equal; boundary17 ->100.8 equal. Screenshots unity_v57_pointer_fix, zoom confirms diamond centered on cyan line. EventSystem disabled in QA so OS cursor cannot override. Selftest94, v56/v54/v52 regressions pass, build0/0 175.1MB. No saved charts changed. NoteIcon@beat naming + DevV57* probes retained for QA.

## v62 追加（2026-12-24）

- SongSelect right detail: removed `SelDiffNumLbl`/`SelDiffNum`; best score + accuracy (no text labels) move to the former difficulty number slot at x1348/y336, 46px difficulty colour. Removed `BestTag`/`BestNone`; max combo no longer shown here. `BestRank2` enlarged from 52px/140×64/y540 to 84px/220×104/y482. Bottom difficulty button such as `自定义 · 3.0` remains.
- Verification: v62 build errors0 warnings0; 1920×1080 `--shots` screenshots `Screenshots/unity_v62_songselect/v62_01_songselect_full.png`, `v62_02_detail_crop.png` show `965,455 · 96.36%` at old 3.0 slot, bigger V, no upper difficulty number, no line above grade. `SelfTest PASS 94/94`; v57 QA and v60 QA exit0 with no exceptions.

## v63 追加（2026-12-24）

- New `Assets/Resources/Audio/result_lumen_anthem.wav` (136 BPM D-major, 32 bars, 56.4706s loop) synthesized from scratch by `Tools/generate_result_music.py`: layered synth-brass motifs, pluck arps, bells, bass, full drums, pads, tom fills, risers/impacts/crashes.
- `AudioManager._completeTheme` loops the track at music-volume×0.78. `GameApp.NotifyRunFinished` starts it only for non-failed Complete results. Failed keeps existing lowered run-music path; leaving Result stops the new theme. `--v63qa` checks start, persistence, loop-wrap, leave stop, and failed no-start; selftest94/94; v60 regression pass; final build0 errors0 warnings.

## v64 追加（2026-12-24）

- HOLD heads no longer keep the BAD tier. `RunnerGame.HoldHeadJudgement(tier)` maps Perfect/Great/Good unchanged (after normal wrong-colour demotion) but any BAD-tier result → immediate MISS. `TryJudgeCandidate` uses it for `nv.hold != null`; `ProcessHand` calls `MissNote` instead of `StartHold` when a hold candidate is MISS. Ordinary tap notes still keep BAD.
- QA `--v64qa`, `Logs/player_v64_qa.log`: blue HOLD beat1 red-hand +120ms (old Good→BAD) → `holding=False bad=0 miss=1`; normal tap +170ms → BAD1; red HOLD beat4 blue-hand on-time → `holding=True holdKind=Great`; `SelfTest PASS98/98`, v63 result-music regression pass, build0/0. Screenshot `Screenshots/unity_v64_hold_judgement/v64_01_hold_bad_to_miss.png`.

## v65 追加（2026-12-24）

- Result music timing/loops/fade. Complete still starts the anthem from its 0s on the first Result frame (`NotifyRunFinished`) and is now verified through a real near-end `FinishRun` with autoplay (`--v65qa`).
- Failed no longer leaves Runner's quiet lowered run-music behind. Its final `AudioSource` clip/timeSamples/pitch (0.55× slowed) is handed to manager-owned `_failedTheme` in `NotifyRunFailed` on the same frame as Result; it loops at music×0.68 (previously about 0.15× and no loop). `--v65failqa` saw it playing on the first Result frame, still playing after1s, and wrap successfully.
- Both result sources fade with SmoothStep over0.45s on any exit via `FadeOutResultMusic()` (Update fallback + EnterMenu/ReturnToSongSelect/ReturnToEditor/StartGame/PlayMenuTheme/PlayPreview). dt is clamped to0.05s/frame so loading hitches do not skip the audible fade. Metronome-chart clip ownership is handed over until fade completes. Final build0/0; selftest98/98; v63/v64 QA regressions pass. Logs `player_v65_qa/failqa/v63qa/v64qa/selftest.log`, screenshots `Screenshots/unity_v65_result_music/`.

## v66 追加（2026-12-24）

- Result theme fade-in: `_resultFadeIn` in AudioManager, 0.45s SmoothStep from volume0 to target for both Complete and Failed. First Complete Result frame: `playing=True time=.000 vol=.000 fadeIn=True`; Failed: `vol=.000 fadeIn=True`.
- Animated Result exit: `GameApp.RequestResultExit(ResultExitKind)` is used by all 6 Result buttons and Enter/Esc hotkeys. It starts `Audio.FadeOutResultMusic()` and `ResultExitAnimator` on top of `_canvasRoot`: 0.45s exit phase (dark veil + outcome accent glow + crossing ±18° light blades + hairline + LUMEN LEAP mark), midpoint commits destination while fully covered, then 0.24s reveal fade. `_resultExitPending` blocks double activation/hotkeys; full-screen raycast veil blocks clicks.
- QA `--v65qa` / `--v65failqa` (logs `player_v66_qa.log` / `player_v66_failqa.log`): Completed fade-in mid .273 / final .655; exit 0.167s still `state=Result pending=True exit phase=exit t=.167 veil=.310` & audio fading vol.452; 0.467s `state=SongSelect phase=reveal alpha=1.0`, audio stopped; then exit=none pending=False. Failed same with Menu at .567s. `SelfTest PASS 98/98`; v63/v64/v60 regressions exit0; build0/0. New screenshots `Screenshots/unity_v66_result_fade/`.

## v67 追加（2026-12-24）

- All three original songs doubled: `Tools/generate_audio.py` beats 208/272/336 at same 112/128/150 BPM, tail2.4→4.8 so WAV total 116.2286/132.30/139.20s = exactly 2.0× v66. Old first-half harmonic layout retained; second half adds new chord slots, break/build/drop/final arc, `hook_final`, octave doubling and section dynamics envelope. Section RMS now shows audible lifts (e.g. Normal verse -10.7 → final -8.4; Hard verse -9.9 → final -7.6).
- All 11 built-in charts doubled via new `Tools/extend_builtin_charts.py` from f083eec baseline. First half untouched; second half reuses selected phrases + rows/pads, final mirrored/colour-swapped. Lengths 208/272/336. `generate_charts.py` now skips existing larger v67 charts (legacy short template guard). `SelfTest PASS98/98` includes rebuilt auto-routes for all; `Content validation PASSED`; final build0/0 size186.9MB. Full autoplay: neon-warmup-off total53, lumen-leap total344, overclock-nebula-high total344 all Complete/V+, result music starts.
- Local profile note: old persistent custom override `Charts/overclock-nebula.json` (168 beats, left/rightExtra3) shadowed built-in Max. Backed up to `_work/v67_userdata_backup/overclock-nebula.v66.json`, then extended same way to336 beats/684 notes preserving wide-lane config. No other custom file touched. Logs `player_v67_*`.

## v68 追加（2026-12-24）

- Creating a new difficulty is now an EMPTY chart. `TryCreateNewDifficultyFromSelected` starts from `SaveSystem.CreateBlankChart()` and only inherits song-level fields (title/subtitle/artist/audio/jacket/order/songId; base bpm/sourceBpm/bpmChanges; length/grid/jump-air/offset/preview/lane widths). `notes/holds/yellowNotes/pads/slides/tileEffects/tileColors/stageEvents/autoRoute` are zero-length; rows are all full ActiveMask tiles with default S fx. `bpmChanges` deep copy is `src.Clone().bpmChanges` (Unity JsonUtility cannot FromJson a top-level array); new id/key/difficulty/value/stars remain input-based and colorHex follows DifficultyColor(new difficulty name).
- UI copy in `EditDifficultyDialog` updated: empty-chart description, no templates; card lists what is NOT copied vs what timing/song fields are inherited.
- `--v46qa` (`Logs/player_v68_v46qa.log`): creating from `lumen-leap-high` (171 notes/12 pads) yields `notes=0 holds=0 yellow=0 pads=0 slides=0 tileEffects=0 tileColors=0 stageEvents=0 rows=556 fullRows=556 nonFullRows=0 bpm=128 length=272 lanes=5 audio=song_normal bpmChanges=0`; `allEmpty=True songKept=True`; source High untouched; temp file cleaned. Screenshots `Screenshots/unity_v68_blank_difficulty/`. SelfTest98/98, build0/0.
