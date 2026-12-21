# QA 报告 · 鲸跃光轨 v1.0

日期：2026-12-20（初版）；2026-12-21（鲸鱼娘贴图改版 8.1 节；第三人称朝向修正 8.2 节；窗口版 8.3 节）（Asia/Shanghai）  
工程路径（交付）：`D:\github\鲸跃光轨`  
工作副本：`C:\Users\13528\Documents\deepseek-harness\default-workspace\_build\鲸跃光轨`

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

## 9. 结论

- **可以立即验收与游玩的**：浏览器试玩版，功能完整，三首曲目、完整 UI 流程与制谱器已通过端到端测试。
- **可以交付给 Unity 继续开发的**：完整、可读、已静态编译通过的 Unity 2022.3 工程与自动构建脚本、原创资产与谱面、文档。
- **待用户在 Unity 环境完成的一步**：激活 Unity 许可证 → `BuildWindows.bat` / `LumenLeap > Build Windows x64` → 在生成的 `Build/Windows/LumenLeap.exe` 与 Unity Play Mode 中做实机回归。
