# 素材、来源与许可说明

## 总原则

本项目不包含从商业游戏、影视、音乐或图片网站下载的美术、音频或关卡。所有图像和声音都由本仓库中的 Python 脚本从零生成，或由 Unity/操作系统自带运行时提供（字体、UI 着色器由 Unity 引擎提供）。你可以用脚本重新生成全部原创资产以核验来源。

## 原创内容

| 资产 | 文件/位置 | 制作方式 |
|---|---|---|
| Q 版鲸鱼娘角色（正面展示×2 待机 + 背面实机：待机×2、奔跑×4、跳跃、蓝/红挥砍、坠落、头像徽章） | `Assets/Resources/Art/fish_*.png`、`fish_back_*.png` | 用户提供的三视图抠图：正面用于主菜单待机展示/头像/图标，**背面视图用于第三人称游戏内奔跑**；`Tools/prepare_whale_sprites.py` 负责透明背景、清除发卷内白块、居中缩放、派生动作帧，`generate_art.py` 生成徽章/图标 |
| 蓝刃/红刃精灵（含剑柄、光晕、剑刃核心） | `blade_blue.png`, `blade_red.png` | `make_blade()` |
| 蓝色/红色光块六边形晶石 | `note_blue.png`, `note_red.png` | `make_glows_and_sprites()` |
| 地砖顶面、跳板箭头、发光/星光/光环 | `tile_top.png`, `jump_pad.png`, `glow_soft.png`, `spark.png`, `ring.png` | 程序化渐变、噪声与多边形 |
| 鼠标左/右键提示 | `mouse_blue.png`, `mouse_red.png` | 程序化绘制 |
| UI 圆角/圆形/描边/渐变条 | `ui_*.png` | 程序化 SDF/渐变近似 |
| 等距柱状投影星空全景（2048×1024） | `sky_panorama.png` | 程序化噪声、星点、行星、环与城市剪影 |
| 标题 Logo、应用图标 | `logo.png`, `icon.png`, `Assets/Icon/GameIcon.png` | 系统字体 + 程序化光刃/标牌/渐变 |
| 三首原创电子曲（v67 双倍时长，WAV，44.1 kHz 立体声 16-bit；208/272/336 拍，116.23/132.30/139.20 秒含尾音） | `Assets/Resources/Audio/song_easy/normal/hard.wav` | `Tools/generate_audio.py` 从零合成鼓、贝斯、和弦 Pad、琶音、Lead/Hook、Bell、Riser、Impact、全曲动态包络 |
| Complete 结算曲《光跃凯歌 / Lumen Anthem》（WAV，44.1 kHz 立体声 16-bit，136 BPM D 大调，32 小节循环） | `Assets/Resources/Audio/result_lumen_anthem.wav` | `Tools/generate_result_music.py` 从零合成铜管主旋律、Pluck 琶音、Bell、Bass、鼓组、Pad、Riser/Impact/Crash；不含任何外部采样 |
| 15 个 SFX（点击/返回/挥刃×2/命中×3/MISS/跳板/落地/坠空/倒计时/开始/节拍器×2） | `Assets/Resources/Audio/sfx_*.wav` | 同脚本的 `make_sfx()` |
| 11 张内置谱面（3 曲的 Off/Low/High/Max 变体，其中霓虹起跑最高档为 High；v67 全长 208/272/336 拍） | `Assets/Resources/Charts/*.json` | v66 原谱前半原样保留；`Tools/extend_builtin_charts.py` 从旧谱选段续写后半（含镜像/换色 Final）；`generate_charts.py` 为早期模板；全部通过实机自动路线验证 |
| Unity 着色器（Glow/TileFace/SkyPanorama/AdditiveFace/Flat） | `Assets/Resources/Shaders/*.shader` | 本项目编写，无第三方代码 |
| 全部 C# 玩法、UI、编辑器与构建脚本 | `Assets/Scripts/`, `Assets/Editor/` | 本项目编写 |
| 浏览器试玩版 | `Preview/` | 本项目编写，共用原始素材与谱面 |

### 曲目音乐说明

- 曲名：《霓虹起跑》《鲸跃光轨》《超频星海》；BPM 112/128/150；v67 双倍曲长：可玩拍数 208/272/336 → 111.43/127.5/134.4 秒；含 4.8 秒尾音的 WAV 总长 116.2286/132.30/139.20 秒（正好是 v66 的 58.1143/66.15/69.60 秒之 2 倍）。
- 调性与和声：C 大调；D 小调（后半向 F 大调抬升）；E 小调（B7 和声小调抬升）。v67 前半保留旧版的四和弦织体，后半扩展为含 Em7/Am7/B7、Fmaj7/Bb 等颜色的新进行、独立 Build/Break 与更大 Final。
- 情感结构：两段 Verse、两次 Build（渐强 clap/riser/impact）、第一段副歌/落点、Break 呼吸、第二段能量副歌、Final 新 Hook + 八度叠加/额外鼓击/更亮铃音；分轨动态包络（intro/verse≈0.82–0.84、build 0.84→1.02、break0.78、final1.08）使副歌比主歌约高 2–3 dB、Final 再抬升。
- 速度与内容：每一拍都按生成的 BPM 合成；音频时长与谱面长度对齐（编辑器校验 `clip.length >= lengthBeats×60/BPM`）。
- 这些曲目由算法合成，未使用任何采样库或现有歌曲旋律；如你计划商业发行，建议自行替换为你拥有完整权利的音乐。

## 字体

- Unity 运行时通过 `Font.CreateDynamicFontFromOSFont` 使用系统安装的 `Microsoft YaHei UI / Microsoft YaHei / SimHei / Arial` 和 `Bahnschrift / Segoe UI`；预览版用同名 CSS 字体栈。
- 不随工程分发 Microsoft 字体文件。`ArtLib.FontBody/FontTitle` 预留读取 `Assets/Resources/Fonts/NotoSansSC-Regular`、`SmileySans-Oblique` 的名称；本包未放入这些字体。
- 若在缺少微软雅黑的系统上使用，请自行安装/引入有许可的开源中文字体（如 Noto Sans SC / 思源黑体，SIL OFL 1.1），修改 `ArtLib` 中资源名即可。

## 第三方引擎与工具

- **Unity 2022.3 LTS**：本项目使用 Unity 引擎的运行时与编辑器（若你安装并生成 Build）。Unity 及其 Logo 是 Unity Technologies 的商标，受其许可约束。项目未分发 Unity 本体。
- **Unity UI (uGUI)**：`com.unity.ugui` 1.0.0（Unity Companion License / Unity 包许可）。`Packages/manifest.json` 仅列出必要依赖。
- Python 3、Pillow、numpy：仅开发期工具（Pillow MIT-CMU、numpy BSD），不随游戏运行；浏览器试玩版不需要 Python。
- Microsoft Edge：预览 QA 使用的已安装浏览器；项目不包含 Edge 二进制。

## 公开参考（设计层面）

以下仅为玩法类型、引擎文档与界面惯例的公开参考；没有复制其资产、关卡数据或代码：

1. Rolling Sky — Google Play 官方商店页（滚球/听音乐节拍/地砖/别掉下去的类型描述）：  
   https://play.google.com/store/apps/details?id=com.dreamplayz.rollingball&hl=en_US
2. Unity 2022.3 Manual：  
   https://docs.unity3d.com/2022.3/Documentation/Manual/index.html
3. Unity UI 工具包对比 / uGUI：  
   https://docs.unity3d.com/2022.3/Documentation/Manual/UIToolkits.html
4. Unity Hub CLI 文档（安装与构建流程参考，最终因无许可证未能执行构建）：  
   https://docs.unity.com/en-us/hub/use-hub-cli
5. Unity Editor 发布与下载：  
   https://unity.com/releases/editor/archive

## 关于鲸鱼娘角色与用户提供的三视图

- 2026-12-21 用户提供了 Q 版鲸鱼娘的三视图（正/侧/后）并明确表示「你要是画不好就直接把我的图抠了拿去用」。最终角色精灵改为直接抠用该图：原始文件存档于 `Tools/Reference/whale_girl_three_views.jpg`（1920×1080，293,663 字节，由用户在对话中提供）。
- `Tools/prepare_whale_sprites.py` 从正面视图抠出 582×834 前景（去除背景、虚线标注与其它视角），清除四处发卷内部残留白底，等比缩放居中到 512×512；`fish_idle_1`、`fish_run_0..3`、`fish_jump`、`fish_fail` 是由正面基准派生的动态帧（腿部区块位移、X 眼/张口/汗滴叠加），`fish_swing_blue/red` 沿用正面基准。头像徽章、应用图标已用新立绘重新生成。
- **背面视图（第三人称）**：同图最右侧背面视图也被直接抠用——原始前景 520×883（全局 (1282,140)–(1802,1023)），清除五处发卷/腿间白底，同比例缩放、底边对齐 512 画布。`fish_back_idle_0/1`、`fish_back_run_0..3`、`fish_back_jump`、`fish_back_swing_blue/red`、`fish_back_fail` 是游戏内实际使用的背影精灵；因为镜头在角色身后，它们才是正确的第三人称朝向。正面奔跑/跳跃帧保留备用，主菜单只用正面待机展示，不再面向镜头奔跑。详见 `Docs/DESIGN.md` 3.5 节与 `Docs/QA_REPORT.md` 8.2 节。
- 先前为该项目绘制的程序化「蓝鲸大肥鱼」及后续程序化「鲸鱼娘」草稿均未再作为游戏贴图使用；`draw_whale_girl()` 程序化函数保留在 `generate_art.py` 作为未启用的备用美术方向。
- 该三视图由用户提供，本项目按用户授权将其用于本游戏的贴图；若需公开或商业发布，请自行确认该角色原画的版权归属与使用范围。本项目与 DeepSeek 官方没有关联、赞助或背书关系；DeepSeek 名称及相关商标归其权利人所有。
- 预览与相关文档中仍使用 `fish_*` 文件名、`FatFishHero` 等内部标识符，这是为了保持 Unity 工程与旧代码的兼容，不影响界面与角色显示（界面文案已全部改为「鲸鱼娘」）。

## 许可状态

本工程里**由本项目原创生成的**代码、美术、音频与谱面：可在保留来源说明的前提下自由用于学习、修改与非商业发布；若需商业发布，请自行检查所依赖的 Unity 许可、字体许可、DeepSeek 名称/形象的使用边界，并考虑替换为完全自有 IP 与原创音乐。

本说明不构成法律意见。所有第三方商标与产品名称归各自所有者。
