# DeepFish3D（大肥鱼）3D 角色素材来源与许可

- 来源仓库：[Tianhang-Cheng/DeepFish3D](https://github.com/Tianhang-Cheng/DeepFish3D)
- 采用版本：`5dd8e5ed45e4f04ff10e04b7dbd48c36ef29d5d8`（2026-12-16）
- 角色模型作者：不想待在银河系（原项目署名）
- 许可：角色模型、贴图及 6 段基础动作（`idle` / `wave` / `nod` / `jump` / `spin` / `tilt`）为 **CC0 1.0**；
  原项目《使用规约》要求只保留署名并避免 R-18、政治/宗教宣传用途，本项目在文档中保留署名。
- 本项目引入：
  - `Assets/StreamingAssets/DeepFish3D/dafeiyu_cc0.glb`：从上游 `assets/dafeiyu.glb` 裁剪，只保留角色、
    25 根骨骼、贴图及上述 6 段 CC0 动作。上游的 `victory`、`newOutfit`、`heroes`、`summon`
    四段舞蹈动作并非 CC0，已用 `Tools/prune_deepfish_glb.py` 删除（连同其未使用的 accessor/bufferView 数据），不随包分发。
    v48 起另把上游 CC0 的网页冬装（`src/winter.js` + `assets/winter-parts.js` 里 `sweater/winterSkirt/hat/satchel/strap/boot×2`
    经实际 JS 变换后的 7 个蒙皮部件）用 `Tools/add_winter_outfit_glb.py` 追加到该 GLB；骨格仍为原 skin[0] 的 25 骨。
  - `Assets/Resources/DeepFish3D/tex_*.jpg|png`：从同一 GLB 提取的 9 张基础贴图（CC0），用于 Unity 内置渲染管线的自定义 unlit 材质。
  - `Assets/Resources/DeepFish3D/tex_winter_{sweater,skirt,hat,bag,shoes}.jpg`：上游 `assets/winter-parts.js` 内嵌的 5 张冬装贴图（CC0，原为 WebP，转为 JPG）。
  - `Assets/Resources/Art/fish_winter_portrait.png`：由用户提供的冬装三视图参考图裁切（v49 重裁为 590×590→512×512，四周留安全边距），用作皮肤卡片缩略图。
  - `Assets/Resources/Art/fish_winter_idle_0.png`：由同一用户冬装三视图前视抠底得到的 512×512 透明菜单立绘（v50；`Tools/prepare_winter_menu_sprite.py` 生成，`Tools/Reference/winter_girl_three_views.jpg` 为存档原图）。
  - 图2 的蓝金冰晶双刃和蓝焰弯月斩击为本项目按参考用 Unity 程序化实现的原创几何/着色（`Sword3D.cs`、`WinterSlashFx.cs`、`WinterSlash.shader`），不是上游素材。
  - `Assets/Resources/Shaders/DeepFishAvatar.shader`：本项目自写的无光照贴图着色器。
  - 运行时导入依赖 Unity glTFast 6.6.0（Apache-2.0，由 Unity Technologies 维护）。
- 原项目不包含在本仓库的音频、配音、表情图集、第三方舞蹈、视频等均未引入。
- 模型「大肥鱼」by 不想待在银河系。
  - `Assets/Resources/Art/winter_blade_blue.png` / `winter_blade_red.png`（v51）：本项目用 `Tools/generate_winter_menu_blades.py` 原创绘制的冬装 2D 菜单剑贴图，不属于上游仓库。
