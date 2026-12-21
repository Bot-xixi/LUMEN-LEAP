# 鲸跃光轨 · LUMEN LEAP

> 双刃音游 · 踏光而行  
> 一款以 **Unity 2022.3 LTS** 为目标的四轨节奏跑酷游戏：Q 版蓝发鲸鱼娘手持蓝、红两柄短光剑，在会消失的空中地砖上随 BPM 疾奔。

![v2 游戏画面：顶部时间/得分、腿部奔跑、光剑碎晶与长条](Screenshots/14_gameplay_v2.png)

---

## 当前状态（请先读这一段）

| 项目 | 状态 |
|---|---|
| Unity 工程源码、美术、音频、谱面、ProjectSettings、Main 场景 | ✅ 完整保存在本文件夹 |
| 运行时 C# 与编辑器构建 C#（共 3 组配置） | ✅ 通过 **Unity 2022.3.56f1 自带 Roslyn** 编译，0 诊断（见 [Docs/compile_check.txt](Docs/compile_check.txt)） |
| 内置谱面可玩性验证 | ✅ 3 首全部通过机器人全曲验证（见 [Docs/chart_validation.json](Docs/chart_validation.json)） |
| **Unity 可执行文件 / Play Mode 实机运行** | ⚠️ **未生成**：本机没有已激活的 Unity 许可证，Unity Editor 在启动阶段被官方许可组件拦截（`No valid Unity Editor license found`） |
| **可立即运行的窗口版**（`WINDOW EDITION`） | ✅ **双击根目录 `LumenLeap.lnk` 或 `鲸跃光轨.lnk`**（`StartPreview.bat` 同）：打开独立 1600×900 应用窗口，只有标题栏，没有浏览器标签页/地址栏；实测 1538×865 内容区、16:9。底层为系统 Edge 的 app 窗口模式，**仍不是 Unity 构建** |
| 可选的浏览器预览 | ✅ [Preview/index.html](Preview/index.html)（与 Unity 工程共用同一批原始美术、WAV 与谱面；同一套玩法与制谱器。窗口版也加载这份预览页并带 `?appwin=1`，因此菜单标签显示 `WINDOW EDITION`） |
| 自动化玩法验收 | ✅ 在浏览器试玩版上完成：三首曲目全曲 Autoplay 全 Perfect / Full Combo；人工左右键、错手、MISS、坠空、暂停、设置、制谱器闭环均通过（[Docs/QA_REPORT.md](Docs/QA_REPORT.md)） |
| 角色贴图改版（2026-12-21） | ✅ 直接抠用用户提供的 Q 版鲸鱼娘三视图：正面用于主菜单待机展示，**背面用于第三人称游戏内奔跑**；头像/图标/文案同步，光剑已明显缩短（见「角色与美术」） |

> **为什么没有 Unity exe？** 这台机器原先没有 Unity。我安装了官方 Unity 2022.3.56f1（`D:\Unity\2022.3.56f1`），但启动 `Unity.exe -batchmode` 时许可客户端返回：`No valid Unity Editor license found. Please activate your license.`。许可证需要 Unity 账号登录/激活，属于账号凭据范围，不能也不应绕过。  
> 你只需在 Unity Hub 登录并激活一个免费的 **Unity Personal** 许可证，再双击 `BuildWindows.bat`（或见下文）即可生成播放器。工程本身无需重新配置。

**重要：** 可立即运行的版本（窗口版 / 浏览器预览）**不是 Unity 构建产物**。它沿用与 Unity 工程相同的素材/谱面/规则，但渲染实现不同（Unity 使用 3D 网格 + SpriteRenderer + 自定义 Shader；窗口版加载的是 Canvas 2D 伪 3D 预览页）。窗口版用 Windows 快捷方式启动系统 Edge 的应用窗口模式（独立 1600×900 窗口，无标签页与地址栏；`Tools/window_launcher/README.md`）。Unity 运行时的最终画面与手感仍需激活许可证后做实机确认。

---

## 立即运行窗口版（无需安装）

1. 双击根目录的 **`LumenLeap.lnk`**（或中文名 **`鲸跃光轨.lnk`** / `StartPreview.bat`）。
2. 会打开一个独立的 **1600×900 游戏窗口**（Edge/Chrome 的 app 模式：只有标题栏，**没有标签页、没有地址栏**），菜单标签显示 `WINDOW EDITION`；首次启动约 1–5 秒。
3. 窗口使用项目目录下独立配置 `.window_profile`，不干扰日常浏览器的标签与登录状态。**不需要联网**、不需要起服务器。第一次点击页面后音乐即可播放。
4. 菜单：开始演奏 / 选择曲目 / 制谱工坊 / 玩法说明 / 设置。

> 想用普通浏览器调试时仍可直接打开 `Preview/index.html`（此时菜单标签是 `BROWSER PREVIEW`）。如果移动了工程目录，运行 `powershell -ExecutionPolicy Bypass -File Tools/window_launcher/create_shortcuts.ps1` 重建快捷方式即可。

窗口版/试玩版支持：

- 三首内置曲目：`霓虹起跑`（112 BPM）、`鲸跃光轨`（128 BPM）、`超频星海`（150 BPM）
- 键盘 `A / D` 或方向键横移，鼠标左键蓝刃、右键红刃
- 跳板腾空 2 拍 + 空中光块、双色和弦、MISS 继续、坠空失败
- 暂停、设置（灵敏度/主音量/音乐/音效/判定偏移/镜头震动）、成绩评级与本地最佳成绩
- 内置制谱器：画笔、右键清除、撤销、缩放、滚动、BPM/曲名/难度修改、原曲或节拍器试听、F5 试玩、保存到浏览器本地、导出 JSON

---

## 用 Unity 打开与构建

环境：Unity **2022.3.56f1**（其他 2022.3 LTS 补丁版本通常也可），Windows x64，内置渲染管线，旧版 Input Manager。

1. 在 Unity Hub 登录并激活许可证。
2. Hub → `Add` → 选择本文件夹 `D:\github\鲸跃光轨` → 用 Unity 2022.3 打开。
3. 首次打开会自动导入素材并编译脚本。场景为 `Assets/Scenes/Main.unity`（引导脚本通过 `RuntimeInitializeOnLoadMethod` 在运行时自行创建全部对象，场景本身可以是空模板场景）。
4. 直接点 **Play**，或使用菜单：
   - `LumenLeap > Configure Project`：写入产品名、图标、分辨率、Build Settings，并精修贴图导入设置（无损 RGBA、透明边缘）。
   - `LumenLeap > Validate Content`：检查 3 张谱面、音频长度、必需美术与 Shader。
   - `LumenLeap > Build Windows x64`：生成 `Build/Windows/LumenLeap.exe`。
5. 命令行一键构建（根目录的 `BuildWindows.bat` 等价）：

```powershell
# 如 Unity 路径不同，先设置：$env:UNITY_EXE = '你的路径\Unity.exe'
& 'D:\Unity\2022.3.56f1\Editor\Unity.exe' -batchmode -nographics -quit `
  -projectPath 'D:\github\鲸跃光轨' `
  -executeMethod LumenLeap.EditorTools.LumenLeapBuild.BuildAll `
  -logFile 'D:\github\鲸跃光轨\Logs\build.log'
```

> 如果许可证客户端提示无许可证，请先在 Unity Hub 激活；命令行构建无法代替登录。

---

## 操作

| 操作 | 按键 |
|---|---|
| 左右横移 | `A` / `D`（也支持 ← / →） |
| 挥动左手·蓝刃 | **鼠标左键**（击碎蓝色光块） |
| 挥动右手·红刃 | **鼠标右键**（击碎红色光块） |
| 双色和弦 | 同一格蓝红两枚光块：左右键同时按 |
| 暂停 / 继续 | `Esc` 或 `P` |
| 暂停时重开 | `R` |
| 菜单 / 结算 | `Enter` 确认，`Esc` 返回 |
| 制谱器 | 左键落笔、右键清除、滚轮滚动、`1–9` 选笔刷、`空格` 试听/停止、`F5` 从当前位置试玩、`Ctrl+S` 保存、`Ctrl+Z` 撤销、`Esc` 返回 |

---

## 玩法规则

> **v2 玩法（2026-12-21 晚）已实装在可立即运行的窗口版 `Preview/`**。Unity 工程中的 C# 玩法仍为上一版权重/四轨逻辑，本轮新增规则尚未移植到 Unity C#（见 `Docs/QA_REPORT.md` 第 8.4 节）。

- **地砖列**：默认 **5 列**（中心 lane 5，x = 0；5 列中心 -4 / -2 / 0 / 2 / 4，列宽 2）。制谱工坊顶部「左扩 / 右扩」可各增加到 3 列，总共最多 **11 列**；最外列之外没有任何护栏。横向滑出时，角色会先明显移出板子（中心要越过最外列边缘再约半个列宽才触发），随后带着向外的横向速度坠入虚空，不再“看着还在板上就掉”。可用 A / D 或方向键连续横移（移动灵敏度 0.50–2.40×）。
- **开局与奔跑**：没有入场掉落动画——从进入游戏的第一帧起，身后已铺好 10 行出发灯带并一直延伸到倒计时起点，鲸鱼娘就站在实心地砖上；倒计时后直接向前跑。奔跑改为 8 帧 / 16fps 的腿部与尾鳍摆动循环（`fish_back_run_0..7.png`）；相机只做平滑跟随，**全局移除镜头震动**（设置里也已删除该开关）。
- **判定**（在对应格子上）：Perfect ±60 ms / Great ±100 ms / Good ±160 ms / BAD ±180 ms。BAD 也会让方块碎裂消失、不可再打（0% 准确率并中断连击）；超过 ±180 ms 未打才记 MISS。空中的光块仍需在腾空时击打。
- **颜色判定**：用错色光剑击中仍会被消耗，但判定退一级：Perfect→Great、Great→Good、Good→BAD、BAD→BAD。
- **位移判定**：目标在第三列时，离目标格中心 1.0 列宽内使用原窗口；进入相邻列靠该目标列内侧的 1/3 区域仍可生效，但 Perfect / Great / Good 窗口在该 1/3 内从 **±60/100/160 ms 线性收窄到 ±40/80/120 ms**（例如离边界 1/6 列宽处：Perfect ±50 ms、Great ±90 ms、Good ±140 ms）。**BAD 不做线性退化，相邻格仍然 ±180 ms**。再远（超过 1+1/3 列宽）则无效。
- **长条 HOLD（红/蓝）**：分蓝（左键）与红（右键）两种。到起点时按住对应键，保持在该列（直到相邻格内侧 1/3 的边缘仍可，超过即移开），单手连续挥舞光剑直到尾端。**松手或移开或中途坠空** → 长条记一次 MISS（不再额外重复记 Miss）；成功抵达尾端 → 只记 **1 个音符 / 1 次连击**，判定采用起手的时机（含错色/位移降级）。每首内置曲目的开场休止处都放了 1 个蓝色 + 1 个红色教学长条（2 拍长）；制谱工坊新增「蓝长条 / 红长条」笔刷（默认 1 拍长）。
- **计分（满分 1,000,000）**：`最终得分 = 50,000 × 最大连击 / 音符总数 + 950,000 × acc`；`acc =（Perfect×1.0 + Great×0.8 + Good×0.65）/ 音符总数`，BAD 与 MISS 都记 0。实时得分使用同一公式：随判定实时累计准度分，并以当前达到的最大连击计算连击分（因此得分只增不减）。全 Perfect 且全连为 1,000,000。
- **HUD**：左上角为时间（当前 / 总时长），右上角为实时 SCORE 与 acc/连击分，顶部中央连击；**左下角按键说明已删除**。右下保留 P/GREAT/GOOD/BAD/MISS 计数。完整命中/长条结算界面另行展示各项计数、最大连击与连击分。
- **打击特效**：只剩光剑本体的挥砍拖尾与音符碎晶；命中后晶石裂成 9 片碎晶落地、弹动后淡出消失。之前的大光球实际来自独立月牙弧 `drawSlashFX` 的叠加绘制，现已**彻底删除这段绘制调用**（连同命中粒子），只保留剑刃挥砍本身。BAD 为灰白碎晶；MISS 只淡出。
- **光剑透视**：手仍固定在角色两侧；**手柄不显示**（从剑贴图底部裁掉 11%，绘制起点就是握点）。攻击时剑尖朝 +Z 前方送出并向中间收拢，屏幕上的剑长由投影距离决定——向前伸时透视缩短；拖尾跟随剑尖，不再向身后/下方甩。
- **奔跑速度设置**：设置 → 奔跑速度 0.60×–1.60×（默认 1.00×）。在每次开始演奏时采样，只改变前进的世界位移/铺砖速度（以及相机的景深节奏），**不改变判定时间窗口**。
- **跳板**：黄箭头砖踩到后自动腾空，弧线固定 2 拍（`jumpAirBeats`）。空中的光块只会布置在跳板弧线上；飞行中不检测地面支撑，落点必须踩到实心砖，否则仍会坠空。
- **地砖会消失**：
  - `□ 虚空`：一开始就没有砖，踩到即失败；
  - `↓ 掉落砖`：跑过之后摇晃并坠入深渊；
  - `↑ 飞天砖`：跑过之后旋转升入星海。
  三种情况在 Unity 中分别有独立 3D 位移/旋转/缩放动画；在试玩版中由伪 3D 渲染近似呈现。
- **速度**：基准前进速度由 BPM 决定，设置里的「奔跑速度」再乘上 0.60–1.60×。
- **其他设置**：移动灵敏度 0.50–2.40×、奔跑速度 0.60–1.60×、主音量、音乐、音效、判定偏移（±120 ms）。画面不再抖动，旧版「镜头震动」开关已移除。

### 内置曲目

| 曲目 | 难度 | BPM | 时长 | 光块 | 跳板 | 空中光块 | 双色和弦 | 说明 |
|---|---|---:|---:|---:|---:|---:|---:|---|
| 霓虹起跑 / NEON WARM-UP | 轻松 ★★ | 112 | 55.7 s | 94 + 2 HOLD | 4 | 15 | 7 | C 大调，入门适应双刃与跳板 |
| 鲸跃光轨 / LUMEN LEAP | 标准 ★★★ | 128 | 63.8 s | 166 + 2 HOLD | 4 | 16 | 17 | D 小调主题曲，标准节奏密度 |
| 超频星海 / OVERCLOCK NEBULA | 困难 ★★★★★ | 150 | 67.2 s | 329 + 2 HOLD | 5 | 29 | 27 | E 小调高速曲，十六分连击与连续跳板 |

三首曲目均为本项目的原创合成电子曲，无采样、无外部版权音频。详细统计见 [Docs/chart_validation.json](Docs/chart_validation.json)。

---

## 角色与美术

- **鲸鱼娘**：依照用户提供的 Q 版鲸鱼娘三视图重新制作——深蓝长卷发与呆毛、海蓝渐变大眼睛、白色蕾丝女仆头饰、浅蓝蝴蝶结、鲸鳍耳、鲸尾、深蓝女仆裙、带褶边的白色围裙与蓝色鲸鱼徽章、金色裙摆刺绣、白色花边袜与深蓝玛丽珍鞋。正面角色直接由原图抠出（已清除边缘白底和发卷间的残留白块）并居中为 512×512 透明精灵，文件名仍为 `fish_*.png` 以保持工程兼容。
- **朝向修正（第三人称背影）**：镜头在角色身后、角色朝 +Z 前进，因此**游戏内使用三视图最右端的背面视图**（`fish_back_*.png`）：待机、4 帧奔跑摇摆/起伏、跳板腾空、蓝/红挥砍与失衡坠落全部为背影；玩家看不到正脸，看到的是长卷发、女仆头饰后部、鲸尾和从身体两侧伸出的双刃。**主菜单是正面待机展示**（`fish_idle_0/1`，不再做“面向镜头奔跑”的动作）。背面图由脚本从原图 (1282,140)–(1802,1023) 抠出 520×883 前景，清除 5 处发卷/腿间白底，同样缩放 0.5683、底边对齐画布；因鲸尾长于双脚，游戏内把背影视图下移 20px（Unity 常量 `BackBodyDrop=-0.104`），让鞋底落在与正面相同的地面线上、鲸尾自然垂到脚下。背面握剑锚点 `HandOffsetYBack=0.631`。正面奔跑/跳跃帧仍保留在资源库里，但不用于实机。
- **双刃（已缩短）**：左手青色蓝刃 `blade_blue.png`，右手红色赤刃 `blade_red.png`；Unity 中为独立 SpriteRenderer + TrailRenderer 拖尾，挥砍角度从 24° 扫到 154°（右手镜像）。光刃图片从 Unity 缩放 0.30→**0.20**（整张图高 1.92→**1.28 世界单位**，约缩短 33%），浏览器试玩版也改为按同一比例绘制（并修正旧版额外叠加 `12×hand.s×0.35` 导致预览光刃比 Unity 长出数倍的问题）；正面展示握点 X=0.40、Y=0.735，背面握点 Y=0.631（预览按 view 参数切换，等效为相对躯干中心 X=±0.40、Y=−0.465 / −0.569）。
- 主菜单与结算使用的角色徽章、Logo、应用图标、天球星云与 UI 圆角贴图由 `Tools/generate_art.py` 生成；徽章与图标基于新的抠图角色重新生成（文案改为「鲸鱼娘 · 双刃」）。
- 角色原画来自**用户提供的三视图**并获准直接抠用；其余音乐、UI、场景、光刃与特效为本项目原创程序化生成。详见 [Docs/ASSETS_AND_LICENSES.md](Docs/ASSETS_AND_LICENSES.md)。

![角色与主菜单的场景](Screenshots/01_menu.png)

---

## 游戏内制谱工坊

Unity 版：主菜单 →「制谱工坊」，或在选曲界面按「在制谱工坊中编辑」。

界面分为三栏：

- **左侧**：曲名/作者输入、BPM −5/−1/+1/+5、曲速统计、滚动视图、缩放、试听（空格）、拍位微调、快捷键提示。
- **中间**：4 轨 × 节拍格。每格 0.5 拍；显示蓝/红/双色光块、`AIR` 空中标记、黄色 `▲ 跳板`、`↓ 掉落`、`↑ 飞天`、`× 虚空`、以及高亮当前编辑格与播放头。
- **右侧**：9 种笔刷（蓝块、红块、双色和弦、擦除、跳板、实心砖、虚空、掉落砖、飞天砖）、当前笔刷说明、从当前位置试玩（F5）、从头试玩、状态区。

写谱流程：

1. 选择曲目，或点「新建」创建空白谱面（默认 120 BPM / 64 拍，可改为 40–300 BPM）。
2. 点击笔刷后在网格左键落笔；右键随时清除该格光块/跳板。
3. 放跳板时，编辑器会自动把落点（后 4 行）补成实心砖；放在跳板弧线内的光块会自动变成 `AIR` 空中光块。
4. 设置虚空时，会同时清除该格的光块与跳板，避免不可玩的格子。
5. 空格试听：曲速与原曲一致且有原曲音频时播放原曲；否则用对应 BPM 的节拍器。试听时网格会自动跟随播放头。
6. F5 从当前拍位试玩；试玩结束后可回到制谱器继续编辑。
7. 「保存」写入用户目录：`Application.persistentDataPath/Charts/<id>.json`；保存过的内置曲目会以自定义版本覆盖选曲界面中的同 id 曲目。切换曲目/试玩/返回时会自动保存未保存的修改。
8. 内置谱面可以通过切换曲目进入；修改并保存后成为 `isBuiltIn=false` 的自定义覆盖。

制谱器数据格式、判定窗口与更细的设计说明见 [Docs/DESIGN.md](Docs/DESIGN.md) 与 [Docs/CHART_FORMAT.md](Docs/CHART_FORMAT.md)。

![制谱工坊 · 跳板与空中光块](Screenshots/05_chart_editor.png)

![制谱工坊 · 编辑中](Screenshots/09_chart_editor_editing.png)

---

## 界面与反馈

- **启动/HUD**：左上角色头像 + 曲名/BPM；顶部中央分数；连击数随节奏变色（10 连金色、25 连粉色）；右上进度条、时间、实时准确率；底部左右键与 A/D 提示、四项判定计数。
- **命中反馈**：光块碎裂为青/红粒子与扩散光环；`PERFECT / GREAT / GOOD` 弹出；左右手光刃挥砍带拖尾；镜头轻微震动；音效随判定层级变化。
- **MISS 反馈**：光块变灰缩小、灰色碎屑、`MISS` 弹字与短暂红色边缘闪烁；连击清零但演奏继续。
- **跳板**：金色粒子、镜头轻推、空中 `AIR` 光块、落地光环。
- **暂停**：继续/重开/设置/返回曲目/回主菜单；设置从暂停打开后按 Esc 会回到暂停面板而不是丢弃暂停状态。
- **结算**：评级大字母、NEW BEST / FULL COMBO 徽章、总分、准确率、最大连击、四项判定与总光块数、评语；失败界面显示「坠入虚空」与失败原因。

![玩法说明](Screenshots/03_how_to_play.png)  
![设置](Screenshots/04_settings.png)  
![选曲](Screenshots/02_song_select.png)

---

## 工程结构

```
鲸跃光轨/
├─ Assets/
│  ├─ Scenes/Main.unity                 # 空模板场景（运行时由 GameApp 引导全部内容）
│  ├─ Editor/LumenLeapBuild.cs          # 导入修正、场景设置、内容校验、Windows 构建
│  ├─ Resources/
│  │  ├─ Art/                           # 原创 PNG 素材
│  │  ├─ Audio/                         # 3 首原创 WAV + 15 个 SFX
│  │  ├─ Charts/                        # 3 张内置谱面 JSON
│  │  └─ Shaders/                       # Glow / TileFace / SkyPanorama / AdditiveFace / Flat
│  ├─ Scripts/
│  │  ├─ Core/  GameModels, SaveSystem, AudioManager, ArtLib
│  │  ├─ Game/  GameApp, RunnerGame, PlayerAvatar, MenuStage, FxManager, RunnerViews
│  │  └─ UI/    UiKit, GameUi, HudUi, ChartEditorController
│  └─ Icon/GameIcon.png
├─ Packages/manifest.json               # 仅 ugui + 必要内置模块，离线可解析
├─ ProjectSettings/                     # 完整 Unity 2022.3 默认设置（已配置产品名等）
├─ Preview/                             # 浏览器试玩版（charts.js + Canvas 2D 渲染 + 试玩版制谱器）
├─ Tools/                               # 美术/音频/谱面生成脚本 + 无依赖 CDP QA 工具
├─ Docs/                                # 设计、资产许可、谱面格式、QA 报告与验证日志
├─ Screenshots/                         # 浏览器试玩版的实际截图（1920×1080）
├─ StartPreview.bat                     # 双击立即试玩
├─ LumenLeap.lnk / 鲸跃光轨.lnk         # 双击打开 1600×900 的应用窗口（Edge app 模式，非 Unity 构建）
├─ BuildWindows.bat                     # 激活许可证后双击构建 Unity Windows 版
└─ OpenInUnity.bat
```

### C# 代码入口

| 文件 | 职责 |
|---|---|
| `GameApp.cs` | 单例根：状态机、相机、音频、UI 切换、暂停/结算/设置、试玩路由、自动化参数 |
| `RunnerGame.cs` | 完整玩法：铺砖、光块、输入、跳板、物理、判定、计时、特效、镜头、自动化演示 |
| `PlayerAvatar.cs` | 鲸鱼娘精灵与双刃角度/拖尾/阴影/姿态 |
| `MenuStage.cs` | 3D 主菜单舞台：跑道、角色、光块、灯柱、镜头漂移 |
| `ChartEditorController.cs` | 制谱工坊 UI 与所有编辑、试听、保存、试玩逻辑 |
| `GameUi.cs` / `HudUi.cs` / `UiKit.cs` | 所有非玩法界面、HUD、程序化 UGUI 组件封装 |
| `SaveSystem.cs` | 谱面加载/保存、内置与自定义覆盖合并、PlayerPrefs 设置/最佳成绩 |
| `ArtLib.cs` | 运行时贴图/精灵/材质/字体缓存与程序化方块/四边形网格 |
| `LumenLeapBuild.cs` | 编辑器菜单、导入/工程设置、内容校验、Windows x64 打包 |

---

## 验证摘要

- **谱面可玩性**：`Tools/generate_charts.py` 使用 6.0 列/秒（默认灵敏度 1.20×）的完美时机机器人逐帧模拟；三首曲目 0 MISS、0 掉落、所有跳板均成功触发。  
  可玩性检查器曾发现原 128 BPM 曲第 31.5→32 拍存在 2 列/半拍 的不可达换轨，已修正并重新生成全部谱面。
- **浏览器试玩版全曲自动通关**（无音频、固定步长模拟；表格为最终结果）：

| 曲目 | 光块 | 结果 | 准确率 | 评级 | 最大连击 |
|---|---:|---|---:|---|---:|
| 霓虹起跑 | 94 | 94 Perfect / 0 Miss / Full Combo | 100.00% | S | 94 |
| 鲸跃光轨 | 166 | 166 Perfect / 0 Miss / Full Combo | 100.00% | S | 166 |
| 超频星海 | 329 | 329 Perfect / 0 Miss / Full Combo | 100.00% | S | 329 |

- **手动输入验收**（浏览器试玩版，CDP 真实事件）：左键击碎蓝色（+1000）、`D` 横移后右键击碎红色（+1000）；对蓝色光块按右键不会消耗它；超过 Good 窗口后记 `MISS` 且继续演奏；走到缺口所在列坠入虚空并进入 `failed=true` 的失败结算。
- **界面流程验收**：菜单→选曲→倒计时→演奏→暂停→设置→Esc 返回暂停→继续→重开→返回选曲；制谱器放蓝块/红块/跳板、右键清除、试听、F5 试玩、返回制谱器、保存、返回菜单，全程无 JS 异常。
- **Unity 静态编译**：使用 Unity 2022.3.56f1 安装包内 `DotNetSdkRoslyn`，引用其真实 `UnityEngine.*`、`UnityEngine.UI` 与 `UnityEditor.*` 程序集，3 组响应文件均 exit 0、无诊断（[Docs/compile_check.txt](Docs/compile_check.txt)）。
- **未完成的验证**：Unity Play Mode 与 Unity 生成的 exe 实机运行（受许可证限制）。因此不能把静态编译和浏览器试玩版的结果等同于 Unity 实机验收。获得许可证后首先运行 `LumenLeap > Validate Content`、`LumenLeap > Build Windows x64`，再在游戏内逐项试玩。

完整测试记录、Unity 许可日志摘要见 [Docs/QA_REPORT.md](Docs/QA_REPORT.md)。

---

## 延伸阅读

- [Docs/DESIGN.md](Docs/DESIGN.md)：游戏名、玩法系统、状态机、输入、镜头、数值与视觉设计
- [Docs/CHART_FORMAT.md](Docs/CHART_FORMAT.md)：谱面 JSON 字段、行/列/拍关系、坐标系与跳板落点公式
- [Docs/ASSETS_AND_LICENSES.md](Docs/ASSETS_AND_LICENSES.md)：原创资产清单、生成方式、公开参考与许可说明
- [Docs/QA_REPORT.md](Docs/QA_REPORT.md)：验证方法、数据、截图索引与已知限制
- [Tools/README.md](Tools/README.md)：重新生成美术/音频/谱面与浏览器 QA 的命令

---

## 名称

正式中文名：**鲸跃光轨**；英文名：**LUMEN LEAP**。  
「鲸跃」取自鲸鱼娘的鲸鱼设定，也有“跃过障碍、超越自己”的意思；「光轨」既指发光地砖铺成的轨道，也指双刃划出的光迹。英文名用 Lumen（光通量/光）和 Leap（腾跃），点明跳板与光主题。
