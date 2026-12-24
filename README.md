# 鲸跃光轨 · LUMEN LEAP

> 双刃音游 · 踏光而行  
> 一款以 **Unity 2022.3 LTS** 构建的 Windows x64 节奏跑酷游戏：Q 版蓝发鲸鱼娘手持蓝、红两柄短光剑，在会消失的空中地砖上随 BPM 疾奔。

![Unity v4 实窗画面：背面视角 / 双光剑 / 实机赛道](Screenshots/unity_v4/saber_check_idle.png)

> **当前版本：v68（2026-12-24）**
> 下文的 v4–v67 是保留的历史迭代记录，其中涉及旧 HUD、旧角色、旧操作模式、旧评级、旧编辑器行为、旧曲长或旧配色的描述不代表当前行为；发生冲突时以本 v68 章节和文末当前说明为准。

## v68 创建新难度改为从空白谱面开始

- **修复**：`GameApp.TryCreateNewDifficultyFromSelected` 不再 `src.Clone()` 复制当前难度。现在从 `SaveSystem.CreateBlankChart()` 建立同曲新难度，**notes / holds / yellowNotes / pads / slides / tileEffects / tileColors / stageEvents / autoRoute 全部为空（0）**，所有行都是满砖、默认 `fx=SSSSSSSSSSS`（无缺口、无掉落/飞天砖、无跳板）。
- **保留的曲目级信息**：`title / subtitle / artist / audioName / jacket / songOrder / songId`、基础 `bpm / sourceBpm / bpmChanges`、`lengthBeats / rowStepBeats / jumpAirBeats / musicOffsetMs / previewStartSec / previewEndSec`、`leftExtra / rightExtra` 的轨道宽度；新 `id / difficulty / difficultyKey / difficultyValue / stars` 按用户输入生成，`colorHex` 按新难度名绑定。曲名、音频、曲绘不复制难度内容；BPM 与变速属于同一录音的时间基准所以沿用，其他谱面编写内容不会带入新难度。
- **UI 文案同步**：编辑选择框副标题改为「新建一张空白的难度」；右卡改为「新建一张没有任何音符的空白谱面。保留曲目信息，创建后进入制谱器从零编写」。新难度表单副标题改为「从空谱面开始，不复制当前 High 的音符」；信息卡从旧的「模板：当前 High」改为「空白谱面 · 沿用《…》的曲目与节奏信息」，明确列出「不复制：音符 / 长条 / 黄符 / 跳板 / 地砖与动效 / 演出事件」与「沿用：音频 / 曲绘 / 基础 BPM、变速 / 谱面长度 / 轨道宽度」。底部提示改为「这一步只会新建空白谱面；之后在制谱器里从零编写并保存。」
- **QA**（`Logs/player_v68_v46qa.log`，`--v46qa`，对 `lumen-leap-high` 6.5 级 171 notes / 12 pads 操作）：创建 `QA 新难度 234534` 9.8 → `v68 blankDifficultyCheck allEmpty=True songKept=True notes=0 holds=0 yellow=0 pads=0 slides=0 tileEffects=0 tileColors=0 stageEvents=0 fullRows=556/556 nonFullRows=0 bpm=128 length=272 lanes=5 audio=song_normal bpmChanges=0`；新难度在制谱器打开，截图 `Screenshots/unity_v68_blank_difficulty/v68_02_create_new_difficulty_form.png`（更新后表单）、`v68_04_editor_created_difficulty.png`（打开即空轨道），原 `lumen-leap-high` 仍 `notes=171 pads=12 holds=2 value=6.5` 未改动。返回选曲选中新难度；QA 清理临时文件成功。`SelfTest PASS 98/98`，最终构建 `errors=0 warnings=0` size=186.9MB。


## v67 三首原创曲与全部 11 张谱面加倍：情感递进重编

- **时长正好翻倍**：`Tools/generate_audio.py` 重编三首原创曲，音乐拍数 **104→208 / 136→272 / 168→336**，BPM 仍为 112/128/150；可玩时长 **55.7→111.4 / 63.8→127.5 / 67.2→134.4 秒**。尾音也从 2.4→4.8 秒，所以最终 WAV **58.114→116.229 / 66.15→132.30 / 69.60→139.20 秒，文件时长和大小均正好 2×**（19.6 / 22.3 / 23.4 MB，44.1 kHz stereo 16-bit）。
- **保留旧曲前半，续写第二段**：前半的和弦与乐句沿用 v66 结构，让原有谱面的前半仍与音乐对齐；后半不是简单重播，而是完整的新情感弧。整体加入 **二次 Verse → Build（加密军鼓/最后一拍 16 分 roll + Riser）→ 第二/第三副歌 → Breakdown 呼吸段 → Final**；新增 `hook_final` 更高音区的独立终章 Hook、Final 的八度 Pluck 叠加、额外反拍 Kick/开镲；`break` 更薄更安静，`final` 再抬一层。`render_song` 用分轨增益包络后处理：intro≈0.82、verse 0.84、build 0.84→1.02、break 0.78、final 1.08（双 0.16s 平滑，无台阶），实测段落 RMS 呈清晰阶梯，不再全程同样响。
  - **霓虹起跑 / NEON WARM-UP（112 BPM，C 大调，208 拍）**：原前半完整保留；第二段以 F–G–Em7 抬色、Am–G→C 的明亮回归，进入 C–G–Am–F 新副歌、G 的短暂屏息，最终 F–G–C 收束并以新高处 Hook 收尾。段落 RMS：intro -17.4 → verse -11.9 → build -10.9 → chorus -10.2 → break -14.8 → verse -11.9 → build -11.0 → chorus -10.2 → break -14.7 → **final -9.6 dB**；综合 -9.3 LUFS。
  - **鲸跃光轨 / LUMEN LEAP（128 BPM，D 小调→F 大调，272 拍）**：原前半保留；第二段从 D 小调的 F–C–Dm 重新上路，Bb–C–Dm 的 Build 推到 F–C–Dm–Bb 新副歌；Dm 的 Break 后，Final 用 **F–C–Bb–C** 的大调抬升与更高 Hook 结束，最后 Dm–Bb 的 Outro 回到余韵。段落 RMS：intro -15.9 → verse -10.7 → build -9.5 → chorus -9.1 → break -12.9 → verse -10.7 → build -9.8 → chorus -9.1 → break -13.1 → **final -8.4 dB** → outro -14.1；综合 -8.4 LUFS。
  - **超频星海 / OVERCLOCK NEBULA（150 BPM，E 小调，336 拍）**：原前半保留；第二段续写新的 Em–C–G–D Verse、C–D–B7→Em 的 Build/Drop2、Am→C 喘息、G–Am–B7 的爬升 Build，最后 32 拍 Em–C–G–D Final 换上更高 Hook、八度叠加与更密鼓组，E 的 Outro 平息。段落 RMS：intro -15.7 → verse -9.9 → build -8.9 → drop -8.3 → break -12.6 → drop2 -8.1 → drop3 -7.8 → break -12.3 → verse -9.9 → build -8.8 → drop2 -8.0 → break -12.5 → build -9.0 → **final -7.6 dB** → outro -12.7；综合 -7.1 LUFS。三首峰值 0.92、True Peak -0.7 dBFS，无削波/断音。
- **11 张谱面同步加倍**：`Tools/extend_builtin_charts.py` 从已提交 v66 基线（f083eec）读取全部 11 张：**前半 notes / pads / rows / holds 原样保留**，新增后半按音乐能量逐段选句续写，行内缺口、跳板 airtime 的 rows 与音符一起搬运；Final 采用 **轨道镜像（3↔6、4↔5）+ 蓝红换色** 的新副歌变奏，高难谱的黄色 Touch 只在未镜像的复制句里保留（避免半格舍入错位），舞台事件整段重复一次。最终谱面拍数：霓虹 208、鲸跃 272、超频 336。
  - notes 数：neon-warmup-off 24→51、-low 47→102、high 94→204；lumen-leap-off 42→86、-low 56→115、-high 83→171、max 166→342；overclock-nebula-off 83→171、-low 110→229、-high 165→342、max 329→684。pads 4→8 / 5–7→11–15，黄色音符 `lumen-leap-low` 10→20、`neon-warmup` 10→20；HOLD 仍为开场 2 条。
- **生成器与保护**：`generate_audio.py` 现为 208/272/336 拍及上述新和声/动态；`generate_charts.py` 的旧三模板构建器会检测到更大 `lengthBeats` 并跳过，避免误把 v67 长谱缩回；`Tools/README.md` 同步记录迁移脚本。
- **QA（v67 最终构建）**：Build 内容校验 `Content validation PASSED`，11 张 `Chart OK`（audio=116.2/132.3/139.2s，均为拍数2倍），`errors=0 warnings=0`、size=186.9 MB。`SelfTest PASS 98/98`（其中自动路线回归覆盖全部内置/自定义谱，含新 v67 长谱与全部 11 张路由）；实机完整 autoplay：neon-warmup-off 118s 到 Result `total=53 Perfect53 Combo53 V+`；lumen-leap `total=344` 全 Perfect；内置 overclock-nebula-high 141s 到 Result `total=344 Perfect344 V+`，`Runfinished` 后 `completeTheme start playing=True`（v65/66结算音频链路仍正常）。`--v65qa` 的实际 FinishRun 从开始拍100→204仍exit0，`--v65failqa` on song_easy now `length=116.229` 通过。详细日志见 `Logs/player_v67_selftest.log`、`Logs/player_v67_full_easy.log`、`Logs/player_v67_full_normal.log`、`Logs/player_v67_full_hard_builtin.log`、`Logs/player_v67_v65qa.log`、`Logs/player_v67_v65failqa.log`。
- **本机旧自定义 shadow 的处理**：用户持久化目录原有一份旧 `overclock-nebula` 自定义谱（168拍、宽轨设置）会覆盖内置 Max；已先把原文件备份到 `_work/v67_userdata_backup/overclock-nebula.v66.json`，再用同一 v67 迁移逻辑把它也扩成 336 拍/684 notes（保留 leftExtra/rightExtra=3），重新 `--selftest` 仍98/98。别的自定义谱没有被改写。


## v66 结算音乐起播淡入 + 退出小转场动画

- **起播淡入（Complete / Failed 都生效）**：`PlayCompleteTheme` 与 `PlayFailedResultTheme` 现在从 **volume 0** 起播，`AudioManager.Update` 用 0.45 s SmoothStep 在结果界面淡入到目标音量（Complete：音乐音量×0.78；Failed：音乐音量×0.68），完成后锁定目标音量；在淡入途中退出也会从当前音量平滑淡出。实测 Complete Result 首帧 `playing=True time=0.000 vol=0.000 fadeIn=True` → 0.15 s `vol=0.273` → 0.6 s `vol=0.655 fadeIn=False`；Failed Result 首帧 `playing=True vol=0.000 fadeIn=True` → 0.15 s `vol=0.238` → 1 s `vol=0.571 fadeIn=False`。
- **退出转场**：Result 页 6 个退出按钮（普通/试玩两套）与 Enter/Esc 热键全部改走 `GameApp.RequestResultExit(kind)`。点击后先锁定重复输入并启动新的 `ResultExitAnimator`：0.45 s 内（与音乐淡出时长一致）深色幕布压暗，结果对应色（Complete 蓝 / Failed 白）的柔光展开、两条交叉光刃从中心扫开、细光线伸展与 `LUMEN LEAP` 小字闪烁；到达 0.45 s 的幕布全黑中点才创建目标界面（Retry / SongSelect / Menu / Editor，重试/新一局/菜单主题在幕布后开始），随后用 0.24 s 淡出幕布揭示新界面，总时长约 0.69 s。全屏遮罩拦截鼠标、`_resultExitPending` 阻断热键与重复触发。
- **实测**（`Logs/player_v66_qa.log` / `player_v66_failqa.log`）：Complete 点选曲后 0.167 s 仍是 `state=Result pending=True exit=t=0.167 phase=exit veil=0.310 slash=0.462`、音乐 `playing=True vol=0.452 fading=True`；0.300 s 仍为 Result（未提前切页）；0.467 s `state=SongSelect pending=True exit=phase=reveal mid=True alpha=1.000`、音乐已 `playing=False vol=0`；约 0.69 s 后 `exit=none pending=False`。Failed 点主菜单路径同样：0.167 s 仍 `state=Result`、`vol=0.394 fading=True`；0.567 s 已 `state=Menu phase=reveal`、音乐已停；最终 `exit=none pending=False`。截图 `Screenshots/unity_v66_result_fade/v66_02_complete_exit_transition.png`、`v66_04_failed_exit_transition.png` 可见压暗中的交叉光刃幕布。
- **回归**：`SelfTest PASS 98/98`；`--v63qa`（含新淡入）、`--v64qa`、`--v60qa` 均 exit0；最终构建 `errors=0 warnings=0` size=177.8MB。之前 v65 已验证的“Result 首帧起播、Complete/Failed 双循环、离场淡出”均保留。


## v65 结算音乐起播时机、循环与淡出

- **Complete 真实流程验证**：用内置曲「Neon Warmup」测试模式从最后 4 拍自动跑完，经过真实 `FinishRun → _finishDelay → FreezeForResult → NotifyRunFinished → Ui.ShowResult`；Result 第一帧日志为 `state=Result waited=2.666 complete=playing=True time=0.000 vol=0.655 loop=True length=56.471 clip=result_lumen_anthem fading=False`，接着 0.6 s 时 `time=0.597`。即 **结算画面出现的同一帧，新曲从 0 秒开始响**；`.wav` 开头实测 0–10 ms RMS -10.1 dBFS，本身没有空白前奏。
- **Failed 起播**：此前失败后只是 `RunnerGame._music`（已经降调/压低到约 0.15 的游玩曲）留在后台自然播完：结算画面出现时没有独立的重新起播、不循环，音量也只剩约 0.11。v65 在 `NotifyRunFailed`（与 `Ui.ShowResult` 同一帧）把当前播放位置、降调后的 pitch（0.55×）的同一段 run track 交给 `AudioManager._failedTheme`，`loop=True`，结果界面目标音量=音乐音量×0.68（默认约 0.571），原 Runner 音源立即停止，因此 **与结算画面同一帧、同一段旋律续播且清楚可闻**。`--v65failqa`（强制真实坠落）：Result 第一帧 `state=Result waited=1.016 failed=playing=True time=0.624 vol=0.571 loop=True pitch=0.550 length=58.114 clip=song_easy fading=False run=playing=False`；1 s 后 `time=1.164` 仍在播；片尾前 0.25 s 切入后 0.65 s 自动回绕 `time=0.125 playing=True`。
- **两首均循环、退出淡出**：新增 `FadeOutResultMusic()`。离开 Result（主菜单、选择曲目、重试、返回制谱器、Esc/Enter）时不再硬切：`AudioManager.Update` 与各退出方法触发 0.45 s SmoothStep 淡出（按 0.05 s 为单帧步长上限，避免切页加载卡顿一帧把淡出跳完）；菜单主题和选曲预览可同时淡入，重试或新一局的新曲也照常启动，旧结算曲继续淡出到 0 再 Stop。实测 Complete 退出：`playing=True vol=0.616 fading=True` → 0.15 s 后 `vol=0.346` → 0.5 s 后 `playing=False vol=0`；Failed 退出：`vol=0.562 fading=True` → `0.364` → `playing=False vol=0`。无外部音频的节拍器谱也会把节拍器 clip 的所有权交给管理器，淡出结束才释放，不会在切页时提前销毁导致硬切。
- **QA**：`Logs/player_v65_qa.log`、`player_v65_failqa.log`、`player_v65_selftest.log`、`player_v65_v63qa.log`、`player_v65_v64qa.log`；`SelfTest PASS 98/98`；v63 结算/回绕/淡出与 v64 HOLD 回归 exit0；最终构建 `errors=0 warnings=0` size=177.8MB。实拍 `Screenshots/unity_v65_result_music/v65_01_complete_result_music.png`（All Perfect 转场首段即已播新曲）、`v65_02_failed_result_music.png`（Failed 转场首段已播降调曲）。


## v64 HOLD 长条不再有 BAD：BAD 档直接判 MISS

- **问题**：长条起手沿用了普通光块的 `V2Tier`，错色/偏差落入 BAD 档时会 `StartHold(_holdKind=Bad)`，到长条结束再记 BAD。用户反馈「长条没有 BAD；红剑砍蓝长条却触发 BAD」，因此 v64 把长条起手判定与普通单点分开。
- **规则**：`RunnerGame.HoldHeadJudgement(tier)` 对 HOLD 起手只保留 **Perfect / Great / Good**；任何 BAD 档（包括错色由 Good 降级、或原本就在 160–180 ms 的 BAD 窗）都直接返回 **MISS**。`TryJudgeCandidate` 对 `nv.hold != null` 使用该映射；`ProcessHand` 遇到 HOLD 候选为 MISS 时立即调用 `MissNote`，**不会进入 HOLD**。普通光块仍走原 `V2Tier`，BAD 保留。
- **未改变的部分**：长条错色仍按原规则从 Perfect→Great、Great→Good；如红剑正好在蓝长条拍点打中，仍为 Great 并开始长条（`holding=True, holdKind=Great`），不会误伤成 MISS。按住后松手/移开/坠空仍为整条 MISS。
- **v64 QA**（`Logs/player_v64_qa.log`，`--v64qa`）：规则探针 `P=0 G=1 Good=2 BadTier=Miss`；对内置 Low 蓝长条 beat1 用红手晚 120 ms（普通 Good 档 + 错色，旧版会 BAD）：`holding=False, good=0, bad=0, miss=1, combo=0`，holdViews 该条 `state=2`（立即 MISS，不进 HOLD）；普通单点晚 170 ms 仍记 `BAD=1`；red HOLD beat4 用蓝手正时：`holding=True holdKind=Great`、holdViews `state=3 kind=1`。实拍 `Screenshots/unity_v64_hold_judgement/v64_01_hold_bad_to_miss.png` 显示中央 **MISS**、右下 `BAD 0 / MISS 1`。`SelfTest PASS 98/98`（新增 4 条 HOLD tier 规则）；v63 结算音乐回归通过；最终构建 `errors=0 warnings=0` size=177.8MB。


## v63 Complete 结算专属音乐：光跃凯歌 / Lumen Anthem

- **新曲**：新增 `Assets/Resources/Audio/result_lumen_anthem.wav`（44.1 kHz 立体声 16-bit，9.5 MB，**136 BPM、D 大调、32 小节、56.4706 秒**）。它与通关/失败不同：更明亮、更激昂、层次更丰富，并作为完整循环在 Complete 后的结算界面播放。
- **编曲**：`Tools/generate_result_music.py` 从零合成，不使用任何外部采样。由 **D–Bm–G–A 大调和声循环** 驱动：三声部合成铜管主旋律（开场「号召」+ 高潮「颂歌」两种动机）、16 分音符琶音 Pluck、铃音闪烁、八度驱动 Bass、四拍底鼓/拍手/16 分踩镲、大鼓过门、Riser/Impact/Crash 与宽立体声 Pad；后半加入铜管八度加倍和更密的 High 层。中段保留一段较轻的呼吸段，再推向最后 8 小节大合唱。实测综合响度 -9.0 LUFS（位于 song_easy 与 song_normal 之间），RMS -11.52 dBFS，峰值 0.92，无声/破音断点；首尾做 4 ms / 28 ms 防爆音处理并首尾循环。
- **接入**：`AudioManager` 新增独立的 `_completeTheme` AudioSource（loop=true，音量=音乐音量×0.78），`PlayCompleteTheme()` 只在 `GameApp.NotifyRunFinished` 且 `!result.failed` 时由 **Complete / Full Combo / All Perfect** 结算调用。它不会影响 `NotifyRunFailed` 的现有行为：Failed 仍走原来的失败路径，不启动新 Complete 音乐。`AudioManager.Update` 在离开 `AppState.Result` 时自动停止；EnterMenu / StartGame / ReturnToEditor / EnterEditor / ChartLibrary / PlayPreview / PlayMenuTheme 也会即时停止，避免与菜单主题、试听、Retry 或制谱器预览叠播。
- **QA（v63 最终构建）**：`--v63qa` 日志 `Logs/player_v63_qa.log`：开始前 `playing=False`；调用真实入口 `NotifyRunFinished` 0.35 s 后 `playing=True time=0.341 vol=0.655 loop=True length=56.471 clip=result_lumen_anthem`；2.325 s 仍播放且结算动画结算为 `hero=Complete score=0965455 target=965455`；从片尾前 0.22 s 起播放后 0.7 s 已自动回绕 `time=0.527 playing=True`；离开 Result 后 `playing=False`；Failed 结算后 `playing=False state=Result`，确认没有启动 Complete 音乐。`SelfTest PASS 94/94`，v60 结算转场回归 exit0；最终构建 `errors=0 warnings=0`（第二次构建；初次导入新 WAV 的瞬时缓存告警在重建后消失）。
- 可独立试听的原始 WAV 在 `Assets/Resources/Audio/result_lumen_anthem.wav`；曲名“光跃凯歌 / Lumen Anthem”。


## v62 选曲详情右栏重排：最佳分数 / 准确率上移，放大评级

- **去掉上方难度值**：删除 `SelDiffNumLbl`（「难度值」）与 `SelDiffNum`（大号难度数）；谱面底部的难度按钮（如 `自定义 · 3.0`）仍保留，不改变切难度功能。
- **原 3.0 的位置换成绩**：有最佳成绩时，在 `(1348, 336)` 的位置只显示 `最佳分数 · 准确率` 两个数字（例如 `965,455   ·   96.36%`，46px、难度色），不再保留「难度值 / 最佳成绩 / 准确率 / 最大连击」等标签或 `最大连击` 字段；没有记录时该位置不显示数字，不出现旧的无记录提示。
- **放大评级、删除上方长行**：删除右栏原来的 `BestTag`/`BestNone` 行（即评级上方那行「最佳成绩…准确率…最大连击」）；`BestRank2` 从 52px / 140×64 / y=540 改为 **84px / 220×104 / y=482**，下缘与 y=602 的难度按钮留出 16px，不遮挡按钮。
- 验证：在 `BuildWindows.bat` 重建的 v62 实际构建上以 1920×1080 走 `--shots`，实拍 `Screenshots/unity_v62_songselect/v62_01_songselect_full.png` 与 `v62_02_detail_crop.png`；当前自建谱「Desultory Signals」右栏显示 `965,455 · 96.36%` 放大 V，难度值行和评级上方长行均已不见。构建 `errors=0 warnings=0`；`SelfTest PASS 94/94`；v57 制谱落点回归、v60 结算转场回归均 exit0，无异常。


## v61 结果转场直接显示最终状态

- 删除 Complete → Full Combo / All Perfect 的中间升级阶段：进入转场 0.25 秒内 Full Combo 已直接显示 `Full Combo`，All Perfect 已直接显示 `All Perfect`；普通通关仍直接 `Complete`，跌落直接 `Failed`。
- QA `player_v60_qa.log` 早段实测：普通 `Complete`、FC `Full Combo`、AP `All Perfect`、跌落 `Failed`；最终七位分数仍正确滚动。

## v60 结算转场与计分滚动动画

- **结果转场**：一进入转场就显示最终状态——普通通关 `Complete`、Full Combo 直接 `Full Combo`、All Perfect 直接 `All Perfect`、半路跌落 `Failed`，不再先显示 Complete 再升级。转场约 1.5 秒后淡出到结算页。
- **模块入场**：结算页标题/状态、曲绘信息、总分、评级、五张判定卡和底部按钮依次上浮并淡入（间隔延迟约 0.42 秒），未完成入场前按钮不可点击。
- **分数滚动**：总分统一为 7 位数字，从 `0000000` 开始用 ease-out 曲线先快后慢滚动约 1.35 秒，最终精确落在目标分（如 12345 → `0012345`，1000000 → `1000000`）。
- **文案**：最大连击标签改为纯 `MAX COMBO`。
- **QA**：`player_v60_qa.log` 依次验证 `Complete/Full Combo/All Perfect/Failed` 四个转场阶段及最终滚动值 `0012345 / 0800000 / 1000000`；`SelfTest PASS 94/94`，构建 errors=0 warnings=0。

---

## v59 结算页 NEW BEST 移到总分旁

- `ShowResult` 不再把 `NEW BEST · 新纪录` 放进左下角通用徽章；该位置只保留制谱工坊试玩、Autoplay 不保存、Full Combo 状态。
- 新纪录徽章 `NewBestBadge` 独立使用金色圆角样式，固定在总得分大数字右侧（`x=1132, y=226`），且仅在真实游玩刷新最佳成绩时显示。
- QA：`player_v59_resultqa.log` 用 `newBest=True` 渲染 Complete+新纪录页面并成功退出，无异常；构建 errors=0 warnings=0。

---

## v58 跳板不再误挥砍 · 地砖色谱换色

- **跳板只起跳**：删除 `RunnerGame.StartJump()` 中遗留的 `_avatar.TriggerHand(0)`。踩跳板现在只进入 Jump 姿态并播放 `sfx_jump`、跳板环/尘粒；没有点击音符时蓝红双刃都不会挥砍。QA `player_v58_qa.log`：起跳瞬间 `inAir=True attacking=False`。
- **地砖颜色**：`ChartData.tileColors: TileColorEntry[] { row, lane, colorHex }` 保存每块实心砖的颜色覆盖。地砖编辑面板新增「地砖颜色…」，打开后是可点击、可拖动的色相 × 饱和度色谱，带当前色块、`#RRGGBB` 读数、应用/恢复默认/关闭；编辑器网格同步显示该颜色。
- **游戏内渲染**：`RunnerGame.BuildWorld` 对配置过的地砖使用 `MaterialPropertyBlock` 单独染色砖体与顶面，不修改共享材质，也不会把其它地砖或舞台事件染色。`.llchart` 导入校验与导出往返支持 `tileColors`。
- **QA**：`player_v58_qa.log` 色谱面板 `active=True spectrum=168x110`，选择纯红后保存 `#FF0000`，运行时实测砖体/自发光/顶面均变红；跳板 `attacking=False`；`player_v58_packagetest.log` 地砖颜色往返通过；`SelfTest PASS 94/94`，构建 errors=0 warnings=0。

---

## v57 制谱器「点哪出哪」：修复静态拍线偏移与行边界归属

- **为什么 v54/v56 的测试会“通过”但实际还是歪**：旧 QA 用 `anchoredPosition` 公式算的悬停中心，对着另一套公式算的图标“行内中心”，两个数不在同一坐标空间。真实渲染时 `SnapScrollToPlayhead`/缩放会在非播放状态留下 `_previewFrac∈(0,1)`；`LocateCell` 与青色 hover 一直加这个偏移，但 `RedrawGrid` 只在 `_previewing` 时移动 `_gridVisuals`。结果编辑时指针/高亮在正确行，已画出的音符（以及整张网格图）却整体少偏了 `previewFrac×rowH`（最多一行，即 3–4 个细分槽），正好出现“线上点、上面显示”。**v57 修复：`_gridVisuals.anchoredPosition.y` 恒为 `-_previewFrac*_rowHeight`，静态编辑、缩放、首拍/下一拍与预览使用同一个分数行偏移；hover、图标、命中检测现在同源。**
- **行边界第二个洞**：自由拍在行底被 clamp 到 `hi-0.0001`，但旧 `NotesInRow` 用严格 `< BeatOfRow(row+1)-0.0001`，恰好把该值排到下一行，图标就画到上一行顶。**v57 修复：会员判定统一用 `ChartData.RowOfBeat(n.beat)==row`（含其 0.0001 容差）；普通/黄符绘制、图标命中与 `RemoveNotesInCell` 同规则。**存档里的 `beat` 不改写，游戏判定仍按同一 beat 走。
- **最终屏幕坐标验收（不是公式估算）**：新增 v57 指针固定测试用 `RectTransformUtility.WorldToScreenPoint` 取 hover 与每个 NoteIcon RectTransform 的真实中心像素。zoom5/rowH104/div16，静态 `frac=.558 gridY=-58 previewing=False`（正是以前会歪的条件）。自由拍五次点击：hover `y=175.7/159.0/142.4/125.8/109.1`，对应新图标同 y，逐像素相等。边界 `.999/.1.0` 两连点：hover `100.9/100.8`，新图标 `13.9995→100.9`、`14.4999→100.8`；边界后再点：`14.0→100.8`。切回等分网格：hover121.6→图标17.375→121.6；网格底边界：hover100.8→图标17.0→100.8。`Screenshots/unity_v57_pointer_fix/v57_zoom_edge_after_click.png` 可见菱形中心正压在青色指针线上。QA期间禁用真实OS指针事件避免覆盖模拟hover。
- 回归：`--v57qa` exit0，无异常；`SelfTest PASS94/94`；v56 align/batchClear、v54 subdivision placement、v52 icon clear 全部 exit0无异常；构建 errors=0 warnings=0 size175.1MB。用户已保存的谱面/偏好未被修改（v57 QA仍是临时空白谱`qa-v57`，不落盘）。

## v56 拍点坐标统一与批量清除修复

- **顶部清理**：删除制谱器右上角「新建」和「▶ 试玩 F5」两个旧按钮；右侧「从当前位置试玩 / 从头试玩 / 谱面预览（Auto）」和 F5 快捷键保留。
- **实际拍点 = 显示位置**：普通/黄色音符图标中心统一为 `rowTop + rowHeight × 子拍比例`，不再额外下移半个细分槽；拍号与同拍音符共用拍线，悬停改成精确拍点短线。保存的 `beat`、判定到达位置、图标中心和拍号现在一致。
- **批量清除**：`DeleteSelectedCells` 改为按选区 `[起始拍,结束拍) × [起始轨,结束轨]` 一次过滤普通音符、黄符和相交 HOLD，再按模式清理跳板/平移砖，不再依赖逐格旧槽公式。
- **QA**：`player_v56_qa.log` 四槽悬停/图标中心为 26/52/78px 完全一致，批量清除 `notes 4→0`；v52/v54 回归通过；`player_v56_selftest.log` 94/94，构建 errors=0 warnings=0。

---

## v55 3D 斜砍轨迹：沿视线的斜切面直线劈砍 · 直线刀光 · 编辑器 Auto 倍速

- **不再在屏幕 XY 平面上转半圆**：`PlayerAvatar.HandSwingDirection` 改用摄像机实际 `right/up/forward` 建立 3D 挥击平面。起手方向是相机平面内的右上/左上对角线（左 `a=R*.70+U*.714`，右镜像）；挥砍参数 `theta=π*SmoothStep`，方向 `a*cos(theta) - camera.forward*sin(theta)`。手臂在真实 3D 中沿含视深轴的斜切面划过（cos 走斜线、sin 只改前后深度，朝后视镜头近侧压过轮廓），从后视看投影是一条斜直线。左蓝仍右上→左下，右红左上→右下，`u≤.10` 保持瞬移起手，`.10–.52` 完成斜砍，`.52–.62` 收势，`.62–1` 回到原垂手后摆待机。所有皮肤共用。
- **直线化斜砍 QA（1536×864 视口实测）**：`Logs/player_v55_qa.log` 的 `DevV55SwingProbe` 采样两个手在归一化 `.10/.16/.23/.31/.39/.46/.52` 的实时剑尖屏幕位置。左侧投影弦 `233px`、相对弦最大垂直偏差 `18.8px=8.1%`；右侧弦`235px`、最大偏差`25.8px=11.0%`（旧版在XY平面直接转203°圆弧，半圆鼓包≈弦长61%，正是本次反馈的半圆）。`Screenshots/unity_v55_planar_swing/` 冻结帧可见：起手在右上/左上、中央斜线穿过帽沿/身形前方、落点左下/右下，三段在同一条斜线上。
- **特效也去掉月牙**：`WinterSlashFx` 把原来面朝镜头的半圆月牙 ribbon 改为多层沿真实挥击对角线的直刃残光（长轴世界方向左 `(-.700,-.671,-.244)`、右镜像 `(.700,-.671,-.244)`），仍用 `TipWorldPosition` 每帧贴在实时剑尖；三层渐细直带+两道并行碎光，不再出现半圆外轮廓。`Sword3D` 的剑尖拖尾因真实 3D 轨迹变成直线而自然成直线。
- **编辑器 Auto 预览继承当前试听倍速**：`ChartEditorController.StartTestPlay` 在 Auto 时把 `_previewSpeed` 传给 `GameApp.StartEditorTest → StartGame → RunnerGame.Initialize(playbackSpeed)`；普通手动试玩与正式游玩仍为1.0×。Runner 将 `_playbackSpeed` 同时作用于：音乐 `AudioSource.pitch`（含暂停/重试保留、掉落时乘原减速曲线）、每帧逻辑时钟 `dt *= _playbackSpeed`（谱面拍/流速/粒子/相机等同步缩放）、`_speed = Chart.RunSpeed * _runMul * _playbackSpeed`（人物实际前进速度同倍）、`PlayerAvatar.AnimSpeed = _playbackSpeed`（3D挥砍/跑步动画同倍）；`GameApp.RetryRun` 保存并复用该倍速。
- **Auto 倍速 QA**（`--v55qa`）：自动预览0.50×时 `playback=.500 audioPitch=.500 anim=.500 worldRunSpeed4.254`（同条件下基准1.00×为 `playback=1.000 pitch=1.000 anim=1.000 worldRunSpeed8.508`），实际1.516s采样内拍的推进 `1.080 vs2.131 beat/s`、角色Z推进 `4.309 vs8.498单位/s`，两路均约为基准的0.507（音频时钟帧采样抖动，速度属性精确为0.5）。`v55_07_editor_auto_half_speed.png` 为0.5×Auto实况。`SelfTest PASS94/94`，构建 errors=0 warnings=0 size175.1MB；实时冬装QA无Exception。无存档/倍速偏好改动（QA恢复原值）。

## v54 制谱器：点蓝色细分高亮格，音符贴图却跑到上方——高亮与实际落点统一

- **根因不止一处，现已一起修**：① 框选后左键点选区内格子仍走 v30 的「整行 × 整列批量应用」，`ApplyToolToSelection()` 不接收细分拍位，蓝刃笔刷全部落在行首——所以高亮在格子底部、图标却出现在顶部；② 青色 `HoverCell` 没有记住指针位置/当前拍高亮，滚轮滚动、缩放、改吸附模式或重绘后可能保留过期的旧位置。两者都会造成「看到的框和实际落点不是同一格」。
- **按看见的格子落点**：`ChartEditorController` 记住最后一次网格内指针 `_lastGridPointer` 及青色高亮对应的精确 `_hoverBeat/_hoverRow/_hoverLane/_hoverVr`；`EditorClick` 命中高亮区域时直接用缓存拍位，不再重新用可能不一致的输入推导。`RedrawGrid`、`CycleSnapMode`/`DevV40SnapMode`、拖选结束都会 `RefreshPointerHover()`，滚动/缩放/改吸附/编辑后高亮即时刷新到当前指针的格子。
- **框选内也按细分格**：音符模式的蓝刃/红刃/和弦笔刷在 `_noteDivisions > 4` 的选区内点击时，把点击的相对子拍偏移传给批量应用（`ApplyToolAt(r,l,BeatOfRow(r)+subOffset)`），选中格不再回退到行首；其它地砖/擦除工具和高级复制/镜像/重复仍保留原整格语义。
- **v54 QA**（`--v54qa`，`Logs/player_v54_qa.log`，空白谱/16细分/zoom5 rowH104）：四格 `.10/.35/.60/.85` 分别落 `15.0000/15.1250/15.2500/15.3750`，高亮中心与图标中心同在 `13/39/65/91px` 附近（±1–2px）。滚轮前后高亮仍 active，从 row30 beat15.375 刷新为 row27 beat13.875 同一屏幕Y761。吸附切到上一音符时高亮由底部 beat16.375 刷新到顶部 beat16.000，切回恢复16.375。**单格框选 row31 lane8 后点底部高亮**：旧行为会写15.5行首；现写 `15.8750`，图标中心90px落进高亮中心91px，选区保留、notes 5→6。`SelfTest PASS 94/94`；`--rangeqa` 仍 notes55→65 及后续 void/solid 回归通过；`--v52qa` 四细分槽清除仍 59→55 且全部清对。构建 errors=0 warnings=0，size=175.1MB。未写用户存档/谱面。

## v53 游戏内动作统一：双手下垂后摆 · 瞬移上方斜劈 · 刀尖特效 · 更大的碎裂音符

- **无打击待机**：3D 角色（默认/冬装共用）不再用旧动画抬臂，也不再把剑独立绕 Z 轴摆动；`DeepFish3DModel` 在
  `LateUpdate` 接替手臂链控制：两臂经肩→肘→腕都朝同一世界方向，剑 `+Y` 与该方向完全对齐
  （实测 idle 左臂/剑上方向 `(-0.613,-0.766,-0.192)`，右 `(0.609,-0.770,-0.190)`，肘偏差≈0.06）。双手在体侧斜向下、
  略向镜头后摆，两只手和直剑在身侧形成一条线。
- **瞬移举刀→下劈→回位**：每次 `TriggerHand` 的挥砍（0.30s）重做：0–0.10 归一化先瞬移到举刀位（左蓝剑在右上，
  右红剑在左上，朝镜头侧高举），0.10–0.52 加速从左/右上方向斜砍到左/右下，0.52–0.62 收势，0.62–1 平滑回到
  下垂后摆待机；同一帧内高亮/尺度脉冲随斩击升起再收回。`_atkL/_atkR` 完全独立，因此双押时左右各走自己的斜线，
  左蓝从右上到左下，右红从左上到右下（镜像）。待机/举刀/中段/落点最终实测方向写入 `player_v53_combat.log`。
- **打击/挥砍特效贴住剑头**：`WinterSlashFx` 不再固定在角色腰侧/背后的局部坐标。`Sword3D.TipWorldPosition` 提供
  实时剑尖世界坐标，每次 LateUpdate 在手臂与剑姿态算完后 `Tick(dt, tipWorld)`，弯月特效 transform.position 直接对齐
  该真实剑尖（默认双色光剑则由剑自带的 tip TrailRenderer 跟随）。冻结帧 QA：左中段 tip/anchor 均 `(-1.34,2.36,0.80)`，
  左落点均 `(-1.33,0.10,0.52)`；右中段 `(1.26,2.42,0.81)`，右落点 `(1.35,0.17,0.45)`。
- **音符碎裂更大**：`FxManager.SpawnShatter` 的 9 片水晶碎片单体尺寸从 `0.14–0.30` 提到 `0.24–0.46`（约 1.6 倍）：
  保留原弹跳/重力/淡出轨迹，只是更容易在远景读清。`v53_11_realtime_slash_and_large_shards.png` 是实际命中时
  的大块星形碎片与贴尖斩击。
- **统一验证**：`Screenshots/unity_v53_combat/` 含 `v53_01_winter_idle.png`、`v53_02/05_*_raised.png`、
  `v53_03/06_*_mid.png`、`v53_04/07_*_down.png`、`v53_08_default_idle.png`、`v53_09_default_both_raised.png`
  及对应 `crop_*`。`Logs/player_v53_combat.log`：冬装 idle 左/右臂向下后摆；`winterLeftRaised` 左臂
  `(0.814,0.579,-0.030)`、右仍下垂；`winterLeftMid` 左 `(-0.642,0.739,-0.205)`，`winterLeftDown`
  `(-0.670,-0.625,-0.401)`；右手 Raised/Mid/Down 为镜像。默认皮肤 idle / 双举方向完全相同。
  实时 `Logs/player_v53_dynamic.log` 另行跑通且无异常；`SelfTest PASS 94/94`；构建 **errors=0 warnings=0，size=175.1MB**。

## v52 制谱器：明明有音符却清除不掉——细分格点击命中的修复

- **原因**：音符模式（每 2 拍等分16）里，每个音符图标画在**细分槽中心**，但 `NoteBeatAtLocal` 用 `Mathf.Round(raw/step)` 取最近的槽边界。
  以第 16 行 / 轨道 6 的蓝块（beat 8.0）为例，右键点它图标正中心得到 raw≈8.07386；8.07386/0.125=64.59，
  `Round` 变成 65 → 得到 8.125，而不是 8.0；`RemoveNotesAtBeat(8.125)` 找不到 8.0 的音符，于是提示
  「这个细分格没有可清除的音符」，实际音符却还显示着。许多细分槽的图标中心都会这样向上/向下偏一格。
- **修复**：格子吸附改为 `Mathf.Floor(raw/step + ε)` —— 点在哪个细分槽的区间里就取那个槽的起点；图标中心
  （槽中心）自然命中该槽。悬停高亮、左键落点、右键清除与橡皮擦都走同一个修正后的定位。
- **自由拍 / 旧数据兜底**：关闭吸附时音符按连续小数拍存储，图标又画在槽中心，指针 raw 本就不等于 `note.beat`。
  新增 `TryHitExistingNoteIcon`：右键或橡皮擦先按正常吸附精确清；没命中时在同一格内找实际图标矩形覆盖指针的最近音符，
  按存储 beat 清除（例如 17.15 拍仍能删，状态也正确显示 17.15）。不会把所有左键放置都改成误吸已有音符。
- **QA**：`Screenshots/unity_v52_clear/v52_01_note_icon_before.png`（可见蓝音符）→ `v52_02_note_icon_after_rightclick.png`
  （蓝音符消失，状态「已清除第 8.00 拍 / 轨道 6 的音符（地砖保留）。」；`Logs/player_v52_clear.log` notes 56→55）。
  同一行同一轨连续放 4 个细分槽 15.000 / 15.125 / 15.250 / 15.375，逐个右键图标中心：59→58→57→56→55，四个全成功；
  橡皮擦左键（16.125）55→56→55；关闭吸附自由落点 17.15 后恢复网格右键 56→55、提示显示 17.15。
  v34 细分回归 `Logs/player_v52_v34_regression.log`：56→60 等分16 放点、切24 后 62 且最小间隔 .08333，同预期；
  `SelfTest PASS 94/94`；构建 errors=0 warnings=0，size=175.1MB。

## v51 主界面冬装武器同步 + 皮肤卡片不再越框

- **主界面冬装专属 2D 武器**：v50 主页虽然换了冬装立绘、左右手也纠正了，但手上仍是默认的白刃光剑。v51 新增
  `winter_blade_blue.png` / `winter_blade_red.png`（128×640，`Tools/generate_winter_menu_blades.py` 程序化绘制）：
  与 3D 冬天剑同语言的弧刃冰晶、明亮晶脊、边缘冰焰长条、金色花形护手、彩色宝石、藏蓝缠柄、金环与彩色流苏。
  装备/切换冬装时 `PlayerAvatar.ApplyMenuBladeSprites` 立即同时更换主页左蓝/右红两柄 SpriteRenderer、Glow 贴图和拖尾端点；
  切回默认立即恢复原 `blade_blue` / `blade_red`。主页仍是 2D 立绘。
- **卡片贴图不再超越方框**：v49 只缩了肖像内容，但方形图片 RectTransform 仍铺满 330×330，而九宫格描边实际画在其内侧
  约 4 个屏幕像素，所以黑底仍从橙框外露。v51 把肖像拆为 `SkinPortraitFrame`（330×330，只画圆角框）和其子级
  `SkinPortrait`（内缩 12：306×306，圆角16），实际像素暗底 bbox 从旧 x844..1107 变为 x854..1097，完整落在可见橙框
  x848..1103 内部。默认/冬装两张卡片一并应用；同时把 v50 变长的冬装说明收短为两行，不再压到按钮。
- **QA**：`Screenshots/unity_v51_winter/`：`v50_01_menu_default.png`、`v50_02_menu_winter.png`、`crop_winter_menu.png`、
  `crop_default_menu.png`（冬装主页可辨蓝/红金饰冰剑，正面仍为角色左手蓝、右手红）、`winter_01_skin_picker.png`、
  `crop_winter_skin_card.png`（圆角黑底完全内缩、两行说明与按钮不重叠）。`Logs/player_v51_winterqa.log`：
  `menuAfterClickedWinter ... sprite=fish_winter_idle_0 ... blueArt=winter_blade_blue redArt=winter_blade_red tag=冬装鲸鱼娘`，
  `menuAfterClickedDefault ... fish_idle_0 ... blade_blue/blade_red ... 鲸鱼娘`，以及原位坐标、`tints=38ADFF/FF425C`、
  `slashWarm=False/True`；构建 **errors=0 warnings=0，size=175.1MB**；`SelfTest PASS 94/94`。

## v50 冬装切换同步主页形象；前视持刃左右纠正；冬装双刃左蓝右红并收窄细化

- **换皮立即刷新主页**：修复 v48/v49 只在谱面 3D 生效的问题。新增透明 512px 前视立绘
  `Assets/Resources/Art/fish_winter_idle_0.png`（从用户冬装三视图前视抠出黑底，按原 2D 立绘同高摆正；
  `Tools/prepare_winter_menu_sprite.py` 可复现，原图在 `Tools/Reference/winter_girl_three_views.jpg`）。
  `PlayerAvatar` 在 `FrontShowcase` 下按当前 `SkinId` 切换 `fish_winter_idle_0` / 原 `fish_idle_0`，支持在皮肤面板中
  点卡片后主页立绘立即变化；`EquipSkin` 也会立即刷新右下角名字（`冬装鲸鱼娘  点击更换皮肤 ▸` / `鲸鱼娘  点击更换皮肤 ▸`）。
  主菜单仍保持 2D 立绘，不切回 3D 封面。
- **主页持刃左右修正**：游玩 3D 的蓝刃绑定 `HandLeft`、红刃绑定 `HandRight`，一直正确；错误出在 2D 前视立绘：
  前视时角色自己的左手在屏幕右侧，之前却把蓝刃放在屏幕左侧。现在 `_bladeL`（蓝）在正面时放屏幕右、`_bladeR`（红）
  放屏幕左，并镜像待机/挥砍角度与 2D 弧光；背面游玩视角维持屏幕左蓝右红。默认与冬装两套前视立绘均已验证。
- **冬装双刃一蓝一红**：左刀冰蓝 `#38ADFF`、右刀焰红 `#FF425C`；右手器的刃芯/宝石/护手内嵌宝石/柄上菱纹/光晕/拖尾与
  弯月斩击全部换成暖红，蓝色手的斩击维持冰蓝。手部绑定不变：左手蓝、右手红。
- **收窄 + 细化**：冬季刀身最宽半宽 `0.150→0.072`、厚度 `.050→.025`（约原来一半），更接近原轻剑的利落比例与参考长剑；
  新增凸起晶脊亮线、真正的尖叶形冰凌网格（边缘 10 枚 + 刀根 2 枚，替换原方块）、护手翼尖宝石、中央双层宝石与金色扣环、
  护手顶缘晶条、更细的三道缠柄冰菱；拖尾 `startWidth 0.63→0.45`、`time .32→.29`。护手仍为金色花瓣造型。
- **QA**：`Screenshots/unity_v50_winter/`：
  `v50_01_menu_default.png`（默认前视：蓝在画面右=角色左，红在画面左=角色右）、`v50_02_menu_winter.png`
  （换成冬装后主页立绘和右下角「冬装鲸鱼娘  点击更换皮肤 ▸」均改变）、`crop_winter_menu.png`、`crop_default_menu.png`、
  `winter_02_gameplay_run.png`、`crop_winter_gameplay_idle.png`、`winter_03..07` 斩击帧与局部图。
  `Logs/player_v50_winterqa.log`：menuDefault blue=0.760/red=-0.780，menuWinter sprite=fish_winter_idle_0
  blue=0.846/red=-0.922，tag 正确；`tints=38ADFF/FF425C`、`slashWarm=False/True`；7 冬装部件/模型/左手蓝斩/右手红斩均 active，
  无异常。构建 **errors=0 warnings=0，size=174.4MB**；`SelfTest PASS 94/94`；默认皮肤临时回归 `--deepfishqa` exit0，
  回归后已恢复用户当前选中的 `whale_winter`。`player_v50_deepfish_default.log` 记录 `outfit=whale_default`。

## v49 冬装皮肤卡片：头像完整收进圆角框，去掉标题里的间隔点

- 重新从用户冬装三视图裁切 `Assets/Resources/Art/fish_winter_portrait.png`（590×590 → 512×512）：左右、顶部留出黑边安全区，
  鲸鱼帽绒球/花结/双耳两侧不再贴边或被裁掉，头像完整落在圆角边框内部。冬装装备后的深色卡片依旧突出显示。
- 两张皮肤卡片标题去掉中间间隔点：`冬装鲸鱼娘`、`初始造型 蓝发鲸鱼娘`（不再显示「冬装 · 鲸鱼娘」）。
- **QA** `Screenshots/unity_v49_winter/winter_01_skin_picker.png` 可见头像完整内缩、标题无点；`Logs/player_v49_winterqa.log`
  卡片点击 roundtrip、冬装 7 部件、冰晶双刃与斩击均通过，`SelfTest PASS 94/94`；构建 errors=0 warnings=0，size=173.4MB。

## v48 冬装鲸鱼娘皮肤 + 蓝金冰晶双刃 + 蓝焰弯月斩击

- **冬装皮肤实装**：角色皮肤面板改为两张可选卡片（初始造型 / 冬装鲸鱼娘），点卡片或卡片内按钮装备；
  装备写入 `PlayerPrefs("ll_skin") = "whale_winter"`。进入谱面后 `DeepFish3DModel.SetOutfit()` 显示冬季毛衣、格纹裙、
  毛绒鲸鱼帽、斜挎包、肩带、左右靴共 **7 个蒙皮部件**，并收起原 `dress / hat / shoe_l / shoe_r`；脸、头发、尾巴等基础
  模型沿用同一副 25 骨骼。初始 `whale_default` 的蓝/红双光剑与 3D 外观保持不变。主菜单封面仍按早前约定保留 2D 初始
  立绘，冬装显示在皮肤卡片与谱面内的 3D 角色上。
- **模型来源**：冬装来自上游 `Tianhang-Cheng/DeepFish3D` 同 commit `5dd8e5e` 的 `src/winter.js` + `assets/winter-parts.js`（CC0）。
  上游是用 JS 在网页端拼装蒙皮网格，本项目把 `sweater / winterSkirt / hat / satchel / strap / boot×2` 烘焙进现有
  `dafeiyu_cc0.glb`，新增 7 个蒙皮 mesh/node；5 张冬装贴图（2K 毛衣/格裙/帽，1280 包/靴）放入
  `Assets/Resources/DeepFish3D/tex_winter_*.jpg`。构建脚本 `Tools/add_winter_outfit_glb.py`；来源与许可见
  `Docs/DeepFish3D_NOTICE.md`。皮肤卡片缩略图由用户提供的冬装三视图裁切为 `fish_winter_portrait.png`。
- **图2 武器**：参考图是设定图、没有可直接导入的模型/贴图，因此按图在 Unity 里程序化做出冬季专属双刃：
  弧线收尖的冰晶弯刃、金色花形护手、藏蓝缠柄、金穗、沿刃冰棱。v48 初版为两柄浅冰蓝；v50 按反馈改为**左蓝右红**、收窄并增加脊线/冰棱/宝石细节，红色手的刃光与斩击同步为焰红。默认皮肤仍是原蓝/红两柄等宽光剑，图2 武器只在冬装时替换。
- **左上角挥砍特效**：新增 `WinterSlashFx`（`Assets/Scripts/Game/WinterSlashFx.cs`）与 `WinterSlash.shader`：
  每只手触发斩击时生成四层叠加的弯月笔触网格（深蓝外墨、蓝青主月、青白高光、分离冰屑），顶点色渐变 +
  `ZTest Always` 叠加发光，在 0.30s 内放大、旋转并淡出；左右手朝向镜像，蓝/红键都会触发。
- **QA**：`Screenshots/unity_v48_winter/`（`winter_01_skin_picker.png` 两卡与冬装装备态；`winter_02_gameplay_run.png`
  冬装 3D；`winter_03..07` 左右手斩击帧；`crop_winter_slash_b.png` 为斩击局部）。`Logs/player_v48_winterqa.log`：
  卡片点击 default→winter→default→winter 生效；`winterOutfit=True, winterParts=7, navyParts=4, swordWinter=True,
  slashFx=True/True`，左右 slashActive 均出现 True；无异常/无 NaN 网格。构建 errors=0 warnings=0，size=173.4MB；
  `SelfTest PASS 94/94`。默认皮肤回归 `--deepfishqa` exit0（`whale_default`，模型/跑姿/原双剑均正常）。

## v47 难度按钮改为对应颜色的实心按钮；删掉下方小字提示

- 选曲右侧四个难度按钮改成**实心难度色**：Off 钢蓝灰、Low 薄荷绿、High 玫红、Max 琥珀橙；文字改深色以保证对比度。
  当前选中项略提亮、浅色描边并加粗，未选中项也保持各自难度色的实心填充。
- 删除难度按钮下方的整行小字「每个难度有独立谱面与最佳成绩；切换难度会立刻试听对应 BPM 的曲目。」；
  5+ 难度时的自动换行与缩字保留。
- **QA** `Screenshots/unity_v47_colors`（High 选中：四块实心色按钮齐全、小字已消失）；`Logs/player_v47_colors.log`；构建 errors=0 warnings=0、size=153.7MB。

---

## v46 编辑该谱面先弹选择框：编辑当前难度 / 创建新难度

- **先弹窗**：选曲界面点「编辑该谱面」不再直接进编辑器，而是弹出标题《编辑该谱面》的选择框：
  - 左卡「编辑当前难度」：显示当前 `High · 6.5`，打开原谱面修改，保留音频/曲绘/已有成绩，返回选曲时仍选回该难度。
  - 右卡「＋ 创建新难度」：进入创建表单。
  - Esc / 取消 / 点击遮罩关闭；弹窗打开时 Enter/Esc/滚轮不会穿透触发开始游戏或换曲。
- **创建新难度表单**：输入「新难度名称」与「难度值」（0.1–99.9，名称 1–24 字符）；默认以当前难度整张谱面为模板
  （音符 / 长条 / 黄符 / 跳板 / 地砖与动效 / 演出事件 / BPM 与变速 / 音频 / 曲绘全部复制）。
  实时显示按名称绑定的配色；同曲目下重名（如 High）会拦住并红字提示。`创建新难度并进入编辑` 会：
  校验 → 克隆并生成独立 id / difficultyKey → 写入单独的自定义谱面 JSON → 选中新难度并直接进入制谱器。
  原难度文件、名称、难度值保持不变；新难度有独立最佳成绩；返回选曲时自动选中刚创建的难度。
- **新增难度后布局不溢出**：选曲行里的难度 chip 与右侧难度按钮自动换行并缩放文字，5 个以上难度不再挤出屏幕。
  自定义难度名称使用与内建 Off/Low/High/Max 不冲突的独立确定性配色。
- **QA** `Logs/player_v46_qa.log`：`editPrompt open=True state=SongSelect`；表单默认 `新难度`/`7.5`；
  重名 `High` 被拒 `✕ 这首歌已经有「High」难度了`；合法 `QA 新难度` + `9.8` →
  `newDifficulty id=lumen-leap-qa-… name=QA 新难度… key=qa-… value=9.8 from=lumen-leap-high`，
  进入 `ChartEditor editor=True fromSelect=True`，曲库 `13→14`，保存文件存在，原 High 仍 `6.5`；
  返回 `SongSelect selected=<新 id> sameNew=True`，测试后清理临时文件 `cleaned=True finalCount=13`。
  `Screenshots/unity_v46` 五张（选择框、表单、重名拦截、新难度编辑器、带新难度的选曲页）；v22 回归通过，`SelfTest PASS 94/94`，构建 errors=0 warnings=0、size=153.7MB。

---

## v45 排序方向键改为单箭头：↑ 升序 / ↓ 降序，点击同一键切换

- 方向键不再并排画 ↑↓ 两个图标；未按降序时只显示亮青色 **↑**，点击后切为亮青色 **↓**，再点切回升序。
  仍然是原来那个圆角按钮与位置，排序依据下拉（默认顺序 / 按难度 / 按曲名）保持不变。
- QA：`Screenshots/unity_v45_sort/crop_up.png`（按曲名＋升序，单 ↑）与 `crop_down.png`（降序，单 ↓）；
  `Logs/player_v45_sort.log`：`sortTitle mode=2 desc=False` → 点击后 `desc=True`。构建 errors=0 warnings=0、size=153.7MB；`SelfTest PASS 94/94`。

---

## v44 难度配色互换；选曲排序收成一个下拉 + 一个方向键；曲目计数只留总数

- **High / Max 配色交换**：High 改为玫红 `#FF5BAE`，Max 改为琥珀橙 `#FFB454`；Off 钢蓝灰、Low 薄荷绿不变。
  实测 rgb：Off `0.576,0.651,0.796`、Low `0.345,0.902,0.698`、High `1.000,0.357,0.682`、Max `1.000,0.706,0.329`。
- **排序区收拢**：删掉原来的「默认顺序 / 按难度 / 按曲名 / 升降序 / 当前…」五连排；顶部只留
  1. `排序依据：默认顺序 ▾` 下拉按钮：点击展开 `默认顺序 / 按难度 / 按曲名` 三项（当前项打勾），点选项或空白关闭；
  2. 一个方向键按钮：同时显示 `↑ ↓` 两个箭头，当前生效的亮青色、另一个仍可见（灰蓝 `#7E90BA`），点击切换升/降序。
- **描述行精简**：「选择曲目」下方只显示 `N 首曲目`，删除「N 张难度谱面 · 左侧整屏可滚轮滚动 · 选择难度后开始演奏」。
- **QA** `Logs/player_v44_colors.log`、`Logs/player_v44_selftest.log`（`SelfTest PASS 94/94`）；截图
  `Screenshots/unity_v44_colors/v43_songselect_3_high_pink.png`（High 玫红/ Max 琥珀）、`v43_songselect_4_max_amber.png`、
  `v44_sort_menu_open.png`（下拉展开）；构建 errors=0 warnings=0、size=153.7MB。

---

## v43 选曲界面精简；难度固定配色；结算状态居中换色

- **选曲卡片精简**：删除列表卡片右下角的「N 个难度 · 已选 / 点击选择」整行。
- **详情页精简**：BPM 行只保留 `BPM · 时长`，删除「光块 + 长条 + 黄符 + 跳板」整段计数；
  删除「当前难度」标签和难度名称文本，只保留左对齐的「难度值 8.0」（顺手让数值改用难度色）。
- **难度固定配色**（不再跟单曲 colorHex 走）：Off=钢蓝灰 `#93A6CB`、Low=薄荷绿 `#58E6B2`、High=琥珀橙 `#FFB454`、Max=玫红 `#FF5BAE`。
  同样的难度在每首歌上颜色一致。选中卡片的边框/侧条/缩略图描边/文字强调、右侧详情大框与曲绘描边、
  四个难度按钮的边框/选中底色都使用难度色；未选中的曲目卡片边框使用同难度色的暗版。切曲目保留难度 → 颜色不变。
- **结算状态色与位置**：`Complete` 改为亮蓝 `(0.30,0.66,1.00)`，`Failed` 改为白 `#F4F7FF`；
  状态胶囊从右上角移到**顶部正中**（宽360×高68、字号32），两侧标题不再压住。顶线、光晕、连击、边框等 accent 也随之蓝/白；
  失败副标题不再发红。评级字母仍按分数独立计算，不受状态色影响。
- **QA** `Logs/player_v43_selftest.log` `SelfTest PASS 94/94`（新增难度配色跨曲一致性、蓝/白断言）；
  `Screenshots/unity_v43_colors`：同一批内置曲在 Off/Low/High/Max 下分别记下
  rgb `0.576,0.651,0.796` / `0.345,0.902,0.698` / `1.000,0.706,0.329` / `1.000,0.357,0.682`；
  `Screenshots/unity_v43_result`：Complete（550000/F）与 Failed（720000/C）各一张。构建 errors=0 warnings=0、size=153.7MB。

---

## v42 分段 BPM、谱面 Auto 预览与编辑器修复

- **分段 BPM**：`ChartData.bpmChanges: BpmChangeData[] { beat, bpm }`。`TempoAtBeat / SecondsAtBeat / BeatAtSeconds / SecondsPerBeatAt` 提供分段速度图与前向/反向时间换算；游戏主时钟、自动路线校验、普通/长条/黄符判定、音乐偏移、试听倍速、A-B 循环、波形拍点、自制节拍器、歌曲时长和预览时长均改为走速度图。
- **编辑器分段 BPM**：高级工具新增「⑥ 分段 BPM」。把播放线定位到任意拍，输入 40–300 BPM 后点「设为段落 BPM」；第 0 拍修改基础 BPM，其它拍添加/更新变速点；删除只移除当前定位拍的变速点。有原曲时会重算覆盖整首歌所需的结束拍。`.llchart` 和有界校验同步支持 `bpmChanges`。
- **谱面预览（AutoPlay 试玩）**：编辑器右侧「▶ 谱面预览（Auto）」与当前位置试玩并列。它使用与试玩相同的编辑器谱面、测试状态和不计成绩流程，但强制 `IsAutoplay=true`：自动走位、自动击打、自动 HUD；结算/退出仍返回制谱器，重试也保持自动模式。
- **拍号与音符对齐**：左侧拍号不再固定在行中线；它按当前音符细分槽的实际图标中心定位。16/24 等分时整数拍号与对应音符落在同一个子拍槽中心，等分网格和普通模式使用各自精确中心。
- **修复 v39–v41 复扫问题**：内置 jacket/logo 纹理改为可读，`RoundedCover` 对内置曲图真正生效；`Forget` 同步回收基础 Sprite/Texture 与圆角缓存。黄色笔刷自动启用目标外轨并补地面砖；黄色擦除/切换/选区删除全部进撤销并生效；批量黄色笔刷可写入选区。高级镜像/粘贴自动启用目标轨道并补齐必要支撑；整体平移改为原子检查，不会先删后丢跨边界长条/动效；倒放 `flyin` 转为可运行的反向单次 `move`。验证器 HOLD 首尾行改用与运行时一致的 Floor，并检查黄符可达性、黄符虚空/重复与轨道越界。波形纹理随编辑器销毁，末小节无音频 A-B 循环不再停播，`generate_charts.py` 重新生成基础谱时保留黄符/演出/变速层。
- **QA**：`player_v42_selftest.log` → `SelfTest PASS 93/93`；`player_v42_qa.log`：120→180 BPM 后第 8 拍实际在约 4.00 秒命中，Auto 预览 `autoplay=True test=True`、2/2 Perfect 0 Miss，返回 `ChartEditor`，内置曲图输出 `jacket-lumen-leap_rounded`；`player_v42_packagetest.log` 覆盖分段 BPM 往返；v39/v40 原有自动 QA 复跑通过。

---

## v41 曲绘严丝合缝：圆角外的图片不再突出图框

- **问题**：曲绘是方图，外框是 9-slice 圆角描边；方图的四个直角会从圆角描边外“探头”。仅靠 `Outline` 叠层不能裁剪图片。
- **修复**：`ArtLib.RoundedCover(src, radiusPx, displayPx)` 读取源图 RGBA 像素，按 UI 圆角半径在源图分辨率下做抗锯齿 alpha 裁切（源图本身被缓存，不改原图）。
  新增 `UiKit.AddRoundedCover` 取代 `AddImage`：图框内的图**本身就是圆角**，从透明度层面永远无法超框。
- 覆盖全部四个曲绘框：选曲详情 380px（半径18）、曲库列表缩略图 150px（半径24）、入场加载 320px（半径18）、结算 420px（半径18）。
  描边仍用原来的 `AddOuterOutline` 在外侧包边；缩略图半径与 `pad=7` 的内孔匹配，加载/详情/结算与 `pad=9` 匹配，照片和内置曲绘共用同一路径。
- **QA**：v22 选曲截图 `Screenshots/unity_v41/v22_02_songselect_edit_button.png`，放大图 `crop_selected_jacket.png` / `crop_thumb.png`
  四个角都收在圆角描边内；构建 errors=0 warnings=0、size=153.7MB。

---

## v40 编辑器效率升级：多选变换 / 演出事件 / 吸附 / 波形 / 验证器 / 批量动效

顶部工具条新增 **高级工具** 按钮（覆盖在网格上的独立面板，Esc / 关闭返回，不破坏选区）。`ChartEditorAdvanced.cs` 承载新 UI 与逻辑。

- **① 选区多选变换**：音符模式任意细分打开后都可以拖选矩形（行区 × 轨道区）——选区覆盖其中所有子拍。
  `Ctrl+C` 复制选区（保留黄符缝位、长条、跳板、平移砖、地砖动效、演出事件）；`Ctrl+V` 以目标拍粘贴（面板输入任意拍）；
  `Ctrl+M` 左右镜像（轨道 lane→10−lane、蓝红互换、黄符 x→−x、平移砖/地砖动效一起镜像）；
  面板的「整体平移选区」「按间隔追加重复 N 次」会保留全部物件类型，平移/重复后保留原样式并检查曲长。所有操作进入原撤销栈。
- **② 吸附与试听**：一按钮切换 **等分网格 / 吸附到同轨前一音符 / 临时关闭吸附**。三连音=每2拍6等分（每拍3），五连音=每2拍10等分（每拍5）。
  试听面板补 **A-B 循环**（A←当前拍 / B←当前拍 → 开），到 B 自动跳回 A；**自动试听当前小节**一键设为当前4拍区间并循环；
  **节拍器音量** 10% 步进（无歌曲/节拍器模式实际生效）。试听速度沿用既有 0.10–1.20×，音乐偏移沿用既有 ±0.5ms。
  **波形**：从 `AudioClip.GetData` 采峰值画 340×62 波形条，叠拍点竖线（金色=每4拍重音线），粉点标记能量峰；无音频/不可读时给出提示，可点刷新。
- **③ 时间轴演出事件**：新增 `StageEventData[] stageEvents { beat, kind, value, text, durationBeats }`。
  面板可在光标拍添加/删除事件：`brightness`（曝光 0.25–2.2，同时缩放环境光与雾色）、`background`（aurora / sunset / ice / void，换天空 Tint）、
  `tilecolor`（gold / cyan / rose / violet，染地砖材质）。RunnerGame 每帧按已到拍的最新事件应用到 `ArtLib.ApplyStageLook`；开 run 和销毁时 `ResetStageLook`，不污染菜单。
  三首内置展示谱已带演出：`lumen-leap-high` 9 个、`neon-warmup` 7 个、`overclock-nebula-low` 9 个（亮度/背景/地砖颜色按节拍变化）。
  `durationBeats` 已校验保存，现阶段为立即切换（渐变过渡留待后续）。
- **④ 谱面验证器**：新增 `ChartValidator.Run`。检查越界拍、同格重复同色光块、HOLD 穿空（按行检查轨道无砖）、
  跳板落点（PadAir 后无砖 = 无法到达的落点）、连续双押过密（≥5 组间隔≤0.5拍，提醒而非错误）；输出带**网格行号/轨道/拍号**的列表。
  测试：正常谱 0/0；注入副本（重复、越界、长条穿空、5 连双押）得到 `errors=3 warnings=1`，并分别列出行号。
- **⑤ 批量地砖动效**：选中源动效砖后在网格拖选区域；「复制当前动效→选区」把同款动效写入选区每块实心砖（15 块实测）、
  「随机偏移」抖动 XYZ ±0.45m / 速度 ±15%、「整段倒放」镜像时间并互换移动起终点/翻转升降、「清除选区动效」保留地砖。
  每个按钮一次 undo，并对选中区域无动效的情况给出提示。
- **QA** `Logs/player_v40_advancedqa.log` + `Screenshots/unity_v40`（`v40_advanced_events.png` 高级面板、`v40_stage_lighting.png` 演出实机）。
  实测 snap `grid=8.6250 / prev=8.5000 / free=8.6850`；wave `340x62`；copy 5物件 → paste 光块56→57 黄符10→14；
  repeat 2次 → 59/22；batch copy 1→15、reverse 9..11→8..9.5、clear→0；舞台事件依次触发 `exp1.45`、`tint(1.35,0.76,0.62)`、`face(1.34,1.03,0.54)`。
  构建 errors=0 warnings=1、size=153.7MB；`SelfTest PASS 89/89`。仍未做：分段 BPM/变速（#4 的进阶部分）。

---

## v39 黄色触击音符（Drag）—— 第一项 Phigros / phiedit 灵感功能

- **黄色音符（Drag-like）**：新增 `ChartData.yellowNotes` / `YellowData { beat, x, height }`；它是只有红蓝块一半视觉大小的金色六边晶体，
  用 `note_yellow` 贴花与 `NoteCube(2)` 金色材质、较小光晕。它不用点击：当拍点到达时人物横向“碰到”（|x - _playerX| ≤ 1.15，
  或自动演示）即登记 **PERFECT**，加连击、喷同款金色碎裂、播完美音效；超过 BadWindow 仍未碰到则 MISS（会断连）。没有额外按键分支。
- **可以放在砖缝**：坐标是真实世界 X（不是轨道整数）；黄色笔刷（第 13 个工具，音符模式 4 列紧凑排版）点击格子时，
  横向吸附到轨道中心或两列的缝：中心 x=…,-2,0,2,…, 缝 x=…,-3,-1,1,3,5…。点已有黄符即移除；右键与 ×擦除也能清。
  放置/移除都走撤销栈；自动重算高度、计数、存档和 `.llchart` 数量/坐标校验。
- **谱面实战**：给三首曲子各一张谱加了一小段黄符测试段（每张 10 个）：`lumen-leap-low` 8.5–13.5 拍（Low，用于 QA）、
  `neon-warmup` 48.5–66 拍、`overclock-nebula-low` 8.5–13.5 拍；中心与缝位交替，共 30 个。`noteCount` 已同步
  (58→68 / 96→106 / 112→122)。自动路线生成现在也把黄符加入路点（就近轨道），自动演示会经过它们。
- **QA** `Logs/player_v39_yellowqa.log`：编辑器真实 `EditorClick` 路径 `yellowCentre count10→11 beat8.125 x0`、
  `yellowSeam count11→12 beat8.625 x1`、再点 `→11`（toggle）、擦除 `→10`；autoplay beat9.10 时 `yellow=10 hit=2 waiting=8 missed=0 total=68 perfect=5`，
  beat14.245 时 `yellow=10 hit=10 waiting=0 missed=0 total=68 perfect=14 miss=0 falling=False`，路线 `route=True`。
  截图 `Screenshots/unity_v39`（编辑器黄符工具/砖缝与自动游玩），`Screenshots/unity_v39_gameplay`。
  `SelfTest PASS 89/89`；构建 errors=0 warnings=0、size=153.7MB。v38 的修复与结算状态仍是基础。

---

## v38 修复与结算状态

- **结算状态与评级彻底分开**：完整打完显示 `Complete`（黄色），中途跌落显示 `Failed`（红色）；字母评级始终按当前得分计算，跌落不再强制变成 `F`。完整打完但分数低于 600000 时，状态仍是 `Complete`，只是评级为 `F`。结算页新增独立状态徽章，评级说明改为“按当前得分”。
- **歌曲替换改为事务式导入**：先解码私有临时副本，成功后才原子替换正式文件并更新缓存；损坏或无法解码的新文件不会覆盖旧歌，也不会再命中旧 `AudioClip` 缓存。谱面 JSON 同样改为临时文件写完再原子替换。
- **谱面包安全上限**：`.llchart` 现在限制条目数、单文件和总解压大小、JSON 大小、BPM、拍数、数组数量、轨道/音符/长条/跳板/地砖动效坐标与文字长度；导入失败会清理已解出的资源。保留自定义音频/曲绘往返和内置资源引用兼容。
- **3D 故障回退与校验**：DeepFish3D 预加载失败后允许下次重试；游玩中模型不可用时回退到背面 2D 主角和双刃，不再出现“菜单正常、谱面里角色消失”。构建前内容校验已覆盖 GLB、3D 贴图、`DeepFishAvatar` 和 `Blade3D`。
- **重复开局不再累积资源**：3D 角色每局生成的材质、3D 光剑的 4 类材质、2D 备用光刃的材质与动态 Sprite 都随角色销毁而释放。
- **换机可构建**：删除写死 `D:/Unity/...` 的 `Assets/csc.rsp`，改为在 `Packages/manifest.json` 声明 `unitywebrequest` / `unitywebrequestaudio` 模块；`UNITY_EXE` 可正常覆盖编辑器路径。
- **暂停键一致**：游玩中 `Esc` / `P` 暂停，暂停中 `Esc` / `P` 都恢复并进入 3→2→1→GO 倒计时。
- **仓库与文档维护**：便携 zip 不再进入 Git 跟踪，避免每版再增加约 60 MB 历史；旧历史压缩仍需单独协调重写。清理了 4 个未使用字段警告。

---

## v4 追加（上一轮）

- **评级按分数**：`<600000 F` ／ `<680000 D` ／ `<760000 C` ／ `<820000 B` ／ `<900000 A` ／ `<960000 S` ／
  `960000–999999 V` ／ `1000000 V+`。V+ 为蓝色，其他评级默认白色；**只要 Full Combo，任何评级都显示为紫色**。
- **四种键位模式**：A 键盘移动+鼠标挥刃；B 鼠标移动+键盘挥刃；C 键盘移动+键盘挥刃；D 鼠标移动+鼠标挥刃。
  设置页四个模式按钮，键位区按所选模式的条件显示（C 同时显示移动/挥砍键位，D 无需键位）。
- **主菜单改版**：「选曲 / 开始演奏」合二为一 → 必须先进入选曲界面才能打歌；`PlaySelected()` 也做了状态门槛。
  「新手教程」入口；右下角鲸鱼娘标签变成按钮 → 可打开「角色皮肤」面板（当前 1 套初始造型）。
- **新手教程**：v4 的 4 页文字教程与「用模式 X 练习」小按钮已在 v5 中替换为整卡点击的互动字幕教程（见下）。
- **选曲界面重做**：曲目列表可滚动；按默认顺序 / 难度 / 曲名排序，可切换升序/降序；每首歌 3–4 个难度：
  霓虹起跑 Off 1.0 / Low 2.5 / High 4.5（3 个），鲸跃光轨 Off 2.0 / Low 4.0 / High 6.5 / Max 9.0（4 个），
  超频星海 Off 3.0 / Low 5.5 / High 8.0 / Max 11.5（4 个）。详情面板预留曲绘（三首各有独立 512px 封面
  `Assets/Resources/Art/jacket-*.png`）并显示 BPM/时长/光块数等。
- **奔跑速度** 0.50–3.00×；速度改变时地砖（及跳板箭头）沿 z 轴拉伸，`1.00×` 时为 `1.94×1.94` 方形地砖。
  旧存档的一次性迁移：旧值低于 1.0（约 0.8～0.9 的方形观感设置）自动归到新 `1.00×` 方形基准。
- **长条**起手被判定的一瞬间，起点的水晶立即消失（`StartHold` 里 `nv.go.SetActive(false)`），只剩光带。
- **暂停继续**：按「继续演奏」后先显示 3 → 2 → 1 → GO 倒计时，配 `sfx_count` / `sfx_start` 卡点音再恢复音乐。
- **跳板**判定宽度 = 地砖宽度 × 1.2（半宽 1.164），不再要求必须是最近列，边缘也能起跳。
- **地形**：最高难度开局的 6 拍是中心单列「独木桥」；`lumen-leap-high` 与 `overclock-nebula-high` 各加入连续跳板；
  高难曲目仍可全曲 Autoplay。
- **光剑修复**：背面视角手心外移到 `HandOffsetXBack=0.88`、休息角度 32°、挥砍向外 72°；剑身加长至 `0.24`，
  附带 Glow Shader 叠加光晕；背面 gameplay 时剑的 sortingOrder=18/19、身体=20（**被头发/身体部分遮挡**），
  主菜单正面展示时保持 21/22 在身体前面。

---

## v5 追加（本轮：互动教程 + 整卡选择 + 平移砖）

- **新手教程整卡交互**：点主菜单「新手教程」→ 只显示「选择一种键位模式，开始完整实机教程」四张大卡片；
  去掉了「用模式 X 练习」小按钮，**整张卡片都是按钮**，点击任意位置即以该模式开始互动教程。
- **关闭 × 居中**：`UiKit.MakeIconButton` 改用对称 Label 矩形并把字形光学中心上移 6px；实测按钮外框中心
  (1240.5,96.5) 与 × 字形中心 (1240.5,97.0) 仅差 0.5px（1536×864 截图）。
- **双键盘模式 C 默认 J/L**：新增 `SettingsData.slashBlueC/slashRedC`（PlayerPrefs `ll_key_sb_c` / `ll_key_sr_c`，默认 J / L）。
  模式 C（键盘移动+键盘挥刃）左手 A/D、右手 J/L；模式 B 仍默认 Q/E。`SettingsData.SlashBlueKey/SlashRedKey` 按模式取键，
  设置页键位区/改键/互换用当前模式对应的那一对键；`RunnerGame.LoadMoveKeys` 也按模式读取。
- **完整的互动字幕新手教程**（`GameApp.BuildTutorialChart` + `BuildTutorialCaptions` + `HudUi.ShowTutorialCaption`）：
  - 教程不再是翻页说明 + 24 拍小练习。点击模式卡片后直接进入 140 拍（128 BPM、65.6 秒）的教程谱，使用真实歌曲音频
    `song_normal` 全程播放；HUD 底部显示半透明字幕带（步骤名 + 正文），**不暂停游戏、不挡输入**，由 `Runner.Beat` 驱动；
    说明时段不写音符。
  - 顺序：欢迎/左右移动 → 地形变化（先左半边塌陷往右 → 再右半边塌陷往左）→ 跳板介绍 → 单跳板 → 4 连连续跳板 →
    蓝色音符介绍 + 4 个蓝块 → 红色音符介绍 + 4 个红块 → 红蓝双押介绍 + 3 个双押 → 长条 HOLD 介绍 →
    蓝长条 → 红长条 → 长条总结 → 综合练习介绍 → 综合段（双押 / 左右移动打蓝红 / 结尾蓝长条）→ 结尾字幕。
  - 共 24 段定时字幕（`0..140` 拍，无空档），每段文本根据当前模式动态生成按键提示（A/B/C/D 各自的移动键与挥刃方式）。
    可验证日志：`Logs/player_v5_tutorialshots.log` 的 `tutorialCaption beat=... [idx] ...` 覆盖全部 24 段，
    最后 `Runfinished chart=tutorial-basic ... perfect=21 ... total=21 maxCombo=21 fullCombo=True rank=V+`
    —— **完整教程 21/21 Perfect / 1,000,000 / Full Combo / V+**（`--tutorialshots` 内置自动走位 + 自动挥刃测试）。
  - 地形：16–22 拍仅右两列（6,7）有地砖、26–32 拍仅左三列（3–5）有地砖；其余全实心五列。外侧列另有 D/U/X 动效示例。
    跳板 45 / 49.5 / 52 / 54.5 / 57 拍均在中列；音符：蓝 68/70/72/74，红 82/84/86/88，双押 97/99/101，
    HOLD 111(2拍蓝) / 115(2.5拍红) / 132(1.5拍综合)，综合 127(双押)、129(蓝左)、130.5(红右)。
  - 开发/验证开关：`--tutorialshots=<dir>`（自动选择模式 C 并内部截图 23 个拍点+汇总，不依赖桌面输入）；
    `--diag` 会输出 `tutorialCaption` 与 `fall reason=... beat=...` 信息。
- **地砖左右平移**：新增 `fx='X'` 平移砖。`TileView.Tick` 中触发后先左右小抖 0.12s，然后在原位左右来回平移
  （`sin(t*4.8+seed)*2.0`，幅度 1 列宽）约 1.8 秒并缩小消失；`ArtLib.TileCube/TileFace` 新增青绿色 tint；
  `RunnerGame` 的 fx 触发/建砖已识别 X。和现有 D/U 一样是**地砖动效（视觉）**，跑过之后触发，不改地砖碰撞遮罩。
  编辑器新增第 12 个笔刷「⇄ 平移砖 / 左右滑动」；统计显示「平移」计数；网格中平移砖有青绿描边和「↔ 平移」标记。
- **`--tutorialshots` 的自动走位**：`BuildAutoTargets` 对 tutorial-basic 追加 5 个 guide 目标
  （beat1 lane7 → beat21.9 lane7 → beat24 lane4 → beat31.8 lane4 → beat34 lane5）以安全绕开两段缺列；只影响 QA 自动模式。
- 新验证：`Logs/player_v5_selftest.log` → **SelfTest PASS 68/68**（68 = 原62 + 2 条 B/C 默认键位 + 4 条教程结构断言）。
  新截图 `Screenshots/unity_v5/`（25 张：mode picker、23 个教学拍点的字幕与道路状态、结算）。

---

## v6 追加（本轮：选曲布局 / 评级颜色 / 编辑器下落式 11 轨 / 相机 / 双押发光）

- **选曲界面布局重排**：
  - 上滚 / 下滚按钮分别移到列表最上方与最下方，并改为「▲ 回到顶部」「▼ 回到底部」——点击分别滚到 0 / maxScroll；
    鼠标滚轮在**左半屏任意位置**都能滚动列表（`Input.mousePosition.x < Screen.width*0.5f`）。
  - 左侧列表占满左半屏（视口 848×628；行高 260；3 首 = 780 内容 → maxScroll 152），原先下方大块空区被列表填满。
  - 排序按钮移到「选择曲目」标题右边（同一行）：默认顺序 / 按难度 / 按曲名 / 升序降序。
  - 「返回主菜单」移到屏幕左下角；「开始演奏 ▶」移到右下角；「在制谱工坊中编辑」在开始按钮左侧；右半详情面板整体右移 92px 并略收窄，
    保留曲绘、难度值、最佳成绩、难度按钮。
- **评级颜色修正**：`RankColor(rank, fullCombo)` 现在先判 `V+ → 蓝色`（不因全连变紫，AP/1,000,000 就是 V+）；
    其余评级默认白色；`fullCombo && rank != "V+"`（全连但非 AP）→ 紫色。结算、主菜单、选曲的最佳评级共用。
    截图 `Screenshots/unity_v6/shot_09_result.png`：1,000,000 / 全连 / V+ 显示**蓝色**。
- **制谱器改为下落式**：时间轴上下翻转——屏幕上方是更晚的拍、下方是更早的拍；`_viewRowStart` 改为“可见的最下方/最早行”，
  `row = _viewRowStart + (_visibleRows-1-vr)`。播放/定位时视图滚动让播放行保持在屏幕下方（`viewStart = playRow-1`），
  即新行从上方出现并向下滑；`LocateCell`、hover、行号、播放线位置都同步翻转。
- **制谱器 11 条可编辑轨道**：网格永远画 11 列（不再随 LaneCount 只画 5 列），轨道 1–11 表头始终显示；
  默认谱面仍只是 `leftExtra=0/rightExtra=0` → 启用中间 5 轨（轨道4–8，中心轨道6 标 ●中），外侧 6 轨显示「未启用」暗格。
  点击任意外侧格用笔刷落笔时 `EnsureLaneActive(lane)` 会自动扩 `leftExtra/rightExtra` 启用该轨（可编辑），
  笔刷实心/虚空/光块/双押/跳板/掉落/飞天/平移/长条全部可用；`LocateCell` / hover / 计数都改为 11 列坐标。
  网格上方提示「11 轨全显示 · 默认启用中间 5 轨 · 点外侧空格自动启用」。左扩/右扩按钮仍保留。
- **相机抬高**：`RunnerGame` 初始化与跟随目标 `6.95f → 7.40f`（+0.45），look 目标不动，只是略微俯视。
- **双押提示开关**：`SettingsData.chordGlow` 默认开（PlayerPrefs `ll_chord_glow`）。设置页判定偏移下方新增
  「双押提示：开（红蓝同格发光）/关」按钮，即时保存并生效。`RunnerGame.HasChordPartner` 检测同一拍同一列的异色光块；
  命中双押的音符多一个 additive `ChordAura`（Glow material，缩放 5.25–6.2、按节拍脉动、青红渐变偏暖白）；
  开关关闭时该 aura `SetActive(false)`（也可在运行中随时切）；教程里的双押段可见明显光晕（`Screenshots/unity_v6_tutorial/tutorial_17_b100.png`）。

验证：`Logs/player_v6_selftest.log` → **SelfTest PASS 71/71**（68 + 全连非AP紫/AP V+蓝修正1条 + 双押检测2条）；
`--shots` 自动流程 `overclock-nebula-high` → `167/167 Perfect / 1,000,000 / FC / V+`，截图在 `Screenshots/unity_v6/`；
`--tutorialshots` 复跑 → 21/21 Perfect / V+（蓝色）且 24 段字幕全部触发，截图 `Screenshots/unity_v6_tutorial/`。

---

## v7 追加（本轮：居中字幕 / 先读后出现 / 塌陷特效 / 3 秒加载 / 选曲居中轮播）

- **新手教程字幕移到屏幕正中**：`HudUi` 的 `TutorialCaption` 从 bottom anchor 改为 anchor/pivot 0.5,0.5、
  `anchoredPosition=(0,0)`，仍为 1520×136 的半透明步骤名+正文带（非交互，不暂停游戏）。
- **塌陷现在有真实特效，且讲解先于配置**：
  - `BuildTutorialChart` 不再一开始就挖掉两段地砖——教程开局整条道都是完整的。字幕 `09..16 拍` 先解释「左半边会塌陷，提前移到右半边」；
    到 **16.0 拍**才由 `RunnerGame.UpdateTutorialCollapse()` 触发：把 rows32..43 的 lanes3..5 的 mask 清掉（碰撞立即生效），并把这些 `TileView`
    切到已有 `kind='D'` 的掉落动画（抖动→失重翻转下坠→消失）。同理 `21..26 拍` 先读「右半边也会塌陷，准备往左」，
    到 **26.0 拍**再让 rows52..63 的 lanes6..7 塌陷。`--diag` 会打 `tutorialCollapse beat=16 rows32..43 lanes3..5` / `beat=26 ...6..7`。
  - 所有练习配置也改为**字幕结束/练习开始后**才出现：`RunnerGame.TutorialRevealBeat` 隐藏 `NoteView.go`（含 hold 头部，hold 光带也同步隐藏），
    PadVisual 的箭头+光晕同样在 `45 拍` 前隐藏。规则：蓝色 68 / 红色 82 / 双押 97；长条 111 与 115 在各自演示段出现；综合段 127；
    跳板 45（跳板介绍 35..41 先讲完，单跳板字幕 41..46 也在读完后才出现）。自动游玩判定不依赖可见性，不受影响。
  - 新验证截图：`Screenshots/unity_v7_tutorial/`（25 张）；b12 字幕居中且还是完整地面；b18 左三列正在翻转掉落；b28 右二列掉落；
    b43 尚未显示跳板；b48 出现跳板；b100 双押光晕仍正常。
- **约 3 秒加载动画**：新增 `AppState.Loading`。`PlaySelected()` 现在 `StartCoroutine(LoadingThenStart(chart))`：
  停试听 → `Ui.ShowLoading(chart)`（全屏深色、居中曲绘+外圈、绕轨旋转的发光点、`NOW LOADING / 光轨准备中`、曲名/BPM/难度、
  760px 进度条 + 0..100% 数字、提示语，CanvasGroup 淡入/末段淡出）→ 以 `Time.unscaledDeltaTime` 累计 **3.0s**，
  每帧 `Ui.UpdateLoading(t)`（填充宽度、百分比、轨道点旋转）→ 结束后 `StartGame(chart,false,0,_autoPlay)` 进入原有倒计时/谱面。
  Loading 状态时 `GameApp.Update` 的输入 switch 直接 break，不响应 Enter/Esc，不可重复触发；截图 `unity_v7/v7_07..v7_09_loading_*.png`。
- **选曲始终居中 + 滚轮/点击切换**：
  - 左列表改为选中卡轮播：视口上移到 y=226（中心 (56+…, 226+628/2)=**y540 = 屏幕正中**），
    `padY=viewH/2-rowInner/2=194`，`contentH=max(viewH, padY*2+(N-1)*rowH+rowInner)`；
    选中组 targetScroll = `index*rowH`，所以每张被选卡片的矩形中心都精确落在 y=540。
  - `UpdateSongScroll(dt)` 在 `GameApp.Update` 的 SongSelect 每帧调用：`Lerp(_songScroll,_songScrollTarget,1-exp(-dt*13))` 平滑滑到居中；
    `ScrollSongList(delta)` 不再自由滚像素，而是滚轮上/下=上一首/下一首（`StepSongSelection`→`SelectChart(DefaultChartForGroup(g))`），
    边界不循环；`SelectSongAtEdge(top/bottom)` 让「回到顶部/回到底部」跳到第一首/最后一首（同样动画居中）。
    点击相邻曲目卡片也走 `_app.SelectChart`，重建后以同一机制滑到中央。排序/切换难度保留选中；排序后 target 按新顺序重新算并滑到中心。
  - 提示文字改为「滚轮上/下切换曲目 · 选中曲目始终居中 · 也可点击相邻曲目或上/下按钮」。
- **验证**：新增内部 `--v7shots=<dir>`（无桌面输入）自动依次捕获当前居中、回顶、滚轮下切换的中段滑动帧、居中下一首、滚轮回上、回底、
  点击「开始演奏」后 0.25s / 1.15s / 2.35s 加载帧、加载完成后 0.45s 的倒计时与 2.2s 后游戏画面。`Logs/player_v7_shots.log` 末尾
  `v7 auto shots complete state=Playing`，`Screenshots/unity_v7/` 共 11 张。`Logs/player_v7_tutorialshots.log`：两次 `tutorialCollapse`
  + `Runfinished chart=tutorial-basic … perfect=21 … rank=V+`。`Logs/player_v7_selftest.log` → **SelfTest PASS 71/71**。
  跑完已把 controlMode 恢复为 0(A)、SelectedChart 恢复为用户原来的 overclock-nebula-high（chordGlow 保持开）。

---

## v8 追加（本轮：切歌保留所选难度）

- 新增 `GameUi.PickChartPreservingDifficulty(groupCharts, current)`：
  1. 在目标曲目的难度列表里，**先找当前所选同一 `difficultyKey`** —— 滚动/点击切换曲目时 Off、Low、High、Max 都保持不变；
  2. 只有当前是 **Max** 而目标曲目**没有 Max** 时，才回退到该曲目的 **High**；
  3. 读完回退后当前难度就是 High，之后继续切歌都保持 High（不会偷偷回到 Max）；其它难度不会因为切歌变 High。
- 接到所有选曲切换路径：滚轮上/下 (`StepSongSelection`)、「回到顶部/回到底部」(`SelectSongAtEdge`)、
  点击相邻曲目卡片（整卡 Button 的 `picked`）。难度按钮仍直接 `SelectChart(dc)` 改当前难度。排序不动已选曲目/难度。
- 验证：`Logs/player_v8_selftest.log` → **SelfTest PASS 76/76**（原 71 + 5 条换歌难度保留断言）；
  新增内部 `--v8shots=<dir>` 流程（无桌面输入）实走 `SelectChart` + `ScrollSongList` + `Button.onClick.Invoke`：
  `Logs/player_v8_shots.log` 显示
  `overclock Max → lumen Max` 保持 Max；`max → neon(no max) → High`；`high → lumen → high`；`low → lumen → low`；
  点相邻卡片从 lumen Off → neon Off（仍 Off）。6 张截图在 `Screenshots/unity_v8/`。
  测完注册表已恢复为 `overclock-nebula-high`、controlMode=0(A)、chordGlow=1。

---

## v9 追加（本轮：倒计时 / 设置 / 结算 / 教程节奏 / 防重叠平移 / 谱面库与导入 / 试听平滑滚动 / Autoplay）

- **进入曲子后的倒计时放慢**：`RunnerGame` 的 3-2-1-GO 不再用 `4×单拍时间`（150 BPM 时只有 1.6 秒）；
  现在固定为 **每秒一跳**（`_countdownLeft=4f`，3 / 2 / 1 / GO 各 1 秒），与谱面 BPM 无关。`--shots` 的 `shot_08_countdown.png` 可见“3”。
- **设置页键位说明图清楚**：删掉 A/B/C/D 混在一行的长列表。模式按钮下改为**当前模式**动态说明
  （如「当前 C：键盘 A/D 移动 · J/L 挥刃（独立键位） · 下方只显示当前模式使用的键位」）；
  key 区标成「移动键位 · A / C 键盘移动共用」「挥砍键位 · C 模式（独立键位）」；B 显示自己的 Q/E 套，
  D 显示“无需配置键盘键位”；切换模式会立刻重绘对应键位。截图 `Screenshots/unity_v9/shot_07_settings.png`。
- **结算界面全屏重做**：`ShowResult` 改为 1920×1080 满屏深色布局（无居中卡片、无舞台透视干扰）：
  - 左侧 420×420 曲绘 + 曲名/作者 + 难度数值/难度名 pill；全屏上显示 headline、分数、最大连击与大字评级圈。
  - **不再显示准确率百分比、连击分、音符总数、命中多少块等**；统计区只有「最大连击」和
    同一排的五张判定卡：**PERFECT / GREAT / GOOD / BAD / MISS**（只写名字与数量，不带百分比）。
  - 仍按规则着色：V+ 蓝；全连非 AP 紫；其它白。右下角操作按钮 [再来一次 / 选择曲目 / 主菜单]，试玩则为 [返回制谱器…]。
  - 新增 `ResultData.isAutoplay`；结算给 Autoplay 标注「AUTOPLAY · 自动演示 · 成绩不保存」，试玩标注仍显示。
- **教程节奏（先读→提前塌陷→再躲）**：
  - 8..13 拍讲解地形；**13 拍**左侧开始塌陷（早于角色 19 拍到达 6 拍 ≈2.8 秒）；18..23 读右半边预告；**23 拍**右侧塌陷（29 拍到）；
    塌陷仍是真实下坠翻转特效。日志：`tutorialCollapse beat=13 rows38..49 lanes3..5` / `beat=23 rows58..69 lanes6..7`。
  - 重排全部练习段，让配置在说明读完后提前出现：跳板 38 揭示（45 才到）；蓝 66→69；红 80→83；双押 95→98；长条 110→114/118；综合 128→131。
    蓝块 69/71/73/75、红块 83/85/87/89、双押 98/100/102、长条 114(2拍)/118(2.5拍)、综合 131双押/133蓝/134.5红/136长条1.5拍；字幕 24 段重新对齐 0..140。
  - 教程自动路线 guide 更新为：1拍车道7 → 24.7拍仍7 → 25.4拍回中（左洞24.5拍结束、右洞29拍开始），tutorial 仍 21/21 全 Perfect V+。
- **平移砖不再与现有地砖重叠**：`TileView` 增加 `slideDir`；`RunnerGame.BuildWorld` 根据该行左右邻居 mask 决定：
  只有一侧为空（虚空）时才向那一侧滑（0..2 格，`1-cos` 往返），两侧都有地砖时原地只抖动（0.024，小于 0.06 间隙）不滑动；抖动幅度也不再越过砖缝。
  教程里的 X 砖放在边界外空白侧（lane3 向左 lane2、lane7 向右 lane8）。编辑器工具说明同步更新。
- **制谱工坊先进谱面库**：主菜单「制谱工坊」和选曲页「制谱工坊 · 谱面库」都调用 `OpenChartLibrary()`（新增 `AppState.ChartLibrary`）：
  - 全屏谱面库列出 `SaveSystem.LoadAllCharts(true)` 的全部谱面（11 张内置 + 自定义；每行显示曲名/副标题/难度/BPM/光块/跳板/来源）。
  - 点击任意整行 → `EditChartFromLibrary` 进入编辑器；右上「＋ 新建谱面」→ `NewChartFromLibrary` 用空白谱面进编辑器；滚轮/返回；编辑器「返回」现在回到谱面库。
  - 截图 `Screenshots/unity_v9/shot_03_library.png`；编辑器 `shot_04_editor.png` 可见新的导入按钮与路线检查。
- **导入歌曲 / 曲绘**：编辑器左栏 StatsBox 底部新增「导入歌曲…」「导入曲绘…」按钮（导入后变「更换…」）。
  - `FilePicker.OpenFile`（Win32 `GetOpenFileName`）选择 MP3/OGG/WAV 或 PNG/JPG；复制到 `persistentDataPath/CustomAssets`。
  - 歌曲：`AudioManager.LoadAudioFileRoutine` 用 `UnityWebRequestMultimedia` 异步解码并缓存到 `_clips[绝对路径]`；`ChartData.audioName=路径`、`sourceBpm=bpm`、
    `lengthBeats` 自动扩展到整首歌（不缩短已有内容）。启动时 `PreloadCustomAudio` 预载自定义音频；加载界面也会等音频读完。
    （因此加了 `Assets/csc.rsp` 明确引用 UnityWebRequest/Audio 模块——本机 Unity 路径 `D:/Unity/2022.3.56f1/...`，换机重建时需同步改此处。）
  - 曲绘：复制图片后 `ArtLib.Spr(path)` 新增按绝对路径从文件读图并缓存；`ChartData.jacket=路径`，选曲/结算/曲绘显示都会用新图。
- **试听：蓝线固定、网格匀速平滑下落**：编辑器 `RedrawGrid` 多画一行并在预览时用 `_previewFrac` 对 `_gridVisuals` 做分数像素偏移；
  `SetPreviewScroll(beat)` 让当前拍稳定落在从下数第 2 行的固定蓝色横线上（y=682 设计像素），不再按整行跳、也不再金线。`_gridContent` 加 RectMask2D 裁切。
  实测两次探针（`Logs/player_v9_shots.log`）：beat=0.77 时 lineY=682.0、viewStart=-1、frac=.547、gridY=-33.9；
  beat=2.05 时 lineY=682.0、viewStart=2、frac=.096、gridY=-5.9 → 蓝线不动、网格持续向下滚动。截图 `shot_05/06_editor_preview_*.png`。
- **选曲页 Autoplay 按钮**：在「制谱工坊 · 谱面库」与「开始演奏」之间新增「▶ Autoplay」（蓝色），点后走同一 3 秒加载→游玩。
  自动路线存进 `ChartData.autoRoute`（`AutoRoutePoint{beat,lane,kind}`，另存 `autoRouteValid/autoRouteError`）；
  `RunnerGame.BuildAutoRoute` 根据音符/长条/跳板生成路线点，`RebuildAutoRoute` 保存，`ValidateAutoRoute` 以 1/240s 步长、固定速度 12u/s 模拟移动并逐帧检查
  地砖支撑/边缘/跳板落点，能报出“第 X 拍路线会踩入虚空（轨道 N）”；编辑器「试玩与测试」右侧新增「路线检查」按钮，保存时也自动生成并校验路线。
  自动演示时 `IsAutoplay` 分支独占移动与击打（鼠标/键盘的移动与挥刃分支全部跳过），`RetryRun` 延续上次的自动标志；
  结算 `isAutoplay=true`，`SaveSystem.RecordBest` 直接拒绝写入 → **不保存任何成绩**。
  实测：`AutoplaySelected()` on `lumen-leap-off` → `autoRoute valid chart=lumen-leap-off points=50` → loading → `isAutoplay=True` → 44/44 Perfect、1,000,000、V+；
  `shots bestBefore=1000000 ... bestAfter=1000000`（记录未改），selftest 另有“自动成绩不写入”断言。
- **验证**：`Logs/player_v9_selftest.log` → **SelfTest PASS 79/79**（76 + 全部谱面路线校验、虚空拒绝、Autoplay 不写入 3 条；另把第一颗教程音符改为 69 拍的断言）。
  `Logs/player_v9_shots.log` 全程无桌面输入：预览探针、路线校验、Autoplay 加载与 44 连全 Perfect、新结算截图、`auto shots complete`。
  新截图：`Screenshots/unity_v9/`（12 张：menu/songselect/library/editor/preview×2/settings/countdown/hold/gameplay×2/result）
  与 `Screenshots/unity_v9_tutorial/`（25 张，新节奏、塌陷提前、居中字幕）。

---

## v10 追加（本轮：设置页四个模式按钮放大 + 只显示当前模式的键盘键位）

- 四个模式按钮由 188×44 / 单行 18 号字放大为 **210×56、两行说明 19 号字**：
  `A / 键盘移动 + 鼠标挥刃`、`B / 鼠标移动 + 键盘挥刃`、`C / 键盘移动 + 键盘挥刃`、`D / 鼠标移动 + 鼠标挥刃`。
  为腾出垂直空间，把 5 个滑杆行的间距从 86 压到 80，模式说明行/键位行重新排版，不与上方判定偏移说明或底部按钮重叠。
- 模式说明行只描述**当前模式**：
  A = 键盘移动（可改键）+ 鼠标挥刃（无需键位）；B = 鼠标移动（无需键位）+ 键盘挥刃（可改键）；
  C = 键盘移动 + 键盘挥刃（两组都可改键）；D = 鼠标移动 + 鼠标挥刃（无需任何自定义键位）。
  加上「下方只显示此模式用到的键位」。
- 下方按键区**按当前模式动态创建**：A 只创建移动 4 键（`Bind0..3`），并显示「鼠标挥刃 · 无需自定义键位」；
  B 只创建挥刃 2 键（`Bind4..5`），并显示「鼠标移动 · 无需自定义键位」；C 两组都创建（移动 A/←/D/→，挥刃 J/L）；
  D 不创建任何键位按钮，也不显示「点击键位」提示，只显示「移动与挥刃都由鼠标操作，无需配置任何键盘键位」。
- 验证：新增内部 `--settingsshots=<dir>` 自动依次点 Mode0..3 并截图、统计存在哪些控件：
  `Logs/player_v10_settingsshots.log` → mode0: bind0=True bind4=False mouseSlash=True；mode1: bind0=False bind4=True mouseMove=True；
  mode2: bind0=True bind4=True；mode3: bind0=False bind4=False noKey=True。跑完自动还原原模式（C）。
  截图 `Screenshots/unity_v10_settings/settings_mode0..3.png`。`Logs/player_v10_selftest.log` → **SelfTest PASS 79/79**；构建 errors=0。

---

## v11 修复：导入对话框真的弹出 + 主界面/游戏内光剑握在手上 + 挥砍动效

- **导入按钮修复**：原来的 Win32 `GetOpenFileNameW` 在 Unity Mono 下会卡住/抛 stack overflow，对话框根本没创建。
  现在 `FilePicker.OpenFile` 起一个隐藏的 Windows PowerShell（`-NoProfile -STA`）加载 `System.Windows.Forms.OpenFileDialog`，
  只通过 stdout 回传所选路径；Unity 侧不阻塞。`--filepicktest` 实测出现标题 `LumenLeapFilePickTest` 的可见 `#32770` 对话框；
  关闭后路径为空、程序正常退出。**此修复已先行单独推送（commit 1af077b）**。
- **主界面光剑没握在手上**：根因是 Avatar 的根节点同时是身体 SpriteRenderer，会按 `BodyScale=.52` 缩放并平移到 `BodyCenterY=1.2`；
  旧 `HandOffsetX=.64/Y=.735` 是 root-local，实际落到太阳穴。现在按 512px 原图手部像素（左178,338 / 右332,338）换算 root-local：
  左 x=.78、右 x=.76、y=-.82（前视与后视同 grip，后视的 BackBodyDrop 由根节点统一处理）。`BladeScale .24→.30`。
  主界面现在蓝刃从左手、红刃从右手握点出发；截图 `Screenshots/unity_v11_avatar/avatar_menu_hold.png`。
- **游戏内挥砍动效**：
  - 根因：背面时 `ApplyBladeSorting` 把双刃放在 18/19（低于身体20，被头发/裙子遮住），且 `Tip` 在本地5.05、Trail 宽.38（又乘 .24 缩放）几乎看不见；自动游玩分支只调用 `HitNote`、从未 `TriggerHand`。
  - 修复：双刃/光效/拖尾统一画在身体上方（core 24/26、glow 25/27、trail 28/29），Trail startWidth 1.45、time .22、Tip y=5.72；
    自动游玩命中 now 调 `_avatar.TriggerHand(nv.data.color)`（手动本就通过 `ProcessHand` 调用）。
  - 新增手绘生成的白调月牙贴图 `Assets/Resources/Art/slash_arc.png`；`PlayerAvatar` 创建 `SlashArcBlue/Red`（GlowMat additive、排序22/23），
    `TriggerHand` 同时启动0.28s弧光：alpha=sin、scale .52→.98、左刃旋转 -62°→28°、右刃 62°→-28°，随时间扫过角色前方。`ResetPose` 会清掉。
  - 验证：`--swingshots` 截6帧：`avatar_menu_hold.png`（握在手中）、`avatar_gameplay_idle.png`（自动命中自然出现光弧）、
    `avatar_swing_blue_a/b.png`、`avatar_swing_red_a/b.png`（青/红扫击光弧+拖尾清楚）。`Logs/player_v11_swingshots.log` `swing shots complete state=Playing autoplay=True`。
- **没换 3D 模型**：2D 握持/挥砍修复后效果可见；DeepFish3D 源码与原有 2D 资源均未删除/未替换。`SelfTest 79/79`，构建 errors=0。

---

## v37 修正光剑贴手/等宽与可见性；HOLD 持续碎裂粒子

- **不再穿透人物**：v36 为了让玩家看见，沿相机射线把 3D 剑沿深度前移了 1.45 世界单位并缩放补偿，结果剑柄从头发上穿出来。
  v37 删除这个前移：`PlayerAvatar.UpdateSword3D` 把剑根直接放到 `hand_l`/`hand_r` 的**真实 3D 手骨位置**，
  深度与人物共用同一套透视 / 遮挡；头发挡住的部分自然被遮住，剑身从手掌处向外伸出。
- **手露出来**：后视角长头发会遮住手，所以奔跑姿态把两只手臂绕角色前向轴外展 55°（左 -55°、右 +55°），
  手和剑格/握柄从头发轮廓外露出来；奔跑的大腿/膝盖/脚掌/反向摆臂/前倾仍保留。副产物是挥砍的剑身从手心处清楚可见。
- **等宽剑身**：`Sword3D.BuildBladeMesh` 改成等宽棱柱：y0.14→2.08 段宽度恒为 0.125（深度 0.075），
  只在插入剑格处做 0.075→0.125 的肩部过渡、靠末端 2.08→2.25 收一个小尖头；不再中间胖、上面一路变窄。
- **挥砍不再藏进头发**：仍为 0.30s 三段式，但后视角改为**向本侧外下方**挥砍：蓝刃 +32° 静止 → +70° 后摆（收力）→ +128° 外下劈 →
  回到持剑位；红刃镜像 -32°→-70°→-128°。挥扫时 22° 前倾与 TrailRenderer 拖尾保留。
- **HOLD 持续碎裂粒子**：`RunnerGame.StartHold` 起手添加一次同款 `SpawnShatter`（9 片），维持 HOLD 时每 0.19 秒的挥砍 tick
  也调用 `_fx.SpawnShatter(HoldShatterPos(hv), ...)`；位置沿长条从 `nv.data.beat` 到 `beat+lengthBeats` 随当前拍推进。
  和单点音符一样使用 9 片 `spark` 旋转/速度/重力/淡出；只在按住且未失败时持续，完成尾判时保留原来尾端碎裂。
  QA `player_v37_holdqa.log`：holdStart shards=9 → 每 0.11s 采样 9/18/17/21/23/18/22，holdDone shards=29；全程 holding=True 期间粒子数>0。
- **QA** `Logs/player_v37_deepfishqa.log`、`swings.log`、`holdqa.log`；截图 `Screenshots/unity_v37_3d`（`run_cycle_sheet.png`）、
  `Screenshots/unity_v37_swings/slash_sequence_sheet.png`、`Screenshots/unity_v37_hold`。`SelfTest PASS 83/83`，
  构建 errors=0 warnings=4、size=153.5MB。封面仍是 2D、谱面内仍是纯 3D（v36 的分工不变）。

---

## v36 3D 光剑本体 + 挥砍动画；程序奔跑循环；封面 2D / 谱面全程 3D

- **3D 光剑**：原来贴在手上的仍是 2D 精灵。现在新增 `Sword3D.cs` 和 `Resources/Shaders/Blade3D.shader`，
  程序生成真正的 3D 剑身网格（菱形截面、6 段收束、真正的厚度/棱面法线）、护手、握柄、柄尾、发光体；
  外层是加色光晕，尖端带 3D TrailRenderer。蓝/红两把剑的握柄仍逐帧跟随 `hand_l` / `hand_r` 手骨。
  主菜单封面只显示原来的 2D 立绘和 2D 光剑，不再创建/显示 3D。
- **挥砍动画**：新的 0.30s 三段式程序动画（以蓝刃为例，红刃镜像）：收力后摆（到 +67°）→ 快速斜劈跨过身体（目标 −66°，
  同时绕 X 前倾 22° 做透视缩短）→ 回弹并回到 −32° 持剑位。攻击期间沿相机射线把 3D 剑整体前移 1.45 世界单位
  （屏幕投影仍贴手，深度在模型前）并按距离缩放补偿透视；光核提亮、剑身轻微放大、TrailRenderer 在挥扫阶段拖尾。
  旧 2D SlashArc 精灵在谱面内停用；HUD/判定不变。
- **专属奔跑动画**：`DeepFish3DModel.ApplyProceduralPose` 在 Legacy Animation 求值后的 LateUpdate 里叠加：
  左/右大腿绕模型侧向轴 ±35° 交替摆动，膝盖随前摆/收腿屈曲（8° + 56°），脚掌反向补偿，左右手臂做 −34°/+34° 反向摆臂，
  脊柱前倾 7°；`RunPhaseSpeed=12.5`，并同步 PlayerAvatar 的跑步弹跳频率。Idle/Jump/Fall 仍用原 clip，离开 Run 时恢复
  腿部 rest localRotation；倒计时 `AnimSpeed=0` 时相位也停住。
- **2D 闪烁修复**：`GameApp.Start` 先 `DeepFish3DModel.Prewarm()`，共享 GltfImport 在后台只加载一次；
  进入谱面时复用它做实例化。`PlayerAvatar` Awake 创建模型，但 `DeepFish3DModel.Start` 对 FrontShowcase 直接返回
  （封面只显示 2D）。gameplay 第一帧起就把 `_body.enabled=false`、旧 2D 剑/旧 SlashArc 隐藏；即使模型尚未就绪也不回退贴图。
  QA 第一帧：`body2D=False modelReady=False sword=False`；约 0.12s 后 `body2D=False modelReady=True sword=True`
  （中间只空一小段模型加载，不再出现 2D 贴图）；封面仍是 2D。
- **QA** `Logs/player_v36_deepfishqa.log`：`DeepFish3D prewarm ready`；第一帧/首轮奔跑日志见上；
  奔跑四帧 `thighL` 交替 `34.8/339.2/343.3/325.5°`，`thighR` 相反；`Logs/player_v36_swings.log`：
  `slashBlueA rot59.2 → slashBlueB 66.9 → slashBlueC 321.1 trail=True`；`deepfishqa complete state=Playing runner=True`。
  截图 `Screenshots/unity_v36_3d`（含 `run_cycle_sheet.png`）、`Screenshots/unity_v36_swings`（含 `slash_sequence_sheet.png`）、
  `Screenshots/unity_v36_v22`。`SelfTest PASS 83/83`，构建 errors=0 warnings=4、size=153.5MB。

---

## v35 光剑真正握到 3D 手上；HOLD 开始不再弹「HOLD」

- **原因**：v33 把主角换成 3D 后只换了身体，`BladeBlue/BladeRed` 仍是原来那套写死的 2D 手部偏移，
  没有读取模型骨骼；而且 3D 角色会写深度，原 z=0 的笔刷反而被头发/衣服挡住。v35 两处都修了：
  - `DeepFish3DModel` 加载后缓存 `hand_l` / `hand_r` 骨骼；`PlayerAvatar.LateUpdate` 在骨骼动画求值之后
    把两把剑的剑柄底部放到手骨的世界位置，再换回角色根空间。因此待机、挥手、跳跃时剑会跟着手骨移动。
  - 主菜单 `FrontShowcase` 把模型 Y 转 180°，屏幕左右是反的，因此菜单里蓝刃用 `hand_r`、红刃用 `hand_l`，
    保持原来的**蓝刃在屏幕左、红刃在屏幕右**；游戏内背影不交换（蓝→hand_l、红→hand_r）。
  - 模型 shader 写深度，所以光剑/光晕/拖尾不能再躺在 z=0。`PushBladeInFront` 沿相机射线把手骨投影点向相机推近
    1.45 世界单位（屏幕坐标不变，深度一定在 3D 模型前），并按 `(dist-1.45)/dist` 缩小世界缩放做透视补偿；
    挥砍用的 `SlashArcBlue/Red` 弧光同样推到模型前方。剑柄/光核/Glow/Trail 都跟手骨。
- **HOLD**：`HudUi.ShowHold()` 不再写 `HOLD` 大字，改为调用 `ClearJudgement()` 把上一枚判定弹字清掉
  （`_judgeT=9`、CanvasGroup alpha=0）。HOLD 尾判仍照常显示 PERFECT/GREAT/…；`ShowJudgement`、颜色、单行居中不变。
- **QA** `Logs/player_v35_deepfishqa.log`：`DeepFish3D ready ... handL=True handR=True`；主菜单
  `blueBone=hand_r redBone=hand_l`，游戏内 `blueBone=hand_l redBone=hand_r`；`Logs/player_v35_swings.log` 挥砍截图正常。
  `Logs/player_v35_judgeqa.log`：HOLD 后 `word=BAD visible=False`（无 HOLD 文字）；`SelfTest PASS 83/83`，构建 errors=0 warnings=4。
  截图 `Screenshots/unity_v35_handattach/deepfishqa_01_menu.png`、`crop_menu_hands.png`、`deepfishqa_05_gameplay_run.png`、
  `crop_game_hands.png`、`unity_v35_swings/avatar_swing_blue_a.png`。

---

## v34 制谱器：分开「设置地砖 / 设置音符」，地砖动效 + 任意等分音符落点

- **右侧顶部两个模式**：`◈ 设置地砖` / `♪ 设置音符`。地砖模式只显示 **■ 地砖 / □ 虚空 / ▲ 跳板** 三个笔刷；
  音符模式只显示 **蓝块 / 红块 / 双色和弦 / 擦除 / 蓝长条 / 红长条**，但**地砖网格、轨道竖列和地砖角标照常保留**。
- **地砖动效**（新 `TileEffectData[] tileEffects`，`ChartData.TileEffectAt(row,lane)`）：设置地砖模式点有地砖的格子会选中它并弹出右侧
  `TileFxPanel`；无动效的旧地砖先自动添加一个默认「移动」供修改（旧 D/U/X 会按原行为给出默认坠落/飞起/平移）。
  面板四个类型可切换，全部参数可改、可从「清除这块地砖的动效」恢复普通地砖：
  - **移动**：开始拍/结束拍、起点偏移 XYZ（米，相对地砖原位）、终点偏移 XYZ；单次 / 往返循环；线性 / 先缓后快 / 先快后缓 / 缓入缓出。
  - **飞起 / 坠落**：开始拍、速度（米/秒）、方向（向前 +Z / 向后 −Z / 竖直向上 / 竖直向下）、姿态（始终水平 / 会翻转）。
    从原位上浮/下坠并持续按速度移动；翻转用绕 X 翻滚；离开场景后隐藏。
  - **飞入**：开始拍、起点偏移 XYZ（三维，米）、速度（米/秒）、姿态、速度曲线；开始拍前隐藏，沿起点→原位直线飞入（方向自动由起点决定），
    抵达后停在原位。
  - 运行时 `RunnerGame.UpdateTiles` 对带 `fx` 的 `TileView` 每帧按 `_beat` 直接求值（不依赖旧的触发计时），支持从任意节拍/位置预览和回跳。
    **这些动效是表现层**：碰撞/踩空判定仍按原格 `HasTile(row,lane)`，地砖不会把玩家物理带走。
- **任意等分音符**：音符模式新增「每 2 拍等分 N」（4–48，默认 16，PlayerPrefs `ll_editor_note_div`），步长 `2/N` 拍。
  默认 16 等分自动放大行高到 88px；切到 24 等分自动到 104px（原最大档），并画出细分横线。悬停高亮与点击落点都吸附到
  细分格；蓝/红/和弦和长条都走真实 `note.beat` 浮点落点（16 等分最小步长 0.125 拍，24 等分 0.08333 拍）。
  N>4 时框选会关闭（避免行级框选与细分格含义冲突）；右键/擦除只清掉命中的细分音符，地砖不动。
- **QA** `Logs/player_v34_qa.log`：`noteDiv=16 step=0.125 notes=56→60 smallestNoteGap=0.125 -> noteDiv=24 step=0.08333 notes=60→62 smallestNoteGap=0.08333`；
  瓦片探针：move `base z=4.98 ->5.36@beat1.957 ->8.74@beat3.004`（从1拍开始移动、3拍后到终点）；
  flyin `beat.956 active=False -> beat1.957 pos=0,4.92,19.74 -> beat3.004 pos=0,3.68,16.02`。
  截图 `Screenshots/unity_v34_editor/v34_01..12`；`SelfTest PASS 83/83`，v22 菜单/编辑往返 QA 通过，构建 errors=0 warnings=4、size=153.5MB。
  旧的掉落/飞天/平移笔刷不再出现在界面，旧 `slides`/D/U/X 数据仍保留兼容；选中旧特殊地砖时会转成新动效默认值。

---

## v33 主角换成 DeepFish3D 3D 骨骼模型（CC0 基础六动作，旧 2D 精灵作加载失败回退）

- **来源/许可**：使用 [Tianhang-Cheng/DeepFish3D](https://github.com/Tianhang-Cheng/DeepFish3D) 的「大肥鱼」rigged GLB
  （25 骨骼、13 个 SkinnedMesh、9 张贴图、30fps 动作）。角色模型/贴图和 `idle` / `wave` / `nod` / `jump` / `spin` / `tilt`
  六段基础动作是 CC0；上游的 `victory` / `newOutfit` / `heroes` / `summon` 不是 CC0，已由
  `Tools/prune_deepfish_glb.py` 从随包 GLB 中删掉（同时删掉这些动作独占的 accessor/bufferView 原始数据）。
  详见 `Docs/DeepFish3D_NOTICE.md`。保留署名：模型「大肥鱼」by 不想待在银河系。
- **运行时**：`Packages/manifest.json` 新增 Unity glTFast 6.6.0 + 内置 Animation 模块；`DeepFish3DModel.cs` 在后台用
  `GltfImport.LoadGltfBinary` 加载 `Assets/StreamingAssets/DeepFish3D/dafeiyu_cc0.glb`（最终 16.98MB）。
  glTFast 的 runtime 材质生成在 player build 里会因内置 shader 被裁剪而变粉/材质为空，所以用同一 GLB 截出的 9 张 CC0 贴图 +
  自写 `Assets/Resources/Shaders/DeepFishAvatar.shader`（无光照、Cull Off、贴图+颜色）重绑 13 个蒙皮网格的材质。
- **替换方式**：`PlayerAvatar` 落地仍是原类/原 API；Awake 时挂 `DeepFish3DModel` 子节点，加载完成的 0.4s 内先用原 2D 精灵显示，
  Ready 后隐藏原 `_body` SpriteRenderer（加载失败则继续用 2D）。主菜单 `FrontShowcase` 把模型绕 Y 转 180° 面向镜头，gameplay
  保持背面；前后比例分别按旧精灵 alpha 可见范围标定：前视高 2.47 world，背面高 2.60 world、脚底 y=-.235。
- **动画**：主菜单/跑步 `idle` 连续骨骼摆动；`Jump` → `jump`，`Fall` → `tilt`；`AnimSpeed=0` 倒计时冻结同样生效
  （切 clip 后重置 state speed）。**上游没有 run/walk 片段**，所以 Run 仍是 idle + 原 `PlayerAvatar` 的 bob/sway/挥刀 sprite 反馈，
  不是新的跑步循环；双刃/slash/拖尾/受击/阴影代码保持原样，未动判定与计分。骨骼蒙皮在真实透视相机下自带透视缩短和遮挡。
- **QA**：`Logs/player_v33_deepfishqa.log`：`DeepFish3D ready load=True inst=True anim=True mats=13`；
  模型 bounds `1.86x2.47x1.58`（前台）/`1.95x2.60x1.65`（背面）对齐旧可见精灵 bounds；
  `Screenshots/unity_v33_deepfishqa/deepfishqa_01_menu.png` 与 `04_gameplay_hold.png`；`Screenshots/unity_v33_menuqa` 通过 v22 九宫格往返。
  `SelfTest PASS 83/83`，构建 errors=0 warnings=5、size=153.5 MB（v32 为 120.6 MB，主要是模型+贴图+glTFast）。

---

## v32 判定弹字：只显示主词，删掉所有副标题

- `HudUi` 的判定弹字原本在 `Word`（PERFECT/GREAT/GOOD/BAD/MISS/HOLD）下方还有一行 `Points` 副标题：
  `100% · COMBO n` / `80% · COMBO n` / `65% · COMBO n` / `0% · 连击中断` / `连击中断 · 继续向前` / `长按保持 · 不要松手或移开`。
  这些全部删掉——`ApplyJudgementWord(text,color,size)` 只设置主词，`Points` 文本对象整个移除；`ShowJudgement` 和 `ShowHold` 所有分支都不再传副标题。
- 主词原先 y=20（给下方副标题留空间），现在下移到 y=0，在 160px 高的判定区里真正居中；主词字号、颜色、缩放弹出/淡出动画、底部的判定计数行都保持不变。
- QA `Logs/player_v32_judgeqa.log`：`MISS word=MISS subLabel=False wordY=0.0`；`PERFECT/GREAT/GOOD/BAD/HOLD` 同样 `subLabel=False wordY=0.0`，
  颜色分别仍是原 Palette；`Screenshots/unity_v32_judge/v32_01_miss_word_only.png` 可见只有居中 MISS，没有「连击中断 · 继续向前」。
  `SelfTest PASS 83/83`，构建 errors=0 warnings=4。

---

## v31 主菜单：按键放大，仍以标题中线（x=408）对齐；修正悬停放大的错位

- **放大按钮**（仍以 wordmark 中心 x=408 对称）：宽 428→**520**（x148..668，左右边缘完全一致），高各 +10：
  Play 96、Tutorial/Lab 76（252+252，中间仍 16px 间隙 → 合计 148..668）、Settings 72、Quit 62；字号同步 +2（35/29/28/24）。
  纵向仍用 v24 的起点 560/662/744/822：放大后底部到 884，标题块下缘约 365 到顶 560、底到屏底 1080-884=196、上留白 195，上下平衡。
- **修正“底端没对齐”**：`UiButtonFx` 之前 hover 会 scale=1.035，鼠标停在「设置」时只有它变大（截图里右边缘伸出去）。
  新增 `hoverScale` 开关，主菜单五个按钮全部设为 false：悬停只变亮不缩放，按下仍保留 .965 反馈；任何时刻五键左右边缘/中线都与标题一致。
- QA `Logs/player_v31_qa.log`: 五个按钮 `hoverScale=False`；Play/Settings/Quit `size=520x96/72/62 screenCenterX=326.4`（1536 截图缩放0.8→设计中心408），
  Tutorial/Lab 各252x76，中心 219.2 / 433.6，成对中心仍为326.4。截图 `Screenshots/unity_v31_menu_large/v22_01_main_menu_opening_theme.png`；
  `SelfTest PASS 83/83`，构建 errors=0 warnings=4。

---

## v30 制谱器：框选后可用任意笔刷一起批量编辑（音符/虚空/掉砖/跳板/长条等）

- **选中后可编辑**：框选后，保持选区，右键「笔刷」里选一个笔刷（蓝/红块、双色和弦、擦除、跳板、实心砖、虚空、掉落砖、飞天砖、长条、平移砖），
  再**左键点选区内任意一格** → `ApplyToolToSelection()` 对矩形内每个格子执行一次该笔刷效果；点选区外则取消选区并照常单格编辑。
  （之前 v29 是左键清除选区，现在改为选区内批量应用；选区在应用/批量清除后**保留**，可继续换笔刷连续操作。）
- 实现：`ApplyToolAt` 增加 `_batchApplyingTool` 分支（批量时不逐格 PushUndo/AfterChartEdited）；`ApplyToolToSelection` 一次 `PushUndo` 后逐格调用它，结束后只做一次
  `AfterChartEdited`（一次 `Ctrl+Z` 整体撤销）。为了不让逐行循环把刚加的长条/跳板/平移砖又擦掉，先对选区预清除同类旧物件；
  跳板/平移砖/长条默认各格放 1 个（长条每个选中格默认 1 拍）。擦除笔刷仍走 `DeleteSelectedCells` 批量清除。
  同时修正实心砖在掉落/飞天/平移砖上不复位效果的问题：tool5 现在 `EnsureTileSolid + ClearSlideAt + SetFx('S')`；虚空也会清除该格遗留的平移砖配置。
- QA `Logs/player_v30_rangeqa.log`：先框选 7×3=21 格 → 右键选区 → notes 56→55，undo=1，选区仍保留；
  选蓝块笔刷，框选 5×2=10 格，左键点选区内 → `notes 55→65, undo=2, selection has=True, count=10`；
  再选虚空笔刷，框选 3×2=6 格，左键选区 → `region present=10→0 gap=0→6, notes 65→59, undo=3`，选区保留；
  同一 6 格选区立刻换「实心砖」再点选区 → `present=0→6 gap=6→0, undo=4`，证明选区不用重拉、可连续换笔刷批量编辑。
- 截图：`Screenshots/unity_v30_batchapply/rangeqa_10_batch_apply_notes.png`（批量蓝光块）、`rangeqa_11_batch_apply_void.png`（批量虚空）、`rangeqa_12_batch_apply_solid.png`。
  `SelfTest PASS 83/83`，构建 errors=0 warnings=4。

---

## v29 制谱器：鼠标左键拖动框选多个砖格；可批量清除

- **拖动框选**：在网格某格按下左键并拖到另一格 → 进入矩形框选（金色半透明蒙层 + 金框），覆盖起点格到当前格的连续行×列；
  选区从画布视图独立保存，随手滚动/缩放/跳拍会重绘位置（被视口裁切的部分不显示，拖出当前可见行时限制在可见范围）。
  `EditorGridInput` 新增 `IBeginDragHandler/IDragHandler/IEndDragHandler`；`OnPointerDown` 记起点格，`OnBeginDrag` 才开始框选（普通单击不会误触）。
  拖动阈值由 Unity EventSystem 判定，单次点击仍是原笔刷/原有操作；`EditorClick` 同时用 `_dragSelecting`（点击先于 EndDrag 的顺序）和 `_suppressGridClickFrame`（EndDrag 先于点击的顺序）吞掉拖拽释放产生的误点击。
- **选区可做什么**：
  - **Delete / Backspace**，或**右键点选区内任意一格** → 用一个 Undo 事务批量清除矩形内的光块、跳板、长条、平移砖（`DeleteSelectedCells` 对每格调 RemoveNotesInCell/RemovePadAt/ClearSlideAt/RemoveHoldsCoveringCell，一次 `PushUndo`）；无东西可清时撤销栈回滚并提示。
  - 左键点格子（选区内外）会先取消选区并按当前笔刷正常操作；`Esc` 先取消选区（不退出编辑器）；开始试听/撤销/切换谱面也会清选区；滚轮/缩放/跳拍保持选区并更新蒙层。
  - 状态栏会报 `已框选 R × C = N 格（拍 X–Y，轨道 A–B）。按 Delete / Backspace 或右键选区批量清除；Esc 取消选择。`
- QA `Logs/player_v29_rangeqa.log`：框选前 `has=False notes=56`；模拟真实 pointer 顺序 `EditorPointerDown→EditorDragBegin→EditorDragUpdate→EditorDragEnd` 从 row100 lane4 拖到 row106 lane6 →
  `dragSelect=True has=True rows=100..106 lanes=4..6 count=21 rect=344.7,-60.0 268.7x724.0 notes=56`（注入的拖拽期/同帧 click 均被吞，未误加光块）；
  再走真实 `EditorClick(...,Right)` 右键选区内 → `has=False notes=55 undo=1`（只删掉该区唯一光块，原56→55，一次 Undo）。
- 截图 `Screenshots/unity_v29_dragselect/rangeqa_08_drag_selection.png`（金色区域框选 7×3=21格）、`rangeqa_09_after_batch_delete.png`。
  `SelfTest PASS 83/83`，构建 errors=0 warnings=4。

---

## v28 制谱器：删掉 左扩/右扩 与统计框；右侧新增可点击跳转的纵向进度条

- **顶栏去掉 `ExtendLeft` / `ExtendRight`（左扩 N/3 / 右扩 N/3）两个按钮**；点外侧格子仍会自动扩轨，`ExtendSide` 保留。
  同时删掉 `_extendLeftText/_extendRightText`，构建恢复 warnings=4。顶栏 CountsTop 右侧到导出按钮留空，不再挤两个灰按钮。
- **左侧 StatsBox 整块删掉**：深色圆角框、蓝边、「202 BPM · 自定义 · 156.8 秒 / 光块… / 掉落…」三行说明全部移除。
  只保留「导入歌曲… / 导入曲绘…」两个按钮（直接挂在 LeftPanel：`ImportAudioButton` x26/y250/w134，`ImportCoverButton` x162/y250/w132），之后各段整体上移 52px 收紧（滚动视图 328、试听 482、试听参数 665、预览段 792、底部快捷键 892 不变）。
- **网格右侧纵向进度条**：
  - `GridWidth` 1094→1070 让出右侧空间；`ProgressRail` 放在 GridPanel x1086/y56/w20/h868（与网格视口同高），深色圆角轨道 + 蓝色外框；
  - 内部 `Fill` 从底部向上按 `playheadBeat / MaxPlayheadBeat` 填满（青色），`Knob` 金色滑块在当前位置；`UpdatePositionInfo()` 每次刷新（滚动、上一拍/下一拍、试听播放、缩放、点击跳转都同步）；
  - 新 `EditorProgressInput`（`IPointerDownHandler` + `IDragHandler`）把点击/拖动位置的局部 y 换算成 0..1：底部=0 拍，顶部=最后可玩拍；再按 `rowStepBeats` 对齐到最近行并 `JumpToBeat()`（会先停试听、把蓝线移到该拍、重新滚动画布）。左键才响应。
- QA `Logs/player_v28_rangeqa.log`：`ExtendLeft=True ExtendRight=True StatsBox=True Stats=True ImportAudio=True ImportCover=True`（True=已删/保留正确）；
  `DevProgressClickForQA(0.25)` → `beat=34.00 pos="第 34 拍 · 00:15.94"`；`0.80` → `beat=108.50 pos="第 109 拍 · 00:50.86"`（真实 PointerEventData 打到进度条 pointer handler）。
  截图：`Screenshots/unity_v28_progress/rangeqa_06_progressbar_25.png`、`rangeqa_07_progressbar_80.png`、`rangeqa_01_editor_range.png`（无 StatsBox/无左右扩按钮）。`SelfTest PASS 83/83`，构建 errors=0 warnings=4。

---

## v27 界面：当前位置只显示整数拍数 + 音频时间

- `ChartEditorController.UpdatePositionInfo` 不再显示「行 N」和「试听中」；格式改成 **`第 25 拍 · 00:11.48`**。
- 拍数按当前行拍值四舍五入到整数（`floor(beat + 0.5)`，24.5 → 25）；时间用当前 `playheadBeat * SecondsPerBeat + musicOffsetMs/1000`，
  按 `mm:ss.ff` 显示（分/秒两位 + 百分秒，含音乐偏移；例如 24.5 拍 @128 BPM = 00:11.48）。
- QA `Logs/player_v27_rangeqa.log`：半拍位置 `beat=24.50 … pos="第 25 拍 · 00:11.48"`；试听推进后 `pos="第 26 拍 · 00:11.95"`，已无「行」「试听中」/小数拍。
  秒数预览、循环淡入淡出、selftest 仍通过。截图 `Screenshots/unity_v27_beat_time/rangeqa_03_editor_beat_time.png`；`SelfTest PASS 83/83`，构建 errors=0。

---

## v26：预览时间段改为音频时间（秒），不再按拍数

- `ChartData` 新增 `previewStartSec / previewEndSec`（音频秒，左闭右开）。生效字段不再使用 `previewStartBeat / previewEndBeat`；旧 beat 字段只留作旧存档迁移读取。
- 制谱器左下「预览段」改为**秒**：
  - 输入框加宽到74（字体13），显示两位小数（如 `9.25 – 12.50 秒`），右侧单位 `拍`→`秒`，`全曲` 一键设为 `0.00 – 谱面时长`；
  - 校验：开始 ≥0、小于结束、小于谱面时长；结束 >开始、≤谱面时长；非数字/越界都拒绝并还原；
  - 状态栏：`选曲预览时段：9.25 – 12.50 秒（音频时间，直接对应音乐播放位置，不随 BPM / 音乐偏移变化）…`。
- 预览播放（AudioManager.PlayPreview）直接取 `previewStartSec / previewEndSec` 作为 AudioSource.time 范围，**不再乘拍长、不再加 musicOffsetMs**；原有只循环该段 + 淡入淡出不变（fade 内/外仍按区间长度）。
- 时长基准 `ChartData.PreviewDurationSec = lengthBeats*60/bpm`；导入新歌若此前是整曲预览，会跟随新音频时长延长尾部；自定义的秒区间保持不动。改 BPM 时自定义秒区间保持；若之前是整曲且时长改变，整曲范围跟随新总时长。
- **旧存档迁移**：`NormalizePreviewRange()` 发现没有有效新秒字段时，用旧的拍范围 `beat*60/bpm` 转成秒并保存；完全没有预览字段的旧谱回退为 `0 … PreviewDurationSec` 整曲。已存在的旧谱无需重设。
- QA `Logs/player_v26_rangeqa.log`（`--rangeqa`）：
  - `chartSec start=9.000 end=11.000 durationSec=63.750 lenBeats=136`；旧拍数据 `20..24`（128 BPM）自动迁成 `9.375..11.250`；
  - 控制器输入 `9.25 / 12.5` → `previewSec=9.25..12.50`；输入 `abc`、结束 `4`、结束 `999` 全部被拒并还原；
  - 播放时故意设 `musicOffsetMs=10`，`Audio.DevPreviewProbe` 仍为 `range=9.000..11.000`（证明秒区间不经偏移），循环/淡入淡出实测 `t0 time9.085 vol0.083 → t1 9.640 vol0.437 → t2 10.515 vol0.353 → t3 9.085 vol0.083（已回环）→ t4 9.427 vol0.414`。
  - 截图 `Screenshots/unity_v26_preview_seconds/rangeqa_02_editor_inputs.png`；`SelfTest PASS 83/83`，构建 errors=0。

---

## v25 排版：主菜单按钮与标题水平对齐（等宽同边）+ 去掉标题黑色底块

- **标题底块**：`Tools/generate_art.py` 的 `make_logo_and_icon()` 不再绘制 `(130,100)-(1350,472)` 的深色圆角矩形 plaque；
  重新生成 `Assets/Resources/Art/logo.png`（1480×620）。标题、青色/红色辉光、交叉双刃、英文副标题、分隔线与「双刃音游 · 踏光而行」全部保留；`icon.png` 未变。
  主菜单仍是深色 LeftShade 背景，去掉的是标题自身那块底板。
- **水平对齐**：按 wordmark 可见字形范围（原图 x301..1178，显示在 48+301*720/1480≈194 到≈622）把左侧内容统一对齐到 **x194..622（宽428）**：
  - `BuildTag` x86→194；
  - `PlayButton` x84/w520 → x194/w428；
  - `TutorialButton` x194/w206，`LabButton` x416/w206（两枚合起来正好194..622）；
  - `SettingsButton` x194/w428，`QuitButton` x194/w428。
  - 纵向位置保持 v24 的下移结果（560/662/744/822）；字号、颜色、样式不变。现在按钮的左右边缘与上方「鲸跃光轨」标题的左右边缘对齐，整体也由原来的中心344px 对上标题中心408px。
- QA: `Logs/player_v25_qa.log`（BGM/卡片隐藏/编辑往返仍通过）；`Screenshots/unity_v25_menu_align/v22_01_main_menu_opening_theme.png`；`SelfTest PASS 83/83`，构建 errors=0。

---

## v24 排版：主菜单左侧按键整体下移 170px，填补卡片移除后的下方留白

- v23 删除左下歌曲卡片后，主菜单左侧按钮堆叠在 390–706px，下方剩余约370px 空白、显得头重脚轻。
- 只在 `ShowMainMenu` 平移按钮的纵向位置（x/尺寸/样式不变）：
  - PlayButton `-390 → -560`；TutorialButton/LabButton `-492 → -662`；
  - SettingsButton `-574 → -744`；QuitButton `-652 → -822`（均相对顶部锚点）。
- 现在按钮组 560–876px，与标题说明（到约365px）之间留白约195px、与底边留白约204px，在标题以下的左侧区域里视觉居中；下方空区不再只堆在底部。
- QA: `Logs/player_v24_qa.log` 主菜单 BGM/卡片移除/编辑往返仍全部通过；`Screenshots/unity_v24_menu_centered/v22_01_main_menu_opening_theme.png`；`SelfTest PASS 83/83`，构建 errors=0。

---

## v23 更正：主菜单左下角的「当前曲目 / NOW SELECTED」歌曲卡片整块移除

- 上一版把“底下的曲子不显示”误解成“卡片缺曲绘”，反而补了 `CardJacket`。这次按真实意思更正：**不保留、不显示**主菜单左下角整张 `SelectedChartCard`。
- `GameUi.ShowMainMenu` 中删除了整块 card：标题 `当前曲目 / NOW SELECTED`、主题色边框、`CardTitle/CardSub`、难度/作者、曲绘 `CardJacket`、最佳成绩/「尚未留下成绩」、提示文字、整卡点击进选曲的 Button/UiButtonFx 全部去掉。
- 主菜单现在只保留左上的标题/菜单按钮与右侧 3D 舞台/角色皮肤入口；选曲从上方「选曲 / 开始演奏 ▶」按钮进入。v22 的循环开场曲、去掉玩法说明入口、选曲页「编辑该谱面」返回选曲逻辑全部保留。
- QA `Logs/player_v23_qa.log`: menu `menu[playing=True time=1.216 loop=True length=32.000 clip=menu_lumen_overture] preview[playing=False] howto=False cardJacket=False songCard=False`；afterEdit/afterBack 仍正常；`SelfTest PASS 83/83`，构建 errors=0。
- 截图 `Screenshots/unity_v23_no_card/v22_01_main_menu_opening_theme.png`（主菜单左下已无歌曲卡片）。

---

## v22 主菜单：开场曲循环 / 补上当前曲目曲绘 / 去掉玩法说明入口 / 选曲页「编辑该谱面」

- **开场曲《Lumen Overture》**：`Assets/Resources/Audio/menu_lumen_overture.wav`（32.000 秒，120 BPM，16 小节，D 大调 Dmaj9–Bm9–Gmaj7–A6/9，44.1kHz 16-bit 立体声，5.4 MB）。
  - 全部用 numpy 从零合成：宽 pad、脉冲贝斯、8 分音符玻璃拨弦、钟声主旋律、轻鼓、海浪氛围；源码 `Tools/generate_menu_theme.py`（无外部采样）。
  - 循环无缝：所有音符尾巴/回声按环回写入，实测首尾采样差 0.0089 < 普通相邻采样差中位数 0.017；RMS 0.230 / peak 0.860。`AudioManager` 独立 `_menuTheme` AudioSource，`loop=true`，主音量走 `settings.music * 0.52`。
  - 进主菜单 `EnterMenu()` 播放；离开 Menu（选曲/制谱/谱面库/游戏）自动停；在设置/皮肤/教程等从主菜单弹出的 overlay 里继续播；返回选曲则停开场曲并恢复该谱面的预览（`PlayPreview` 会先停 menu theme）。
- **底部当前曲目卡片不显示曲绘**：`ShowMainMenu` 的 selected chart 卡片右上补回 `CardJacket`（126×126，`ArtLib.Spr(chart.jacket)`，外扩金框）；标题/副标题/作者缩窄并加 BestFit，避免压到曲绘。现在卡片显示 1:1 曲绘。
- **删掉「玩法说明」入口**：主菜单不再有 `HowToButton`；设置按钮加宽到整行（520×64）。玩法说明仍在新手教程里；旧 `OpenHowTo/ShowHowTo` 代码保留但主菜单已无入口。
- **选曲界面「制谱工坊 · 谱面库」→「编辑该谱面」**：按钮仍名 `EditSelected`，文字改「编辑该谱面」，点击 `EditSelectedChartFromSongSelect()` 直接 `EnterEditor(SelectedChart.Clone())`，不经过谱面库。
  - 新增 `_editorOpenedFromSongSelect` 标志；从选曲进入后按返回/Esc/保存退出，`DestroyEditorAndEnterMenu` 会更新 SelectedChart 后 `ReturnToSongSelect()`，回到同一个选曲界面并选中刚编辑的谱；从主菜单/谱面库进入仍走原谱面库返回流程。
- **QA**（`Logs/player_v22_qa.log`, `--v22shots`）：menu `playing=True time=1.195→3.221 loop=True length=32.000 clip=menu_lumen_overture preview[playing=False] howto=False cardJacket=True`；
  选曲 `editLabel="编辑该谱面" menu[playing=False] preview[playing=True]`；afterEdit `ChartEditor editor=True fromSelect=True`；
  afterBack `SongSelect fromSelect=False sameId=True preview[playing=True]`；回主菜单 `themeRestart menu[playing=True]`；
  设置 overlay `return=Menu menu[playing=True]`，关闭后仍 playing。`SelfTest PASS 83/83`，构建 errors=0 warnings=4。
  截图 `Screenshots/unity_v22_menu_edit/v22_01_main_menu_opening_theme.png`、`v22_02_songselect_edit_button.png` 等。

---

## v21 修复：制谱器窄栏文字溢出 + 精简滚动/缩放栏 + 放大网格上限提高

- **当前位置溢出**：`PositionInfo` 由 `当前位置  第 53.0 拍  ·  行 106  ·  试听中`（19号字，超过280px栏宽）缩为
  `第 53.5 拍 · 行 107 · 试听中`（16号字），左右20px内居中显示，试听中3位拍号也不会顶出左边栏。
- **平移砖笔刷说明标题叠字**：未选中时的 `⇄ 平移砖 · 点格子放置或选中` 改成 `⇄ 平移砖 · 未选中`；右上「右键清除」从贴边 x=258..352 移到 x=224..338，
  不再被说明框右边裁掉，也不再和标题相撞。选中后标题仍为 `⇄ 平移砖 · 起止设置`，四个输入框（起点轨/终点轨/开始拍/结束拍）完整可读。
- **按反馈删除滚动/缩放栏两处内容**：
  - 删除第一排 `ScrollUp` / `ScrollDown`（▲上移4行 / ▼下移4行）两个按钮；滚轮、拖动、首拍/末拍仍可用。
  - 删除最下面一排 `ZoomInfo`（网格行高 62 px · 显示 14 行）说明；`_zoomInfo=null`，`UpdateCounts` 空引用保护保留。
  - 其余模块整体上移收紧，底部留回一条小字快捷键提示（空格试听 · F5 试玩 · Ctrl+S 保存 · Ctrl+Z 撤销），不再留大洞。
- **放大网格上限更大**：`RowHeights` 从 `{48,54,62,72}` 扩为 `{48,54,62,72,88,104}`。
  默认仍是62px；再点两次放大到88/104px，最多再按也只停104px（104px时可见8行，自动重算网格视口/固定蓝线/滚动范围）。
  QA log: `rangeQA zoomMax ... zoom=5 rowH=104 visibleRows=8`（3次ZoomIn后仍5，证明上限生效）。
- 截图：`Screenshots/unity_v21_layout/rangeqa_03_editor_preview_position.png`、`rangeqa_04_editor_zoom_max.png`、
  `rangeqa_05_slide_panel_no_selection.png`；`SelfTest PASS 83/83`，构建 errors=0。

---

## v20 修复：曲绘金框现在真的在图片外面，把 1:1 曲绘完整圈住

- 原因：`UiKit.AddOutline` 的 9-slice 描边是画在**它自己的矩形内部**的（可见金线在框边约 4–10px 处）。
  v18 图片经过 1:1 裁剪后正好铺满 380×380 的 `cover` 矩形，于是金线压在图片里面、图片四边露在金框外，看起来“框没圈住图”。
- 新增 `UiKit.AddOuterOutline(rt,color,pad)`：先按原方式建描边，再把描边 RectTransform 的 offsetMin/offsetMax 各向外扩（`-pad,+pad`），
  让可见金线落在图片边缘外侧约 2–3px，四边和圆角都完整包围曲绘。
- 已应用到全部曲绘显示处：选曲页大曲绘（pad=9）、选曲列表缩略图（pad=7）、加载页曲绘（pad=9）、结算页曲绘（pad=9）。
- 实测：选曲页截图 `Screenshots/unity_v20_coverframe/coverqa_01_songselect_legacy_cropped.png`；
  原来金线 x≈757..1061 与图片同宽，现在金框 x≈753..1064、y≈133..443，包住图片的 756..1061 / 136..440。`SelfTest 83/83`，构建 errors=0。

---

## v19 新功能：制谱器设置选曲预览时段；选曲界面只循环该段并淡入淡出

- 新数据：`ChartData.previewStartBeat / previewEndBeat`（单位：拍，左闭右开）。`EnsureDefaults` 调用 `NormalizePreviewRange()`：
  旧谱/新谱没设过时自动归一为 **0 – lengthBeats（整曲）**；输入越界或 end≤start 会自动修正；改 BPM 后也会 clamp。
- 制谱器左下「试听参数」底部新增 **「预览段 [开始] – [结束] 拍 [全曲]」**：
  - 两个输入框可直接输小数拍（最多两位），改完状态栏会同时显示对应**音频秒数**（已计入音乐偏移）；
  - 「全曲」一键恢复 0–lengthBeats；
  - 非法输入（非数字、负数、开始≥结束、结束>总拍）会拒绝并还原；
  - 修改只影响选曲界面的预览，不影响游戏内试听/正式游玩；随谱面保存和 `.llchart` 导出/导入。
- 选曲界面（AudioManager.PlayPreview）：
  - 将拍范围转成音频秒：`startSec = previewStartBeat*SecondsPerBeat + musicOffsetMs/1000`，end 同理，clamp 到音频长度；
  - 关闭 AudioSource 自带整段循环，改为手动只循环 `[startSec,endSec)`：到结束点先 Stop→seek →Play 回起点，不会整首歌乱播；
  - 循环淡入/淡出：音量包络 `min(fadeIn: (t−start)/min(0.45s, 30%段长), fadeOut: (end−t)/min(0.65s, 30%段长))`，乘到基础音量上；每次重新进入起点都会重新淡入。
- 实测（`Logs/player_v19_rangeqa.log`，对 lumen-leap-low 克隆，BPM128，区间20–24拍）：
  - 编辑器输入21.5→26 → `range=21.5..26`；输入非法abc、结束4（≤start）都被拒绝保持21.5..26；
  - 音频换算 range=9.375..11.250s（20*.46875=9.375）。`t0 time=9.439 vol=0.062`（淡入初期）→ `t1 time=10.015 vol=0.437`（满音量）→ `t2 time=10.868 vol=0.296`（接近结束淡出）→ `t3 time=9.546 vol=0.166`（已经回环到起点附近，重新淡入）→ `t4 time=9.908 vol=0.437`（满音量）。
  - 截图 `Screenshots/unity_v19_range/rangeqa_01_editor_range.png` / `rangeqa_02_editor_inputs.png`；`SelfTest PASS 83/83`，构建 errors=0。

---

## v18 修复：导入曲绘自动中心裁剪为 1:1，方形曲绘框完整铺满

- 原因：`ImportCover` 过去只把原图原样复制到 CustomAssets，保留原宽高比；`ArtLib.Spr(path)` 又按整张原图创建 Sprite，
  SongSelect 的 `preserveAspect=true` 只会等比缩小，竖长截图/拼图就留在方框里显示成缩略图带白边，看起来完全不匹配。
- 现在导入（PNG/JPG）：
  - 读取原图，取 `side = min(width,height)`，从正中裁出 1:1 正方形，再采样成最多 512×512；
  - 写成真正的正方形 PNG 到 `CustomAssets/<谱id>_cover.png`，并 `ArtLib.Forget(dest)` 清掉旧缓存后重新加载；
  - 状态提示会显示裁剪后的尺寸（512×512）。
- 旧曲绘也兼容：`ArtLib.Spr` 对自定义图片文件直接按中心 1:1 子矩形创建 Sprite（不用重新导入也能立即修正显示）。
  新的导入则文件本体就是 1:1；以后导出/发给别人也是正方形文件。
- 验证（`Logs/player_v18_coverqa.log`、`Screenshots/unity_v18_cover/coverqa_01_songselect_legacy_cropped.png`）：
  旧的非方形封面 680×633 → 显示 Sprite 633×633（中心裁剪）；
  `WriteSquareCover` 从这张图生成 `512×512` PNG（520,547 bytes）；选曲页主曲绘与左侧缩略图都变成正方形并完整铺满金框，不再露出白边/多张缩略图。
  `SelfTest PASS 83/83`，构建 errors=0。

---

## v17：试听倍速 / 文字排版 / 音乐偏移 / 教程残留 / 流速视角 / 平移砖可配置 / 长条起止可调

1. **试听倍速 0.10–1.20×**：左侧「试听参数」新增 `− / 数值 / ＋ / 复位`（0.05×步进）。改速会实时设置试听 AudioSource.pitch；无原曲的节拍器试听用同一倍速推进节拍时钟。默认1.00×，记在 PlayerPrefs `ll_editor_preview_speed`，重启后保留。只影响制谱工坊试听，不影响正式游玩。
2. **文字放不下**：把全部笔刷说明压到 1–2 行（字体17→16、图标文字17→16），解决旧截图里「平移砖」说明溢出笔刷框压到「试玩与测试」的问题；v16新增的长跳板说明也改成短提示。新增的平移砖输入框都给了充足的 88px 宽。
3. **音乐偏移（0.5ms）**：`ChartData.musicOffsetMs`，左侧「音乐偏移 ms（+晚 −早）」可输入精确数字或点 −0.5 / +0.5，范围±2000ms、0.5ms取整。预览与正式游玩都用 `beat=(music.time−offset)/spb`，预览起播定位到 `startBeat*spb+offset`；正数=音乐更晚，负数=音乐更早。随谱面保存/导出/导入。
4. **教程打掉的音符残留**：根因是 `UpdateNotesVisuals` 在 `revealBeat>0` 的教程分支每帧按“已揭示”把 `go` 重新 SetActive(true)，覆盖了 HitNote 的隐藏。现在只有 state 0（待击）/2（MISS渐隐）的教程水晶会显示；state1（已命中）保持隐藏，长条头/已消失的也不再复现。
5. **更改流速时视角/人物比例不动**：`RunnerGame` 相机不再乘 `_runMul`（8.7、8.0、倒计时8.25/15.45全部改固定距离），FOV不再含 `_speed` 项，只保留腾空/连击/结束等状态项；相机 z 直接锁定目标（去掉了速度越快滞后越大的 Lerp 滞后）。另把人物 `RefreshPlayerTransform` 的视觉 z 向后移 `AvatarBackViewOffset=0.55`（在视角中稍靠后）。实测 runSpeed1 vs2：`fov=57.000`，`avatarTop=0.3664 avatarBottom=0.1733 avatarHeightVP=0.1930 avatarWidthVP=0.1271 avatarCenterX=0.5000` 完全一致。
6. **平移砖可配置 + 右键可删**：
   - 新 `SlideData{row,fromLane,toLane,startBeat,endBeat}`（`ChartData.slides`，旧谱没有则为空、旧X砖行为不变）。
   - 选「⇄ 平移砖」笔刷后，右侧说明框变成四输入框：**起点轨 / 终点轨 / 开始拍 / 结束拍**（轨道1–11）。点空格放砖并自动选中；点已有平移砖选中并回填；改起点轨会把X标记移到新轨并补实；开始/结束是绝对拍，线性的从起点轨移动到终点轨，结束后停在终点。**右键/橡皮擦**把平移砖恢复成普通实心砖并删掉配置。
   - `RunnerGame.UpdateTiles` 对带 `slide` 的X砖按 `_beat` 插值 x 从 fromLane→toLane（0→1，超过结束拍保持终点）；旧无配置X砖仍用原自动滑动逻辑。沿用原先“平移砖是地形视觉动画”的定位，地砖碰撞判定未改。
7. **长条起止可自己设置 + 仅有长条也能试玩**：
   - 根因：`StartTestPlay` 只检查 `_chart.notes.Length`，只放长条(holds)时被挡。现在 notes+holds>0 即可试玩。
   - 新增两段点击：选蓝/红长条笔刷 → 点第一格定**起点（打击位置）**（格子青框高亮）→ 再点**同一列下方任意格**定结束位置（含该格 = 结束拍在格末）。支持任意长度（向下多行）；未完成时右键取消。已放长条右键/橡皮擦点其覆盖的任意一格都能整条删除。
   - `HoldData.lengthBeats` 自动按 (endRow−startRow+1)*rowStep 写入，所有覆盖格补实心砖；`BuildAutoRoute`/`StartHold` 等原本就用 lengthBeats，所以长条试玩、自动路线、结算都支持自定义长度。目前长条仍为同列竖向（不支持斜向）。

### v17 QA
- `Logs/player_v17_qa.log`（隔离副本 `--v17shots`，不保存用户的谱）：
  - 初始 speed1.00×，SpeedMinus×2 → 0.90×；OffsetInput 输入12.5 → off=12.5。按试听：`previewSpeedA beat=.49 audioTime=.243`（(.243−.0125)/.46875=.49），约1秒后 `beat2.50 audioTime1.184`（0.9×实测音频时钟变慢），`metro=False` 原曲。
  - 平移砖：新建 `from6/to7`→改 `from4/to8/start3.25/end4.75`；右键后 slides=0,X=0。
  - 长条：起点10行→终点15行得 `holds=3`、新条 `5.00..8.00/len3.00/lane5/color0`；右键中点后整条消失（holds2）。新建空白谱只放一条红长条→ `holdOnlyAfterTest state=Playing runner=True holds=1 beat=.51 waiting=1`（能试玩，长条在场上）。
  - 流速视角：runMul1 vs2 的相机/人物视口数据完全一致（见上）；教程 autoplay第69拍命中后 `hit=1 hitStillVisible=0`。
- `Logs/player_v17_selftest.log`: **SelfTest PASS 83/83**；构建 errors=0 warnings=4。
- 截图 `Screenshots/unity_v17_all/`（保留关键帧，见文件）。

---

## v16 更新：跳板腾空时长可以自定义（默认 + 单个跳板覆盖）

- 数据：`PadData` 新增 `airBeats`（>0 表示该跳板自己的腾空拍数；0 表示跟随 `ChartData.jumpAirBeats` 默认值，兼容旧谱）。
  新增 `ChartData.PadAirBeats(p)` 统一取有效时长。
- 编辑（制谱工坊 → 选 **▲ 跳板** 笔刷）：右侧原笔刷说明框会切换成 **「▲ 跳板 · 腾空时长」** 控件，带 **− / +** 按钮，每次 0.5 拍，范围 0.5–12 拍：
  - 未选中任何跳板时显示 **「默认 X.X 拍」**：改的是整张谱的默认腾空，所有没有单独设置的跳板跟着变。
  - **左键点已有跳板**会选中它（格子青色描边，值显示 **「选中 X.X 拍」**），再用 −/＋只改这一个跳板；右键/橡皮擦仍可删除。
  - 放置新跳板后会立即选中它，方便马上单独调；每个跳板的格子里会直接显示自己的 **「▲ X.X拍」** 徽标。
  - 改时长会自动把新的落点行补成实心砖（旧落点地砖保留），并把 `autoRouteValid` 标为待检查/保存时自动重建。
- 玩法/路线：`IsAirBeat`（空中光块高度）、`RunnerGame.StartJump` 的 `_jumpEndBeat`（实际腾空与落地）、
  `BuildAutoRoute` 的 land 路点、`ValidateAutoRoute` 的跳板落地模拟都改为使用 `chart.PadAirBeats(pad)`，不再是全局 2 拍。
- QA（`Logs/player_v16_padair.log`）：对 `lumen-leap-high` 的克隆在编辑器里用真实左键点到第39拍跳板 → 选中 2.0 拍 →
  + 两次 → **3.0 拍**（`pad0=3.0, pad1=2.0`）；再选第二个跳板显示 2.0；切回其他笔刷再切到跳板笔刷后点 + →
  **默认 2.5 拍**，此时 `pad0=3.0`（单独覆盖保留）、`pad1=2.5`（跟随默认）。
  截图 `Screenshots/unity_v16_padair/padair_01_pad0_selected.png` / `padair_02_pad0_air3.png` / `padair_04_default25.png`。
  `SelfTest PASS 83/83`（新增默认继承、单个 3 拍腾空窗口、默认 4 拍覆盖、自动路线 land 路点用 per-pad 时长的检查），构建 errors=0。

---

## v15 修复：改过 BPM 后，试听/试玩仍然播放导入的原曲（不再回退节拍器）

- 原因找到了：你的 `Desultory Signals` 是 `bpm=202`，但 `sourceBpm=120`（导入歌曲那一刻的 BPM）。旧版在
  `ChartEditor.StartPreview` 和 `RunnerGame.SetupAudio` 里都写了 `Mathf.Abs(bpm-sourceBpm)<=0.01` 才使用原曲，
  所以你改了 BPM 之后，原曲被有意跳过，改用节拍器。
- 现在：**只要谱面有 audioName，试听和试玩都优先用这首歌**；BPM 只是节拍网格的速度，不再决定是否用节拍器。
- 改 BPM 会自动重算时长，保证整首歌都装得下：
  `ChangeBpm` 用 `clip.length * newBpm / 60`（拿不到 clip 时按 oldBpm 比例推算）更新 `lengthBeats`，保护已写音符/长条/跳板的末尾，
  把 `sourceBpm` 同步为当前 BPM，并把播放头保持在固定蓝线。
- 旧存档迁移：`SaveSystem.LoadFromFile` 对 BPM≠sourceBpm 的旧音频谱自动把 `lengthBeats` 按 `bpm/sourceBpm` 拉长并同步 `sourceBpm`。
  你的谱 `313.5 → 527.5` 拍，即 `93.1 秒 → 156.7 秒`（和实际 6.2MB MP3 的时长一致）。只在内存中修正，不会擅自改你的谱文件。
- 实测（`Logs/player_v15_scrollshots.log`，对当前选中的这份谱，只读克隆）：
  `bpm auto-audio sync ... sourceBpm 120 -> 202 length 313.5 -> 527.5`；
  `scrollProbe previewStart ... metro=False bpm=202 sourceBpm=202 lengthBeats=527.5`（截图状态「正在试听 · 第7.5拍（原曲）」）；
  再点 +1：`bpm=203 sourceBpm=203 lengthBeats=530.5`；`lineY=682` 全程不变。`SelfTest PASS 79/79`，构建 errors=0。

---

## v14 修复：蓝线在屏幕内始终不动，鼠标滚轮只滚动谱面

- 起因：v12 的 `UpdatePlayheadVisual` 仍按 `_viewRowStart/_playheadBeat` 计算蓝线 y；滚轮改变 `_viewRowStart` 后蓝线会跟着上下跳甚至滚出屏幕。
- 现在 `FixedLineY = 682f` 是网格内固定的蓝色判定线位置。`UpdatePlayheadVisual` 永远把 Playhead 锚在 `y = -682`，编辑、滚轮、缩放、试听全部一样。
- 滚动状态统一为 `_viewRowStart`（整数）+ `_previewFrac`（0..1 的平滑小数），当前拍由固定线所在的连续行推导：
  `RowAtLine = _viewRowStart + _previewFrac + (visibleRows - 1) - FixedLineY / rowHeight`。
  - 鼠标滚轮上/「▲ 上移 4 行」/PageUp：viewStart 增 3/4 行 → 谱面向上翻到更晚的拍（拍值变大）；滚轮下/下移/PageDown同理向更早拍。
    只改 viewStart 与线下的 `_playheadBeat`，**蓝线 y 不动**。
  - 「上一拍/下一拍」、↑/↓：改变 `_playheadBeat` 后 `SnapScrollToPlayhead()` 反向滚动谱面，让新拍仍落在固定蓝线上（而不是移动蓝线）。
  - 点击格子只编辑该行，不再把蓝线/playheadBeat 跳到所点行；首拍/末拍按钮用 `JumpToBeat` 把首/末拍滚到固定线。
  - 缩小/放大网格：保持同一拍在蓝线下，行高变化后 `_previewFrac` 可能是小数；`LocateCell`/hover 已补偿 `_previewFrac*rowHeight` 的垂直偏移，点击不会错行。
  - 试听 `SetPreviewScroll` 用同一固定线公式；停止试听会取最近拍并 `SnapScrollToPlayhead`，蓝线依然不动。
- QA（`Logs/player_v14_scrollshots.log`，最终 build 重跑）：initial `lineY=682 viewStart=-2 playRow=0` → wheelUp `lineY=682 viewStart=1 playRow=3 beat=1.5` → wheelDown 回到 `viewStart=-2 playRow=0 lineY=682`
  → next1/5/13/14/15 全部 `lineY=682` 而 viewStart -1→3→13；previewStart/Run 与 afterPreview、zoomOut、zoomRestored 全部 `lineY=682`（zoomOut 后 viewStart19 frac≈.63，blue line/report拍11不变）。
  截图 `Screenshots/unity_v14_fixedline/`。`SelfTest 79/79`，构建 errors=0。
  自检同时修正：尚未写任何音符/长条的空白自建谱（用户正在编辑）不再被“必须已有自动路线”的断言误判；其余谱仍全部通过。

---

## v13 新功能：本地素材文件夹 + 可分享的谱面包 `.llchart`（含音频/曲绘/谱面信息）

### 本地素材文件夹（直接可用）
导入歌曲/曲绘后，它们会和自定义谱面一起保存在：

`%USERPROFILE%\AppData\LocalLow\LumenLeap Studio\鲸跃光轨\CustomAssets\`

- 游戏启动时就通过 `SaveSystem.CustomAssetsDir` 创建该文件夹（不再等到首次导入才出现）。
- `CustomAssets` 里存的是导入的音频、曲绘的原始文件副本；`…\鲸跃光轨\Charts\*.json` 存本地自定义谱面。
- 这些目录都在本机用户数据里，不随 git/克隆走；分享给别人用下面的 `.llchart`。

### 导出谱面包
- 制谱工坊顶部栏新增 **「导出谱面」** 按钮（在「保存」和「新建」之间）。
- 点击后先自动保存，再用系统另存为窗口导出 **`<曲名>.llchart`**。
- `.llchart` 其实是一个标准 ZIP，内含：
  - `manifest.json`：`format: LumenLeapChartPackage`，`version: 1`
  - `chart.json`：完整 `ChartData`（曲名、作者、难度、BPM、行参数、轨道、音符、长条、跳板、自动路线、说明等）
  - `audio.<ext>`：自定义音频文件的完整字节（来自 CustomAssets 的副本）
  - `cover.<ext>`：自定义曲绘文件的完整字节
- 如果谱面用的是游戏内置音频/曲绘（如 `song_normal` / `jacket-lumen-leap`），包里只留资源名，不重复打包（对方游戏里本来就有）。

### 别人导入即可玩
- 制谱工坊 → 谱面库右上角新增 **「导入谱面包 .llchart」** 按钮。
- 选一个 `.llchart` 后：`ChartPackage.Import` 读取谱面并**把包里的音频/曲绘解到导入者本机的 `CustomAssets`**，自动改写成新本机的绝对路径，
  重新校验 `autoRoute`，保存到 `Charts`，刷新谱面库并在顶部提示成功。新谱面用独立的 `imported-时间-随机` id 与 songId，
  **不会覆盖已有谱面**；在谱面库/选曲界面就能找到并直接试听、游玩。
- 导入的曲绘会一起被读取；导入的音频会立刻开始异步预加载。

### 实测（`--packagetest` + `--savepicktest`）
- `qa_song.wav`（1.00s 真实 WAV）+ `qa_cover.png` 与一套 85 音符/6 跳板谱面 → 导出 `qa_roundtrip.llchart`（6.8KB）
  → 导入后 `info=True audioRebased=True coverRebased=True audioDecoded=True clipLength=1.00 autoRoute=True`，`chartCount 11→12`；
  log: `Logs/player_v13_packagetest.log`。ZIP 条目实测 `manifest.json, chart.json, audio.wav, cover.png`。
- 内置资源谱面导出/导入后 `audioRef=song_normal jacketRef=jacket-lumen-leap same=True`（仍用内置资源，不写死本机路径）。
- 系统另存为窗口实测出现：`savepicktest` 找到可见 `#32770` 窗口 `LumenLeapSaveFilePickTest`（约5.7s），关闭后返回空路径正常退出。
- 自动化截图 `Screenshots/unity_v13_package/shot_03_library.png`（库页有「导入谱面包 .llchart」）与 `shot_04_editor.png`（顶部有「导出谱面」）确认布局无遮挡。
- `SelfTest 79/79`，构建 `errors=0`。测试创建的临时导入谱面/素材已清理，本地 `CustomAssets` 文件夹保留。

---

## v12 修复：制谱工坊上下滚动方向与下落式一致（滚动模型已被 v14 固定蓝线取代）

- 翻转后时间轴是「上=更晚拍、下=更早拍」，但滚轮/按钮仍沿用翻转前的映射：
  已修正 `EditorScroll`（滚轮上→+3 行 → 更晚/上方；滚轮下→-3 行 → 更早/下方）；
  「▲ 上移 4 行」「▼ 下移 4 行」与 PageUp/PageDown 同步翻转（上/PageUp=更晚，下/PageDown=更早）。
  「首拍」仍到 Row0（底部），「末拍」仍到 MaxViewStart（顶部）；方向与下落式一致。
- 编辑态（非试听）的 `EnsurePlayheadInView` 改回**逐行光标移动**：↑ 让蓝色播放线从底部一行一行向上移动
  （lineY 806→744→496→0），到顶行 13 后才让网格跟随向上滚一行；↓ 同理向下。不会再每按一次箭头都把播放线钉回底部。
  试听仍用 `SetPreviewScroll` 的固定蓝线 + 匀速平滑滚动（v9 逻辑未动）。
- 验证：`--scrollshots` 自动打开编辑器并滚动，`Logs/player_v12_scrollshots.log`：
  `initial viewStart=0 topRow=13 playRow=0 lineY=806` → `wheelUp viewStart=3 topRow=16`（更晚拍）→ `wheelDown viewStart=0 topRow=13`
  → `next1 lineY=744 playRow=1` → `next5 lineY=496` → `next13 lineY=0 viewStart=0 topRow=13` → `next14 viewStart=1 topRow=14 lineY=0` → `next15 viewStart=2`。
  截图 `Screenshots/unity_v12_scroll/`。`SelfTest 79/79`，构建 errors=0。

---

## 立即运行（Unity v38）

- 在本机运行 `BuildWindows.bat` 会生成 **`Build\Windows\LumenLeap.exe`**；也可直接双击根目录的 **`鲸跃光轨.lnk`** / **`LumenLeap.lnk`**。
- `Build/Windows` 与便携 zip 都是本机构建产物，不再随源码提交；发布时请把 zip 作为 GitHub Release 资产，避免继续膨胀 Git 历史。
- 只保留 Unity 工程这一套实现：早期 `Preview/` 浏览器版及 `StartPreview.bat` 已删除。

| 项目 | 状态 |
|---|---|
| Unity 工程源码、美术、音频、谱面、ProjectSettings、Main 场景 | ✅ 完整保存在仓库 |
| Unity 版本 | ✅ Unity 2022.3.56f1c1；`BuildWindows.bat` 重建成功（`Logs/build.log`） |
| 可执行文件 | ✅ 本地运行 `BuildWindows.bat` 生成 `Build\Windows\LumenLeap.exe` |
| 实窗验收 | ✅ 11 张难度谱面、3D 主角/光剑、谱面包往返、3D 缺失回退、Complete/Failed 两种结算状态 |
| 制谱工坊 | ✅ 地砖/音符分模式、5–11 列、任意等分落点、地砖动效、试听、试玩、保存、导入导出 |
| 自动化玩法验收 | ✅ `--selftest`、`--packagetest`、`--v38qa`、`--v37qa` 等内部 QA 流程 |

---

## 操作

| 操作 | 按键 |
|---|---|
| 左右横移（模式 A，默认） | `A` / `←` 左，`D` / `→` 右；设置里每个方向可改绑两枚键 |
| 挥动左手·蓝刃（模式 A） | **鼠标左键** |
| 挥动右手·红刃（模式 A） | **鼠标右键** |
| 左右横移（模式 B） | **鼠标左右移动**（相对位移，运行时指针锁定） |
| 挥动蓝刃 / 红刃（模式 B） | 键盘 **`Q` / `E`**（设置 →「挥砍键位」可改） |
| 双色和弦 | 同一格蓝红两枚光块：蓝刃键与红刃键一起按 |
| 暂停 / 继续 | `Esc` 或 `P` |
| 暂停时重开 | `R` |
| 菜单 / 结算 | `Enter` 确认，`Esc` 返回 |
| 制谱器 | 左键落笔、右键清除、滚轮滚动、`1–9` 选笔刷、`空格` 试听/停止、`F5` 从当前位置试玩、`Ctrl+S` 保存、`Ctrl+Z` 撤销、`Esc` 返回 |

### 设置页

- **操作模式**：`A · 键盘移动 / 鼠标挥刃`（默认）、`B · 鼠标移动 / 键盘挥刃`、`C · 键盘移动 / 键盘挥刃`、`D · 鼠标移动 / 鼠标挥刃`。
- **移动键位（键盘模式，仅模式 A 显示）**：左移 1/2、右移 1/2；默认 `A / ←` 与 `D / →`。点击键位后按新键即可（Esc 取消、Backspace 清除、同组重复键互换）。例如把四个槽位绑成 左移 1=D、左移 2=A、右移 1=O、右移 2=P（即 ADOP）。
- **挥砍键位（鼠标模式，仅模式 B 显示）**：蓝刃 / 红刃；默认 `Q` / `E`。键位区随上方所选模式只显示对应的一组。
- **移动灵敏度** 0.50–2.40×（四种模式通用）、**奔跑速度** 0.50–3.00×（每次开始演奏时采样，只改变前进速度，不改判定窗口）、主音量 / 音乐 / 音效、判定偏移 ±120 ms。
- **偏移测试**：判定偏移旁的「偏移测试 ▸」会用正式游玩同款 3D 场景 / 光块 / HUD 跑一段 80 BPM 节拍器（第 3 拍光块抵达时挥刃），
  测得 δ = 点击时刻 − 第 3 拍，一键「采用」±5 ms 档的建议偏移。测试中角色固定在中心列，Esc 取消。
- 「恢复默认」会重置所有设置与键位。所有修改立即生效并自动保存。
- 相机始终只做平移跟随，**不再有镜头震动**；左右移动时只平移、不旋转（`look.x == pos.x`）。

---

## 玩法规则（v2）

- **地砖列**：默认 **5 列**（中心 lane 5，x = 0；列心 −4/−2/0/2/4，列宽 2）。制谱工坊「左扩 / 右扩」可各加到 3 列，最多 **11 列**。最外列之外没有护栏：角色中心超出最外列中心 **1 个列宽**（默认 |x| > 6.0）即向外横移坠落；跳板落点同理。键盘横移范围限制在外列中心 ±1.15 列宽。
- **判定**（目标列）：Perfect ±60 ms / Great ±100 ms / Good ±160 ms / BAD ±180 ms。BAD 也会击碎光块、中断连击、准确率记 0；超过 ±180 ms 未打才记 MISS。空中的光块仍需在腾空时击打。
- **错色降级**：用错色光剑击中仍消耗光块，但 Perfect→Great→Good→BAD 逐级降一级（BAD 仍 BAD）。
- **相邻列容差**：与目标列中心距离在 1 列宽内用完整窗口；进入相邻列内侧 1/3 仍可生效，但 Perfect / Great / Good 窗口线性收窄到 ±40 / ±80 / ±120 ms；BAD 恒定 ±180 ms。超过 1+1/3 列宽无效。
- **长条 HOLD**：蓝/红两种。到起点按住对应键，并保持在该列（容差同相邻列收窄规则）；单手每 0.19s 连续挥砍，到尾端只结算 1 个音符 / 1 次连击，判定采用起手时机。松手 / 移开 / 坠空 → 整条只记一次 MISS。内置三首曲目开场各有 1 蓝 + 1 红教学长条（2 拍）；制谱器提供蓝/红长条笔刷（默认 1 拍）。
- **计分（满分 1,000,000）**：`得分 = 50,000 × 最大连击 / 音符总数 + 950,000 × acc`，`acc = (Perfect×1.0 + Great×0.8 + Good×0.65) / 音符总数`，BAD/MISS 记 0。每次判定后按同一公式实时重算。
- **实时 ACC**：右上 `ACC` 只统计**截至当前已判定**的音符（`P + Great + Good + BAD + MISS`），尚未判定时显示 0.00%；结算准确率仍用整曲音符总数。
- **HUD**：左上时间，右上 SCORE + 实时 ACC / 连击分 + 进度条，顶部中央连击；**左下角为歌曲名卡**（头像 + 歌名 + 难度/BPM/副标题）；右下 P/GREAT/GOOD/BAD/MISS 计数；无左下按键提示。结算页为三列统计（P/GREAT/GOOD、BAD/MISS/NOTES）+ 最大连击 / 连击分。
- **倒计时 / 开局**：从第一帧起身后已有 r=−10..−1 的出发灯带；倒计时期间整幅场景完全静止（beat、相机、stageTime、角色动画），只有倒计时数字在走；初始机位 = 起跑机位，GO 后无切镜。倒计时结束才开始音乐。
- **奔跑 / 镜头**：`fish_back_run_0..7` 8 帧 16fps 奔跑循环；`runSpeed` 同时作用于世界 z 与相机 z 偏移 / FOV。镜头只平滑跟随、不震动。
- **打击特效**：光剑细微拖尾（非大光团，命中后只留下音符被击中的声音；空挥与 HOLD 连砍不再播放挥刃音效）+ 命中时晶石碎成恰好 **9 片碎晶**，带旋转 / 重力 / 弹地 / 淡出；BAD 为灰白碎晶；MISS 只淡出；没有命中大光球和爆发粒子。
- **跳板**：黄箭头砖，触发后腾空固定 2 拍（`jumpAirBeats`）；空中光块只在跳板弧线上出现；落点必须踩到实心砖或仍在轨道范围内。
- **地砖会消失**：`虚空`（踩到即失败）、`掉落砖`（跑过后摇晃坠渊）、`飞天砖`（跑过后旋转升空）。
- **奔跑速度**：基准速度由 BPM 决定，设置里的「奔跑速度」再乘 0.60–1.60×。

### 内置曲目

| id | 曲名 | BPM | 难度 | 光块 (含长条) | 跳板 |
|---|---|---:|---|---:|---:|
| `neon-warmup` | 霓虹起跑 | 112 | 轻松 | 96（94+2） | 4 |
| `lumen-leap` | 鲸跃光轨 | 128 | 标准 | 168（166+2） | 4 |
| `overclock-nebula` | 超频星海 | 150 | 困难 | 331（329+2） | 5 |

内置谱面 JSON 是 v1 四轨源文件，加载时由 `ChartData.EnsureDefaults()` 升级为 v2 11 槽格式（车道 +3、补 lane7、加两条教学长条）。

---

## 用 Unity 打开与构建

环境：Unity **2022.3.56f1c1**（其他 2022.3 LTS 补丁版本通常也可），Windows x64，内置渲染管线，旧版 Input Manager。

1. Unity Hub → `Add` → 选择本文件夹 → 用 Unity 2022.3 打开。
2. 场景 `Assets/Scenes/Main.unity` 为空模板场景，`GameApp` 通过 `RuntimeInitializeOnLoadMethod` 在运行时创建全部对象。
3. 直接 **Play**，或使用菜单：`LumenLeap > Configure Project` / `Validate Content` / `Build Windows x64`。
4. 命令行一键构建（根目录 `BuildWindows.bat` 等价）：

```powershell
& 'D:\Unity\2022.3.56f1\Editor\Unity.exe' -batchmode -nographics -quit `
  -projectPath 'D:\github\鲸跃光轨' `
  -executeMethod LumenLeap.EditorTools.LumenLeapBuild.BuildAll `
  -logFile 'D:\github\鲸跃光轨\Logs\build.log'
```

如移动了工程目录，运行 `powershell -ExecutionPolicy Bypass -File Tools/window_launcher/create_shortcuts.ps1` 可重建根目录两个指向 Unity exe 的快捷方式。

---

## 验证摘要

- **当前规则自检**：`LumenLeap.exe --selftest -logFile Logs\player_v38_selftest.log` → `SelfTest PASS 89/89`（含 Complete/Failed 与评级解耦、音频缓存替换、原子文件提交等 v38 断言）。
- **最终 Build 的 11 张难度谱面实窗 Autoplay**（1536×864 窗口；全部 1,000,000 / 全 Perfect / Full Combo / V+；`Logs/v4_autoplay_summary.txt`）：

| 谱面 id | 难度 | 难度值 | 光块+长条 | Perfect | 评级 |
|---|---|---:|---:|---:|---|
| neon-warmup | High | 4.5 | 94+2 | 96 | V+ |
| neon-warmup-low | Low | 2.5 | 47+2 | 49 | V+ |
| neon-warmup-off | Off | 1.0 | 24+2 | 26 | V+ |
| lumen-leap | Max | 9.0 | 166+2 | 168 | V+ |
| lumen-leap-high | High | 6.5 | 83+2 | 85 | V+ |
| lumen-leap-low | Low | 4.0 | 56+2 | 58 | V+ |
| lumen-leap-off | Off | 2.0 | 42+2 | 44 | V+ |
| overclock-nebula | Max | 11.5 | 329+2 | 331 | V+ |
| overclock-nebula-high | High | 8.0 | 165+2 | 167 | V+ |
| overclock-nebula-low | Low | 5.5 | 110+2 | 112 | V+ |
| overclock-nebula-off | Off | 3.0 | 83+2 | 85 | V+ |

- **v4 实窗 UI 验收**：`player_v4_ui_tour*.log` → 教程翻页、皮肤面板 `skinPicker open`、选曲滚动、难度/曲名/升降序、选难度
  `selectChart id=neon-warmup-off diff=Off value=1.0`；`player_v4_tutorial_pause.log` → `tutorialPractice mode=2`、
  `resumeCountdown tick 3/2/1/go`（3 秒倒计时 + `sfx_count` / `sfx_start`）。截图：`Screenshots/unity_v4/tutorial_*.png`、
  `skin_picker_v4.png`、`songselect_v4b.png`、`songselect_scrolled.png`、`songselect_sort*.png`、`songselect_diff_off.png`、
  `tutorial_resume_3.png`、`tutorial_practice_paused.png`、`saber_check_idle.png`、`shot_01_menu … shot_09_result.png`。
- **偏移测试实窗验收**（保留上一轮）：`Logs/player_v2_offsetcal.log` → rawDelta -7ms / recommend -5ms / applied -5ms，重启仍生效。
- 旧日志（保留）：`Logs/player_v2_run.log`、`player_v2_selftest.log`、`player_v2_manual.log`、`player_v2_keybind_*.log`、`player_v2_modeb.log`、`player_v2_offsetcal.log`；
  本轮 `Logs/player_v4_*`、`Logs/v4_autoplay_*.log`、`Logs/build.log`。
- 实窗截图历史目录：`Screenshots/unity_v2/`（v2）；最新 `Screenshots/unity_v4/`。
- 历史浏览器预览版的证据记录仍保留在 `Docs/QA_REPORT.md` 8.4.x 作为移植过程存档；`Preview/` 已按用户要求删除，当前只有 Unity v2。

---

## 工程结构

```
鲸跃光轨/
├─ Assets/
│  ├─ Scenes/Main.unity                 # 空模板场景（运行时由 GameApp 引导全部内容）
│  ├─ Editor/LumenLeapBuild.cs          # 导入修正、场景设置、内容校验、Windows 构建
│  ├─ Resources/
│  │  ├─ Art/  Audio/  Charts/  Shaders/
│  └─ Scripts/
│     ├─ Core/  GameModels, SaveSystem, AudioManager, ArtLib
│     ├─ Game/  GameApp, RunnerGame, PlayerAvatar, MenuStage, FxManager, RunnerViews
│     └─ UI/    UiKit, GameUi, HudUi, ChartEditorController
├─ Build/使用说明.txt                   # ✅ 随包玩法/更新说明
├─ Build/Windows/LumenLeap.exe          # 本机构建（被 .gitignore 忽略；BuildWindows.bat 生成）
├─ 发布 zip                             # 不进 Git；作为 GitHub Release 资产发布
├─ BuildWindows.bat                     # 命令行重建
├─ LumenLeap.lnk / 鲸跃光轨.lnk         # 都指向 Build\Windows\LumenLeap.exe
├─ Tools/                               # 素材/谱面生成脚本 + 快捷方式生成脚本
├─ Docs/                                # 设计、资产许可、谱面格式、QA 报告、交接记录
└─ Screenshots/unity_v2/                # Unity v2 实窗验收截图
```

## 延伸阅读

- [Docs/UNITY_V2_PORT_HANDOFF.md](Docs/UNITY_V2_PORT_HANDOFF.md)：v2 移植完成记录、追加反馈（相机 / 键位 / 模式 B / 实时 ACC / 歌名左下）与复验命令
- [Docs/QA_REPORT.md](Docs/QA_REPORT.md)：历史 QA 与最新 Unity v2 验收（8.5～8.7）
- [Docs/DESIGN.md](Docs/DESIGN.md)、[Docs/CHART_FORMAT.md](Docs/CHART_FORMAT.md)、[Docs/ASSETS_AND_LICENSES.md](Docs/ASSETS_AND_LICENSES.md)
- [Tools/README.md](Tools/README.md)：重新生成美术 / 音频 / 谱面与快捷方式的命令

---

## 名称

正式中文名：**鲸跃光轨**；英文名：**LUMEN LEAP**。  
「鲸跃」取自鲸鱼娘的鲸鱼设定，也有“跃过障碍、超越自己”的意思；「光轨」既指发光地砖铺成的轨道，也指双刃划出的光迹。英文名用 Lumen（光通量/光）和 Leap（腾跃），点明跳板与光主题。
