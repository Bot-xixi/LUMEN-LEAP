# QA 报告 · 鲸跃光轨 v1.0

日期：2026-12-20（初版）；2026-12-21（8.1–8.4 历史记录）；2026-12-23（v38 当前状态）（Asia/Shanghai）
工程路径（交付）：`D:\github\鲸跃光轨`
工作副本：`C:\Users\13528\Documents\deepseek-harness\default-workspace\_build\鲸跃光轨`

> **2026-12-23 v38 当前状态**：Unity 2022.3.56f1c1 可正常批处理构建，当前可执行文件由 `BuildWindows.bat` 生成；自检、谱面包往返、3D 缺失回退和 Complete/Failed 结算实窗验证见 `Logs/player_v38_*.log` 与 README 的 v38 章节。
> 本报告第 1 节“Unity 许可证未激活”、1–8.4 的浏览器 Preview 内容都是早期历史存档，不代表当前工程状态；后续 8.5–8.43 及 README v38 才是 Unity 实现记录。

## 1. 环境与限制

| 项 | 结果 |
|---|---|
| 操作系统 | Windows 11（10.0.26300 64-bit），32 GB 内存 |
| .NET 运行时 | 9.0.9（用于运行 Unity 自带 Roslyn csc.dll） |
| Unity 安装 | 官方安装包 `UnitySetup64-2022.3.56f1.exe` → `D:\Unity\2022.3.56f1\Editor\Unity.exe`（实际安装为 2022.3.56f1c1，revision 12280848） |
| Unity 许可 | ❌ 未激活。`Unity.exe -batchmode -nographics -quit -projectVersion ... -executeMethod ...` 退出码 1，日志关键行：`No valid Unity Editor license found. Please activate your license.` |
| 浏览器预览 | Microsoft Edge 159.0.4402.55，headless 1920×1080，通过自写 CDP 客户端驱动 |

**因此本次实际完成的验证分为两类：**

1. Unity C# 代码与编辑器脚本的 **Roslyn 静态编译检查**（引用真实 Unity 2022.3 程序集）；
2. 共用同一批素材与谱面的 **浏览器试玩版** 的端到端运行、输入模拟、全曲自动通关与截图验收。

Unity Play Mode 与 Unity 生成的 Windows exe 实机验证 **尚未完成**，原因是许可证，不是代码/构建失败。许可证激活后，请先运行 `LumenLeap > Validate Content` 与 `LumenLeap > Build Windows x64`，再在 Unity 中逐项试玩确认；不要把本报告中的浏览器结果当作 Unity 运行时已经通过的证明。

## 2. Unity 静态编译检查

使用 Unity 2022.3.56f1 安装目录内自带编译器：

```
D:/Unity/2022.3.56f1/Editor/Data/DotNetSdkRoslyn/csc.dll
```

引用：

- `Data/NetStandard/ref/2.1.0/netstandard.dll`
- `Data/Managed/UnityEngine/UnityEngine*.dll`（全部运行时模块）
- uGUI 模板缓存中的 `UnityEngine.UI.dll`（UnityEngine.UI 1.0.0）
- `Data/Managed/UnityEngine/UnityEditor*.dll`（编辑器配置）

检查 3 组响应文件（详见 `Docs/compile_check.txt`）：

| 配置 | 源文件 | 结果 |
|---|---|---|
| runtime | `Assets/Scripts/**/*.cs`（无 UNITY_EDITOR 定义） | ✅ exit 0，无诊断 |
| runtime_editor | 同上，定义 `UNITY_EDITOR`（覆盖 `GameApp.QuitGame` 的编辑器分支） | ✅ exit 0，无诊断 |
| editor | `Assets/Editor/LumenLeapBuild.cs` | ✅ exit 0，无诊断 |

编译检查发现并修复过的问题（留档）：

- `UiKit` 中与 `UnityEngine.UI.Image/Text/Button/Slider/InputField` 同名的静态辅助方法造成 C# 名称遮蔽 → 全部改名为 `AddImage / AddText / MakeButton / MakeSlider / MakeInput` 等。
- `HudUi` 对 `Image.rect` 的误用 → 改为 `rectTransform.rect`。
- `RunnerGame` 与 `ChartEditorController` 中多处 `float → int` 隐式转换（`LaneCenterX(lane)`、`Mathf.Clamp` 边界、`SetViewRow(MaxViewStart)`）→ 增加显式转换并把 `MaxViewStart` 改为 `int`。
- 自检还促成了两处运行时质量改进：自制 `Flat.shader` 取代对 `Shader.Find("Standard")` 的依赖；程序化 Cube 网格取代 `Resources.GetBuiltinResource<Mesh>("Cube.fbx")` 依赖。

## 3. 谱面可玩性验证

验证脚本：`Tools/generate_charts.py` 的 `validate_chart()` + `protect_intended_path()`。

- 步长 dt = 0.002 拍；横向最大速度 6.0 列/秒（= 10 单位/秒 × 默认灵敏度 1.20 / 2 单位每列）。
- 需要按顺序踩中每个地面光块所在列、每个跳板触发中心列，并在腾空期间留在跳板列直到落地；空中光块在弧线内自动命中；检查每个落脚行是否有砖。
- **修正记录**：第一版验证器把“列/秒”误写成了 `MAX_LANE_SPEED * dt / spb`（相当于快了约 4.5 倍），导致 128 BPM 曲 31.5→32 拍“2 列 / 半拍”的换轨、150 BPM 曲同位置附近 2 列换轨没被发现。浏览器试玩版 Autoplay 先发现 1 个 Miss（正好在这两处），随后修正公式为 `MAX_LANE_SPEED * dt * spb`、把两处不合法的换轨改为 1 列可达，重新生成并验证；最终三首全部 0 Miss、0 Fall。

最终结果（详见 `Docs/chart_validation.json`）：

| 曲目 | BPM | 时长 | 光块 | 空中光块 | 双色和弦 | 跳板 | 空心砖格（带缺口行） | 掉落砖 | 飞天砖 | 验证 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---|
| 霓虹起跑 | 112 | 55.71 s | 94 | 15 | 7 | 4 | 69（58 行） | 77 | 76 | ✅ 94/94 命中，0 坠落，4/4 跳板 |
| 鲸跃光轨 | 128 | 63.75 s | 166 | 16 | 17 | 4 | 71（71 行） | 106 | 102 | ✅ 166/166 命中，0 坠落，4/4 跳板 |
| 超频星海 | 150 | 67.20 s | 329 | 29 | 27 | 5 | 96（89 行） | 127 | 128 | ✅ 329/329 命中，0 坠落，5/5 跳板 |

生成器还会自动补回被“装饰性清空”误伤的必走支撑砖（`protected support tiles restored: 2 / 2 / 3`）。

## 4. 浏览器试玩版全曲 Autoplay

浏览器通过 CDP `Runtime.evaluate` 调用页面内置测试钩子 `__preview.step(dt=0.02s, n=300)` 做固定小步长全曲模拟；`noaudio=1`，`autoplay=1`，每首从头开始（含 4 拍倒计时）。模拟使用与 Unity `RunnerGame` 相同的规则与默认灵敏度 1.20×，逐帧判定光块、跳板、落脚、MISS 与终点。

| 曲目 | 最终 state | 光块数 | Perfect | Great | Good | Miss | 分数 | 准确率 | 评级 | FC | 最大连击 |
|---|---|---:|---:|---:|---:|---:|---:|---:|---|---|---:|
| 霓虹起跑 | result | 94 | 94 | 0 | 0 | 0 | 94,000 | 100.00% | S | ✅ | 94 |
| 鲸跃光轨 | result | 166 | 166 | 0 | 0 | 0 | 166,000 | 100.00% | S | ✅ | 166 |
| 超频星海 | result | 329 | 329 | 0 | 0 | 0 | 329,000 | 100.00% | S | ✅ | 329 |

三次运行 `window.__errors` 均为空（含 console.error 捕获）。

> 这是**逻辑层**验证：验证了节拍映射、横移可达、跳板/空中段、MISS 继续、终点判定、成绩/评级与最佳成绩写入。它不等同于 Unity 渲染与输入实机测试，也不等同人工可玩性平衡测试。

## 5. 手动输入与异常路径验收（浏览器试玩版）

使用页面事件（`KeyboardEvent`/`MouseEvent`）与 CDP 真实鼠标/键盘两种方式：

| 用例 | 步骤 | 期望 | 实际 |
|---|---|---|---|
| 蓝刃命中 | `beat=8.0` 蓝块，轨道 2（lane1），玩家初始在 lane1，按左键 | 得分 +1000，Perfect +1 | ✅ score=1000, perfect=1, combo=1, 光块 state=hit |
| A/D 横移 | 按住 `D` 约 0.17 s，从 x=-1 移到 x≈0.98 | 最近轨道变为 lane2 | ✅ x=0.98（`D` 键事件生效） |
| 红刃命中 | `beat=10.0` 红块，lane2，在正确时机按右键 | +1000, Perfect | ✅ score=1000→2000, perfect=2, combo=2 |
| 错手 | `beat=12.0` 蓝块，玩家在 lane1，按**右键** | 不消耗光块、不扣分；之后仍可正确击中/超时转 MISS | ✅ 分数保持 2000，光块仍 pending；超过窗口后 MISS+1，状态仍为 `playing`，combo 归零 |
| MISS 继续 | 不击 `beat=12` 蓝块，推进到 12.45 拍 | HUD MISS，游戏不结束 | ✅ miss=1，state=playing；继续推进可继续游玩 |
| 坠入虚空 | 按 `A` 移到最左 lane0，跑到 21.0–22.0 拍的 lane0/1 缺口 | 坠落并进入失败结算 | ✅ beat≈21.0 falling=true；0.92 s 后 state=result，failed=true，rank=F，reason=「踩空，坠入虚空」 |
| 暂停/设置/返回 | 菜单→选曲→开始→暂停→设置→Esc→继续→暂停→返回曲目 | 各状态正确，暂停期间时钟冻结，关闭设置后回到暂停面板 | ✅ state 序列 menu→songs→playing→paused→settings→paused→playing→…→songs |
| 制谱器编辑 | 选蓝块笔刷点击 row0/lane1 → 选跳板点击 row1/lane2 → 右键清除后者 → 空格试听→再按空格停止→F5 试玩→Esc→返回制谱器→保存→返回菜单 | 笔记/跳板变化正确、可试听试玩并返回、保存后出现在自定义覆盖中 | ✅ notes 94→95，pads 4→5→4；试听取原曲（曲速未变）；F5 后 isTest=true；返回后 notes 仍 95；保存写入 `neon-warmup` 自定义覆盖；最终无 JS 异常 |

**修复记录**：试玩版 QA 发现并修复了 `settings.OffsetSec`（JS 中不存在）导致判定全 NaN、`edBack` 指向未定义函数、结算卡 `pop-in` 动画覆盖居中 transform、结果弹窗左栏与按钮重叠、`edApplyTool` 名称等问题；最终回归全部通过。

## 6. 截图清单（均为浏览器试玩版 1920×1080 实际截图）

| 文件 | 内容 |
|---|---|
| `Screenshots/01_menu.png` | 主菜单：Logo、当前曲目卡片、3D 舞台上的鲸鱼娘与双刃 |
| `Screenshots/02_song_select.png` | 选曲界面（三首内置曲目） |
| `Screenshots/03_how_to_play.png` | 玩法说明弹窗 |
| `Screenshots/04_settings.png` | 设置弹窗（全部滑条/开关） |
| `Screenshots/05_chart_editor.png` | 制谱工坊：128 BPM 主题曲 36–42 拍的跳板、空中光块、虚空、掉落/飞天砖 |
| `Screenshots/06_gameplay_jump.png` | 演奏中：128 BPM 主题曲，跳板腾空瞬间（第三人称**背影**：长卷发、鲸尾与双刃），HUD/判定/光块/金粒子 |
| `Screenshots/07_result_clear.png` | 全曲完成结算（S，Full Combo，166 Perfect） |
| `Screenshots/08_result_failed.png` | 坠入虚空失败结算（F） |
| `Screenshots/09_chart_editor_editing.png` | 制谱工坊编辑中：新放蓝/红光块与跳板、自动补落点提示 |
| `Screenshots/10_character_sheet.png` | 改版后的鲸鱼娘 12 帧角色精灵表（待机、奔跑、跳跃、挥砍、失衡、头像、图标） |
| `Screenshots/11_window_edition.png` | **窗口版实际运行截图**（1600×900 Edge app 窗口的内容区，DPR 2；菜单标签 `WINDOW EDITION`） |

> 预览页面的菜单左下角标注 `BROWSER PREVIEW`，不冒充 Unity 构建。截图可在 README 与最终答复中预览。

## 7. 尚未验证 / 已知风险

1. **Unity Editor Play Mode 与 Unity Player 未运行**（许可证）。静态编译能保证语法/类型/程序集引用正确，不能发现仅在 Unity 运行时出现的布局/生命周期/Shader 平台差异。授权后第一时间应实机回归。
2. **Unity 视觉效果差异**：Unity 世界由自写 Flat/Glow/TileFace/SkyPanorama/AdditiveFace Shader、SpriteRenderer、TrailRenderer 组成；试玩版是 Canvas 2D 伪 3D 近似（角色为平面精灵、拖尾为折线、粒子为圆形/渐变）。两边的布局数值与规则相同，但是 3D 透视、发光观感与部分文字排版需以 Unity 实机为准。
3. **试玩版是 QA/临时游玩手段**，不是 Unity 的替代交付；`README.md` 与工程中均明确标注。
4. **Unity 编辑器版本提示**：本机实际安装的官方包是 China 分支 `2022.3.56f1c1`（rev 12280848），`ProjectVersion.txt` 写的是通用 LTS `2022.3.56f1 (dd0c98481d00)`；任何 2022.3 LTS 打开时若提示版本升级，确认后即可，不影响 API 兼容性。
5. **字体**：仅使用 Windows 自带字体。若目标机器没有微软雅黑/Bahnschrift（非 Windows 环境），中文可能方框；请放开源字体到 `Assets/Resources/Fonts/`（见 ASSETS_AND_LICENSES.md）。
6. **难度平衡**：简易/标准/困难分别 2/3/5 星，是设计目标而非经真人样本统计的结论。Hard 曲 150 BPM 的 0.5 拍换轨在默认 1.20× 下约需半秒 1 列，低于 1.0× 灵敏度时可能过紧。

## 8. 复现命令摘要

```powershell
# 重新生成并验证谱面（Python 3.13, numpy）
python Tools/generate_charts.py

# Unity 静态编译（此机已装 .NET 9 运行时；Unity 路径按本机）
$ed='D:\Unity\2022.3.56f1\Editor\Data'
dotnet "$ed\DotNetSdkRoslyn\csc.dll" "@_logs\runtime_compile.rsp"   # 0 errors
dotnet "$ed\DotNetSdkRoslyn\csc.dll" "@_logs\runtime_editor_compile.rsp" # 0 errors
dotnet "$ed\DotNetSdkRoslyn\csc.dll" "@_logs\editor_compile.rsp"   # 0 errors

# 浏览器试玩（无需构建）
StartPreview.bat
```

（C# 编译用响应文件的内容由项目脚本临时生成，记录见 `Docs/compile_check.txt`；Unity 自己的 `-executeMethod` 导入/构建在许可证激活后由 `BuildWindows.bat` 执行。）

## 8.1 角色贴图改版验收（2026-12-21）

**需求**：用户提供 Q 版鲸鱼娘三视图，要求将游戏贴图改成该角色，并把光剑缩短；并补充「要是画不好就直接把我的图抠了拿去用」。

**实际采用方案**：

- 直接抠用三视图的**正面视图**。原图（`Tools/Reference/whale_girl_three_views.jpg`，1920×1080）存档入库。
- `Tools/prepare_whale_sprites.py`：在 ROI (50,100)–(850,1045) 内做边界连通的白色背景泛洪，再取包含前视图角色的最大连通前景；裁剪包围盒为 **(128,134)–(710,968)，582×834 px**。该步骤自动排除左右侧/后视图、标题与虚线标注。
- 等比缩放（高 474 px）并以脸部对称轴居中放入 512×512 透明画布（左 98，上 12，鞋底约 y=486，贴地）。角色脸部中心由原图抠出坐标换算到 x≈256。
- 清除了四处被发卷/呆毛围住的白色背景残留（512 画布上分别 1117 / 348 / 279 / 182 像素，种子 `(215,41),(404,247),(408,302),(146,263)`）；围裙、头饰、袜子的服装白色未被波及。最终 `fish_idle_0.png` 约 102,008 个不透明像素。
- 派生动作帧：`fish_idle_1` 下移 2px 的呼吸；`fish_run_0..3` 交替上移左右腿区块 7/0、2/6、0/7、6/2 px；`fish_jump` 双腿同时上移 12px；`fish_fail` 叠加 X 形双眼、张开的嘴与小汗滴；`fish_swing_blue/red` 沿用基准立绘。`fish_portrait.png` 与 `icon.png` 用新立绘重生成，徽章文字改为「鲸鱼娘 · 双刃」。
- 已把界面、教程、README、设计与许可文档中的旧角色称呼全部改为「鲸鱼娘」。

**光剑缩短与握点**：

- Unity `PlayerAvatar`：光刃缩放 **0.30 → 0.20**（整张图高 1.92 → 1.28 世界单位，约短 33%）；主菜单角色展示缩放 1.08 → 1.16。
- 浏览器试玩版：原 `bh = lenPx*1.07 + 12*hand.s*0.35` 中的第二项在 1080p 下会让光刃比 Unity 版本长出数倍，是旧预览中双刃异常巨大的主要原因。已改为与 Unity 一致的 `bh=6.4×0.20×hand.s`，按 0.11 轴心绘制，`bladeLen=1.14`；现在预览与 Unity 的光刃比例一致。
- 握点按抠图后的真实手部位置重测：Unity `HandOffsetX 0.65→0.40`、`HandOffsetY 0.48→0.735`；预览 `handW = [x ± 0.40×scale, centerY − 0.465×scale]`。
- 回归截图：`01_menu.png`、`06_gameplay_jump.png` 等全部重新拍摄；新增 `10_character_sheet.png` 角色精灵表。可直观看到光刃明显短于旧版且握在手中。

**改版回归结果**：

- 浏览器试玩版 3 首曲子再次全曲 Autoplay：94/94、166/166、329/329 全 Perfect，0 MISS，Full Combo，S，`window.__errors=[]`。
- 截图流程（菜单、选曲、玩法、设置、制谱、腾空、通关结算、失败结算、编辑器加光块/跳板）全程无 JS 异常。
- 资源：鲸鱼娘贴图 512×512 RGBA PNG；`fish_idle_0` 尺寸与文件名不变，Unity 代码只需上述握点/缩放常量更新，无其它资源引用变化。
- Unity 3 组 Roslyn 静态编译再次全部 exit 0、无诊断（见 `Docs/compile_check.txt`，已刷新为 2026-12-21）。Unity 运行时实机验证仍受许可证限制，状态与上文相同。

## 8.2 第三人称朝向修正（2026-12-21 晚）

**反馈**：用户指出「奔跑的第三人称不应该只能看到背影吗，你为什么是倒着跑的」。这是正确的：`RunnerGame` 相机在角色身后（z 更小），角色朝 +Z 前进，镜头本应看到背面；但 8.1 版把三视图的**正面**当作奔跑帧，导致角色面向镜头倒退跑。

**修复内容**：

- 三视图最右端的**背面视图**直接抠图：ROI (1180,70)–(1920,1080) 白底泛洪 → 包含背面角色的最大连通前景，bbox **(1282,140)–(1802,1023)，520×883 px**；等比缩放 .568345，轴心 x=256，底边对齐画布（top=10, left=108）。清底后背面基准不透明像素约 90,962 px。
- 清除背面发卷内与腿间的 5 处白底：512 画布上 (142,243) 360px、(360,240) 337px、(126,296) 202px、(377,297) 158px、(241,439) 85px；保留头饰、鲸鳍耳下侧、衬裙与白袜的服装白色。
- 新增 10 个背影精灵：`fish_back_idle_0/1`、`fish_back_run_0..3`、`fish_back_jump`、`fish_back_swing_blue`、`fish_back_swing_red`、`fish_back_fail`。背面奔跑因为鲸尾遮住双腿，采用 ±1.6°/±0.4° 的整身摆动 + 两帧上抬 3px 的起伏，不再使用切断尾巴的抬腿矩形。
- **朝向分流**：Unity `PlayerAvatar.FrontShowcase` 默认 `false` → 游戏内 `prefix="fish_back_"`（Idle/Run/Jump/Fall/Attack 全用背影）；`MenuStage` 设 `FrontShowcase=true` 且 `AvatarMode.Idle` → 主菜单只用正面待机构图（`fish_idle_0/1`），不再有“面向镜头奔跑”。预览版 `drawHero(..., backView)` 由游戏调用传 `true`、主菜单传 `false` 并使用 `'idle'` 姿态；`ASSET_NAMES` 预加载全部背面精灵。
- **地面与握点**：背面鲸尾长于脚底，背面图底边对齐后鞋底比正面高约 20px。Unity `BackBodyDrop=-0.104f`、预览 `bodyDrop=20×spH/512` 把背面人物下移，使鞋底回到 y≈486 的地面线（鲸尾自然垂到脚下）；背面握剑 Y 锚点 Unity 用 `HandOffsetYBack=0.631`，预览用相对躯干中心的 −0.569（X 仍 ±0.40）。正面展示仍用 0.735 / −0.465。
- `Assets/Editor/LumenLeapBuild.cs` 的必需美术检查已加入全部新背面精灵（以及 `fish_idle_1`）；三视图原图存档不变。

**回归结果**：

- 三首曲目再次全曲 Autoplay：**霓虹起跑 94/94、鲸跃光轨 166/166、超频星海 329/329 全 Perfect，0 MISS，Full Combo，S，JS 错误 0**（背面渲染不影响逻辑，确认无加载/运行时异常）。
- 预览截图：`01_menu.png` 为正面待机展示；`06_gameplay_jump.png` 清楚显示游戏中为背面（长卷发、女仆头饰后部、鲸尾、双刃）；`Screenshots/10_character_sheet.png` 已更新为「第三人称背影版」，展示 9 个背面实机帧 + 菜单正面展示 + 头像/图标。
- 浏览器流程回归：菜单 / 倒计时 / 待机 / 奔跑 / 腾空 / 蓝红挥砍 / 失败 / 通关 / 暂停 / 制谱器截图流程 `window.__errors=[]`。
- Unity 3 组 Roslyn 静态编译再次 exit 0、无诊断（`Docs/compile_check.txt` 已刷新）；Unity Editor Play Mode/构建仍因许可证未实机执行。

## 8.3 窗口版入口（2026-12-21 下午）

**反馈**：用户说「为什么打开是个浏览器，我要窗口运行」。之前 `StartPreview.bat` 直接 `start Preview/index.html`，即默认浏览器的普通标签页。

**修复**：根目录新增 Windows 快捷方式 **`LumenLeap.lnk` / `鲸跃光轨.lnk`**，`StartPreview.bat` 改为优先启动 `LumenLeap.lnk`。快捷方式目标为本机 `msedge.exe`，参数：

```
--app="file:///D:/github/鲸跃光轨/Preview/index.html?appwin=1"
--user-data-dir="D:\github\鲸跃光轨\.window_profile"
--window-size=1600,900 --window-position=160,75
--no-first-run --no-default-browser-check --disable-sync --disable-extensions
--disable-default-apps --disable-background-mode
--disable-features=msEdgeFirstRunExperience,msEdgeSidebarV2,Translate,msEdgeTranslate
```

- 效果：只显示带标题栏的独立应用窗口，**没有标签页和地址栏**；标题栏/任务栏图标为 `Assets/Icon/GameIcon.ico`，窗口标题 `鲸跃光轨 · LUMEN LEAP`；菜单顶部标签在 `?appwin=1` 时显示 **`WINDOW EDITION`**（普通浏览器直开 `Preview/index.html` 仍显示 `BROWSER PREVIEW`）。
- 使用项目目录下 `.window_profile`（已加 `.gitignore`，只保留 `.gitkeep`）作为专用 Edge profile，避免碰用户日常 Edge 的标签、登录状态与扩展。首次启动会创建该 profile，约 1–5 秒显示窗口。
- 快捷方式内嵌本机绝对路径；如移动工程目录，运行 `powershell -ExecutionPolicy Bypass -File Tools/window_launcher/create_shortcuts.ps1` 重建。脚本见 `Tools/window_launcher/create_shortcuts.ps1`。
- 页面 `<title>` 改为 `鲸跃光轨 · LUMEN LEAP`，新增网站图标 `Assets/Icon/GameIcon.png`；退出按钮在窗口模式下提示点击窗口右上角 ×。
- **实测（Windows Shell `os.startfile(LumenLeap.lnk)`，等价双击）**：0.5 秒出现页面标题；`state=menu`，`innerWidth=1538`、`innerHeight=865`（16:9），`devicePixelRatio=2`，`appWindow=true`，菜单标签 `WINDOW EDITION`；CDP `Browser.getWindowForTarget` 返回窗口 bounds 1551×900 @(160,75)，windowState=normal。窗口内容截图保存为 `Screenshots/11_window_edition.png`（3076×1730，DPR2）。
- **诚实说明**：窗口版仍由系统 Microsoft Edge 的 Chromium 引擎渲染本地预览页（类似 WebView / Electron 应用窗口），**不是 Unity 播放器**，也不是一个独立的原生游戏引擎。它不依赖浏览器标签页，但依赖 Windows 自带的 Edge（或已安装的 Chrome；快捷方式生成脚本会优先找 Edge）。本机 Unity 许可证仍未激活，`BuildWindows.bat` 仍无法生成 Unity exe；若要真正的 Unity 可执行文件仍需在 Unity Hub 激活许可证后构建。
- 注意：测试过程中曾尝试用 .NET WinExe 包装器，但在此环境的进程链里 Edge 只启动主/GPU/工具进程而不启动渲染进程，窗口会空白，因此该实验性 exe 已删除，不随工程交付。现在的入口只有已验证可用的 `.lnk` 快捷方式与 `StartPreview.bat`；`Preview/index.html` 仍可手动用浏览器打开作调试。

## 8.4 玩法大改 v2（2026-12-21 晚，可立即运行的窗口版）

**范围**：本次改动实装在 `Preview/js/app.js` / `Preview/js/world.js`、`Tools/prepare_whale_sprites.py` 与新增的 `Screenshots/12-14`。**Unity C# 的旧四轨/旧判定逻辑没有同步**，Unity 静态编译仍是此前结果；`Tools/prepare_whale_sprites.py` 已重新生成 8 帧 `fish_back_run_0..7.png`（Unity 目前只会用到其中 0..3）。Unity 播放器构建仍被许可证阻断。

### 已实现

- **开局地砖（按反馈修正）**：取消入场掉落动画。第一帧起 world.js 就画身后 10 行出发灯带（r=-10..-1，一直铺到倒计时起点），倒计时时 `introY=0`、角色就站在地砖上，不再下坠/落地，也没有落地粒子或音效。截图 `Screenshots/12_intro_v2.png` 为倒计时中 00:00 时站在地砖上的画面。测试起点/试玩跳过倒计时时不画装饰台。
- **无抖动、流畅**：全局删除 `World.drawGame` 的相机 shake 注入与 `g.shake` 更新；设置删除「镜头震动」。`prepare_whale_sprites.py` 新 `back_swing()` 用 8 个角度帧（-5.2° … +5.2°）摆动下半身（双腿 + 尾鳍）并羽化接缝；前后端奔跑帧率 11→16fps 并取 `&7`。
- **光剑与碎晶（按反馈修正）**：`triggerSlash` + `g.slashes` 月牙弧（canvas 逐帧绘制，按下即出，长条每 0.19s 连续挥砍）；命中 `spawnShatter` **只产生 9 片**带旋转/重力/弹地/淡出的碎晶（`g.shards`），已经删除命中时的大光球与全部命中粒子。MISS 仍旧淡出。
- **新判定**：`judgeWindowsAt(dx)` 同格 ±60/100/160/180ms；相邻格内侧 1/3 只有 Perfect/Great/Good 从 ±60/100/160 线性收窄至 **±40/80/120**，**BAD 恒为 ±180ms、不做线性退化**；超过 1+1/3 列宽不再允许。错色 `ti=min(3,ti+1)`。BAD 消耗方块且 combo=0、acc=0。
- **长条**：`chart.holds` 新数据；`judgeCandidate` 长条不因 g.hold 重复选；`startHold`/`failHold`/`completeHold`；按住起始键并保持在该列（容差同位移规则 1+1/3 列宽）直至 `beat+lengthBeats` 才结算一次，松手/移开/坠空只记一次 MISS；长条每 0.19s 自动 `g.attack[side]=0` 做单手续砍。三首内置谱面内置开场两个教学长条（蓝 beat1 长 2 拍；红 beat4 长 2 拍，lane5 中心列）。**长条 Miss 的解释**：起手后松手/移开/坠空 → 整条记一次 MISS（没有进度 Miss tick，不会同一条多次 Miss）；「长条没有 Miss 判定」按此实现，若你指完全不会 Miss 请告诉我。
- **计分**：`computeScore = round(50000*maxCombo/total + 950000*acc)`，`gameAcc = (P + .8G + .65Good)/total`（BAD/MISS 0）；实时 HUD 每次 registerJudgement 后重算。总分上限 clamp 1,000,000。评级仍按 acc：S≥.95,A≥.88,B≥.78,C≥.62。
- **HUD**：重写 renderHud/updateHud。左上加粗时间（当前/总）、其下小头像卡；右上大 SCORE 卡、其下 ACC + 连击分与进度条；顶部中央连击；移除 `.hud-hint` 左下 A/D 鼠标提示；右下计数加 BAD。结算模板改为 3 列：P/GREAT/GOOD、BAD/MISS/NOTES、最大连击/连击分。
- **设置**：`DEFAULT_SETTINGS.runSpeed=1.0`，范围 0.60–1.60，设置页新增滑条；`createGame` 采样 `runMul`，世界 z 统一乘 `runMul`（`g.zOfBeat`、world.js 铺砖 z、相机 z 偏移、终点、空气柱、速度 FOV 全部按 runMul），不改 `judgeNow`/spb 判定。`sensitivity` 仍在。
- **列槽位**：内部 11 列（中心 lane5，`laneX=(lane-5)*2`），chart `format:2`，默认 `leftExtra:rightExtra:0` 激活 lane3..7（5 列）；编辑器「左扩 / 右扩」按钮各最多 3 次 → 11 列。旧 4 轨谱面在 `normalizeChart` 里 `upgradeChart`：旧 lane0..3→lane3..6，补满 lane7，`fmt 11 位 fx`，notes/pads lane +3。`fxAt` 11 位、padSet/fxTime 键 `row*11+lane`、所有 world 铺砖/音符/空气柱 lane 改动态区间。边缘可坠落：`isOutOfTrackX` 判断 `x` 超出最外列外侧半列即 `beginFall('滑出光轨边缘，坠入虚空')`，手动移动范围放宽到外列外 0.74 列宽（无护栏）。
- **制谱器**：网格动态 `laneMin..laneMax` 与 `colW=1024/cols`；11 支笔刷（新增 蓝长条 / 红长条，`e.tool 9/10`，1 拍长）；`holds` 在格子中画色条；擦除/放置普通光块会移除同格长条；`ensureGroundTilesEditor` 为长条全程补实心砖；顶栏 edExtendLeft/Right 可扩列（扩列自动给新列所有行补实心砖和 fx）。`edRefreshHeader` 统计动态列与长条数。
- **新增文件**：`Assets/Resources/Art/fish_back_run_4..7.png`、`Screenshots/12_intro_v2.png`、`13_hold_v2.png`、`14_gameplay_v2.png`；`README.md` 玩法规则段落已改 v2。

### 实测（无头 Edge 1600×900，CDP 调用 `__preview`）

- 加载：`state=menu`、无 JS 异常；chart 视图 3 首均 `holds=2`，注意旧 4 轨→新 lane3..6，升级后 min lane=3。
- **全曲 Autoplay（skipCountdown）**：霓虹 96/96（94+2长条）Perfect、FC、S、score 1,000,000；鲸跃 168/168，1,000,000；超频 331/331，1,000,000。g.bad=0,g.miss=0,g.maxCombo=total。
- **长条**：begin 1.0 拍 `handleHand`→state holding、combo 0（未提前计）；到 beat3.008 自动完成 → state hit、perfect 1、combo 1、maxCombo 1、score 5952（总168：50000/168+950000/168 四舍五入）。第二个长条 beat4 开始按住后 4.4 拍松手 → state missed、miss 1、combo 0、不再多计；后续到 8.2 拍仍只有 p1/miss1。长条仅占1个total。
- **判定/颜色/位移**：用合成单音符测试，0ms 蓝块 perfect；+50ms 同格 perfect，+80ms great，+160ms good，+175ms bad（bad=1,combo=0）；+181ms 仍 pending（之后会被 miss）。错色右键 +50ms → great（降一级）。目标 lane5，玩家 x=-1.3333（离目标1.333=1/6 lane）：+50ms perfect，+52ms great；x=-1.6667 边界 +40ms 因浮点边界落入 great（临界等值），+41ms great，+120/121ms→bad（浮点临界同因）；x=-1.7 超出阈值 → 不消耗、不判定。
- **边缘坠落**：skipCountdown 后设 playerX=-5.15（默认左外列中心 -4 外侧半列是 -5），一步 update 后 `falling=true, failedReason='滑出光轨边缘，坠入虚空'`。
- **编辑器**：enterEditor(selectedChart)；连点 左扩 ×3 → leftExtra=3, laneCount=8, row.mask=255(0..7)；第 4 次点击提示上限 3 不再扩；右扩 ×3 → 11 列；`edApplyTool(20,0,false)` 且 tool=9 添加蓝长条 → holds 3，最后一条 `{beat:10,lane:0,lengthBeats:1}`，row20 bit0 实心。
- **入场/HUD 截图**：`12_intro_v2.png` 显示 0.24s 空中入场帧（下方有实体灯带）；`14_gameplay_v2.png` 显示左上 00:03、右上 11,905、ACC 1.2%/连击分、中央 combo2、左下说明已消失、底部 BAD 计数；`13_hold_v2.png` 显示红色 HOLD 长条与剑刃连砍姿态。

### 未完成/需知

- **Unity C# 未同步 v2**（仍是旧四轨、旧 ±60/112/170、1000/700/400 分与镜头震动设置）。本次窗口版已验证；Unity 的对应实现需要后续移植并在激活许可证后实测。不要将本节视为 Unity 已通过。
- 本稿对「长条没有 Miss 判定」取「只有松手/移开/坠空时整条一次 MISS、没有逐帧 Miss」。
- 旧 `Docs/QA_REPORT.md` 中第 2-7 节的历史数据/截图描述的是 v1 规则，保留作历史记录，不代表当前窗口版判定。

### 8.4.1 首轮反馈修正（同日）

- 命中大光球连同命中粒子一起删掉（`spawnShatter` 只剩 9 片碎晶）；实测命中瞬间 `particles=0, shards=9, slashes=1`。
- 相邻格 BAD 恒为 ±180ms：`deg = [0.040,0.080,0.120,0.180]`。实测在 x=-1.3333 与 -1.6667 的相邻带内，dT=0.175/0.179 → bad，dT=0.181 → 不消耗。
- 去掉入场掉落：开场就画 10 行出发灯带且角色 y=0，从第一帧就是实体地砖。实测倒计时中 `introY=0, introT=0, beat≈-2.8, running=false`，截图 `12_intro_v2.png` 已换成地砖上的倒计时画面。
- 全曲 Autoplay 回归仍为 96/96、168/168、331/331 全 Perfect/FC/S/1,000,000，无 JS 异常。

### 8.4.2 第二轮反馈修正（同日）

- **大光球真正来源已找到并删除**：不是粒子，也不是碎晶，而是 `drawSlashFX()` 用 Canvas 画的月牙弧在 `globalCompositeOperation='lighter'` 下产生的巨大叠加光团（此前设置 `g.slashes=[]` 后现场截图光团立即消失，arc 日志 radius 60–73 / lineWidth 10–11 / shadowBlur 26 / globalAlpha 0.78）。现已彻底删除 `drawGame` 中的 `drawSlashFX(ctx, cam, g)` 调用，只留下剑刃自身挥砍（向前）的拖尾与 9 片碎晶；命中瞬间 `particles=0, shards=9`，截图为证。脚本 URL 版本号升到 `?v=20261221f`。
- **滑出边缘的位移**：`isOutOfTrackX` 的阈值由「外沿」改为「外沿再多 0.55 列宽」，手动横移范围放宽到 `laneX(外列) ± LANE_W*1.15`，故在掉出前会看到角色整个滑出板外；`beginFall` 时沿左右方向给 `fallVx = ±3.4`，坠落期间 `playerX` 继续按 `fallVx*dt` 向外移动并轻微加速，身体还按方向侧倒。实测默认 5 列从中间按住 D：x=4.08→4.68→5.28→5.88（持续在板上滑出），到 **6.12**（板沿 5.0 之外 1.12）才触发 falling；随后 0.16s 内 x 从 6.12 → 6.756，y 从 0 → −0.52，确实有掉出去的位移。跳板落点过界的坠落也改用同样阈值。
- **光剑透视**：重写 `drawHero`。①剑尖 tipW 改由「静止侧举」与「向前峰值 (x 向中间收拢, y 略抬, z + 0.92*bladeLen)」按攻击进度 lerp，并用投影后的 `lenPx` 反算图片高度，所以朝前刺出时透视缩短；②剑图片用 `drawImage(img, 0,0, w, h*0.89, ...)` 裁掉底部 11% 手柄，只画剑刃；③为保持向前挥砍时能看见剑光，剑刃在人物 sprite 之后叠加绘制，但柄已裁掉；不再出现戳在身外的手柄。静止与峰值截图在 `_logs/sword_rest.png` / `_logs/sword_peak.png`（仅 QA）。
- 回归：全曲 Autoplay 三首仍为 96/96、168/168、331/331 全 Perfect / Full Combo / S / 1,000,000，无 JS 异常。

### 8.4.3 第三轮反馈修正（同日）

- **光球/剑透视“仍存在”的原因：窗口缓存的旧 index.html**。之前只给 JS/CSS 的 URL 加了版本号，但快捷方式仍打开同一个 `Preview/index.html?appwin=1`，Edge 窗口复用了旧 HTML（旧脚本地址），所以又跑回旧 `drawSlashFX` 光团与旧剑姿。修正：`create_shortcuts.ps1` 的快捷方式 URL 改为 `Preview/index.html?appwin=1&build=20261221g`，`index.html` 增加 no-cache meta、脚本带版本 `?v=20261221g`；重新生成 `LumenLeap.lnk`/`鲸跃光轨.lnk` 并重开窗口。以后再改资源应同步递增 `build` 与 `?v=`。
- **静态倒计时**：主曲目倒计时不再让 beat 从 −4 跑：createGame 时 beat/z 保持起跑点、`countdownLeft=4*spb`；updateGame 仅在 running 时 `stageTime+=dt`（倒计时期间冻结场景时间）。倒计时分支只递减 countdownLeft、显示数字，不调用 updateCamera；初始相机直接取运行机位（camPos=[px*.42,6.95,z−8.7*runMul], look=[px*.56,1.32,z+8*runMul], fov=运行公式初值）。实测倒计时 t0、+0.24s、+0.84s：beat=0,z=0,cam=(0,6.95,−8.7),look=(0,1.32,8),fov=58.81,stageTime=0,playerY=0 完全一致，只有 countdownLeft 递减；GO 后机位连续跟跑，无 cut/无过渡摆动。
- 带完整倒计时的三首 Autoplay 仍全部 Perfect / Full Combo / S / 1,000,000（96/96、168/168、331/331），无异常。
- 另已确认删除 `drawSlashFX` 调用、剑姿改动确实进入 D 仓库（commit 5f6b989 ⇒ 本轮再以 build=20261221g 强制新 HTML）。

### 8.4.4 边缘阈值统一（最新）

- 用户要求「不管什么方向，统一超出半格后再坠落」：`isOutOfTrackX` 的额外余量由 0.55 列宽改为 **0.5 列宽**，并仍由同一个函数统一处理左侧/右侧的地面支撑与跳板落点判断。阈值统一为 `|x − 最外列中心| > 1.0 列宽`（0.5 列到板沿 + 0.5 列超出板沿；默认 5 列即 |x| > 6.0）。
- 滑出期间仍持续可见横向位移，坠落瞬间 `fallVx` 沿用相同逻辑（左 −3.4 / 右 +3.4，坠落中 x 继续向外并加速），身体侧倒由 `fallVx` 方向决定。
- 实测同一函数（地面）：x=5.99 不掉、6.02 掉；x=−5.99 不掉、−6.02 掉；x=±4.99 正常在板上。阈值左右对称。
- 最新资源版本：脚本 `?v=20261221h`，快捷方式 `build=20261221h`。

### 8.4.5 大光球真实原因与实窗验证（关键更正）

**更正 8.4.2 / 8.4.3：光球不是 `drawSlashFX` 造成的。**

- 用 **实际 D 窗口** 的调试端口验证（`index.html?appwin=1&build=20261221h`，确认 loaded script = `charts.js?v=h, world.js?v=h, app.js?v=h`）：合成单音符命中后 `p=1, particles=0, shards=9, slashes=1`，但截图仍然出现巨大青色光团。因此之前「g.slashes=[] 后光团消失」只是时间流逝造成的误判（清空时攻击已过期）。
- 冻结时验证：命中后立刻 `app.state='paused'`（不再跑 updateGame，`trails=0`）→ 画面无光团；继续 running 几帧后 `g.trails[0]` 累积出带不同屏幕位置的点，光团出现。定位到 `drawBlade` 的拖尾：
  - `ctx.lineWidth = Math.max(2, 13 * age * hand.s * 0.55)`；`hand.s` 是 project 的像素/世界单位（实测约 60），故线宽 ~400px；再加 `globalCompositeOperation='lighter'`、`globalAlpha=age*.55`、`shadowBlur=16`，剑尖一动就糊成巨大白心青边圆团。
  - 修复：`ctx.lineWidth = Math.max(1.5, 0.10 * hand.s * age)`（最高约 6px）。拖尾仍是 additive 细剑光，但不再是大光球。
- 已把修复同步到 D 真实文件，并用 `Network.setCacheDisabled` + `Page.reload ignoreCache` 重载当前窗口；再次命中截图 `Screenshots/15_hit_fixed.png` 显示：PERFECT、9 片碎晶、左侧细青拖尾，**没有光球**。
- 资源版本升为 `?v=20261221i` / 快捷方式 `build=20261221i`，让普通窗口重开时强制获取新文件。
- 同时实窗截图核对剑姿：静止时剑自手部向上、无柄；攻击峰值时双剑向中间/前方收拢并透视缩短。相关 QA 截图在 `_logs/D_sword_run_rest.png`、`_logs/D_sword_run_peak.png`（工作区日志，不入仓库）。
- 这轮是先在**实际窗口**用 CDP `Page.captureScreenshot` 截图看过的，不再只依赖 headless 测试。

### 8.5 Unity v2 移植与实窗验证（2026-12-21 晚，最新）

上一节 8.4 的「未同步」状态已结束：`Assets/Scripts` 的 C# 已按 Preview v2 行为完成移植，并用本机
Unity 2022.3.56f1c1 重新构建 `Build/Windows/LumenLeap.exe`。明细交接见 `Docs/UNITY_V2_PORT_HANDOFF.md`。

**改动摘要**：`RunnerGame` 新判定窗口 `V2Tier`（同格 60/100/160/180ms；相邻格内侧 1/3 收窄 40/80/120ms、BAD 恒 180ms；
错色 `V2Demote` 降一级；>1+1/3 列宽拒绝）；统一 `RegisterJudgement` + `ComputeV2Score`（`round(50000*maxCombo/total+950000*acc)`）；
HOLD 状态机（起手键、1+1/3 列宽容差、松手/移开/坠空整条一次 MISS、到尾端结算一次、0.19s 连砍、autoplay 自动按住、
长条光带）；HUD v2 版式（左上时间+曲目卡、右上 SCORE、ACC+连击分、进度条、顶中连击、右下含 BAD 计数、无左下操作提示）；
设置 `runSpeed` 0.60–1.60 滑条并删除镜头震动；倒计时整场冻结（beat/camera/stageTime/角色动画）、初始机位=起跑机位、
补 r=-10..-1 出发灯带；全局 z × `runMul`；`V2OutOfTrack` 统一「中心超出最外列中心 1 列宽才坠落」+ 向外横移；
`PlayerAvatar` 8 帧 `fish_back_run_0..7` @16fps；`FxManager.SpawnHit` 改为 `SpawnShatter`（恰好 9 片碎晶，重力/弹地/淡出，
无命中大球/爆发粒子）；`ChartEditorController` 动态 11 列网格、左右扩按钮（0..3）、蓝/红长条笔刷（1 拍）与长条全程补实心砖；
顺带修复 `RunnerGame` 对外属性未绑定私有计数字段导致的 HUD 永远读 0 问题，以及 `AdditiveFace.shader` 的 `v.uv` → `v.texcoord` 编译错误。

**Unity 构建**（`Logs/build.log`）：`[LumenLeap] Content validation PASSED`；
`[LumenLeap] Build result: Succeeded | errors=0 | warnings=3`；
内置谱面升级打印：neon-warmup `notes=94 holds=2 lanes=5`、lumen-leap `notes=166 holds=2 lanes=5`、overclock-nebula `notes=329 holds=2 lanes=5`。

**真实 exe 实窗验证**（1536×864 窗口）：

- `Logs/player_v2_selftest.log`：`[LumenLeap] SelfTest PASS 33/33`（判定窗口/相邻收窄/错色/边缘阈值/分数公式，纯规则）。
- `Logs/player_v2_run.log`：`--shots` 全流程截图 + 完整倒计时 + autoplay lumen-leap：
  `score=1000000 acc=1.0000 perfect=168 great=0 good=0 bad=0 miss=0 total=168 maxCombo=168 fullCombo=True rank=S`。
- `Logs/player_v2_neon-warmup.log` / `Logs/player_v2_overclock-nebula.log`：autoplay 分别 **96/96** 与 **331/331** 全 Perfect、
  `score=1000000 acc=1.0000 fullCombo=True rank=S`（与 Preview 8.4 实测一致）。
- `Logs/player_v2_manual.log`：真实键盘 Enter 开始 → 按住 D 滑出边缘 → `Runfailed ... miss=1 total=168 ... rank=F
  failReason=滑出光轨边缘，坠入虚空`（miss 来自坠空时正在进行的 HOLD，只记一次）。
- 截图：`Screenshots/unity_v2/shot_01_menu.png` … `shot_09_result.png`（含 `03_editor` 11 笔刷/5 列/两条教学长条、`04_settings`
  奔跑速度滑条无震动项、`05_countdown` 静止出发、`06_hold` HOLD 光带、`07/08_gameplay` 新 HUD/计分、`09_result` 三列计数与连击分），
  以及 `Screenshots/unity_v2/manual_edge_fail_desktop.png`（真实桌面窗口标题「鲸跃光轨」+ F 结算）。

**复验命令**：`BuildWindows.bat` 重建；`LumenLeap.exe --selftest -logFile Logs\player_v2_selftest.log`；
`--shots=Screenshots\unity_v2 -logFile Logs\player_v2_run.log -screen-width 1536 -screen-height 864 -screen-fullscreen 0`；
`--demo=<chart> -logFile Logs\player_v2_<chart>.log`（Autoplay 结果看 `Runfinished` 日志行）。

### 8.6 反馈追加：相机平移不旋转 + 可改键位（2026-12-21 晚，最新）

- **相机**：Unity `RunnerGame.UpdateCamera` 的 `lx` 从 `playerX * 0.56` 改为 `lx = pxc`（`pxc = playerX * 0.42`），
  `Initialize` 的 `_camLook.x` 同步改 `playerX * 0.42`；`Preview/js/app.js` 的 `createGame` / `updateCamera` 同步。
  左右移动只平移相机不改变朝向（forward.x = 0）。真实 exe `--diag` 日志采样：`playerX=-1..-6 → camPosX=-0.127..-1.903,
  camLookX` 与之相等、`forward=(0.000000, -0.330…, 0.944…)`；向右 `playerX=+1..+6 → camPosX=+0.127..+1.903` 同理。
- **键位设置**：设置页新增「移动键位」4 个按钮（左移 1/2、右移 1/2）。默认 `A / ←` 左、`D / →` 右；点击键位后按新键即改
  （Esc 取消、Backspace 清除、重复键互换）。Unity 存 `SettingsData.leftKey1/leftKey2/rightKey1/rightKey2` →
  PlayerPrefs `ll_key_l1/l2/r1/r2`，`RunnerGame` 每帧按 `Input.GetKey(绑定键)` 计算左右移动，`ApplyLiveSettings` 热加载；
  Preview 同步用 `ev.code`，设置存 `keyLeft1/keyLeft2/keyRight1/keyRight2`。Preview 资源版本升 `?v=20261221j` / `build=20261221j`，
  `LumenLeap.lnk` / `鲸跃光轨.lnk` 已重新生成。
- **实窗验证**：`Logs/player_v2_selftest.log` → `SelfTest PASS 38/38`；`Logs/player_v2_run.log`（默认键位、全曲 autoplay）仍
  `168/168 Perfect · 1,000,000 · S`。真实窗口鼠标点设置 → 把四枚键绑为 左=D/A、右=O/P（ADOP）→ 完成 → Enter 开始 →
  按 D 实际向左（`player_v2_keybind_d.log` camPan: playerX=-1..-6）并滑出边缘 F；重开按 O 实际向右
  （`player_v2_keybind_o.log`: playerX=+1..+6）并 F。截图：`Screenshots/unity_v2/shot_04_settings.png`（新键位区默认值）、
  `keybind_settings_adop_desktop.png`（ADOP 已绑定）、`keybind_adop_fail_desktop.png`、`keybind_adop_o_fail_desktop.png`、
  `keybind_settings_default_desktop.png`。验证后已删除 `ll_key_*` 恢复默认键位。
- **Preview 回归**（headless Edge/CDP）：设置界面存在；依次给 4 个槽位发真实 keyDown（D/A/O/P）得到
  `['KeyD','KeyA','KeyO','KeyP']`；O 使 playerX 正向增加，D、A 使负向减少；`camLook[0] == camPos[0]`，无 JS errors。
- 追加 QA 开关：`--diag` 在日志打印 `camPan playerX / camPosX / camLookX / forward`（关键横向位移时，每 ~0.9 单位一次）。

### 8.7 反馈追加 2：鼠标移动模式 + 实时 ACC + 歌名左下（2026-12-21 晚，最新）

- **操作模式（设置页 A/B 按钮）**：`SettingsData.controlMode`（`ll_control_mode`，默认 0）。
  - **A** 默认：键盘横移 + 鼠标左右键挥刃（与原 v2 一致）。
  - **B** 新增：**鼠标左右移动横移 + 键盘两键挥刃**。运行时 `Cursor.lockState=Locked`，用 `Input.GetAxisRaw("Mouse X")`
    相对位移驱动 `_playerX`（`*0.1*sensitivity`，约 100px→1 世界单位），沿用 ±1.15 列宽夹取与统一边缘坠落；B 模式下鼠标键不再挥刃。
    挥砍键默认 **Q=蓝刃 / E=红刃**（`slashBlue/slashRed` → `ll_key_sb/ll_key_sr`），设置中两槽位可改；
    长按 HOLD 必须按住起手的那枚键盘键且留在列容差内。A/B 两组键位各自组内互换、跨组可同键。
  - Preview 同步：`controlMode`、`slashBlue/slashRed`（`ev.code`）、pointermove `movementX` 累加驱动 playerX
    （`md*0.01*sensitivity`），B 模式 mouse 点击被忽略。资源版本升 `?v=20261221k` 并重建快捷方式。
- **实时 ACC**：`RunnerGame.AccuracyLive` 分母改为 `JudgedCount = P+G+Good+Bad+Miss`（新增纯函数 `ComputeLiveAccuracy`）；
  尚无判定为 0%。`AccuracyFinal`（整曲 total 分母，结算与 score 用）保持不变。`HudUi.Refresh` 的 ACC 缓存键加 `MaxCombo`，
  修复全 Perfect 时 100% 不变导致「连击分」文本停在第 1 次判定（298）的问题，现显示 10,417。
  Preview 的 `updateHud` 改用 `liveAccOf(g)`；`gameAcc`/`computeScore`/结算仍用整曲。
- **歌名左下角**：Unity `HudUi` 歌曲身份卡（头像 + 歌名 + 难度/BPM/副标题）改 `UiKit.BL(root,"SongIdentity",32,28,430,68)`；
  Preview `.hud-identity` 改 `top:auto;bottom:28px`。顶部只留时间。
- **验证（最终 exe）**：`Logs/player_v2_selftest.log` → `SelfTest PASS 42/42`（新增 4 条实时 ACC 公式检查）；
  `Logs/player_v2_run.log`（默认 A 模式全曲 autoplay）仍 `168/168 Perfect · 1,000,000 · S`；
  `Screenshots/unity_v2/shot_08_gameplay_b.png`：`ACC 100.00% · 连击分 10,417`（19s, combo 35），左下歌名卡、右下计数均可见。
  `Logs/player_v2_modeb.log`：真实鼠标点设置切到 B → Enter 开始 → Q/E 日志 `modeB slash blue key=Q` / `modeB slash red key=E`
  → 6 次真实相对鼠标移动使 `camPan playerX=1.32→2.64→3.96→5.28`（`camPosX==camLookX`, `forward.x=0`）→ 过 +6 阈值 →
  `Runfailed ... miss=2 ... failReason=滑出光轨边缘，坠入虚空`。截图 `Screenshots/unity_v2/modeb_settings_desktop.png`（B 高亮）、
  `modeb_fail_desktop.png`。验证后删掉 `ll_control_mode*` / `ll_key_*` 恢复默认 A 模式键位 A/← D/→ + Q/E。
  Preview CDP `_unity_v2_preview_check2.py`：切换 mode B、movementX=150 → playerX 0→1.8、Q→attack[0]≥0、B 模式鼠标点击不挥刃、
  HUD 64.5%（5P+1G+1Good+1Bad+2Miss）/100.0%（5P）、identity bottom=28px、无 JS errors − PASS。
- 追加开关：`--diag` 也打印 `modeB slash blue/red key=…`（A/B 切换与 B 模式的真实输入可据此核对日志）。

### 8.8 反馈追加 3：偏移测试（真实游玩画面）+ 静音挥砍 + 设置按模式显示键位（2026-12-21 晚，最新）

- **挥砍静音**：删除 `RunnerGame.ProcessHand` 每次挥刃的 `sfx_slash_*`、`StartHold` 的 slash 音、HOLD 每 0.19s 连砍的 slash 音；
  空挥完全无声。只保留音符被判定时的 `sfx_hit_perfect/great/good`（BAD 用 `sfx_miss`），以及原有的 MISS / 跳板 / 倒计时 / 落地等
  非挥砍音效（`sfx_slash_blue/red` 资源保留但不再播放）。
- **移动灵敏度对 A/B 两种模式同时生效**：键盘 `BaseMoveSpeed * sensitivity`；鼠标 `Input.GetAxisRaw("Mouse X") * 0.1 * sensitivity`。
  设置提示改为「横移速度（A/B 模式通用）」。
- **键位区随模式只显示一组**：设置页操作模式 A 时只显示「移动键位（键盘模式）」4 枚槽位；B 时只显示
  「挥砍键位（鼠标模式：蓝刃 / 红刃）」2 枚槽位（不再两个同时出现）。
- **判定偏移「偏移测试 ▸」**（位于判定偏移滑条右下）：
  - 说明页（`offsetcal_intro_desktop.png`）→「开始测试」→ 直接用**正式游戏的 RunnerGame / 相机 / 3D 赛道 / 光块 / HUD** 跑一个
    临时校准谱面 `offset-calibration`：80 BPM 节拍器（`CreateClickTrack`，滴声在 beat 0/1/2…），`lengthBeats=16`，
    只有 1 个中心列蓝块在 beat 2（第 3 次滴声，1.5s）。HUD 左下曲名显示「偏移测试 · 第 3 拍挥刃 / 校准 · 80 BPM · OFFSET TEST」。
    测试中 `RunnerGame._offsetProbeActive` 把 `_playerX` 锁在中心列、不会坠落/失败；Esc 取消；超时（beat>4.5）回说明页并提示
    「没有检测到点击…」。
  - `RunnerGame.ProcessHand` 开头记录首次手动挥刃的原始时刻：`rawDelta = round((judgeNow + settings.OffsetSec − 2*spb)*1000)
    = 点击时刻 − 第三拍 (ms)`（与当前偏移设置无关）。A 模式鼠标左/右键、B 模式 Q/E 均走正常的挥刃输入路径、都算点击。
    `GameApp.Update` 轮询 `Runner.OffsetProbeHit` → `FinishOffsetCalibration` → `EnterMenu()` 后回到设置 overlay 显示结果：
    测得 δ（偏早/偏晚）、建议偏移（`RecommendOffsetMs`: 取整到 5ms、夹取 ±120ms）、当前偏移；按钮「采用 ±X ms」写回
    `offsetMs` 并保存、「再测一次」直接再开、「返回设置」。`--diag` 日志：`offsetProbe rawDelta=…ms` →
    `offsetTest measured=… recommend=…` → `offsetTest applied=…`。
  - **实窗验证**：`player_v2_offsetcal.log`：`offsetProbe rawDelta=-7ms` → `offsetTest measured=-7ms recommend=-5ms` →
    `offsetTest applied=-5ms`；`offsetcal_gameplay_desktop.png` 可见与正式游玩一致的全屏 3D 赛道、角色、光块、HUD 和左下歌名；
    `offsetcal_result_desktop.png` 显示「测得 δ = -7 ms（偏早）/ 建议判定偏移 -5 ms」；`offsetcal_applied_settings_desktop.png`
    设置显示 -5 ms；重启后 `offsetcal_relaunch_settings_desktop.png` 仍为 -5 ms（确认 `PlayerPrefs` 持久化）。
    验证后已删除 `ll_offset` 恢复默认 0；用户原有的 B 模式 / 1.44× 灵敏度设置保持不动。
  - `Logs/player_v2_selftest.log` → `SelfTest PASS 47/47`（新增 5 条 `OffsetDeltaMs` / `RecommendOffsetMs` 公式断言）。
  - `Logs/player_v2_run.log` → 当前选曲 overclock-nebula 的 autoplay 仍 `331/331 Perfect · 1,000,000 · S`；
    `shot_04_settings.png` 中当前 B 模式只显示挥砍键位（Q/E）一组，灵敏度提示「A/B 模式通用」。
  - 实现备注：测试期间不保留旧的竖条式自绘测试面板；该校准 run 结束后由 GameApp 重建主菜单并叠回偏移测试结果页/设置页。

### 8.9 反馈追加 4：评级 / 四种键位模式 / 选曲重做 / 新手教程 / 手感与光剑修复（v4，2026-12-21 晚）

#### 评级与颜色
- `ResultData.RankFromScore(score, failed)` 改为纯分数评级：`<600000 F / <680000 D / <760000 C / <820000 B / <900000 A /
  <960000 S / 960000–999999 V / 1000000 V+`；failed 恒为 F。`RankLetter` 返回 `V+`/`V`/`S`/`A`/`B`/`C`/`D`/`F`。
- 颜色 helper `GameUi.RankColor(rank, fullCombo)`：`fullCombo` 时一律紫色 (0.72,0.52,1)；否则 `V+` 蓝色，其余（含 F / 旧记录的白字 S）为白色。
  结果页大评级、主菜单最佳评级、选曲列表/详情的 best rank 均改用该 helper。结算页全屏截图 `Screenshots/unity_v4/shot_09_result.png`。
- selftest 新增 15 条断言（11 条评级边界/颜色：599999→F、600000→D…1000000→V+、failed→F、V+ 蓝、FC 紫；+4 条四模式 MoveByMouse/SlashByKeyboard 属性）。

#### 四种键位模式
- `SettingsData.controlMode` 现为 0..3 枚举：A=0 键盘移动+鼠标挥刃（默认）；B=1 鼠标移动+键盘挥刃；C=2 键盘移动+键盘挥刃；D=3 鼠标移动+鼠标挥刃。
  （**不是**普通独立位掩码：B=1 同时要求「鼠标移动」与「键盘挥刃」。）
- `SettingsData.MoveByMouse= mode==1||mode==3 (B/D)`，`SlashByKeyboard= mode==1||mode==2 (B/C)`；
  `RunnerGame` 使用同一映射；横移用 `MouseMoveMode`，手动挥刃/长条按住用 `KeyboardSlashMode`；`SetControlMode` clamp 改为 0..3（4 个按钮均可点）。
  selftest 新增 4 条模式属性断言。**开发中间曾误用 bit0/bit1（B 没有键刃、键位区在 B 显示“无需键位”），截图检查时发现并修正；最终 shot_04_settings 的 B 模式只显示挥砍键位 Q/E。**
- 设置页 `操作模式` 变为 4 个按钮 `A 键移·鼠刃 / B 鼠移·键刃 / C 键移·键刃 / D 鼠移·鼠刃`，下方 4 模式摘要。
  键位区按模式只显示需要的组：C 显示移动键位 4 槽 + 挥砍键位 2 槽；A 仅移动；B 仅挥砍；D 显示「无需配置键位」。
  移动灵敏度文字改为「四模式通用」；`ResetDefaults` 回 A；`LoadSettings` controlMode 夹取 0..3。

#### 主菜单 / 皮肤 / 新手教程
- 主菜单去掉「开始演奏」与「选择曲目」两个按钮，合为一个 **「选曲 / 开始演奏 ▶」** → `OpenSongSelect()`；Menu 的 Enter 也改为进入选曲。
  `PlaySelected()` 首行加 `if (State != AppState.SongSelect) return;` 状态门槛。`shot_01_menu.png`。
- 右下 `HeroTag` 现在带 Button + UiButtonFx（Round raycastTarget=true 修复了点击被穿透的问题）→ `OpenSkinPicker()` 打开 `ShowSkinPicker()`：
  初始造型蓝发鲸鱼娘、1/1 套、当前使用中✓；装备写 PlayerPrefs `ll_skin`（`whale_default`），`--diag` 记 `skinPicker open`。截图 `skin_picker_v4.png`。
- 主菜单新增「新手教程」按钮 → `OpenTutorial()` → `ShowTutorial(page)` 4 页：
  0 规则与判定窗口；1 四种键位模式 4 张卡（每张有「用模式 A/B/C/D 练习」按钮）；2 长条/跳板/暂停/偏移/评级；3 上手练习。
  选模式按钮调用 `StartTutorialPractice(mode)`：写回 controlMode 并存档，再 `StartGame(BuildTutorialChart(), false,0,false)`。
  教程谱 `tutorial-basic`「新手教程 · 上手练习」：100 BPM、24 拍、15 个光块 + 2 长条 + 1 跳板（中央蓝/红、移动左右、长条、空中四连、跳板落点），无虚空。
  截图 `tutorial_01_goal.png`、`tutorial_02_modes.png`、`tutorial_03_holds.png`、`tutorial_04_ready.png`。
  实窗点击「用模式 C 练习」→ `--diag` 记 `tutorialPractice mode=2`，进入真实 HUD/song card 教程谱；`tutorial_practice_countdown.png` / `tutorial_practice_playing.png`。

#### 选曲界面重做 / 11 张难度谱面 / 曲绘 / 排序 / 滚动
- 新增 `ChartData.songId / difficultyValue / jacket / songOrder`。原 3 首曲目 JSON 升级成 v2 format 2 并改写：
  - 霓虹起跑：Neon Low=Off 1.0 / Low 2.5 / High 4.5（原文件为 High；3 个难度）。
  - 鲸跃光轨：Lumen Leap Off 2.0 / Low 4.0 / High 6.5 / Max 9.0（原文件为 Max；4 个难度）。
  - 超频星海：Overclock Off 3.0 / Low 5.5 / High 8.0 / Max 11.5（原文件为 Max；4 个难度）。
  新文件 `neon-warmup-off/-low`、`lumen-leap-off/-low/-high`、`overclock-nebula-off/-low/-high`（共 11 张，`noteCount/padCount` 已重算）。
  Low/Off/High 的 note 列表是原曲按 stride 2/3/4 截取的子集，pads 保留，均带 v2 的蓝/红两条教学长条。
  8 张生成变体的地砖统一为五列全实心（`rows[].mask=248`、`fx=S`）；因为它们减了音符后 autoplay 走位与原始地形轨迹不再一致，
  原版的缺列/下落特效会造成「踩空」。最高难度（原 base 文件）保留地形难度，High 变体保留额外连续跳板。
  `SaveSystem.BuiltInIds` 与 `LumenLeapBuild.BuiltInChartIds` 扩为 11 个；Build `Content validation PASSED`。
- 三张原创曲绘 `Assets/Resources/Art/jacket-neon-warmup.png` / `jacket-lumen-leap.png` / `jacket-overclock-nebula.png`（512×512；
  由 `Tools/generate_jackets.py` 用 Pillow 合成；构建验证的必需 art 列表已加入）。
  `ShowSongSelect` 重写：左侧 `RectMask2D` 滚动列表（视口 716×520，行高 214，内容高 642 → maxScroll 122），右侧详情面板
  含 400×400 曲绘、标题/艺人/BPM/时长/光块/长条/跳板、当前难度、难度数值（如 `High 6.5`）与最佳成绩；
  左侧行含 128 缩略曲绘和该曲所有难度数值。点行选歌（保留当前难度；新歌默认 High），点难度按钮切谱面。
- 排序控件：默认顺序 / 按难度（组内最大 difficultyValue）/ 按曲名（Ordinal） + 升序/降序切换；按钮高亮当前排序。
  鼠标滚轮（`Input.mouseScrollDelta` → `Ui.ScrollSongList`）+ ▲上滚/▼下滚按钮。滚动条说明实时刷新 `滚动位置 x / max px`。
  实窗证据：`songselect_v4b.png`、`songselect_scrolled.png`、`songselect_sortdiff.png`、`songselect_sortdiff_desc.png`
  （超频→鲸跃→霓虹）、`songselect_sorttitle.png`（超频→霓虹→鲸跃）、`songselect_diff_off.png`（选 Off 后 24 光块+2 长条+4 跳板，
  难度值 1.0，最佳成绩空；`--diag` 记 `selectChart id=neon-warmup-off diff=Off value=1.0`）。

#### 手感 / 规则修复
- **奔跑速度** `LoadSettings` 与 `RunnerGame.Initialize` 同时由 0.6–1.6 改 0.5–3.0；设置滑条 min0.5/max3.0；
  `Initialize` 的 `_runMul` 也同步新范围。地砖网格间距本来乘 `_runMul`，现把 Body 深度 `1.94*_runMul`、TopFace 深度
  `1.94*_runMul`、DropMark 深度、跳板箭头 z 也乘 `_runMul`；`1.00×` 时 1.94×1.94 方形；`0.5×` 压扁、`3.0×` 拉长。
  旧存档加载时做一次性速度刻度迁移（`ll_v4_runbase`）：旧值 `<1.0`（约0.8–0.9，旧方形观感的手感值）重设为新 `1.00×` 方形基准；
  此后滑条按新刻度 0.50–3.00 自由调整。本轮最终截图里奔跑速度显示 1.00×（灵敏度仍是用户之前的 2.40×，未改）。
- **长条起手水晶消失**：`StartHold` 设 `nv.state=3` 后立即 `nv.go.SetActive(false)`。`UpdateHoldRibbon` 仍用 `nv.state==3`
  更新光带；`UpdateNotesVisuals` 对非激活 go 设位置无影响。`shot_06_hold.png` 可对照。
- **暂停继续 3 秒倒计时**：`ResumeGame` 不立刻 `ResumeAudio()`，改调 `Runner.BeginResumeCountdown()`。
  `RunnerGame.Update` 在 `_resumeCountdownLeft>0` 时进 `UpdateResumeCountdown(dt)` 后 return（不推进时钟、不判定）：
  每满 1 秒 `Hud.ShowCountdown("3"/"2"/"1")` + `Audio.PlaySfx("sfx_count",0.62f)`；到 0 显示 `GO!` + `sfx_start 0.7` + `ResumeAudio()`。
  实窗日志 `player_v4_tutorial_pause.log`：`resumeCountdown start 3.0s` → `tick 3` → `tick 2` → `tick 1` → `go`；
  截图 `tutorial_resume_3.png`（画面上显示巨大 3）、`tutorial_resume_2.png`、`tutorial_resume_after_go.png`、`tutorial_practice_paused.png`。
- **跳板宽度**：判定由 `nearest==pv.lane && |dx|<=LaneWidth*0.52` 改为仅 `|dx|<=1.94*1.2*0.5=1.164`（砖宽的 1.2 倍），
  不再要求是最近列 → 边缘可起跳。仍要求 `!_inAir` 且跨过 `beat+rowStep*0.5` 中心。
- **地形难度**：最高难度（`neon-warmup` / `lumen-leap` / `overclock-nebula`）开局 rows0..11（0–6 拍）仅中列有地砖 =「独木桥」，
  row12 起恢复五列；`lumen-leap-high` 在 gaps 内加连续跳板 beat98.25/100.5 lane4，`overclock-nebula-high` 加 beat102.25/104.5 lane6。
  调试记录：曾把跳板腾空区间内的 note height 改 2.45，但 autoplay 的 autoTargets 只收录 `height<1.9` 的地面音符，
  导致 `overclock-high` 漏掉 lane4 的 beat106（975150 / V / miss1）。最终把 lumen beat102 与 overclock beat106 的高度恢复 1.32
  （判定只看拍点与列），重跑后 `overclock-high` 167/167 V+、`lumen-high` 85/85 V+。
- **光剑修复（`PlayerAvatar.cs`）**：
  - 手位：背面 `HandOffsetXBack=0.88`（原来 0.40 完全埋在头发里）；正面继续 `HandOffsetX=0.64`。`BladeScale=0.24`（原 0.20）。
  - 背面待机角度 32°，back swing 目标改为向外 ±72°（正面仍是原 inward SwingLeft/SwingRight），避免挥砍峰值剑身被头发吞没。
  - 新增加速 Glow 子 SpriteRenderer：同 sprite、Glow Shader (`_Intensity=1.65`)、略放大 1.08–1.10 → 明亮芯线/光晕。
  - 排序：背面 gameplay `bladeL/R=18/19`、glow 19/20、trail 16/17，身体 sortingOrder=20 → **光剑/光晕被头发和身体遮挡一部分**；
    主菜单正面 showcase 仍 blade 21/22、glow 22/23，在身体前。`ApplyBladeSorting()` 每帧调（FrontShowcase 是 Set 在 Awake 之后也能及时切换）。
  - 视觉验证：`Screenshots/unity_v4/saber_check_idle.png`（实际游玩截图，可见双剑分别从身体两侧探出，内缘被头发遮挡且带光晕）；
    `tutorial_practice_playing.png`、`saber_check_idle.png`。菜单正面 `shot_01_menu.png` 保持原有展示。

#### 本轮验证
- `Logs/player_v4_selftest.log` → **SelfTest PASS 62/62**（原 47 + 11 条评级/颜色断言 + 4 条四模式属性）。
- `Logs/player_v4_demo_neon.log`：`--demo=neon-warmup` → 96/96 Perfect、1,000,000、Full Combo、rank **V+**（而且是最新的桥地形数据）；
  **最终 build 的 11 张难度谱面批量 autoplay 全部 1,000,000 / 全 Perfect / Full Combo / rank V+**，逐条结果见
  `Logs/v4_autoplay_summary.txt`（行数 11：96,49,26,168,85,58,44,331,167,112,85 个 Perfect）。出现过的问题与修复：
  ① 子集变体沿用原版缺列地形 → 5 张踩空，改为五列全实心后重跑通过；② `overclock-high` 把 lane4 的 beat106 设为 height2.45
  → 不在 autoplay autoTargets 内被漏掉；把该 note（及 lumen beat102）恢复 height1.32 后重跑 167/167 / 85/85。
- 实窗 UI 脚本日志：`player_v4_ui_tour.log`（教程/皮肤/选曲）、`player_v4_ui_tour2.log`（skin picker + scroll + sort + difficulty：
  `skinPicker open` / `selectChart id=neon-warmup-off diff=Off value=1.0`）、`player_v4_tutorial_pause.log`（mode C 练习 + 倒计时 tick）。
- 最终 `Build result: Succeeded | errors=0 | warnings=4 | Content validation PASSED`，大小 118.1 MB。

### 8.10 反馈追加 5：关叉居中 / 整卡交互 / C 模式 J·L / 互动字幕教程 / 平移砖（v5）

- **右上 × 居中**：`UiKit.MakeIconButton` 在 `MakeButton` 后取 `Label` 子矩形，改为左右上下对称 offset（先零化 inset），
  再把 `anchoredPosition` 设为 `new Vector2(0f, 6f)` 向上补偿字形光学中心，并强制 MiddleCenter。用 `unity_v5/tutorial_00_modepicker.png`
  量测：按钮外框 centre=(1240.5,96.5)，× 字形 bbox centre=(1240.5,97.0)，偏差 0.5px。设置页/偏移测试/皮肤等所有 icon 按钮共用此 helper。
- **整卡直接点击**：`ShowTutorial` 改为单页「选择一种键位模式，开始完整实机教程」；四张大卡片均为 Button（`UiKit.Round(..., true)`＋`UiButtonFx`），
  点击整张卡片即 `_app.StartTutorialPractice(i)`。删除小「用模式 A/B/C/D 练习」按钮（原页脚/翻页/文字页也删除）。
- **双键盘 C 默认 J/L**：`SettingsData.slashBlueC/slashRedC`（默认 `"J"`/`"L"`，PlayerPrefs `ll_key_sb_c`/`ll_key_sr_c`）；
  `SlashBlueKey` / `SlashRedKey` 在 C 模式取 C 键，其它取 Q/E。设置键位 `SlotKeyLabel/GetSlotKey/SetSlotKey` 按 `controlMode==2` 读写 C 对键；
  `RunnerGame.LoadMoveKeys` 读 `SlashBlueKey/SlashRedKey`。B 仍 Q/E；`ResetDefaults` 重置 C 为 J/L。
- **互动字幕教程**（替换 v4 的四页 modal 教程）：
  - `StartTutorialPractice(mode)` → `StartGame(BuildTutorialChart(), false,0,_autoPlay)`；`BuildTutorialCaptions()` 按当前 settings 生成 24 段字幕
    （动态插入 `TutMoveHint()` / `TutBlueAction()` / `TutRedAction()` 的键位文字）。`GameApp.Update` 在 Playing 时用 `Runner.Beat` 选当前段
    → `HudUi.ShowTutorialCaption(step,text)`；`HudUi` 底部 1520×136 字幕带（非交互 Canvas，不暂停，不影响输入）。`_tutorialCaptions` 在非教程 StartGame
    清空；教程 Retry/继续仍显示；暂停时 Update 分支隐藏，恢复后按 beat 再显示。
  - 教程谱 `tutorial-basic`：`bpm=sourceBpm=128, lengthBeats=140, rowStepBeats=.5, jumpAirBeats=2, audioName="song_normal"`（真歌，全程 65.625s）。
    rows: 16–22 只右两列(6,7)、26–32 只左三列(3–5)；另外 10–15 拍/32–35 拍外侧列设置 D/U/X 演示动效。
    pads: 45 / 49.5 / 52 / 54.5 / 57 全在 lane5（单跳 + 4 连连续跳）。notes: 蓝 68,70,72,74；红 82,84,86,88；
    红蓝双押 97,99,101；综合 127（双押）129（蓝 lane4）130.5（红 lane6）。
    holds: 111 蓝 2 拍；115 红 2.5 拍；132 综合蓝 1.5 拍。共 18 个 note + 3 个 hold = 21 音符、5 跳板。
    第一颗 note 在 beat68，保证开场/移动/地形/跳板讲解期间无谱面；之后每段介绍窗口只放字幕、不写音符（`--diag` 的 caption 日志时间点可核对）。
    说明顺序：欢迎→左右移动→地形会变化（提示往右→右侧→准备往左→左侧→完成）→跳板介绍→单跳→连续跳→完成→蓝色介绍→蓝练习→
    红色介绍→红练习→双押介绍→双押练习→长条介绍→蓝长条→红长条→长条完成→综合练习介绍→综合开始→结尾。
  - **验证（无桌面输入）**：新 dev 参数 `--tutorialshots=<dir>` → `TutorialShotsRoutine()` 自动打开 mode picker、`StartTutorialPractice(2)`（C 模式，J/L）、
    用 `BuildAutoTargets` 中 `Chart.id=="tutorial-basic"` 的 5 个 guide 目标（beat1 lane7、beat21.9 lane7、beat24 lane4、beat31.8 lane4、beat34 lane5）
    绕开缺列并自动挥刃；内部 `ScreenCapture` 拍 23 个拍点 + 结果。日志 `Logs/player_v5_tutorialshots.log`：
    24 条 `tutorialCaption beat=0.0[0]` … `beat=135.0[23] 教程完成`；最终 `Runfinished chart=tutorial-basic … perfect=21
    great=0 good=0 bad=0 miss=0 total=21 maxCombo=21 fullCombo=True rank=V+ score=1000000`。截图 `Screenshots/unity_v5/` 共 25 张。
    之前尝试用桌面输入脚本时发现前景切到用户浏览器，已立即停止；此后只用内部截图/日志验证。
- **平移砖 `fx='X'`**：`RunnerViews.TileView.Tick` 新增：触发后 0.12s 横向小抖 → 1.8s 以
  `basePos + (sin(t*4.8+seed)*2.0, 0, 0)` 左右来回平移（1 个列宽）→ 缩放并隐藏。`ArtLib.TileCube/TileFace` 加青绿色 tint；
  `RunnerGame` 建砖识别 `X`，附加 Overlay Face `ShiftMark`，fx 触发 beat 用 0.70*rowStep。
  仍是视觉地形动效（与现有 D/U 一样不改变 Chart mask 碰撞）。编辑器：`ToolLabels` 新增第 12 个「⇄ 平移砖 / 左右滑动」，
  `UpdateCounts` 统计 `slide` 并在 infoStats 输出「平移」，`RedrawGrid`/`DrawGrid` 中 X 用青绿 fill/border + 「↔ 平移」badge，
  `ApplyTool` tool==11 → EnsureTileSolid + SetFx('X')；ToolColors 第12项 `#5AD8C8`。tutorial 中外侧列已实际使用 X/D/U 演示。
- **验证**：`Logs/player_v5_selftest.log` → **SelfTest PASS 68/68**
  （在 v4 的 62 基础上新增：mode C 默认 J/L、mode B 默认 Q/E、教程 140拍/128bpm/song_normal、18 note+3 hold+5 pad、首 note≥68、24段字幕0..140）。
  最终构建 `Build result: Succeeded | errors=0 | warnings=4 | Content validation PASSED`。

### 8.11 反馈追加 6：选曲布局 / 评级颜色 / 制谱器下落式 11 轨 / 相机 / 双押发光（v6）

- **选曲界面**（`GameUi.ShowSongSelect` 重排）：
  - 标题(62,22)右边同一行放排序：`排序`标签(384,30) + 默认顺序(454,30,118×40)/按难度(578)/按曲名(688)/升序降序(798)；当前排序在(454,74)；
  - 「▲ 回到顶部」按钮在(56,162,160×34)，点击 `ScrollSongList(-100000)` 回 0；「▼ 回到底部」在(56,836,160×34)，点击 `+100000` 到 max；
    `_songScrollLabel` 显示「滚轮位置 x / max px · 在左半屏任意位置滚动鼠标滚轮」。
  - 列表视口从716×520扩到 **848×628**(x56,y200)，行高260、内高240、曲绘150；3首内容高780 → maxScroll152。列表填充左半屏大部分；
    `GameApp.Update` 仅当 `Input.mousePosition.x < Screen.width*0.5f` 时处理滚轮（左半屏任意位置）。
  - 底部：`BackMenu` 左下 (0,0 anchor, x60,y32,240×64)；`StartSelected` 右下 (1,0 anchor,-60,32,380×78)；
    `EditSelected` 在开始按钮左侧 (-460,34,270×70)；hotkey hint at (390,1008,700×34)。右侧 DetailBackplate 移至 x922,w952，
    cover 946,170,380×380，info 列 1350 起；难度按钮 946,602 起，步宽224×62。截图 `Screenshots/unity_v6/shot_02_songselect.png`。
- **评级颜色**：`GameUi.RankColor` 改为 `if(rank=="V+") blue; else if(fullCombo) purple; else white;`。
  V+ 就是 AP/1,000,000，保持蓝；全连但非 AP（例如 Perfect+Great 无 miss）才是紫色；其它白。
  更新 selftest（原“S全连==V+全连紫”的断言改成“全连非AP为紫 / AP V+仍蓝”）。`shot_09_result.png` 显示 1,000,000 全Perfect V+ 为蓝色。
- **制谱器下落式**：`ChartEditorController.RedrawGrid` 行映射改为 `row = _viewRowStart + (_visibleRows - 1 - vr)`（顶部=更晚拍，底部=更早拍），
  行0在最下方；`LocateCell` 同一公式，hover 的 vr 不变；`UpdatePlayheadVisual` 的 y 改为
  `(_viewRowStart + _visibleRows - 1 - _playheadBeat/rowStep) * _rowHeight`。
  为符合下落播放：`ChangeZoom`/`SetViewToPlayhead` 用 `viewStart = playRow - 1`；最终版 `EnsurePlayheadInView` 与 `Update` 预览跟随
  也改为**每次 `viewStart = Clamp(playRow - 1,0,MaxViewStart)`（变化即重绘）**，把播放行固定在下数第二行附近；
  这样播放时新行从上方出现，行与音符的屏幕位置逐步向下滚（下落式）。`ScrollRows/PageUp/PageDown` 语义保持：+delta=往更高拍。
  截图 `unity_v6/shot_03_editor.png`：从上到下 beat 6→0，当前行0在底。
- **11 条可编辑轨道**：新增 `EditorLaneCount=11`；`RedrawGrid` 固定画 11 列表头（轨道1..11，`轨道6 ●中` 青色），
  列宽 `(GridWidth-RulerWidth)/11≈93`，所有格子都可 hover/点击。默认 `leftExtra=0,rightExtra=0` 仍只启用中间5轨（3..7）。
  未启用轨格显示暗色「未启用」；启用后为空则红色「× 虚空」。`LocateCell` 直接 `lane=col` (0..10)，不再用 `lmin+col`；
  hover 位置 `RulerWidth+lane*colW+2`。`ApplyToolAt` 在落笔前若 lane 超出范围 → `EnsureLaneActive(lane)`
  （`leftExtra = Clamp(3-lane,0,3)` / `rightExtra = Clamp(lane-7,0,3)`）自动启用该轨，保留下笔的实心/光块/双押/跳板/虚空/掉落/飞天/平移/长条工具。
  顶部提示 `11 轨全显示 · 默认启用中间 5 轨 · 点外侧空格自动启用 · 点击编辑 / 右键清除`；
  `_countsTop` 保持短文本「光块 N · 跳板 N · 5 列」避免与左扩/右扩按钮重叠（先前用长文本会挡按钮，已回退）。
  `lmin/lmax` 只用于活动范围/缺口统计。`shot_03_editor.png` 可见 11 列。
- **相机**：`RunnerGame` 的相机初始 y 与跟随目标 y 从 `6.95f` → `7.40f`（+0.45）；look.y=1.32 不变（略微抬高俯视）。
  截图 `shot_07/08`。
- **双押提示开关 + 发光**：
  - `SettingsData.chordGlow = true`；PlayerPrefs `ll_chord_glow` 默认1（Save/Load）；`ResetDefaults` 设 true。
    设置页判定偏移行下方 x590,y606,272×30 的按钮「双押提示：开（红蓝同格发光）/ 关」，点击即 `s.chordGlow=!s.chordGlow; ApplySettings(); ShowSettings();`。
  - `RunnerGame.HasChordPartner(notes,n)` 找同拍同列异色；建 Notes 时对双押音符添加 child `ChordAura`（glow_soft additive，5.4，order9，alpha0初始）。
    `UpdateNotesVisuals` 在 state0/3 根据 `_settings.chordGlow && !holding` SetActive；开启时缩放 `5.25+0.95*beatPulse`、颜色在青红之间摇摆并混 42% 暖白、alpha .28~.48，
    关闭时隐藏（live 生效）。`NoteView.chord/chordAura`。
  - 实窗截图 `Screenshots/unity_v6_tutorial/tutorial_17_b100.png`（双押段中心红蓝光块有明显更大的暖色光环，字幕「双押练习」）；
    switch 关时逻辑为隐藏 aura。
  - selftest 新增 2 条 `HasChordPartner` 正反断言 + 前述颜色修正共从68→**71**。

验证：`Logs/player_v6_selftest.log` → `SelfTest PASS 71/71`；`Logs/player_v6_shots.log` → `Runfinished chart=overclock-nebula-high
autoplay=True … perfect=167 … score=1000000 … fullCombo=True rank=V+`；`Logs/player_v6_tutorialshots.log` → tutorial 21/21 1,000,000 FC V+。
截图所在 `Screenshots/unity_v6/`（9张 shots）与 `Screenshots/unity_v6_tutorial/`（25张）。以上验证全部使用游戏内部截图/自动输入，无桌面键鼠注入。

### 8.12 反馈追加 7：居中字幕 / 先读后出现 / 塌陷特效 / 3 秒加载 / 选曲居中轮播（v7）

- **字幕居中**：`HudUi.cs` `_tutRt = UiKit.Rect(...,0.5f,0.5f,0.5f,0.5f,0f,0f,1520f,136f);`（原 anchor bottom 108）。
  截图为 `Screenshots/unity_v7_tutorial/` b03/b12 可见字幕带在屏幕 y≈432（1536×864）正中，步骤名/正文完整可读。
- **地形塌陷特效与延后**：`BuildTutorialChart` 去掉两段初始 mask 设置，初始全部实心。`RunnerGame.UpdateTutorialCollapse()` 每帧（仅 tutorial-basic）：
  `_tutTilesCollapse1 && _beat>=16` → `CollapseTutorialTiles(32,44,3,5)`；`_tutTilesCollapse2 && _beat>=26` → `(52,64,6,7)`。
  `CollapseTutorialTiles` 找到 `_tiles` 对应 row/lane：`Chart.rows[row].mask &= ~(1<<lane)`（立即不支撑/掉坑判定）并设 `tv.kind='D'; triggered=false; state=0; timer=0; moveTimer=0; Trigger()`，
  复用掉落动画（0.12s 抖 → 翻转下坠 → 隐藏）。字幕 9..16 原先讲「前方左半边会塌陷…提前移到右半边」，16 才开始塌；
  21..26 讲「接下来右半边也会塌陷…往左」，26 才塌。截图 b18/b28 显示翻倒下坠中的地砖；`Logs/player_v7_tutorialshots.log` 两条 `tutorialCollapse` 日志。
- **其他练习配置也在读完字幕后出现**：`TutorialRevealBeat(beat)`：68(蓝 notes 68..74)/82(红 82..88)/97(chord97,99,101)/111、115(蓝/红 hold 在各自 walkthrough 段；值为 beat)/127(综合127..132)。
  `NoteView.revealBeat`：Build 时 root.SetActive(false)；UpdateNotesVisuals 每帧按 `_beat>=revealBeat` SetActive；`UpdateHoldRibbon` show 也要求 revealed。
  PadVisual.revealBeat=45（仅 tutorial）：Build 时 arrow/halo SetActive(false)；`UpdatePadVisuals` 每帧 reveal 后启用。截图 b43 无跳板、b48 已有连续跳板；
  b12 无未来笔记（远距离干净），b72 蓝块出现。自动判定/自动走位仍正常：`Runfinished chart=tutorial-basic ... perfect=21 ... fullCombo=True rank=V+`。
  普通歌曲所有 revealBeat=0，无行为变化。
- **3 秒加载动画**：`AppState.Loading`（GameModels）。`GameApp.PlaySelected()` → `StartCoroutine(LoadingThenStart(SelectedChart))`：
  State=Loading；Audio.StopPreview；光标可见；`Ui.ShowLoading(chart)`；`while(t<3){ t+=Time.unscaledDeltaTime; Ui.UpdateLoading(t/3,chart); yield null; }` 后 `StartGame(chart,false,0,_autoPlay)`。
  `GameUi.ShowLoading`：全屏深蓝底、居中 320 曲绘+470 圆环+CoverHalo、`LoadSpinner` 内含围绕圆轨道转动的发光点、`NOW LOADING / 光轨准备中`、
  chart title/subtitle/difficulty/BPM、760×12 底条与随进度伸长的 Round Fill、百分比文本、`正在校准节拍与光轨……马上出发`。
  `UpdateLoading`：CanvasGroup alpha 淡入(0..14%)/淡出(末尾10%)、fill.sizeDelta.x=760*t、百分比取整、spinner.localRotation Z=-540*t；末尾清为1后进 StartGame。
  GameApp Update 加 `case Loading: break;`（不响应输入、防重入/跳过）。`unity_v7/v7_08_loading_115.png` 显示 41% 时的完整加载现场。
- **选曲居中轮播**：`GameUi.ShowSongSelect`：viewY 226（viewH628，中心 226+314=540）；`padY=314-rowInner/2=194`；
  contentH=max(628,388+(N-1)*260+240)；`_songScrollTarget=selIndex*260`；rows y=padY+gi*260。
  新增 `_songGroupsView`、`_songScrollTarget`；`UpdateSongScroll(dt)` 用 `1-exp(-13dt)` 指数平滑到 target（GameApp.Update 的 SongSelect 每帧在滚轮前调用）。
  `ScrollSongList(delta)` 改 `StepSongSelection(sign)`：以 `_songGroupsView` 找当前 selected 的组 index → ±1 → `SelectChart(DefaultChartForGroup(...))`（不自由滚动）。
  `SelectSongAtEdge(true/false)` 选第一/最后一首，绑定 ScrollToTop/Bottom（按钮文案不变但语义为首尾曲）。
  点击相邻卡片：原 Button onClick → SelectChart → ShowSongSelect 重建，target 按新的 index 设并平滑居中。排序后不重置 `_songScroll`，由 Update 平滑滑到新顺序的中心。
  `--v7shots` 验证：v7_01 overclock 选中居中；v7_02 回顶 neon 居中；v7_03 滚下后 0.10s 中间滑动；v7_04 lumen 居中；v7_05 滚回 neon；
  v7_06 回底 overclock；v7_07/08/09 依次 25%/41%/68% 左右加载；v7_10 倒计时 3；v7_11 游戏；日志 `v7 auto shots complete state=Playing`。
  selfTest 仍 `PASS 71/71`；tutorialshots 仍 21/21、两段 collapse 日志；`unity_v7_tutorial`25张、`unity_v7`11张。
  已按测试前值恢复注册表 selected=overclock-nebula-high、controlMode=0(A)。

### 8.13 反馈追加 8：切歌保留当前所选难度（v8）

- 根因：v7 的 `StepSongSelection` / `SelectSongAtEdge` 与邻近卡片点击都用 `DefaultChartForGroup` 取 High，导致切歌强制回 High。
- 修复：`GameUi.PickChartPreservingDifficulty(List<ChartData> groupCharts, ChartData current)`：
  先对目标组按当前 `difficultyKey`（忽略大小写）匹配 → 找到则选同难度；只有 `current.difficultyKey=="max"` 且目标无 Max 时，
  才回退到目标组的 High；空/未知难度才沿用旧 High 兜底。`DefaultChartForGroup` 改为调用同一 helper 的 current=null 版本（仅用于组级展示）。
  接入三处：`StepSongSelection`（滚轮 ±1）、`SelectSongAtEdge`（首/尾）、`ShowSongSelect` 内整卡 Button 的 `picked`（点邻近曲目）；
  难度按钮仍直接 `_app.SelectChart(dc)`。排序不改变 selected，不重置已选难度。
- 验证：selftest 新增 5 条（Max→有Max保持 Max；Max→无Max回 High；Low / High / Off 切歌保持），
  `Logs/player_v8_selftest.log` → **SelfTest PASS 76/76**。
  新增 `--v8shots=<dir>` 内部走查（无桌面输入）：`Logs/player_v8_shots.log`：
  `v8check max → lumen => lumen-leap / max`；`max → neon(no max) => neon-warmup / high`；
  `high → lumen => lumen-leap-high / high`；`low → lumen => lumen-leap-low / low`；
  最后用 `SongRow_0` Button.onClick.Invoke 实测点相邻卡：`off + click neighbor => neon-warmup-off / off`。
  截图 `Screenshots/unity_v8/v8_01..v8_06`（含 lumen Max 保持、neon Max→High、lumen High 保持、lumen Low 保持、点邻卡 Off 保持）。
  测后恢复注册表 selected=overclock-nebula-high、control_mode=0(A)。

### 8.14 反馈追加 9：倒计时 / 设置 / 全屏结算 / 教程节奏 / 平移防重叠 / 谱面库与导入 / 试听平滑 / Autoplay（v9）

- **倒计时**：见 `RunnerGame.UpdateCountdown`，`_countdownLeft=4f`（秒，不再乘 `_spb`），`remaining=_countdownLeft`，3/2/1/GO 各 1s；`shot_08_countdown.png` 为“3”。
- **设置**：`ShowSettings` 的 ModeHint 改为当前模式动态行（含当时键位）；绑定标签改为「移动键位 · A/C 共用」/「挥砍键位 · B 或 C（独立键位）」；切换模式 `ShowSettings` 重绘。
  截图 `unity_v9/shot_07_settings.png`：模式 C 高亮 → 提示行「当前 C：键盘 A/D 移动 · J/L 挥刃（独立键位）」，下方仅 A/←/D/→ 和 J/L，归属一致。
- **全屏结算**：`ShowResult` 重写为 1920×1080 满屏；曲绘 420×420 + 曲名/作者/难度 pill，分数、最大连击、评级圈；
  五张判定卡同一排：PERFECT/GREAT/GOOD/BAD/MISS 只显示名称与整数（无 %），删掉准确率、连击分、音符总数、命中文字条。
  V+蓝/全连非AP紫/其他白不变；`ResultData.isAutoplay` 时显示「AUTOPLAY · 自动演示 · 成绩不保存」；试玩 / 新纪录 / FC 标签保留。
  截图 `unity_v9/shot_12_result.png`（V+蓝、44 Perfect / 0 / 0 / 0 / 0 单排、全屏）。
- **教程节奏**：字幕表重排（24段，0..140连续无空档）见 `GameApp.BuildTutorialCaptions`：8-13 地形讲解 →13 左塌（rows38..49 lanes3..5）→18-23 右预警 →23 右塌（rows58..69 lanes6..7）。
  角色到左/右塌陷区的 beat 为 19 / 29，即字幕读完前先塌 6 拍≈2.8s 反应；塌陷仍是下坠翻转。`TutorialRevealBeat` 66/80/95/110/128，pad 38。
  `BuildTutorialChart` 音符/长条已移到 69..75 / 83..89 / 98..102 / 114,118 / 131..136，自动 guide 改 1拍lane7 →24.7拍lane7→25.4拍lane5。
  运行 `--tutorialshots` 日志：`tutorialCollapse beat=13`、`tutorialCollapse beat=23`、`Runfinished chart=tutorial-basic ... perfect=21 ... fullCombo=True rank=V+`；截图 `Screenshots/unity_v9_tutorial/`。
- **平移砖防重叠**：`TileView.slideDir` 由 BuildWorld 按邻居 mask 算：仅空侧可滑；`dx=slideDir*(1-cos(t*4.8))` 只在0..2单位空车道；两侧solid则 slideDir=0 原地不动。警告抖动0.024<砖缝0.06。
  编辑器 tool desc/消息同步改；教程 X 在 lane3/7 的 boundary empty 侧安全滑动。
- **谱面库**：新增 `AppState.ChartLibrary`、`GameApp.OpenChartLibrary/EditChartFromLibrary/NewChartFromLibrary/CloseChartLibrary`、
  `GameUi.ShowChartLibrary/ScrollChartLibrary`；主菜单 LabButton 与选曲 EditSelected 改调 OpenChartLibrary；编辑器 BackToMenu 现在回谱面库。
  谱面库逐行列全部 `LoadAllCharts(true)`（11内置+custom），整行Button点击编辑，右上新建，滚轮滚动，Esc/返回主菜单；截图 `unity_v9/shot_03_library.png`。
- **导入**：`FilePicker`（comdlg32 GetOpenFileName Unicode）；编辑左下 StatsBox 内加「导入歌曲…」「导入曲绘…」。
  `AudioManager.LoadAudioFileRoutine`（UnityWebRequestMultimedia，MP3/OGG/WAV 解码缓存；`Assets/csc.rsp` 引用 UnityWebRequestModule/AudioModule），`ArtLib.Spr` 支持文件路径贴图缓存；
  `ImportSong`/`ImportSongRoutine` 把文件拷到 persistentDataPath/CustomAssets、设 audioName=path/sourceBpm=bpm、按音频时长扩 lengthBeats；
  `ImportCover` 拷图→Spr校验→jacket=path。启动 `PreloadCustomAudio`；3s 加载前若 clip 未就绪会等一次 LoadAudioFileRoutine。
  （实际点文件对话框需桌面，只能人工试；底层文件路径解析已编译进并 `AudioManager` 路径分支做保护。）
- **编辑器试听平滑**：`_previewFrac` + `SetPreviewScroll(beat)`；RedrawGrid 画 vr=-1 额外行并 `_gridVisuals.anchoredPosition.y=-frac*rowHeight`；RectMask2D 裁切；
  UpdatePlayheadVisual y 含 frac，颜色改固定蓝。`Logs/player_v9_shots.log`：`previewProbe A beat=0.77 lineY=682.0 viewStart=-1 frac=.547 gridY=-33.9`
  与 `previewProbe B beat=2.05 lineY=682.0 viewStart=2 frac=.096 gridY=-5.9`：蓝线同高、整格与分数偏移连续；截图为 shot_05/06 preview。
- **Autoplay**：选曲底栏新「▶ Autoplay」按钮调用 `GameApp.AutoplaySelected`：无路线先 `RebuildAutoRoute`，有路线 `ValidateAutoRoute`；
  失败→ `Ui.SetSongSelectNotice("自动演示不可用："+err)` 不启动；成功→ `LoadingThenStart(chart,true)`。
  `ChartData.autoRoute: AutoRoutePoint[]` + `autoRouteValid/autoRouteError`；`RunnerGame.BuildAutoRoute/RebuildAutoRoute/ValidateAutoRoute`（1/240s，12u/s，逐帧检查地面/边缘/跳板落点）；
  编辑器 `CheckAutoRoute` 按钮及 SaveChart 自动重建；`BuildAutoRoutePoints` 优先用已存路线。自动演示移动/击打均由 IsAutoplay 分支处理，手动分支跳过；自动速度固定1.2×灵敏度=12u/s。
  `BuildResult.isAutoplay`、FinishRun 在 test/autoplay 时不 RecordBest、`SaveSystem.RecordBest` 也拒绝 isAutoplay。
  `--shots` 改走真正 `AutoplaySelected()`：`autoRoute valid chart=lumen-leap-off points=50` → loading → `isAutoplay=True` → `Runfinished ... perfect=44 ... rank=V+`；
  `shots bestBefore=1000000` `shots autoplayQA bestAfter=1000000 isAutoplay=True state=Result`（记录未变）；result 显示 AUTOPLAY 标签。
- **验证**：`Logs/player_v9_selftest.log` **SelfTest PASS 79/79**（新增：全部谱面路线有效、虚空洞被拒绝、Autoplay 不写入；注：当前用户有一份 overclock-nebula 自定义谱，selftest 按全部加载谱检查）。
  `Logs/player_v9_shots.log`、`Screenshots/unity_v9/`（12张）与 `Logs/player_v9_tutorialshots.log`、`unity_v9_tutorial/`（25张）。
  当前用户设置未被重置：selected 仍 `lumen-leap-off`、control_mode=2(C)、chordGlow=1（测试前 12:08 用户已运行并可能设置，不强行改回）。

### 8.15 反馈追加 10：设置页模式按钮放大、下方仅展示当前模式键位（v10）

- 四个模式按钮：210×56、两行 19 号字（A/B/C/D 标题 + 输入设备说明），位置 x=158+mi*219, top=670。
  为容纳更大的按钮，6 个滑杆的 y 增量由 86 变 80；ModeLabel 回到 636（不再压到判定偏移提示），ModeHint 730，键位区从 758 开始；
  最后一组键位按钮 bottom≈892，仍低于 footer 分隔线 898，无重叠。
- 键位区由 `needMoveKeys=!s.MoveByMouse`、`needSlashKeys=s.SlashByKeyboard` 条件生成，KeyBindHint 现在也只在有键盘键位时创建：
  - A（键盘移动+鼠标挥刃）：仅 Bind0..3（A/←/D/→），另有「鼠标挥刃 · 无需自定义键位」，无挥刃按钮。
  - B（鼠标移动+键盘挥刃）：仅 Bind4..5（Q/E），另有「鼠标移动 · 无需自定义键位」，无移动按钮。
  - C（双键盘）：Bind0..3 + Bind4..5，标题分别「移动键位 · C 模式」「挥刃键位 · C 模式（独立键位）」。
  - D（全鼠标）：无任何 Bind 按钮/无 KeyBindHint，仅「移动与挥刃都由鼠标操作，无需配置任何键盘键位。」
- 验证：`--settingsshots=<dir>` 自动点 `Mode0..3` Button.onClick，读回控件：mode0 bind0 True / bind4 False / mouseSlash True；mode1 bind4 True / mouseMove True；
  mode2 bind0 bind4 True；mode3 bind0 bind4 False / noKey True。`Logs/player_v10_settingsshots.log` `originalMode=2 now=2`（自动还原）。
  截图 `Screenshots/unity_v10_settings/settings_mode0..3.png`；`Logs/player_v10_selftest.log` 79/79。用户设置未变（lumen-leap-off / 模式 C）。

### 8.16 反馈追加 11：导入对话框修复（先推）+ 光剑握持 + 挥砍动效（v11）

- **导入**：旧 FilePicker 的 `GetOpenFileNameW` 在日志里 “FilePicker failed: The requested operation caused a stack overflow.”，从未创建窗口。
  新实现：`FilePicker.OpenFile` 用 `powershell.exe -NoProfile -STA -WindowStyle Hidden -EncodedCommand` 执行 `System.Windows.Forms.OpenFileDialog`，
  stdout 回传路径（UTF8）；`-EncodedCommand` 避免 filter 引号；filter 原样 `|` 分隔；取消 stderr CLIXML 且 exit0 时不再打 warning。
  `--filepicktest`：EnumWindows 发现可见 `#32770` 标题 LumenLeapFilePickTest（约4.8s出现）；PostMessage WM_CLOSE 后 app exit0 并记录 `returned path=`。
  此修复单独提交 `1af077b` 已 push。
- **握持**：`PlayerAvatar` 根节点=body SpriteRenderer。手部像素 left(178,338)/right(332,338) on 512, ppu100；root-local:
  xL=(178-256)/100=-.78, xR=(332-256)/100=.76, y=(256-338)/100=-.82。修正 HandOffsetXLeft/Right=.78/.76、HandOffsetY=-.82、Back用相同 local（BackBodyDrop已整个root下移）。
  BladeScale .24→.30；slash arc 中心 local(0,.05)（root origin=身体中心）。
  `Screenshots/unity_v11_avatar/avatar_menu_hold.png`：菜单下蓝刃从左袖口手部、红刃从右袖口手部出发；此前在额侧。
- **挥砍**：
  - ApplyBladeSorting always above body: coreL24,glowL25,coreR26,glowR27,trailL28,trailR29（旧 back18/19被头发遮）。
  - Tip local y5.05→5.72；Trail startWidth .38→1.45，time .18→.22。
  - 新 `slash_arc.png`（512×512 RGBA白色月牙）→ `PlayerAvatar.MakeSlashArc` 两个 SpriteRenderer（ArtLib.GlowMat additive，22/23）；
    `_slashArcTimeL/R`、`SlashArcDuration .28`；`TriggerHand` 设0；`UpdateSlashArc` alpha=sin、scale .52→.98、左旋转-62→28、右62→-28；ResetPose 隐藏。
  - 自动游玩命中 `TryJudgeCandidate` 成功后 now 调 `_avatar.TriggerHand(nv.data.color)`（此前只在手动 ProcessHand 中调用），所以自动与手动均可见挥砍。
  - `--swingshots`：6张 `unity_v11_avatar/avatar_menu_hold.png`, `avatar_gameplay_idle.png`, `avatar_swing_blue_a/b.png`, `avatar_swing_red_a/b.png`；
    log `swing shots complete state=Playing autoplay=True`。截图可见弧形光带扫过身体 + 左右刃摆动 + 拖尾。
- **模型**：DeepFish3D 的 GLB 已做可行性调查（18MB、glb/skins/10动画/手骨 hand_l/hand_r），但未引入/未替换当前 2D 资源，避免无谓增包与风格风险；
  用户给的3D仓库源码和在用2D资源都未删除。此次只修2D绑定。`SelfTest 79/79`（最终 build 后复跑），warnings=4。

### 8.17 反馈追加 12：制谱工坊上下滚动方向符合下落式（v12）

- 翻转后的映射：top=更晚拍（row 大），bottom=更早拍（row 小）。发现翻转时只改了绘制/定位，滚动方向仍沿用旧映射：
  `EditorScroll`（wheel up 应为更晚/更高行）由 step=-3 改 `delta>0?3:-3`；`ScrollUp` 调 `ScrollRows(4)`、`ScrollDown` 调 `-4`；
  `PageUp` → `ScrollRows(+visibleRows)`、`PageDown` → `-visibleRows`。`ToStartRow(0)` 与 `ToEndRow(MaxViewStart)` 不变（0=下面是首拍、max=上面末拍）。
- 另修编辑态 `EnsurePlayheadInView`：v7 曾为试听平滑改成每步 `viewStart=row-1`，导致 ↑ 时蓝线钉在底部、只有网格滚。
  现在非试听编辑态改为逐行移动线：行超过屏幕顶（row>viewStart+visibleRows-1）→ 设 viewStart=row-(visibleRows-1)（行变顶行）；
  行<viewStart → viewStart=row（行变底行）；否则只移动蓝线。试听的 `SetPreviewScroll` 固定线逻辑保持不变。
- 验证：新增 `--scrollshots` 自动打开编辑器并滚，`Logs/player_v12_scrollshots.log`：
  initial viewStart=0 topRow=13 playRow=0 lineY=806 → wheelUp viewStart=3 topRow=16（更晚）→ wheelDown viewStart=0 topRow=13
  → next1 playRow1 lineY744 → next5 lineY496 → next13 lineY0 viewStart0 topRow13 → next14 viewStart1 topRow14 lineY0 → next15 viewStart2 topRow15。
  即 ↑ 时蓝线先逐行上升，顶行到边后网格跟随向上滚一行。截图 `Screenshots/unity_v12_scroll/`；`SelfTest 79/79`；构建 errors=0。

### 8.18 反馈追加 13：本地素材目录 + `.llchart` 谱面包导出/导入（v13）

- 本地目录：新增 `SaveSystem.CustomAssetsDir` = `Application.persistentDataPath/CustomAssets`（Windows: `%USERPROFILE%\AppData\LocalLow\LumenLeap Studio\鲸跃光轨\CustomAssets`），
  按需创建且 GameApp.Start 启动时创建；ChartEditorController.CustomAssetDir 改为同一个属性，保证导入音频/曲绘真正有统一归处。
  当前本机该文件夹已创建（测试后为空），`Charts` 仍只有用户自己的 `overclock-nebula.json`。
- 新 `Assets/Scripts/Core/ChartPackage.cs`：`.llchart` = ZIP。Export 克隆谱面（不改当前对象），把真实存在且带路径分隔符的 custom audio/jacket 写为 `audio.<ext>/cover.<ext>`，
  对应字段写 `package:audio.<ext>`/`package:cover.<ext>`；内置资源名原样保留；manifest `format=LumenLeapChartPackage` `version=1`。缺文件则置空并告警。
  Import 验 manifest/version/chart.json，新 id+songId=`imported-yyyyMMdd-HHmmss-xxxx`、songOrder9000、isBuiltIn=false；把 package 音频/曲绘写入 CustomAssets 为 `<id>_song.ext/<id>_cover.ext` 并改写绝对路径；RebuildAutoRoute；SaveCustom；返回ChartData。不会覆盖已有谱。
- UI：ChartEditor BuildTopBar 右侧重排至 1380..1896：Undo/Save/Export(导出谱面)/New/Test/Back；Handler `ExportChartPackage` → SaveChart(true) → FilePicker.SaveFile(另存为对话框) → ChartPackage.Export + SetStatus。
  FilePicker 抽出 RunPowerShellDialog，新增 SaveFile（SaveFileDialog AddExtension/OverwritePrompt）；`--savepicktest` 实测 #32770 可见，关闭回空串正常退出。
  ChartLibrary 右上：LibNew、LibImport（导入谱面包 .llchart）、LibBack 重新排位，LibSub 宽度1200→1000；`GameApp.ImportChartPackageFromDialog()` 验证/导入/预加载音频/ShowChartLibrary+SetChartLibraryInfo提示。
- QA：`--packagetest=D:\github\鲸跃光轨\Logs\qa_pkg`（测试 WAV 44144B/PNG830B/克隆lumen-leap-high 85音符6板）：
  export bytes=6982；import msg shows new imported json; verify info=True audioRebased=True coverRebased=True audioDecoded=True clipLength1.00 autoRoute=True chartCount11→12；清理后Charts恢复只有overclock-nebula.json、CustomAssets空。
  内置谱导出导入 audioRef=song_normal jacketRef=jacket-lumen-leap same=True。ZIP namelist含 manifest/chart/audio.wav/cover.png。
- `--shots` v13 重新跑整套：previewProbe lineY682恒定，autoRoute valid points287，autoplay完成，12张截图无异常。保留 shot_03_library/shot_04_editor 验证新按钮布局。
- `SelfTest 79/79`；构建 errors0 warnings4 size119.2MB。文档已更新。

### 8.19 反馈追加 14：制谱工坊蓝线固定，滚轮只滚谱面（v14）

- 现象：v12 的滚轮只改 `_viewRowStart`，而 `UpdatePlayheadVisual` 的 y 还是 `(viewStart+frac+visibleRows-1-playRow)*rowHeight`，所以滚轮会把蓝线滚走；
  ↑/↓（Nudge）也仍移动蓝线。用户要求蓝线在屏幕内始终不动，鼠标滚轮只滚动谱面。
- 重构成固定判定线模型：`FixedLineY=682f`；`UpdatePlayheadVisual` 永远将 `_playheadLine.anchoredPosition=(0,-682)` 且 active。
  `_viewRowStart` + `_previewFrac` 共同表示连续滚动（编辑和预览共用）；`RowAtLine` 决定当前拍。
  `SetViewRow`（滚轮 ±3、按钮 ±4、Page ±visible）只改滚动并反推 `_playheadBeat=Round(RowAtLine)*step`；`NudgePlayhead`/↑↓/首末拍 `JumpToBeat` 改 beat 后用 `SnapScrollToPlayhead` 滚谱面把拍放回固定线；EditorClick 不再改 playheadBeat（只编辑所点行）；ChangeZoom 后 Snap；StopPreview 取整并 Snap，保持蓝线 y682。
  边界模型 `MinViewStart=floor(FixedLineY/rowHeight-(visibleRows-1)+eps)`（默认 -2，允许多行空区在底部）；`MaxViewStart` 取最后有效拍对齐所需 viewStart，确保首末拍能落在线上。
  `SetPreviewScroll` 改为用 FixedLineY 求 desired/fraction；`LocateCell`、hover 对 `_previewFrac*rowHeight` 的格层下移做补偿（缩放后小数值不再错格）。
- QA log `Logs/player_v14_scrollshots.log`：
  initial viewStart=-2 topRow11 playRow0 lineY682 → wheelUp viewStart1 topRow14 playRow3 lineY682 beat1.5 → wheelDown -2/0/682 →
  next1 viewStart-1 lineY682; next5 viewStart3 lineY682; next13 viewStart11 lineY682; next14 viewStart12 lineY682; next15 viewStart13 lineY682;
  previewStart beat7.95 lineY682 frac.897; previewRun beat10.75 lineY682 frac.507; afterPreview playRow22 lineY682; zoomOut viewStart19 lineY682 beat11; zoomRestored viewStart20 lineY682 beat11。
- 因用户正在编辑的新自建谱 `custom-1222-184217`「Desultory Signals」(0 音符/0 长条/空白) 无 autoplay 路线，原 selftest 会 78/79；
  调整 route selftest 跳过 notes+holds==0 的空白谱（仅跳过未成形的自建谱），重跑 `player_v14_selftest.log`: `route selftest skip empty chart id=custom-1222-184217` → `SelfTest PASS 79/79`。
  截图 `Screenshots/unity_v14_fixedline/`（initial / wheel_up_later / preview_run / zoom_out）。构建 errors0 warnings4 size119.2MB。

### 8.20 反馈追加 15：修过 BPM 后试听改放节拍器（v15）

- 根因：`custom-1222-184217.json` (Desultory Signals) 是 `bpm=202, sourceBpm=120, lengthBeats=313.5`。
  v9 起 `StartPreview` / `RunnerGame.SetupAudio` 有 guard `abs(bpm-sourceBpm)<=0.01`，BPM 改过就停用原曲音频，改放节拍器。
- 修复：两处 guard 改为仅判断 `!string.IsNullOrEmpty(audioName)`；`ChartEditor.ChangeBpm` 现在同步 `lengthBeats`
  （clip.length*newBpm/60，clip null 用 oldBpm 比例）保护 authored 末端、设 sourceBpm=newBpm、clamp+snap playhead；
  `SaveSystem.LoadFromFile` 对旧 custom audio chart 有 `NormalizeBpmChangedAudioChart`：length*=bpm/sourceBpm、sourceBpm=bpm、EnsureRowBuffer，只改内存缓存不改磁盘。
  加 `HighestAuthoredBeat()` 与 `DevPreviewProbe` 的 metro/sourceBpm/lengthBeats 字段、`DevScrollProbe` 的 bpm/sourceBpm/lengthBeats 字段。
- QA 对当前用户谱只读克隆：
  `bpm auto-audio sync chart=custom-1222-184217 sourceBpm 120 -> 202 length 313.5 -> 527.5 (natural speed song; no metronome fallback)`
  → `scrollProbe previewStart ... metro=False bpm=202 sourceBpm=202 lengthBeats=527.5`；截图信息从 `93.1秒` 变 `156.7秒`，预览状态显示「（原曲）」；
  `bpmPlus1` → `bpm=203 sourceBpm=203 lengthBeats=530.5`；lineY一直682。
  磁盘上用户的 chart 文件 lastWrite 18:50:18 未变（测试没保存）；新版本加载时在内存修正，下次保存才落盘。
  `player_v15_selftest.log`: SelfTest PASS79/79. Build errors0 warnings4 119.2MB.
  Screens `Screenshots/unity_v15_bpm_audio/scroll_00_initial.png` (156.7秒), `scroll_preview_start.png` (原曲).

### 8.21 反馈追加 16：跳板腾空时长可自定义（v16）

- Models: PadData.airBeats (0=inherit), ChartData.PadAirBeats(p) returns custom if >0.01 else clamp(jumpAirBeats,.01,64); IsAirBeat uses PadAirBeats.
- RunnerGame: removed `_jumpAir` global field & usage; BuildAutoRoute land waypoint center+PadAirBeats(p); ValidateAutoRoute jumpEnd=center+PadAirBeats(p); trigger now `StartJump(center,pv.data)` and `_jumpEndBeat=centerBeat+Chart.PadAirBeats(pad)`.
- Editor: ToolLabels[4] "▲ 跳板\n自定腾空". Right panel InfoBox (16,298,368,82) switches to PadAirRoot (24,302,352,74) only when tool4 selected: title + hint, minus "−" (Btn PadAirMinus), `_padAirText` value, plus "＋" (Btn PadAirPlus), 0.5 step, clamp 0.5..12.
  AdjustPadAir: selected pad -> PushUndo, set airBeats, ensure landing tile at row+airRows, invalidate autoRoute, AfterChartEdited recalculates note heights, status; no selection -> edits chart.jumpAirBeats, ensure landing tile for pads airBeats<=.01 only.
  EditorClick tool4 left: TrySelectPadAt existing pad (cyan border via selection, badge) instead of removing; otherwise ApplyToolAt places new PadData airBeats=0 and selects it. Right-click/eraser RemovePadAt clears selection. SelectTool other tool clears selection. RefreshPadAirUI updates text "选中/默认 X.X 拍"; called from RefreshEverything, AfterChartEdited, SelectTool, RemovePadAt.
  Badge "▲ X.X拍". ToolInfoTitle/Desc hidden when tool4.`
- QA: new --padairshots shows lumen-leap-high clone; logs: initial default2.0 pad0=2 pad1=2; tool4; selected0=True 39.0/lane7/air2.0 ui选中2.0; +→2.5; +→3.0 (pad1 2.0); selected1 60.0/lane6/air2.0 pad0=3.0; tool0 cleared default2.0; tool4 + -> default2.5, pad0 remains3.0 pad1 becomes2.5, ui默认2.5. 5 screenshots before cleanup; 3 kept.
- Selftest new 4 checks (total PASS 83/83): no override→default2; override3 → IsAirBeat window 3; default4 applies fallback; tutorial auto-route land waypoint uses pad override3. Build errors0 warnings4 size119.2MB.

### 8.22 反馈追加 17：七项编辑器/教程/视角修订（v17）

- ① ChartEditor fields `_previewSpeed`, `_previewSpeedText`, `_previewMetroBeatAnchor/_previewMetroTimeAnchor`; left bottom重建「试听参数」：SpeedMinus/SpeedValue/SpeedPlus/SpeedReset, step .05, clamp .1..1.2, pref ll_editor_preview_speed (default1, QA restores1). StartPreview pitch=speed；song beat=(audio.time-offset)/spb; metro beat=anchor+(now-t)*speed/spb; live speed change adjusts anchor. QA initial1.00→after2 minus0.90; preview audioTime .243→1.184 across ~1s, beat .49→2.50, metro=False.
- ② ToolDescs shortened to 1–2 lines; tool icon desc font17→16/desc17→16; removed long overflow; screenshot v17_01. New slide IMGUI fields widened to88 with 2-row layout (v17_04 readable 4,8,3.25,4.75).
- ③ ChartData.musicOffsetMs default0 clamp±2000; ChartEditor OffsetMinus/Plus±.5, OffsetInput onEndEdit accepts decimal, rounds to .5ms; sign positive=music later. Preview and RunnerGame use offset: RunnerGame `_musicOffsetSec`, StartMusicNow seek startSec+offset with negative-lead `_runTime=-seek`, AdvanceClock t=music.time-offset-startSec. ChartPackage automatically includes field. QA off12.5 proof audioTime.243 vs beat.49*spb=.230+.0125=.242.
- ④ RunnerGame.UpdateNotesVisuals: for revealBeat>0 `show = revealed && (state==0||state==2)`; before reactivated state1 notes. QA tutorial start69 autoplay: beat70.18 total21 waiting20 hit1 hitStillVisible0 missed0.
- ⑤ RunnerGame camera: removed _runMul from `_camPos/_camLook` initial and UpdateCamera (tz _z-8.7, lz _z+8, countdown _z-8.25/+15.45), fov base57 without `_speed` term (only air/combo/finish/fall). UpdateCamera sets camPos.z=tz, camLook.z=lz directly (no Lerp lag). `AvatarBackViewOffset=.55` added in RefreshPlayerTransform playerRoot z = _z+.55. QA runMul1/2: both fov57.000, cam ratio, avatarTop.3664 bottom.1733 height.1930 width.1271 centerX.5000 exactly.
- ⑥ SlideData model (row,fromLane,toLane,startBeat,endBeat), ChartData.slides/slides EnsureDefaults/SlideAt. Editor right-click adds ClearSlideAt (sets fx S removes config) in EditorClick right & eraser; TrySelectSlideAt selects/adopts legacy; ApplyToolAt tool11 creates SlideData default to adjacent; info box becomes `_slideRoot` with SlideFromInput/SlideToInput/SlideStartInput/SlideEndInput (2-row layout width88) callbacks OnSlide*Edited (fromLane moves fx X & ensure tile); RefreshSlideUI in RefreshPadAirUI, RefreshToolInfo toggles slideRoot. RunnerGame.UpdateTiles uses slide config to animate x over _beat (skip legacy trigger; BuildWorld only legacy adds fx event); UpdateTiles(0) after BuildWorld. QA slideEdited 8/from4/to8/start3.25/end4.75, deleted right-click slides0 X0. Limitation: collision mask unchanged (existing slide already was visual terrain anim).
- ⑦ StartTestPlay noteCount=notes+holds>0. Hold edits: fields _holdAnchor...; SelectTool clears anchor; EditorClick hold tools -> HandleHoldClick; first sets anchor/highlight border cyan; second same lane row>=anchor creates HoldData beat=BeatOfRow(start), length=(endRow-startRow+1)*rowStep, EnsureTileSolid all covered rows, state status; right-click cancels pending; RemoveHoldsCoveringCell added for right/eraser; tool labels/desc updated; old ApplyToolAt hold branch unreachable. QA hold5.00..8.00/len3/lane5/color0 holds3 via clicks; right mid delete holds2; blank hold-only chart (notes0 holds1) StartTestPlay -> State Playing runner True holds1 waiting1 metroFalse; screenshot shows long red ribbon. Limit: vertical same lane only.
- QA hooks: ChartEditor DevClickCellForQA, DevSlideProbe, DevHoldProbe, DevStartHoldOnlyTestForQA, extended DevPreviewProbe speed/off/audioTime; RunnerGame DevCameraProbe, DevNoteStateProbe; GameApp helpers DevClickButton/DevSetInput; --v17shots; PlayerPrefs preview speed set1 start/end so user registry restored. Logs `player_v17_qa.log`, `player_v17_selftest.log` (83/83). Build errors0 warnings4 size119.2MB.

### 8.23 反馈追加 18：导入曲绘裁剪成 1:1 并铺满曲绘框（v18）

- Root cause: ImportCover copied source bytes unchanged (any aspect ratio); ArtLib.Spr custom path used full texture rect; SongSelect coverImg preserveAspect=true留白，截图里出现大量原图缩略图/白边。
- ArtLib.Spr custom file branch: side=min(w,h), rect=((w-side)/2,(h-side)/2,side,side) -> square Sprite (legacy non-square files display cropped without reimport). Add `ArtLib.WriteSquareCover(src,dest,outSize=512)`: LoadImage -> center side -> bilinear resample 512² RGBA32 -> EncodeToPNG -> File.WriteAllBytes; add `ArtLib.Forget(name)` to evict sprite cache when overwriting.
- ChartEditor.ImportCover: validate png/jpg; dest = CustomAssetDir/<safe id>_cover.png; WriteSquareCover(src,dest,512); ArtLib.Forget(dest); ArtLib.Spr(dest); status says center-cropped 1:1 size.
- QA new flag --coverqa=<dir> logs: legacy jacket currently C:/.../custom-1222-184217_cover.png texture=680x633 spriteRect=633x633; WriteSquareCover ok=True bytes=520547 texture=512x512 spriteRect=512x512. Screenshot `unity_v18_cover/coverqa_01_songselect_legacy_cropped.png` shows cover fills gold frame and thumbnail square. Selftest83/83 build errors0 warnings4.

### 8.24 反馈追加 19：制谱器预览时段 + 选曲界面循环与淡入淡出（v19）

- GameModels: ChartData previewStartBeat=0, previewEndBeat=0; NormalizePreviewRange() clamps start to [0,length-step], end to (start,length], invalid→length; EnsureDefaults calls it. ChangeBpm calls it after possible length scaling; ImportSongRoutine若原预览覆盖整曲(oldLength)随导入新歌长度延长，否则保用户自定义范围。
- ChartEditor: fields _previewStartInput/_previewEndInput in left bottom replacing KeyCheat line: "预览段 [start] – [end] 拍 [全曲]". RefreshPreviewSettingsUI fills chart values. OnPreviewStartBeatEdited / OnPreviewEndBeatEdited parse invariant decimal, round 2, reject invalid, normalize, dirty, status shows beat+audio seconds incl offset. ResetPreviewRange sets0..length. DevPreviewProbe now includes range=.
- AudioManager: fields _previewSegmentLoop,_previewRangeStart/End, constants fadeIn .45s fadeOut .65s; ApplyPreviewEnvelope volume=music*.52 * min(fadeInRamp,fadeOutRamp) with ramp min(const,30%segment). Update manual loop: if !playing→time=start Play; if t>=end-.002 or t<start-.05 → Stop;time=start;Play (bug fix: setting time while playing MP3 didn't seek → stopped first). PlayPreview computes seconds from beats+musicOffset, clamps, sets loop=false,time=start,volume=0,Play,ApplyEnvelope. StopPreview segmentLoop=false. Added DevPreviewProbe.
- QA --rangeqa=<dir>: chart20..24 → editor after Inputs21.5..26, invalidInput & invalidEndLeStart rejected same range; audio t0 time9.439 vol.062, t1 10.015 vol.437, t2 10.868 vol.296, t3 9.546 vol.166 (looped), t4 9.908 vol.437. range9.375..11.250 clip song_normal bpm128. screenshots unity_v19_range 2 kept; selftest83/83; build errors0.

### 8.25 反馈追加 20：曲绘金框圈住图片（v20）

- 原因：ui_outline 9-slice 的可见描边位于 sprite rect 内侧（边框像素4..10/72），v18 将图片铺满整380 rect 后金线压在图像边缘内，四边露图。
- Fix: UiKit.AddOuterOutline(rt,color,pad=9) calls AddOutline then enlarges its rect offsets by -pad/+pad. Replace in GameUi all four jacket/cover outlines: loading cover (357,pad9), list thumb (534,pad7), SelectedJacket (573,pad9), ResultCover (1199,pad9).
- QA: rebuilt, --coverqa on isolated copy, screenshot unity_v20_coverframe/coverqa_01_songselect_legacy_cropped.png. Pixel scan: image 756..1061 x 136..440; gold frame 753..1064 x 133..443 → outside image by ~2-3px each side, full wrap. selftest83/83.

### 8.26 反馈追加 21：制谱器左侧/右侧文字溢出、删滚动按钮与缩放说明、放大上限（v21）

- ChartEditor.UpdatePositionInfo: removed "当前位置" prefix and extra double spaces, font 19→16 at creation, still center in 280 width. QA at preview beat53.96: screenshot line "第53.5拍·行107·试听中" fully inside left panel.
- RefreshSlideUI no-selection title shortened from "⇄ 平移砖 · 点格子放置或选中" to "⇄ 平移砖 · 未选中"; SlideHint moved x224 w114 (was258 w94) so right-aligned "右键清除" ends at338 inside root352. Crop verified fully visible.
- BuildLeftBar: deleted ScrollUp/ScrollDown Btn lines; deleted ZoomInfo label; compacted: ToStart/End y412, zoom buttons y460, sep520, SecListen534, prev/next566, preview616, PositionInfo672, sep708, SecPreviewCfg717, speed745, offset label778/buttons800, preview range844, KeyCheat892. _zoomInfo=null.
- RowHeights={48,54,62,72,88,104}; default zoom index2 row62 unchanged. QA 3x ZoomIn → zoom=5 rowH=104 visibleRows=8, extra click stays5. Screenshots kept 3 in unity_v21_layout; selftest83/83 build errors0.

### 8.28 反馈追加 22：主菜单开场曲/底部曲绘/去玩法说明/选曲页直接编辑（v22）

- Menu theme: new Assets/Resources/Audio/menu_lumen_overture.wav (32s 120bpm D major, 5.4MB, generated Tools/generate_menu_theme.py; seam diff .0089 vs median adjacent .017; RMS .230 peak .860). AudioManager: `_menuTheme` source loop=true volume music*.52; PlayMenuTheme/StopMenuTheme/DevMenuProbe; Update stops when state outside Menu and not menu-return overlay; PlayPreview stops theme; ApplySettings updates volume. GameApp EnterMenu StopPreview+PlayMenuTheme (no longer plays selected chart preview on main menu); SelectChart in Menu preserves theme; OpenChartLibrary/EnterEditor/StartGame explicitly StopMenuTheme.
- MainMenu: removed HowToButton; SettingsButton x84 y-574 w520 h64; selected chart card now CardJacket 126x126 at x434,y22 with ArtLib.Spr & AddOuterOutline(6), title width380/bestfit, subtitle380, artist230.
- Song select: EditSelected label "编辑该谱面" font25, calls new EditSelectedChartFromSongSelect (clone selected, EnterEditor then flag true); EnterEditor resets flag false; BackToMenu captures EditorOpenedFromSongSelect; DestroyEditorAndEnterMenu routes ReturnToSongSelect if true else EnterMenu; ChartEditor only calls OpenChartLibrary if not backToSongSelect.
- QA v22shots log: menu theme playing time1.195→3.221 looptrue length32 previewfalse howtoFalse cardJacketTrue; songselect editLabel编辑该谱面 menufalse previewtrue; afterEdit ChartEditor fromSelectTrue; afterBack SongSelect sameIdTrue previewtrue; themeRestart playing true; settingsOverlay returnMenu playing true then settingsClosed still playing. Selftest83/83 errors0 warnings4. 5 screenshots in unity_v22_menu_edit.

### 8.29 反馈更正 23：主菜单左下歌曲卡片整块不保留（v23）

- v22 误解“底下的曲子不显示”为缺曲绘；v23 更正为删除整张 SelectedChartCard。GameUi.ShowMainMenu 从“// Selected chart card (clickable)”到 UiButtonFx 一整块移除（含 NowLabel/CardTitle/CardSub/DiffPill/Artist/CardJacket/Best*/NoBest*/Button）。
- V22ShotsRoutine log now adds songCard; QA player_v23_qa.log: howto=False cardJacket=False songCard=False; BGM still playing/time1.216 loopTrue previewFalse; afterEdit ChartEditor fromSelectTrue; afterBack SongSelect sameIdTrue previewTrue; themeRestart playingTrue. Screenshots unity_v23_no_card 5 (first main menu shows no bottom card). selftest83/83 errors0.

### 8.30 反馈追加 24：主菜单左侧按键整体下移居中（v24）

- GameUi.ShowMainMenu only y anchored positions changed: Play -390→-560, Tutorial/Lab -492→-662, Settings -574→-744, Quit -652→-822 (shift +170). Button widths/styles and all v22/v23 features unchanged. Screenshot unity_v24_menu_centered/v22_01... shows button group centered in left region below title; QA player_v24_qa.log still songCard=False howto=False BGM playing, afterBack SongSelect etc. selftest83/83 errors0.

### 8.31 反馈追加 25：主菜单按钮与标题对齐 + 去掉标题底块（v25）

- Tools/generate_art.py: remove dark rounded plaque drawing in make_logo_and_icon; regenerate logo.png only (icon unchanged). New logo has transparent-free area with glow/text/blades but no dark rounded rectangle.
- GameUi ShowMainMenu: BuildTag x194; Play x194 y560 w428; Tutorial x194 y662 w206; Lab x416 y662 w206; Settings x194 y744 w428; Quit x194 y822 w428. Wordmark glyph bbox original301..1178 /1480 scaled to720 => display194..622; buttons now same left/right extents. v24 y positions unchanged. QA v25 log menu BGM still playing, no card/HowTo; selftest83/83 errors0. Screenshot unity_v25_menu_align.

### 8.32 反馈追加 26：预览时段改用音频秒数（v26）

- GameModels: add previewStartSec/previewEndSec (seconds, left-closed right-open); legacy previewStartBeat/EndBeat kept for migration only. NormalizePreviewRange now: if no valid seconds, converts legacy beats*60/bpm once, else full [0,PreviewDurationSec]; clamps to duration. PreviewDurationSec=lengthBeats*60/bpm.
- ChartEditor: unit/label seconds, inputs 74px font13 formatting0.00; OnPreviewStartSecEdited / OnPreviewEndSecEdited validate & round2; reset full=0..PreviewDurationSec; status shows seconds and notes not affected by BPM/music offset. ImportSong/ChangeBpm detect "was full" by seconds and extend end only when full; a custom seconds range remains absolute. AudioManager.PlayPreview uses previewStartSec/EndSec directly (no spb, no musicOffset).
- QA player_v26_rangeqa.log: chart 9..11 duration63.750; legacy 20..24 beats @128 =>9.375..11.250; editor input9.25/12.5 => previewSec9.25..12.50; invalid abc/4/999 restored; audio with musicOffset10 still range9.000..11.000; volume/time t0 9.085 .083, t1 9.640 .437, t2 10.515 .353, t3 9.085 .083 (loop), t4 9.427 .414. screenshots unity_v26_preview_seconds; selftest83/83 errors0.

### 8.33 反馈追加 27：左下位置显示改为整数拍 + 时间（v27）

- ChartEditor.UpdatePositionInfo: removed row and 试听中; beatInt=floor(row*step+.5), audioSec=max(0,playheadBeat*SecondsPerBeat+musicOffsetMs*.001), centis=round(audioSec*100), text="第 "+beatInt+" 拍 · "+mm:ss.ff. DevPreviewProbe includes pos. QA RangeQARoutine jumps to row49 (beat24.5) and logs pos="第 25 拍 · 00:11.48"; after preview advance beat25.50 logs pos="第 26 拍 · 00:11.95"; audio envelope unchanged. Screenshot unity_v27_beat_time/rangeqa_03_editor_beat_time.png; selftest83/83 errors0.

### 8.34 反馈追加 28：删左扩右扩/统计框 + 制谱器纵向可点击进度条（v28）

- Removed top `ExtendLeft`/`ExtendRight` buttons and field refs; removed StatsBox frame/Stats text; kept ImportAudioButton x26 y250 w134 and ImportCoverButton x162 y250 w132 direct on LeftPanel; compacted following sections up52 (see README).
- GridWidth 1094→1070; new ProgressRail x1086 y56 w20 h868 with bottom-up Fill + gold Knob; UpdatePositionInfo calls UpdateProgressVisual; EditorProgressInput handles pointer down/drag → AcceptProgressPointer uses RectTransformUtility → normalized y (bottom0 top last beat) → round to rowStep → JumpToBeat.
- QA log: layoutRemoved ExtendLeft/Right/StatsBox/Stats all True, imports true; progressClick25 → beat34.00, pos第34拍 00:15.94; progressClick80 → beat108.50, pos第109拍 00:50.86. Screenshots unity_v28_progress incl progressbar_25/80; selftest83/83 errors0 warnings4.

### 8.35 反馈追加 29：鼠标拖动框选砖格 + 批量清除（v29）

- EditorGridInput implements IBeginDrag/IDrag/IEndDrag; controller fields _selectionRect/_hasCellSelection/_dragSelecting/start+minmax row/lane/_suppressGridClickFrame. Overlay gold translucent rounded rect under hover/playhead, updated in RedrawGrid and on drag; selection cleared on LoadChart/Undo/StartPreview/Esc.
- EditorClick guards `_dragSelecting || Time.frameCount==_suppressGridClickFrame`; left click clears selection before normal single-cell action; right-click inside selection calls DeleteSelectedCells (new: one PushUndo loops selected cells calling RemoveNotesInCell/RemovePadAt/ClearSlideAt/RemoveHoldsCoveringCell → AfterChartEdited; no changes→PopUndoIfUnchanged). Delete/Backspace also calls it. Esc clears selection instead of back-to-menu when selection exists. Status announces R×C count/range and actions.
- QA v29: selectionBefore has=False notes56; DevDragSelectForQA(100,3→106,5, simulateReleaseClick) => dragSelect=True has=True rows100..106 lanes4..6 count21 rect344.7,-60 268.7x724 notes56; simulated both click orderings suppressed. Real EditorClick(103,4,Right) → afterDelete has=False notes55 undo1. Screenshot rangeqa_08_drag_selection.png shows gold rectangle around 21 cells. selftest83/83 errors0 warnings4.

### 8.36 反馈追加 30：选区可批量应用任意笔刷（v30）

- EditorClick: if selection exists & left click inside → ApplyToolToSelection; outside→ClearCellSelection+normal single edit. Right-click unchanged (inside→DeleteSelectedCells).
- ApplyToolAt adds `_batchApplyingTool` skip per-cell PushUndo/After; ApplyToolToSelection does one PushUndo, pre-clears conflicting pads/tool11 slides/holds in selected cells, loops ApplyToolAt, then one AfterChartEdited. Eraser uses DeleteSelectedCells. Selection now persists after batch delete/apply (v29 cleared) so brushes can chain; status tells user. Tool5 now always SetFx S & ClearSlideAt; tool6 also ClearSlideAt.
- QA v30: after v29 delete notes56→55 undo1 selection stays; Tool0 select5x2=10 & left-click inside → notes55→65 undo2 hasTrue count10; Tool6 select3x2=6 & click → region present10→0 gap0→6 notes65→59 undo3 hasTrue; Tool5 same selection → present0→6 gap6→0 undo4 hasTrue. Screenshots unity_v30_batchapply 10/11/12; selftest83/83 errors0 warnings4.

### 8.37 反馈追加 31：主菜单按键放大+保持标题中线/消除悬停错位（v31）

- GameUi ShowMainMenu widths 520 for Play/Settings/Quit (x148..668, center408), Tutorial/Lab 252 each x148/416 gap16; heights96/76/76/72/62; font35/29/29/28/24. y positions unchanged560/662/744/822; bottom now884 giving balanced top/bottom whitespace. UiButtonFx.hoverScale new bool; set false on all five buttons so hover only brightens, not scales.
- QA player_v31_qa.log: v31 mainButton lines: Play/Settings/Quit size520x96/72/62 centerX326.4 (design408 at0.8 scale), Tutorial/Lab252x76 centers219.2/433.6 pair center326.4, all hoverScale=False. Screenshot unity_v31_menu_large. selftest83/83 errors0warnings4.

### 8.38 反馈追加 32：判定弹字只保留主词（v32）

- HudUi: remove `_judgePoints` creation/field and sub argument from ApplyJudgementWord(text,color,size). ShowJudgement all cases pass only word; ShowHold also word only. Word anchored y20→0 to center single line. Judgement counters bottom-right remain.
- QA new --judgeqa: after StartGame test chart, show Miss then Perfect/Great/Good/Bad/Hold; log all: word correct, subLabel=False, wordY=0.0 colors same. Screenshot unity_v32_judge/v32_01_miss_word_only.png shows MISS alone centered (no 连击中断 line). selftest83/83 errors0warnings4.

### 8.39 反馈追加 33：DeepFish3D 3D 主角替换（v33）

- Source: Tianhang-Cheng/DeepFish3D @5dd8e5e; CC0 model/textures + base clips idle/wave/nod/jump/spin/tilt only. Tools/prune_deepfish_glb.py removes non-CC0 victory/newOutfit/heroes/summon and their orphaned accessors/views; output Assets/StreamingAssets/DeepFish3D/dafeiyu_cc0.glb 16,976,104 bytes. 9 extracted CC0 textures in Assets/Resources/DeepFish3D. Docs/DeepFish3D_NOTICE.md.
- Package com.unity.cloud.gltfast 6.6.0 + com.unity.modules.animation. DeepFish3DModel loads via GltfImport.LoadGltfBinary asynchronously; glTFast built-in materials were null/magenta in player (shader stripped) so remap to self-written LumenLeap/DeepFishAvatar unlit shader + extracted textures; mats=13 at QA. PlayerAvatar hides old sprite once Ready; fallback remains. FrontShowcase yaw180; bounds calibrated front 1.86x2.47x1.58/back1.95x2.60x1.65 matching old alpha bbox. Sync idle/jump/tilt, respects AnimSpeed freeze. No upstream run clip: Run=idle+bob/sway (documented limitation). Blades/slash/trails unchanged.
- QA player_v33_deepfishqa.log: deepfishqa complete state=Playing runner=True, both menu and gameplay models ready. Screenshots unity_v33_deepfishqa (01 menu /04 gameplay hold /05 run); unity_v33_menuqa v22 roundtrip; selftest83/83; build errors0 warnings5 size153.5MB.

### 8.40 反馈追加 34：制谱器双模式、地砖动效与任意等分音符（v34）

- ChartEditorController: mode tabs SetEditMode(Tiles/Notes) with reflow tool grid; tile mode tools {5地砖,6虚空,4跳板}, note mode {0,1,2,3,9,10}; note grid/columns/tiles remain visible. Tool5 on existing tile calls TrySelectTileForFx → creates default TileEffectData and opens TileFxPanel; kinds move/flyup/fall/flyin; numeric fields + toggles loop/easing/direction/posture; lower right panel content hidden while fx panel active; ClearSelectedTileFx restores plain tile.
- GameModels: TileEffectData (row,lane,kind,startBeat,endBeat,start/end XYZ offsets,speed,direction,posture,loop,easing); ChartData.tileEffects and TileEffectAt. RunnerViews.TileView.fx; RunnerGame.ApplyCustomTileFx evaluated in UpdateTiles per beat. Move ping-pong/once with 4 easing curves; flyup/fall speed*direction + optional flip; flyin hidden before start, starts at offset, speed-or-eased path toward base, posture flip; far-out tiles hidden. Collision still original HasTile (visual only).
- Note subdivisions: NoteDivisions per two beats N=4..48 default16; NoteStep=2/N; rows auto-zoom 88 (16) /104 (24); subgrid lines; hover snapped to slot; NoteBeatAtLocal snap; ApplyToolAt exactBeat; RemoveNotesAtBeat; HandleHoldClick uses precise beat and slot length; drag select disabled when N>4. QA log: initial zoom4 rowH88 noteDiv16 notes56, after 3 sub-clicks notes60 smallestNoteGap0.125; set24 zoom5 rowH104 step0.08333 notes62 smallestNoteGap0.08333.
- Runtime probes from v34qa: flyin hidden at beat.956, visible pos0,4.92,19.74 at1.957, 0,3.68,16.02 at3.004; move base z4.98 pos5.36 at1.957 pos8.74 at3.004; active true. Editor screenshots v34_01..12; selftest83/83; v22 QA passes; build errors0 warnings4 size153.5MB.

### 8.41 反馈追加 35：3D 光剑跟手骨握持 + HOLD 不弹 HOLD（v35）

- DeepFish3DModel caches HandLeft=hand_l/HandRight=hand_r after instantiate. PlayerAvatar.LateUpdate (after legacy Animation evaluates) places BladeBlue/BladeRed bottom pivot at matching hand bone world position, converted via root.InverseTransformPoint. FrontShowcase swaps targets (blue→hand_r/red→hand_l) so screen-left blue/right red stays as before; gameplay uses blue→hand_l/red→hand_r.
- Depth fix: glTF model writes depth, so rays to hand bone are moved 1.45 world toward camera (same screen point) and blade localScale *= (dist-1.45)/dist; draws fully in front (not hidden by hair/dress). SlashArc sprites pushed front similarly; trail/glow inherit blade depth. QA log shows handAttach with correct bones both modes; swing screenshots show blue slash visible.
- HudUi.ShowHold now calls ClearJudgement (judgeT=9, alpha=0) instead of ApplyJudgementWord("HOLD"); tail judgement still shown. DevJudgementProbe includes visible; judgeQA hold row: word=BAD visible=False; prior misses/perfect etc visible=True. selftest83/83, errors0 warnings4, v35 deepfishqa/swings logs and screenshots.

### 8.42 反馈追加 36：3D 光剑本体、挥砍动画、专属奔跑动画、封面/谱面视图分离（v36）

- New Sword3D.cs + Resources/Shaders/Blade3D.shader: procedural tapered diamond prism mesh (6 rings, 4-sided section), emissive faceted Blade3D shader, additive halo mesh, cubes for grip/pommel/guard/emitter, TrailRenderer at tip. PlayerAvatar drives both 3D swords from hand_l/hand_r each LateUpdate; no 2D blade sprites in gameplay. Foreground along camera ray from hand 1.45 world with scale compensation; 3D thickness/rotation preserved.
- Slash: AttackDuration0.23→0.30 (visual only; judge windows untouched). absolute in-plane rest angle with sway → windup(rest±35°) → diagonal sweep to ∓66° with pitch 22°*drive → overshoot/recovery; glow boost, slight scale, TrailRenderer 0.27s wide0.50..0.80 emitting u.12..0.80. Old SlashArc sprites skipped/disabled in gameplay.
- Run: DeepFish3DModel.ApplyProceduralPose after Animation? Actually called from PlayerAvatar.LateUpdate after Animation eval. Thigh ±35° sine around transform.right, knee 8+56*max(0,+/-s), foot -0.42*(thigh+knee), arms counter ±34°, spine 7°, RunPhaseSpeed12.5 synced with PlayerAvatar bob. Restores thighs/legs from stored rest locals on leaving Run; idle clip not animate legs so restore essential. QA pose logs show alternating thighL/R and foot z offsets.
- Loading/skin split: GameApp.Start calls Prewarm shared GltfImport once; DeepFish3DModel instances reuse it (await InstantiateMainSceneAsync; sync .Result deadlocked and was removed). PlayerAvatar Awake creates model; Start skips when owner.FrontShowcase (cover 2D); gameplay Update sets body.enabled=false and hides legacy 2D blade/arcs from first frame. QA firstFrame body2D=False modelReady=False sword=False → firstRun .12s body2D=False modelReady=True sword=True. Menu screenshot still old 2D.
- QA logs player_v36_deepfishqa.log/swings.log; screenshots unity_v36_3d/unity_v36_swings/unity_v36_v22 incl sheets; selftest83/83 errors0 warnings4 size153.5MB.

### 8.43 反馈追加 37：3D 光剑不再穿透/等宽/看得见手；HOLD 持续碎裂（v37）

- Removed camera-ray push from PlayerAvatar.UpdateSword3D (v36 moved sword 1.45 world toward camera + scale compensation, which pierced hair/body). Now blade root = actual hand_l/hand_r world point via root.InverseTransformPoint; no depth hack. To expose hands in rear view, ApplyProceduralPose now abducts arms around transform.forward: left -55°, right +55° while running (in addition to prior X swing ±34, thigh/knee/foot/spine). Manual adaptive sign experiment caused asymmetric visibility and was reverted to fixed signs.
- Sword3D.BuildBladeMesh constant-width silhouette: ys .14,.28,.82,1.55,2.08,2.25; ws .075,.125,.125,.125,.125,.018; ds .05,.075,.075,.075,.075,.01. Only emitter shoulder/tip taper. Slash angle: outward/ downward on own side: rest±32 → wind±70 → target±128, pitch22*drive and trail unchanged; old inward path crossed behind hair. QA swings: blue rot61.5→105.2→131.4 trail true at mid frames.
- HOLD continuous shatter: StartHold spawns one Shatter (9 shards); maintenance tick every .19s now calls _fx.SpawnShatter(HoldShatterPos(hv)) at clamped current beat on ribbon; same FxManager.SpawnShatter as tap. New v37qa: holdStart at beat1.001 shards9; ticks .11s apart: 9,18,17,21,23,18,22; holdDone beat3.004 shards29, holding true throughout. FxManager.ActiveShardCount added for QA. Screenshots unity_v37_hold.
- QA: player_v37_deepfishqa/swings/holdqa logs; screenshots unity_v37_3d/unity_v37_swings/unity_v37_hold; selftest83/83 errors0 warnings4 size153.5MB. 2D cover/3D gameplay split still holds.

### 8.44 v38：结算状态与评级解耦、导入事务化与安全加固

- 结算新增 `Complete`（黄色）/ `Failed`（红色）状态徽章；完整完成永远是 Complete，中途跌落才是 Failed。字母评级只按分数计算，跌落不再强制 F：实窗 QA `player_v38_resultqa.log` 验证 Complete+F（550000）与 Failed+C（720000），颜色日志分别为黄色与红色。`--v38qa` 输出两张 1920×1080 结算截图。
- 歌曲导入先解码同目录私有临时副本，成功后才 `File.Replace` 原子替换，并替换 `AudioManager` 文件缓存；解码/替换失败保留旧歌。自定义谱面 JSON 也使用临时文件原子提交。
- `.llchart` 导入限制 32 条目、277 MB 总解压量、64 KB manifest、4 MB chart JSON、256 MB 音频、16 MB 曲绘，并校验 BPM、拍数、数组数量、文字、轨道、音符、长条、跳板、地砖动效坐标；失败时回收已解出的资源。`player_v38_packagetest.log`：正常自定义/内置往返均通过，非法 BPM 与 33 条目包均被拒绝。
- DeepFish3D 失败任务可重试；移除 GLB 后实跑 `--v37qa`，日志出现 `fell back to the 2D rear-view avatar` 且 `body2D=True modelReady=False`，自动游玩仍能继续。Editor 内容校验增加 GLB、9 张 3D 贴图与两套 3D shader。
- 3D 角色、3D 剑和 2D 备用光刃的运行时材质/动态 Sprite 均在其 `OnDestroy` 中释放；移除机器专属 `csc.rsp`，改由 Unity 包模块引用网络请求/音频模块。
- QA：`player_v38_selftest.log` 89/89；`player_v38_packagetest.log`、`player_v38_resultqa.log`、`player_v38_fallbackqa.log` 通过。

### 8.44 反馈追加 38→39：黄色 Drag-like 触击音符（v39）

- Data: YellowData {beat, x world, height}; ChartData.yellowNotes default empty; SaveSystem.noteCount + ChartPackage.Validate + import summary include it; autosave/undo/clone just work via existing JSON. ChartPackage bounds count and x/height/beat.
- Gameplay: Build adds half-sized gold NoteCube(2)+smaller halo+note_yellow face at any x. UpdateYellowTouchNotes: at beat within +BadWindow, IsAutoplay or abs(playerX - x)<=1.15 registers a PERFECT (same combo/score/shatter gold SFX); otherwise after window registers MISS with fade (same NoteView-style 0.28s shrink). No click path required. _totalNotes includes yellow views. FxManager SpawnShatter extended gold for color2.
- Editor: tool12 "yellow touch"; note-mode tools compact 4 columns (7 visible) to fit. Click snaps horizontal to half-lane centre/seam via YellowXFromLocal; centre x=0, seam x=+1. Toggle off, right-click and eraser clear yellow. RedrawGrid draws half-size note_yellow icons at free X. counts string includes 黄符. DevV39 hooks and --v39qa.
- Charts edited: lumen-leap-low / neon-warmup / overclock-nebula-low each get 10 yellows at alternating centre/seam x=±1 (first at8.5..13.5 /48.5..66 /8.5..13.5); noteCount updated. BuildAutoRoute adds yellow targets to nearest lane.
- QA: player_v39_yellowqa.log centre 10→11 at8.125/x0; seam 11→12 at8.625/x1; toggle12→11; erase11→10; route=True; beat9.102 yellow=10 hit=2 waiting=8 miss0 total68 perfect5; beat14.245 hit10 waiting0 missed0 total68 perfect14 miss0 fallingFalse. deepfishqa pass; selftest89/89; errors0 warnings0 size153.7MB. Screenshots unity_v39 + unity_v39_gameplay.

### 8.45 v40：编辑器效率工具集（多选变换/演出事件/吸附/波形/验证器/批量动效）

- ChartEditorController → partial; new ChartEditorAdvanced.cs + ChartValidator.cs + ChartData.stageEvents/StageEventData. Top bar 高级工具 opens overlay (ToggleAdvancedPanel); Esc closes when open; Ctrl+C/V/M call selection ops. Drag selection now allowed in Notes at any subdivision (entire row×lane rectangle).
- Selection: CaptureSelection copies notes/yellow/hold/pad/slide/tilefx/stage events; Shift/Repeat/Mirror erase+append; repeat 2 with gap4. QA: copy clip5, paste adds note56→57/yellow10→14; mirror unchanged counts; repeat→59/22; shift unchanged. Batch: source tile click 18/5 adds fx1; drag-selection 15 tiles; copy→15, jitter, reverse→8..9.5, clear→0.
- Snap modes: grid=8.625, prev=8.5, free=8.685; triplet=SetNoteDivisions6, quintuplet=10. Preview: A-B loop toggle + A/B at playhead, PlayCurrentBar 4-beat loop; metro volume 10% persisted ll_editor_metro_vol; waveform 340x62 generated from AudioClip.GetData with beat lines/accent peaks. StartPreview starts at A when loop on; Update applies ApplyABLoopIfNeeded.
- Stage events: brightness exposure scales SkyMaterial._Exposure/ambient/fog; background tints aurora/sunset/ice/void; tilecolor tints TileFace/TileCube S via ArtLib.ApplyStageLook; RunnerGame.ApplyStageEvents latest per kind, reset on start/destroy. QA before1.0→brightness1.45→sunset tint(1.35,.76,.62)→tile gold(1.34,1.03,.54). Added events to 3 built-in showcase charts (9/7/9). durationBeats saved/validated but immediate switching only.
- Validator: out-of-range, duplicate same-colour note same cell, HOLD through void row, pad landing void, dense consecutive chords warnings. Valid low=0/0. Injected copy=errors3 warnings1 with row numbers (dup row17, HOLD row3, out-ofrange, chords rows61–63).
- QA logs player_v40_advancedqa.log; screenshots/unity_v40; selftest89/89; build errors0 warnings1 size153.7MB.

### 8.46 v41：曲绘圆角裁切（图片不超出图框）

- Root cause: GameUi used square Image with preserveAspect inside rounded 9-slice AddOuterOutline; outline can't clip square corners.
- Fix: ArtLib.RoundedCover builds cached RGBA32 clipped sprite from source pixels (rounded-rect distance coverage, antialias) and UiKit.AddRoundedCover applies it with preserveAspect. Used on selected 380/r18, list thumb150/r24, loading320/r18, result420/r18. No source texture mutation; cache by sprite instance + radius + display size.
- QA: v22shots pass (v22 menu, editor round-trip); screenshots unity_v41/v22_02_songselect_edit_button.png + crop_selected_jacket/crop_thumb show clean rounded corners inside frames. Build errors0 warnings0 size153.7MB.

### 8.47 v42：分段 BPM / Auto 谱面预览 / v39–v41 复扫修复

- `ChartData.bpmChanges` 与 `SecondsAtBeat / BeatAtSeconds / TempoAtBeat` 构成分段速度图；Runner 主时钟与所有 note/hold/yellow 判定目标时间、自动路线、生成节拍器、编辑器音乐试听/偏移/A-B/波形均使用该图。高级工具 Card 6 可在当前拍设置或删除分段 BPM。
- 编辑器新增 `谱面预览（Auto）`：走 `StartEditorTest(..., autoplay=true)`，HUD/走位/击打全自动，不保存成绩，退出与结算回编辑器。
- 拍号标签按整数拍音符的细分槽中心定位，不再是固定行中线；16/24 等分与默认模式的图标/数字中心对齐。
- 复扫修复：内置 jacket/logo 导入改为 `isReadable=true`，实窗 `builtinRounded=True`；`ArtLib.Forget` 清圆角缓存；黄色音符自动扩轨/补砖、撤销/批量/选区清理接入；高级镜像补轨和支撑、平移全量预检、flyin 倒放转换；验证器 Floor 行号和黄符可达性；波形纹理销毁；末小节 A-B 循环；生成器保留编辑层。
- QA logs: `player_v42_selftest.log` 93/93；`player_v42_qa.log` t0=0/t8=4/t16=6.667，预览第8拍 elapsed≈4.25 时 perfect=1，最终 perfect=2 miss=0，返回 ChartEditor；`player_v42_packagetest.log` 分段BPM往返；`player_v42_v39qa.log` 与 `player_v42_v40qa.log` 正常路径通过。Build errors=0 warnings=0 size153.7MB。

### 8.47 v43：选曲界面精简、难度绑定颜色与结算状态样式

- SongSelect: removed row Counts label (“N个难度·已选/点击选择”）；detail SelBpm now only “BPM · 时长”；removed SelDiffLabel文字和难度名称文字，difficulty value moved to left with accent.
- `GameUi.DifficultyColor(ChartData)`: stable difficulty palette Off #93A6CB, Low #58E6B2, High #FFB454, Max #FF5BAE; unknown/custom difficulties get deterministic fallback. Row outline/stripe, title accents, thumbnail outline, detail outline/cover or other selAccent and difficulty buttons all use it; unselected group accent uses PickChartPreservingDifficulty with selected, so same difficulty gives same color across songs. QA v43 diffColor logs rgb for four builtins.
- Results: OutcomeColor(false)=bright blue (0.30,0.66,1.00), OutcomeColor(true)=Palette.Text white. ResultStatus moved from 1556,40 to 780,40 360x68 font32 (centre top); accent global styling uses new blue/white; subline neutral. Ranking remains score-based. v38qa screens show Complete blue centre and Failed white centre.
- QA: player_v43_selftest.log 94/94; player_v43_songselect.log, player_v43_result.log, player_v43_colors.log; screenshots unity_v43_songselect/result/colors. Build errors0 warnings0 size153.7MB.

### 8.48 v44：High/Max 换色；排序改为下拉 + 方向图标；描述只留曲目数

- DifficultyColor: High now HotPink (1.000,0.357,0.682), Max now amber #FFB454 (1.000,0.706,0.329); Off/Low unchanged. v43qa diffColor log confirm.
- SongSelect: ShowSongSelect clears sort-menu state; header now has SortBy dropdown text + SortDir rich-text arrow button (both ↑↓ visible, active cyan). Removed old SortOrder/SortDiff/SortTitle/SortNow controls. BuildSongSortMenu creates SortMenuRoot: dismiss layer, rounded panel, 3 options (default/difficulty/title) with ✓. SetSongSortMode/ToggleSongSortDir rebuild and close menu. SortDesc arrow active switches.
- Desc label now only "N 首曲目". QA screenshot v44_sort_menu_open shows expanded three options; no layout collision with song list; selftest94/94; build errors0 warnings0 size153.7MB.

### 8.49 v45：排序方向键只显示当前方向的单个箭头

- SongSelect SortDir label changed from dual rich-text ↑↓ to one cyan arrow reflecting current state: asc → "↑", desc → "↓"; click still calls ToggleSongSortDir. SortBy dropdown untouched.
- QA player_v45_sort.log sortTitle desc=False then desc=True; screenshots unity_v45_sort/crop_up.png & crop_down.png; build errors0 warnings0 size153.7MB; selftest94/94.

### 8.50 v46：编辑该谱面的双选提示框 + 创建新难度

- New partial GameUi EditDifficultyDialog.cs: ShowEditChartPrompt with two large buttons EditCurrentDifficultyButton / CreateNewDifficultyButton, Cancel/Esc. AppState remains SongSelect while prompt open; GameApp.Update gates scroll/Enter/Esc so modal cannot leak. GameApp.EditCurrentDifficultyFromSongSelect is old direct edit; EditSelectedChartFromSongSelect now just opens prompt.
- Create form: NewDifficultyName (default suggestion), NewDifficultyValue (default current+1.0), template summary, color preview, BackToEditChoiceButton / ConfirmNewDifficultyButton / inline validation error. GameApp.TryCreateNewDifficultyFromSelected validates length/control chars/value .1–99.9/duplicate name per song group; clones current chart, keeps songId/audio/jacket/BPM etc, assigns unique difficultyKey + new id, sets difficulty/difficultyValue/stars, saves custom JSON, selects it, enters editor with _editorOpenedFromSongSelect=true. Original untouched; old best record stays with old id; new id fresh.
- Layout: song-select difficulty chips and right difficulty buttons now auto-wrap with best-fit text (5+ difficulties no overflow); new custom palette excludes built-in family colours. Prompt hint moved below Cancel; footer/hint overlap fixed.
- QA player_v46_qa.log: prompt open True state SongSelect editor False; form default 新难度/7.5; duplicate High rejected stays SongSelect count13; valid QA 新难度 222333 value9.8 created id lumen-leap-qa-222333, state ChartEditor fromSelect True, count13→14 file exists; original High remains6.5; BackButton returns SongSelect selected new sameNew True; QA removes temp file cleaned True finalCount13. v22shots regression logs editPrompt -> editor -> songselect sameId True. Selftest94/94, build errors0 warnings0 size153.7MB. Screenshots unity_v46 + unity_v46_regression.

### 8.51 v47：难度按钮实心难度色、移除下方提示小字

- SongSelect DiffBtn fill = DifficultyColor (solid, alpha1), selected fill lerped 8% toward white + pale border + bold text; unselected fill full difficulty color with slightly bright border; label text dark navy #09101D. Removed conditional DiffHint label entirely. Wrap layout for 5+ difficulties preserved.
- QA screenshots unity_v47_colors (High selected shows solid steel/green/pink/amber buttons, no caption); build errors0 warnings0 size153.7MB; selftest94/94.

### 8.52 v48：冬装鲸鱼娘皮肤、蓝金冰晶双刃与蓝焰弯月斩击

- 皮肤选择器 `ShowSkinPicker()` 从单卡占位改为两张可点击卡片（`SkinCard0/1`、`SkinEquip0/1`、`fish_portrait` / `fish_winter_portrait`），装备状态写入 `ll_skin`；默认 `whale_default` 或 `whale_winter`。点卡片与按钮均会 `EquipSkin` 并重建选中态。
- 冬装模型：上游 DeepFish3D @5dd8e5e 的 CC0 `src/winter.js` + `assets/winter-parts.js` 的 7 个程序化蒙皮部件由 Node/Three 执行其实际坐标变换、UV、蒙皮权重后，`Tools/add_winter_outfit_glb.py` 追加到 `dafeiyu_cc0.glb`（45 nodes / 20 meshes / 225 accessors）；沿用 skin[0] 原 25 骨顺序。5 张 WebP 贴图转 JPG 资源 `tex_winter_{sweater,skirt,hat,bag,shoes}.jpg`。`DeepFish3DModel.ApplyAvatarMaterials` 增加 7 个材质映射；`SetOutfit` 在 `whale_winter` 时只显示 7 个 Winter 渲染器并隐藏 dress/hat/shoe_l/shoe_r，其它部位保留；PlayerAvatar 在 3D Ready 时每帧同步皮肤。冬季裙的顶点色用于裙摆染色。
- 冬装武器：`Sword3D.Create(..., winterStyle=true)` 的 `BuildWinter` 替换为程序化弯刃冰晶刀身（9 段截面，微弧 + 叶形收尖）、蓝白刃光 + FrostAura 叠加光、金色花形护手/双层蓝宝石/藏蓝缠柄 + 冰纹/金穗、7 个刃侧冰棱；左手浅冰蓝 #61D1FF、右手宝蓝 #4099FF，双持均为冬装 Look，默认皮肤原剑式未改。
- `WinterSlashFx`（新脚本 + `Resources/Shaders/WinterSlash.shader`）：每次 `TriggerHand` 启动对应手的四层弯月 ribbon 网格（外墨条/主月/高光/碎屑），约 0.30s 生命周期里缩放 .96→1.40、左右镜像旋转 −24°→12°、顶点色/Intensity 淡出；ZTest Always + additive 保证在角色前景可见。`Sword3D` 的 Trail 在冬装时为冰蓝→宝蓝渐变、稍宽。排查并修复初版 `Mathf.Pow(sin(pi),.62)` 在 t=1 的 NaN 顶点边界（改为 Max(0,sin)，并限制 ragged 抖动范围）；复测无 invalid mesh 警告。
- QA 最终日志 `Logs/player_v48_winterqa.log`：`skinPickerStart whale_default→ClickedWinter whale_winter(winterEquip=当前使用中 ✓)→ClickedDefault whale_default→winter`；`outfit=whale_winter winterParts=7 navyParts=4`；`winterReady ... modelReady=True winterOutfit=True winterParts=7 swordWinter=True slashFx=True/True`；slashL1..3 active True/False，slashR1..2 active True/True（触发手均 True）；结束后 `skinRestored=whale_default`。截图 `Screenshots/unity_v48_winter/winter_01_skin_picker.png`、`winter_02_gameplay_run.png`、`winter_03..07_*.png`，局部 `crop_winter_run.png`、`crop_winter_slash_b.png`。
- 回归：`--deepfishqa` exit0 默认皮肤 `outfit=whale_default`，DeepFish3D ready load=True inst=True anim=True mats=20 handL/R=True，跑姿/原双剑正常（回归截图在 workspace `_work/deepfish_regression_v48`，不提交）；`SelfTest PASS 94/94`；最终 build **errors=0 warnings=0 size=173.4MB**。未改用户存档/原有谱面；QA 临时皮肤设置已恢复。菜单 2D 封面沿用初始立绘，冬装作用于皮肤卡片与谱面 3D。

### 8.53 v49：冬装皮肤卡片头像溢出修复 / 去标题间隔点

- 用户反馈冬装卡片头像超出圆角框且标题中间的点不要。原因：v48 从 1665×937 三视图中裁 (15,20)-(555,560) 540²，原作该角色可见范围 x17..566、y26..883，右花结到 x566 被 crop 边缘截断，且内容贴满整个正方形，RoundedCover 圆角/描边上显得溢出。
- 修复：改从 (0,0)-(590,590) 590² 重新裁切再 LANCZOS 到 512²；缩放后非黑内容 bbox x15..491、y22..511，左右/顶部均有安全边距，花结、绒球、鲸鱼帽顶喷水完整在内。`Assets/Resources/Art/fish_winter_portrait.png` 已替换。
- `GameUi.ShowSkinPicker`: titles 改为 `初始造型 蓝发鲸鱼娘` / `冬装鲸鱼娘`（无中点）。
- 复测：`Screenshots/unity_v49_winter/winter_01_skin_picker.png` 头像内缩不再碰边，冬装选中态正确；`Logs/player_v49_winterqa.log` ClickedWinter/Default roundtrip、winterParts=7、winterOutfit True、swordWinter True、slash active，无 NaN/Exception；`SelfTest PASS 94/94`；Build errors0 warnings0 size173.4MB。旧皮肤状态在 QA 结束后恢复（当前用户偏好 whale_winter 未改）。

### 8.54 v50：冬装换皮同步主页、前视左右手纠正、冬季双刃一蓝一红且收窄细化

- 用户反馈：换冬装后主页立绘/右下角名字未变；冬装两柄都是蓝；3D 游玩左蓝右红正确但主页 2D 前视红蓝拿反；冬装剑太粗不够细。定位：`PlayerAvatar.FrontShowcase` 固定用 `fish_idle_0/1` 与 `swing_*`，`EquipSkin` 只改 prefs+label 原为静态；2D 正面把 `_bladeL` 放在屏幕左（但正面角色左手在屏幕右）；v48 BuildWinter 调用右手也传冰蓝且半宽 .15。
- **2D 主页冬装**：从 `Tools/Reference/winter_girl_three_views.jpg`（用户图）只取前视 x<590，边界亮度≤20 连通抠黑+纯黑孔透明，再缩为 322×512 贴到 512² 透明画布的 (95,0) → `Assets/Resources/Art/fish_winter_idle_0.png`；bbox (102,12)-(408,486) 与原 `fish_idle_0` 的 (98,12)-(429,486) 同高同轴。`Tools/prepare_winter_menu_sprite.py` 存复现。
- `PlayerAvatar`: `_winterLook` 每帧取 `GameApp.SkinId`，换肤时清 `_lastBodySprite`；`Awake` 按当前皮肤初始化 sprite；FrontShowcase+冬装时用 `fish_winter_idle_0` 并跳过原默认 `swing_blue/red` 2D 帧；`EquipSkin` → `Ui.RefreshHeroSkinLabel()`（GameObject.Find TagText→Text.text）+ `ShowMainMenu` 初值用 `HeroSkinLabel()`。底标签无间隔点：`冬装鲸鱼娘  点击更换皮肤 ▸` / `鲸鱼娘  点击更换皮肤 ▸`。皮肤面板提示也改成会一起切换。
- **正面左右手**：`_bladeL`=角色左=蓝色。背面后视：`x=-0.78` 蓝 / `+0.76` 红（未改）。正面 2D：交换屏幕侧，蓝 `+0.760`、红 `-0.780`（手测 `blue=0.760,-0.820 red=-0.780,-0.820 rotB=334 rotR=24.8`）；正面 rest 改为 `-RestLeft/-RestRight`、挥砍目标为 `-SwingLeft/-SwingRight`、`UpdateSlashArc` 在 FrontShowcase 对旋转取反；`ResetPose` 同。冬装图实测手位 map：蓝 `+0.846,-1.230`，红 `-0.922,-1.230`（与精灵图指尖对齐）。
- **冬装双刃颜色/比例**：`EnsureSwords3D` winter left tint #38ADFF、right tint #FF425C；`Sword3D.BuildWinter` 依据 warm 计算 accent/`_gemMat`/`_halo`/拖尾渐变，右手为红宝石红晕，右手 `WinterSlashFx(warm:true)` 的四层弯月换暖红（`Warm=False/True`）。刀身采样 13 段，最大半宽 .072（旧 .150），最大半厚 .025（旧 .050）；细分：实心凸起 Ridge mesh（同曲线×0.58 宽、×1.30 厚）、叶形 `WinterShardMesh` 边缘 10 枚/刀根 2 枚、GuardWingTip 宝石、EmitterRim 晶条、GuardJewel 双层宝石、握柄 wrap 与 3 对冰菱；拖尾 startWidth .45、time .29，headLight color per tint。
- QA：`Screenshots/unity_v50_winter` v50_01_menu_default / v50_02_menu_winter / crop_default_menu / crop_winter_menu / winter_02_gameplay_run / crop_winter_gameplay_idle / winter_03..07 + crop_winter_slash_blue/red；`Logs/player_v50_winterqa.log` 上述字串，modelReady True、winterOutfit True、winterParts7、swordWinterTrue、slashFxTrue/True、左蓝斩及右红斩 active；无异常。build errors0 warnings0 size174.4MB；`player_v50_selftest.log` PASS94/94。默认皮肤临时切回后 `--deepfishqa` exit0（`outfit=whale_default`、模型/跑姿正常），立即恢复用户选择 `whale_winter`（注册表已核验 restored=whale_winter）。

### 8.55 v51：主界面冬装武器随皮肤更换；皮肤卡片肖像真正内缩、说明回两行

- 用户反馈 v50 切冬装后「主界面武器没跟着换，贴图还是超出方框了」。查：v50 `PlayerAvatar.FrontShowcase` 冬装时只在 `ApplyMenuBladeSprites` 尚无实现，`_bladeL/_bladeR` 始终用 `MakeBlade("blade_blue","blade_red")` 旧光剑纹理。v49 头像内容留边仍越框：截图像素量到橙框可见 x848..1103（宽256）但暗底矩形 x844..1107（宽264）；`AddOutline` 九宫格描边在 rect 内缩约4屏幕像素，而 330×330 Image rect 铺满原 rect，黑底从描边外露出。v50 的加长冬装 desc 在 18px/448 宽排成3行并压到按钮（截图 winter_01_skin_picker 可见）。
- **2D冬装武器**：新增 `Tools/generate_winter_menu_blades.py` → `Assets/Resources/Art/winter_blade_blue.png` / `winter_blade_red.png`（128×640 RGBA，4×超采样：渐变冰晶刀身、明亮晶脊/边、13片叶形冰焰、金花护手+双翼宝石+中央双层宝石、藏蓝缠柄+3金环+3彩菱、金帽、同色流苏；蓝/红各自调色板）。冬装 Sprite 用完整640高纹理，pivotY=50/640（手点 top y590），比旧保留569.6高的lightspur blade同长比例；glow 材质 mainTexture、glow sprite、blade sprite 一并随皮切换；轨迹尖 tip 位置 5.68（冬装）/5.72（默认）。
- `PlayerAvatar`: fields `_winterBladeSpriteL/R`，Awake 及每帧 `_winterLook` 变化时调用 `ApplyMenuBladeSprites`；winter→`winter_blade_blue/red`，default→原 `_bladeSpriteL/R` 与 `blade_blue/red` 纹理；OnDestroy 释放新 Sprite。`DevV50ShowcaseProbe` 加 `blueArt/redArt` 名称。
- **肖像内缩**：`GameUi.ShowSkinPicker` 将原 portrait 拆为 frame 330×330 at (85,14) + child `SkinPortrait` at(12,12) 306×306 `AddRoundedCover(...,16f)`，outline 仍画在 frame 上（后添加，位于子肖像之后）。新截图暗底bbox x854..1097,y259..503，橙框外沿 x848..1103；四周已留可见边距，且说明改回两行 `毛绒鲸鱼帽、浅蓝围巾与奶白冬装外套。/一蓝一红冰晶双刃，挥砍带同色弯月斩击。`，按钮不重叠。
- QA `Logs/player_v51_winterqa.log`: menuDefault `blueArt=blade_blue redArt=blade_red`; menuAfterClickedWinter `winterLook=True sprite=fish_winter_idle_0 blueArt=winter_blade_blue redArt=winter_blade_red`，tag冬装； menuAfterClickedDefault `winterLook=False sprite=fish_idle_0 blueArt=blade_blue redArt=blade_red`，tag鲸鱼娘； final menuWinter 回冬装。仍 tints38ADFF/FF425C、slashWarmFalse/True，无异常。截图 unity_v51_winter 9张+3局部。Build errors0 warnings0 size175.1MB；player_v51_selftest PASS94/94。用户偏好 whale_winter 保留。

### 8.56 v52：制谱器细分音符图标右键/橡皮擦清不掉

- 用户反馈「明明有音符为什么清除不掉」，截图状态 `这个细分格没有可清除的音符。`，且网格有多个 ×虚空 槽位。复现 harness `--v52qa`（ChartEditorController.DevV52* hooks + GameApp.V52ClearQARoutine）实际右键第0个音符图标中心：修复前 log `before count=56 ... noteDiv=16 noteStep=.125 rowH=88`; target `idx=0 beat=8.0000 lane=5 row=16 color=0 rowH=88.0 sz=20.0 iconFrac=0.14773`; after count=56 status=「这个细分格没有可清除的音符。」。
- 根因：`NoteBeatAtLocal` grid branch used `Mathf.Round(raw/step)*step`; icons centered in slot. At icon center row16/ lane5 raw=8+13/88*.5=8.07386, /0.125=64.591, Mathf.Round=65 → 8.125 ≠ stored8.0 → `RemoveNotesAtBeat` tolerance.0005 miss. Slot center lies half slot after stored beat, so round picks mostly adjacent boundary. Changed grid snapped to `Mathf.Floor(raw/step + 0.00001f)*step`, clamp first/max snap; pointer in interval returns slot start. Affects hover/placement/right-click/eraser consistently.
- Off-grid: added `TryHitExistingNoteIcon(local,row,vr,lane,out beat)` using same icon y formula as RedrawGrid (slotH/sz/ch/frac; legacy 4-division y also handled). Right-click notes branch: if exact removal fails, find note icon rectangle ±(sz/2+3) under pointer, remove stored beat, update exactBeat and shownBeat. Eraser `_tool==3` left: before ApplyToolAt replace applyBeat with hitBeat. Normal non-eraser placement not overridden.
- Final QA: v52 before notes56 note visible; right click icon count55 status 已清除8.00轨道6. Add four notes in row30 lane8 at fracs .10/.35/.60/.85 → stored beats15.0/15.125/15.25/15.375, counts56/57/58/59. Remove right icons idx58..55 → counts58/57/56/55, all four cleared. Eraser (tool3) note16.125 count55→56→55 status已擦除16.13. Free snap mode2 at frac.30 produces beat17.1500; switching to grid and right-clicking icon center → count56→55 status已清除17.15. No exceptions. Screenshot dir unity_v52_clear: v52_01..before/after, v52_03 four_subdiv_notes, v52_04 cleared, v52_05 after eraser/free.
- Regressions: `--v34qa` exit0; initial notes56→notes16 clicks60 smallestGap.125→switch24→notes24 clicks62 smallestGap.08333. Build errors0 warnings0 size175.1MB; `player_v52_selftest.log PASS94/94`. No user save file changed; working on Clone. Editor PlayerPrefs noteDiv restored old value.

### 8.57 v53：动作统一（垂手后摆 / 瞬移上方斜劈 / 回位）、特效贴剑尖、音符碎片加大

- 用户反馈图：粉红弯月特效浮在腰背旁而非红剑尖；要求无击中时双手下垂稍后摆、剑与手臂一线；挥砍瞬移到上方并下砍后恢复；左蓝从右上→左下、右红从左上→右下；音符碎裂碎片更大。
- DeepFish3DModel v53: Start captures world rest quats for arm/forearm/hand (armRestWorld etc; _armRestWorldCaptured). `ApplyProceduralPose(mode, animTime, leftDirWorld, rightDirWorld)` always runs arm override after legacy clip+run overlay: resets arm world rotation via `FromToRotation(restDir, targetWorld)*rest`; because GLTFast flips local X, left bone axis Vector3.left and right Vector3.right; forearm aligned to target separately and hand rotation = foreDelta*handRest; elbow deviation~.06. Run leg cycle and spine tilt retained; old additive arm counter-swing removed.
- PlayerAvatar `HandSwingDirection(left, atk, out drive,out trail)`: idle angle screen-plane left232°/right-52°, z=-.25 → down/back/outward. On atk/0.30: u<=.10 raised left32°/right148°, z=-.02; u .10-.52 SmoothStep to left235°/right-55°, z=-.48; .52-.62 hold; .62-1 return to idle. Drive=sin(pi*clamp((u-.08)/.58)), trail u .11-.69. `UpdateSword3D` sets local pos hand, world rotation `FromToRotation(up, hand.position-arm.position)` (actual arm-chain) => sword straight on arm; localScale1+.055drive; SetEnergy/SetTrail. Logs: idle armL(-.613,-.766,-.192) armR(.609,-.770,-.190) elbowL.06; left raised(.814,.579,-.030), mid(-.642,.739,-.205), down(-.670,-.625,-.401); right mirror (-.814,.579,-.036)/(.645,.737,-.201)/(.667,-.629,-.399); default idle/raised identical.
- Tip VFX: Sword3D.TipWorldPosition = trail tip world; PlayerAvatar moved WinterSlashFx.Tick(dt,tip) from Update to LateUpdate **after** ApplyProceduralPose+UpdateSword3D. WinterSlashFx.Tick(dt, tipWorld) stores anchorWorld=tipWorld and Apply sets transform.position=_anchorWorld (no more fixed torso local -0.72). QA frozen frames: left mid tipL=(-1.34,2.36,.80) anchorL same; left down (-1.33,.10,.52) same; right mid (1.26,2.42,.81); down (1.35,.17,.45). Real-time log v53dynamic slashL1/R1 same (rounded). Shader still ZTest Always.
- Shards: FxManager.SpawnShatter s.size 0.14+rand*.16 → 0.24+rand*.22 (0.24–0.46), same 9 shards/bounce/gravity/fade; LastShardSize probe logs .276 in v53QA. Scene capture `v53_11_realtime_slash_and_large_shards.png` from real-time final-build winterQA shows bigger stars; deterministic freeze screenshot not used.
- QA additions: `--v53qa=<dir>` V53CombatQARoutine sets Time.timeScale=0 after ready, DevV53SetAttackPhase per hand uses same HandSwingDirection/drive/trail so frozen pose==live; captures both skins. probe DevV48WinterProbe extended pose/elbow/swordUp/tip/fxAnchor. `Logs/player_v53_combat.log` lines above; dynamic `player_v53_dynamic.log` exit0 no exceptions; selftest94/94; build errors0 warnings0 size175.1MB. Screenshot folder `Screenshots/unity_v53_combat`: nine frozen full frames v53_01..09 + nine crops + one real-time hit frame v53_11 (10 full total).
- No save/chart changes. User prefs restored whale_winter after QA (oldSkin save/restore). Previous v52 editor clear fix untouched.

### 8.58 v54：点选蓝色细分区域时音符贴图在上方——高亮与落点统一

- 用户截图：青色 HoverCell 在格子底部细分槽，已有音符图标在上方；点击该蓝色高亮后新音符却出现在行首/上方。代码审计发现两条可致现象路径：(a) v30 `ApplyToolToSelection()` 的蓝笔刷调用 `ApplyToolAt(r,l)` 无 exactBeat → 按 BeatOfRow(r) 行首落点，细分模式下=显示在最上方；且 RemoveNotesInCell 会清掉行内其余音符。该分支在 EditorClick 的 `_hasCellSelection` 早退，优先于 exactBeat 路径。(b) EditorPointerMove 的 hover 只在指针事件时算，RedrawGrid 会隐藏；滚动/缩放/换吸附后留下的旧高亮与点击时实际 beat 可不一致（snap toggle不重绘 hover）。
- Fix: add `_pointerInGrid/_lastGridPointer/_hoverBeat/_hoverRow/_hoverLane/_hoverVr` in controller; EditorPointerMove stores pointer then RefreshPointerHover(). RefreshPointerHover uses remembered pointer, same NoteBeatAtLocal and dimensions as before, stores exact beat and visible bounds; called at end of RedrawGrid, EditorDragEnd, CycleSnapMode and DevV40SnapMode; reset in EnterEditor. EditorClick takes cached `_hoverBeat` when active and row/lane/vr still match. Drag UpdateDragSelection updates last pointer.
- Selection: EditorClick selection branch when Notes && noteDivisions>4 && tool in {blue,red,chord 0,1,2}: `ApplyToolToSelection(subOffset=exactBeat-BeatOfRow(row))`. ApplyToolToSelection(float subOffset=-1f) loops ApplyToolAt(r,l, subOffset>=0?BeatOfRow(r)+subOffset:-1f). Other tools unchanged. Old rangeQA batch blue count still +10.
- QA `--v54qa` exit0 (Logs/player_v54_qa.log): setup Notes tool=Blue zoom5 rowH104 visibleRows8 div16 notes0. At row30 lane8 fracs .10/.35/.60/.85: hover centers 13/39/65/91px, chord. After click beats15.0/15.125/15.25/15.375; icon centers15/40/65/90px; counts1..4. `hoverBeforeScroll active=True row=30 lane=8 beat=15.3750 topAbs=761 centerAbs=773 h=24`; `EditorScroll(-1)` synchronous → `row27 lane8 beat13.875 topAbs761 center773` active true. Snap on row32: grid hover beat16.375 topAbs761 center773; DevV40SnapMode(1) → beat16.0 topAbs683 center695 (previous note16.0 at top); back to0 →16.375 bottom. Single-cell selection row31 lane8: before click selections rows31 lanes9 notes5; click .85 selected cell → `selectionClick ... counts5->6 beat15.875 iconCenterInRow90 hoverCenterInRow91 hoverH24`, status batch applied selection retained. That was old bug (row-start15.5) now fixed. DevV54ClearSelection after. No user chart saved/changed (QA uses blank chart, restores div).
- Regression: SelfTest PASS94/94. `--rangeqa` exit0, batchApplyNotes notes55→65 still 10 rows/lanes applied; batchVoid/solid still; `--v52qa` exit0: add59, slotRemove 58/57/56/55 each correct beat/log. Build 0 errors 0 warnings size175.1MB. Screenshot captures under QA were polluted by the live OS cursor hovering another row during waits, so not committed as evidence; logs are authoritative. No actual chord changes to v53 gameplay files.

### 8.59 v55：劈砍改为3D视向斜切面、直线残光、编辑器Auto预览按试听倍速运行

- User: slash still looks like semi-circle from rear; should slash diagonally in front with straight-line trajectory in real 3D, not a 2D effect. Also editor's preview Auto should use the currently set playback speed; chart flow speed / character movement speed should use the corresponding multiplier.
- PlayerAvatar.HandSwingDirection v55: old arm direction angle interpolation in world XY replaced by camera basis right/up/forward. `upRight = normalize(cam.right*(left?+.7:-.7)+cam.up*.714)`. raise hold returns upRight. Sweep theta=PI*SmoothStep(t) over u .10..52: direction=upRight*cos(theta) - cam.forward*sin(theta) (sign chosen so mid-sweep comes toward rear camera and stays visible over silhouette; +forward was tested in temp, mid hidden behind cream hat and much less readable). Follow hold -upRight until .62. Recovery Slerp(-upRight, idleDir, smooth). drive & slashTrail timings unchanged. Works both skins. Idle unchanged.
- Geometry QA: `DevV55SwingProbe` returns cam.WorldToViewportPoint of tipL/tipR and arm. `--v55qa` freeze Time.timeScale=0 uses DevV53SetAttackPhase .10,.16,.23,.31,.39,.46,.52. Viewport px at1536x864 (converted x*1536,y*864): L start(827.7,540.8 from top) →mid(735.0,666.0)→end(667.6,709.9); chord233px, max perpendicular deviation18.76px=8.06%. R start(702.7,545.7)→mid(792.0,666.4)→end(872.6,707.7); chord234.7px maxdev25.75px=10.97%. Previously direction sweep 32→235° in XY =203° circular arc, sagitta/chord≈61%. Screens `Screenshots/unity_v55_planar_swing/v55_01..06` and frozen frames show start/mid/end on same diagonal. Dynamic winterQA (Logs/player_v55_dynamic.log) exit0 no exceptions.
- WinterSlashFx v55: face-on semicircular crescent ribbons removed. BuildMesh now AddStreak with 3-vertex cross-section per t, straight local X long axis symmetric tapered streak, 3 main layers (length1.32 wide halo .245; length1.24 bright core .105; length1.06 hot .032) + two detached narrow tail sparks. Apply rotates ribbon to billboard diagonal: dir=cam.right*(left?-1:+1)*.70 - cam.up*.714; zAxis=-cam.forward, yAxis=cross(zAxis,dir), LookRotation. Still position=anchor tip, localScale grows .96→1.40, fade env same. `StreakAxisWorld` logs show left(-.700,-.671,-.244), right mirror. Sword trail still tip attached and now straight because real tip projection straight.
- Auto speed: ChartEditorController.StartTestPlay -> `_app.StartEditorTest(_chart,sb,autoplay,autoplay?_previewSpeed:1f)`. GameApp.StartGame adds optional playbackSpeed default1, stores `_lastRunPlaybackSpeed`, Runner.Initialize adds optional playbackSpeed. Auto only passes preview speed; manual test & normal play default1. RunnerGame `_playbackSpeed` clamps .1..1.2: dt*=speed at Update after frame clamp; _speed=Chart.RunSpeed*_runMul*_playbackSpeed; audio pitch set in SetupAudio and StartMusicNow, falling pitch multiplied; AnimSpeed=playbackSpeed for running and countdown. RetryRun passes stored speed. Pause/Resume leaves pitch; ReturnToEditor untouched preview speed restored by QA.
- QA speed log: `--v55qa` after freeze ReturnToEditor, oldSpeed read, set.5, DevV42StartAutoPreview, wait .35 then log start/end across1.5163s: half playback.500 pitch.500 anim.500 worldRunSpeed4.254 base8.533 runMul.997 musicTime/runTime .171→.939 beat.364→2.002 z2.002→8.536. Restore to1.0 auto: playback1 pitch1 anim1 world8.508; runTime.341→1.856 beat.728→3.959 z3.454→16.340. Derived beat rates1.080 vs2.131=0.507; z rates4.309 vs8.498=0.507. Speed config properties exact 0.5; measured clock jitter ~1.4%. QA restored oldSpeed. Selftest PASS94/94, build errors0 warnings0 size175.1MB. v54 editor changes untouched (only added dev getter/setter).

### 8.60 v56：音符实际拍点与图标坐标统一、批量清除

- `RedrawGrid` 不再把图标放在细分槽中心；普通/黄色音符均以存储 `beat` 的精确 Y 为中心，拍号标签和精确拍点悬停短线同轴。
- `DeleteSelectedCells` 改用拍区间 × 轨道区间直接过滤，一次清除选区内的普通音符、黄符和相交 HOLD，避免逐格 helper 造成漏删。
- 制谱器右上角移除 `NewButton` / `TestButton`；右侧试玩、Auto 预览及 F5 保留。
- QA: `player_v56_qa.log` 四槽悬停/图标中心 26/52/78px 完全一致，批量清除 4→0；`player_v56_v52qa.log`、`player_v56_v54qa.log` 回归通过；`player_v56_selftest.log` 94/94；build 0 errors / 0 warnings。

### 8.61 v57：点击落点实际屏幕像素仍偏移——previewFrac 网格不同步 + 边界行归属

- 用户二报：点细青色线段，新音符仍出现在上方若干细分格。复测 v56 正常 helper 日志看似相等，但 `DevV48...`公式对照并非真实渲染位置。新增 `DevV57HoverScreen/DevV57IconScreens` 使用 RectTransformUtility.WorldToScreenPoint(rt.TransformPoint(center local)) 取实际底部原点屏幕像素，发现自由拍点击后 hover y100.8 vs 新图标 y147.3（pre-fix）等真实错位。
- Root A: `SnapScrollToPlayhead()` always sets `_previewFrac=clamp01(desired-baseStart)` even outside `_previewing`. LocateCell and RefreshPointerHover use `vr*rowH+_previewFrac*rowH`; RedrawGrid ended with `_gridVisuals.anchoredPosition = _previewing ? -previewFrac*rowH : 0`. In static editing after any SnapScroll/zoom a fraction survived; grid icons rendered unshifted while hover/pointer used shifted frame. Evidence v57DevPreviewProbe: previewing=False frac=0.558 gridY=-58. Fix: always set `_gridVisuals.anchoredPosition = (0, -_previewFrac*_rowHeight)` in RedrawGrid; preview already used same. This shifts entire grid content (icons, guides) together with hit/hover coords.
- Root B: free snap at exact bottom boundary clamps raw to hi-0.0001f. NotesInRow old test n.beat < BeatOfRow(row+1)-0.0001f excluded equality from current row; next row lo =hi-0.0001 included it at frac≈0. It was drawn at next (upper) row's top. Fix: ChartData.NotesInRow uses `RowOfBeat(n.beat)==row` canonical. ChartEditorController RedrawGrid yellow filter, TryHitExistingNoteIcon filter, RemoveNotesInCell all used same canonical. RowOfBeat=floor(beat/rowStep+0.0001). Stored beat unchanged; gameplay same.
- QA `--v57qa` final Logs/player_v57_qa.log: blank chart, Notes/toolBlue/div16/zoom5, Time normal, EventSystem disabled and simulated real pointer path via DevV54HoverPlace/EditorClick. `viewBefore ... frac=0.558 gridY=-58.0 previewing=False`. Free mode (snapMode2) five clicks frac .10,.30,.50,.70,.90 → hover screen y175.7,159.0,142.4,125.8,109.1, newly labelled iconScreens same y to0.1px. After edge cases: hover100.9→new13.9995 icon100.9; hover100.8→14.4999 icon100.8; boundary click→14.0 icon100.8. snap mode0 grid: hover121.6→17.375 icon121.6; pointer bottom boundary: hover100.8→17.0 icon100.8 (two visible icons second is17.375 at38.4). notes final list includes 14.49990@row28 and14.00000@row28 (previously14.4999 excluded to row29); smallest gap.375. Screenshots unity_v57_pointer_fix (v57_free_after_click, near_bottom, edge, zoom cropped nearest). QA exits0; selftest94/94; v56 align + batchClear pass; v54 selection etc pass; v52 fourSlots/clear pass. Build errors0 warnings0 175.1MB. No saved charts touched.
- Note: QA diagnostic names NoteIcon@<beat> and helpers DevV57* are dev-only; gameplay/VFX untouched since v56.

### 8.62 v58：跳板无误挥砍、地砖色谱换色

- `RunnerGame.StartJump` 移除遗留 `_avatar.TriggerHand(0)`；QA 在纯跳板谱上确认 `inAir=True attacking=False`。
- 新增 `ChartData.tileColors / TileColorEntry`；地砖面板提供 168×110 HSV 色谱 RawImage、点击/拖动取样、#RRGGBB 预览、应用与恢复默认。运行时用 `MaterialPropertyBlock` 单独染色 Body/TopFace。
- Package 校验/往返覆盖 tileColors；generator 保留该编辑层。QA `player_v58_qa.log` 纯红 `#FF0000` 保存与运行时 RGBA 读取成功、跳板无挥砍；packageTest info=True；selftest94/94；build0/0。

### 8.63 v59：NEW BEST 移到总分旁

- `GameUi.ShowResult` 从 ResultBadge 优先级中移除 newBest；左下方只处理试玩、Autoplay、Full Combo。
- 新增独立金色 `NewBestBadge`，位于 ScoreBig 右侧 x=1132/y=226；仅 `newBest && !isTest && !isAutoplay` 显示。
- QA `player_v59_resultqa.log`: complete fixture newBest=True 输出并截图 `qa_v59_result/v38_01_complete_rank_f.png`，exit0 无异常；build errors0 warnings0。

### 8.64 v60：结算转场、模块入场、七位分数滚动

- 新增 `ResultRevealAnimator`：全屏 overlay 直接显示最终状态 Complete / Full Combo / All Perfect / Failed（不做中间升级），再淡出；对结算页直接子模块添加 CanvasGroup，延迟上浮淡入；按钮在入场完成前不可交互。
- ScoreBig 固定 7 位 D7：从 0000000 用 `1-(1-p)^3` 先快后慢滚到目标分；ComboKicker 文案改为 MAX COMBO。
- QA `player_v60_qa.log`: normal early Complete/0000000 → final 0012345；FC t=.55 Full Combo → 0800000；AP t=.82 All Perfect → 1000000；Failed t=.28 Failed；无异常。selftest94/94；build errors0 warnings0。

### 8.65 v61：直接显示最终转场状态

- ResultRevealAnimator 去掉 t=.44/t=.72 的升级门槛；FC/AP 从 t=.10 起直接采用最终 hero 文案。QA `player_v60_qa.log` 早段 t=.25 分别读到 Full Combo / All Perfect，普通 Complete、Failed 和最终分数不变。

### 8.66 v62：选曲详情右栏改为数字成绩 + 大评级

- `GameUi.ShowSongSelect` 删除 `SelDiffNumLbl`/`SelDiffNum`，上方难度值不再出现；有最佳成绩时在该位置只放 `SelBestScore`：`best.score.ToString("N0") + "   ·   " + (best.accuracy * 100f).ToString("0.00") + "%"`（46px、难度色、x=1348/y=336），不保留「最佳成绩 / 准确率」文案，也不显示最大连击。无记录时不渲染该行，旧的 `BestNone` 提示一并删除。
- 删除评级上方 `BestTag` 长行。`BestRank2` 由 52px/140×64/y=540 改为 84px/220×104/y=482；其下缘 586 与难度按钮 y=602 留 16px。底部难度按钮（`自定义 · 3.0`）保留。
- 验收：v62 实际构建 `BuildWindows.bat` → `errors=0 warnings=0`；`--shots` 在 1920×1080 截取当前自建谱「Desultory Signals」，`Screenshots/unity_v62_songselect/v62_01_songselect_full.png`、`v62_02_detail_crop.png` 可见：原 3.0 处显示 `965,455 · 96.36%`（无标签）、评级 V 放大、上方「难度值」及评级上长行消失，底部「自定义 · 3.0」仍在。`Logs/player_v62_selftest.log` → `SelfTest PASS 94/94`；`Logs/player_v62_v57qa.log`、`Logs/player_v62_v60qa.log` exit0 且无 Exception；`Logs/player_v62_songselect.log` 无异常。未改用户存档。

### 8.67 v63：Complete 结算专属音乐「光跃凯歌」

- 新增 `Assets/Resources/Audio/result_lumen_anthem.wav`：44.1kHz stereo16bit，9.5MB，136 BPM，D大调，32小节，56.4706s，`Tools/generate_result_music.py` 全合成。编曲含铜管主旋律（Call/Anthem两动机）、Pluck 16分琶音、Bell、octave Bass、四拍底鼓/clap/hats、tom fill、Riser/Impact/Crash、宽Pad与高八度叠层；实测 integrated -9.0 LUFS、RMS -11.52 dBFS、peak0.92、无静音段、近削波2 samples、首尾防爆音并循环。
- `AudioManager` 新增独立 `_completeTheme`（CompleteThemeClip=`result_lumen_anthem`、gain0.78、loop=true、`PlayCompleteTheme/StopCompleteTheme/DevCompleteThemeProbe`）；`GameApp.NotifyRunFinished` 仅在 `!result.failed` 调起；Failed 调 `StopCompleteTheme`，不碰现有下降变调 run-music。离开 Result 由 `AudioManager.Update` 与 EnterMenu/StartGame/ReturnToEditor/EnterEditor/ChartLibrary/PlayPreview/PlayMenuTheme 显式停止。
- QA `Logs/player_v63_qa.log` (`--v63qa`): pre playing=False; after NotifyRunFinished0.35s playing=True time=.341 vol=.655 loop=True length=56.471 clip=result_lumen_anthem; settled2.325s stillTrue + anim Complete score0965455 target965455; seek to last0.22s then wait0.7s → time0.527 playing=True (loop wrap); leaveResult → playing=False; NotifyRunFailed → playing=False stateResult. `--selftest` PASS94/94；v60 result transition regression exit0；final build errors0 warnings0 size177.8MB. 新音频首次导入产生1条瞬时cache warning，第二次构建0/0。

### 8.68 v64：HOLD 去 BAD，BAD 档直接 MISS

- Bug: `TryJudgeCandidate` 把 HOLD 与普通单点共用 `V2Tier`，wrong-color `Good→Bad` 或 BAD-window tier3 仍会 `StartHold(Bad)` 并在尾判入账 BAD，与“长条没有 BAD”的规则冲突。
- Fix: `RunnerGame.HoldHeadJudgement(tier)` 只保留 P/G/Good，tier3→Judgement.Miss；`TryJudgeCandidate` 对 hold 用此映射；`ProcessHand` 在 hold 候选为 MISS 时立即 `MissNote`（state2，不启动 `_holdNote`）。普通 notes 的 V2Tier 与 BAD 完全未改；错色 Perfect→Great 的 HOLD 仍可正常开始。
- `--v64qa` (`Logs/player_v64_qa.log`): `holdTier P=0 G=1 Good=2 BadTier=Miss`; 内置 Low 蓝 hold beat1 用红手晚120ms（旧：Good→BAD）→`holding=False holdKind=- bad=0 miss=1 combo=0`，holdViews state2；普通蓝单点 beat8 晚170ms→`bad=1 miss=1`（普通BAD仍在）；红 hold beat4 蓝手正时→`holding=True holdKind=Great`，holdViews state3 kind1。截图 `Screenshots/unity_v64_hold_judgement/v64_01_hold_bad_to_miss.png` 可见 MISS 且 BAD0/MISS1（截图拍摄于普通单点 BAD 测试之前，因此画面干净）。
- `SelfTest PASS 98/98`（新增4条 HOLD tier 检查）；v63 结果音乐QA exit0；build errors0 warnings0 size177.8MB。

### 8.69 v65：结算音乐起播对齐、双曲循环、离场淡出

- **Complete（真实 FinishRun）**：`--v65qa` 从 `neon-warmup-off` 最后4拍以 autoplay 实际跑完，`FinishRun` 真实触发。`Logs/player_v65_qa.log`: Result 首帧 `state=Result waited=2.666 complete=playing=True time=0.000 vol=0.655 loop=True length=56.471 clip=result_lumen_anthem fading=False`；+0.6s `time=0.597`；片尾前0.22s测试回绕后 `time=0.484 playing=True`。0–10ms RMS -10.1dBFS，无空头。退出（`ReturnToSongSelect`，同“选择曲目”按钮）：`playing=True vol=0.616 fading=True` → 0.15s `vol=0.346` → 0.5s `playing=False vol=0 fading=False`。
- **Failed**：不再把低音量降调 run-music 留给 Runner 自然播完。`NotifyRunFailed` 同帧把当前 `clip / timeSamples / pitch` 交给 `AudioManager._failedTheme`（loop=true，目标 volume=music×0.68），原 Runner `_music.Stop()`。`--v65failqa` (`Logs/player_v65_failqa.log`) 真实坠落1.016s：Result 首帧 `failed=playing=True time=0.624 vol=0.571 loop=True pitch=0.550 length=58.114 clip=song_easy fading=False run=playing=False`；+1s `time=1.164`；片尾前0.25s测试回绕成功 `time=0.125 playing=True`。退出（`ReturnToMenu`，同“主菜单”按钮）：`vol=0.562 fading=True` → `0.364` → `playing=False vol=0`。
- **Fade 机制**：`FadeOutResultMusic()` 在离开 Result 的入口与 `AudioManager.Update` 兜底调用，`SmoothStep` 0.45s；每帧 dt 上限0.05s，切页加载卡顿不会一帧跳完淡出。Retry→StartGame 会先 `FadeOutResultMusic()` 再创建新局；EnterMenu/ReturnToSongSelect/ReturnToEditor 同样；节拍器谱 `_failedThemeOwnsClip` 防提前销毁。最终构建 `errors=0 warnings=0`，`SelfTest PASS 98/98`；`--v63qa`、`--v64qa` 回归均 exit0。实拍 `Screenshots/unity_v65_result_music/v65_01_complete_result_music.png`、`v65_02_failed_result_music.png` 为转场最前段（0.6s/1s）即已处于对应结算音乐播放状态。

### 8.70 v66：结算音乐起播淡入 + 退出小转场动画

- **音乐淡入**：`_resultFadeIn` + `_resultFadeInElapsed`，`ResultFadeInSeconds=0.45`，SmoothStep 从0→目标音量；`PlayCompleteTheme` / `PlayFailedResultTheme` 把 source volume 置0再 Play；`FadeOutResultMusic` 取消正在进行的淡入并从当前音量淡出。`ApplySettings` 在淡入/淡出中不硬覆盖。`Dev*ThemeProbe` 增加 `fadeIn=`。
- **实测淡入**：`player_v66_qa.log`: Complete Result 首帧 `playing=True time=0.000 vol=0.000 fadeIn=True`→0.15s `vol=0.273`→0.6s `vol=0.655 fadeIn=False`；自片尾回绕 `time=0.505` 仍工作。`player_v66_failqa.log`: Failed Result 首帧 `playing=True time=0.638 vol=0.000 fadeIn=True`→0.15s `vol=0.238`→1s `vol=0.571 fadeIn=False`→回绕 `time=0.114`。
- **退出动画**：`ResultExitKind` 枚举 + `GameApp.RequestResultExit(kind)`；GameUi 6个 Result按钮 + GameApp Result 热键都改走它。`ResultExitAnimator` 挂在 `_canvasRoot` 最上层，0.45s `exit` 阶段（=淡出时长）：暗幕 alpha0→1、outcome accent glow、两条±18°光刃从中心展开、hairline 伸展、LUMEN LEAP 小字；中点回调 `CommitResultExit` 建目标界面，随后0.24s `reveal` CanvasGroup alpha1→0并销毁。 `_resultExitPending` 阻断热键/双击，遮罩raycast阻断点击；Update在转场活动时提前 return。
- **实测退出**：`player_v66_qa.log`: `completeExitRequest state=Result pending=True exit=t=0 phase=exit veil=0 slash=.001 complete=vol.655 fading=True`；0.167s `exit=t=.167 phase=exit veil=.310 slash=.462 complete=vol.452 fading=True state=Result`；0.300s仍 `state=Result phase=exit t=.300 veil=.741`；0.467s `state=SongSelect pending=True exit=t=.467 phase=reveal mid=True alpha=1.000` 且 complete已 `playing=False vol=0`；随后 `exit=none pending=False`。Failed/主菜单同：0.167s stateResult vol.394 fadingTrue；0.567s stateMenu phase=reveal alpha=.522 failed已停；最终 done。截图 `Screenshots/unity_v66_result_fade/v66_02_complete_exit_transition.png` / `v66_04_failed_exit_transition.png` 展示半透明暗幕、双光刃与光晕。
- **回归**：`player_v66_selftest.log` 98/98，`player_v66_v63qa.log` / `v64qa.log` / `v60qa.log` exit0，无 Exception；最终 build errors0 warnings0 size177.8MB。

### 8.71 v67：三首原创曲与11张内置谱面加倍（情感递进重编）

- **音频**：`Tools/generate_audio.py` 的 `SONGS` 拍数 104→208、136→272、168→336，BPM 不变；`tail` 2.4→4.8s，WAV 总长 58.114→116.229 / 66.15→132.30 / 69.60→139.20（2.000x），20.50/23.34/24.55MB。第一段保留原四和弦/节奏织体；后半以新 8-beat 和弦槽续写：Easy 原前13槽不变，随后 F-G-Em/Am-G/C-G-Am-F/G/F-G-C；Normal 原前17槽不变，随后加入 F-C-Dm-Bb/C 抬升与 final F-C-Bb-C；Hard 原前21槽不变，后面 C-D-B7→Em、Am-C、G-Am-B7→32拍 final Em-C-G-D、E outro。新增每首 `hook_final`、Final 八度 Pluck 叠层、非 hard Final 反拍 kick、final 开镲 accent、drop3 高能标签；`render_song` 加双箱平滑的段落动态包络（intro0.82/verse0.84/build0.84→1.02/break0.78/final1.08）。实测 section RMS：Easy final -9.6 vs verse -11.9 / chorus -10.2 / break -14.8；Normal final -8.4 vs verse -10.7 / chorus -9.1 / break -13.1；Hard final -7.6 vs verse -9.9 / drop -8.3 / break -12.5。峰值0.92，LUFS -9.3/-8.4/-7.1，无削波（>0.918样本3/9/28个，仅靠近峰值）。
- **谱面**：`Tools/extend_builtin_charts.py` 读取 f083eec 的 11 张原谱；前半 notes/pads/rows/holds 完全一致（脚本逐项断言）。新 half 按段落从自身谱面选句搬迁（行 mask/fx、pads/yellow 同搬），最后副歌使用 mirror lanes 3↔6/4↔5 + color flip。新长度 208/272/336；notes 51/102/204，86/115/171/342，171/229/342/684（分别对应三首各难度），pads 8 / 8–12 /11–15，黄色音符 neon-warmup 10→20、lumen-low 10→20、overclock-low 10→10，holds 保持开场2条；stageEvents 循环平移+整首长度。
- **Route/内容验证**：初版镜像 Final 的 yellow Touch 因 ±1 x 在 11 轨坐标的 .5 舍入不对称造成 neon-warmup 184.5 踩空，已在 flipped 段不复制 yellow 后修复。`SelfTest PASS 98/98`（含全部内置/自定义自动路线）；11张`Chart OK`与`Content validation PASSED`；build errors0 warnings0 size186.9MB。实机完整autoplay：neon-warmup-off 118s `Runfinished Complete total53 Perfect53`；lumen-leap `total344 Perfect344`；overclock-nebula-high 141s `total344 Perfect344`，后二者均触发 `completeTheme start`。`--v65qa` startBeat204正常完成，`--v65failqa` 读取 `song_easy length=116.229` 并正常FadeIn/循环/退出。
- **用户旧自定义影子**：本机 `%LocalLow%/.../Charts/overclock-nebula.json` 是168拍/leftExtra=rightExtra=3 的旧自定义版，会覆盖内置Max。已备份到 `_work/v67_userdata_backup/overclock-nebula.v66.json`（SHA256 acda686d…）后用同一 extend_chart 扩成336拍/684 notes/pads11并保留宽轨设置；再跑 selftest 98/98。其他 custom-* 未改。

### 8.72 v68：创建新难度改为空谱面

- 旧 `TryCreateNewDifficultyFromSelected` 使用 `src.Clone()` 深拷贝源难度全部内容，导致新难度不是空谱。v68 改用 `SaveSystem.CreateBlankChart()` 为底：不继承 notes/holds/yellow/pads/slides/tileEffects/tileColors/stageEvents/autoRoute（全部长度0），重新按 `lengthBeats` 和继承的 `leftExtra/rightExtra` 建满砖 rows（mask=ActiveMask、fx默认全S）；只复制曲目级字段：title/subtitle/artist/audioName/jacket/songOrder/songId、bpm/sourceBpm/bpmChanges（用 `src.Clone().bpmChanges` 取得深拷贝，绕过 JsonUtility 不能读顶层数组的问题）、lengthBeats/rowStepBeats/jumpAirBeats/musicOffsetMs/previewStartSec/previewEndSec/leftExtra/rightExtra。新 id/key/difficulty/value/stars 仍按输入；colorHex 用新难度名对应 DifficultyColor。
- UI `EditDifficultyDialog`：选择框副标题/右卡说明、新建表单副标题、信息卡（由「模板：当前 High」改「空白谱面 · 沿用《…》的曲目与节奏信息」）、底部提示全部改为空谱面措辞；明确「不复制：音符/长条/黄符/跳板/地砖与动效/演出事件」「沿用：音频/曲绘/基础 BPM、变速/谱面长度/轨道宽度」。
- `--v46qa`（`Logs/player_v68_v46qa.log`）从 `lumen-leap-high`（171 notes/12 pads）打开表单→创建 `QA 新难度 234534` 9.8：`v68 blankDifficulty ... notes=0 holds=0 yellow=0 pads=0 slides=0 tileEffects=0 tileColors=0 stageEvents=0 rows=556 rowStep=0.5 bpm=128 length=272 lanes=5 audio=song_normal bpmChanges=0`；回读同样 `allEmpty=True songKept=True ... fullRows=556/556 nonFullRows=0`，进入编辑器、返回选曲自动选中新难度，原 High 仍171 notes/12 pads/value6.5，重名High被拒；QA 删除临时新难度文件成功、目录恢复。`SelfTest PASS 98/98`，构建 errors=0 warnings=0 size186.9MB。截图 `Screenshots/unity_v68_blank_difficulty/v68_02_create_new_difficulty_form.png`、`v68_04_editor_created_difficulty.png`。

## 9. 结论

- **当前交付**：Unity 2022.3.56f1c1 工程；`BuildWindows.bat` 可重建 `Build/Windows/LumenLeap.exe`，便携 zip 不再进入 Git 历史，应作为 Release 资产发布。
- **已验证**：v38 构建、规则自检、11 张谱面路线、谱面包往返/拒绝非法包、3D 缺失 2D 回退、Complete/Failed 两种结算状态。
- **历史记录**：第 1–7 节及 8.4 的 Edge/Preview 结果是旧存档，与当前 Unity 实现无关。
