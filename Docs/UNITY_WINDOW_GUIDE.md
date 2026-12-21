# 用 Unity 打开 / 构建 / 运行 · 鲸跃光轨 v2

> 当前状态（2026-12-21 晚）：本机 **Unity 2022.3.56f1c1** 许可证已激活，Unity v2 已移植完成并重建成功：
> `Build\Windows\LumenLeap.exe`，`Logs\build.log` → `Build result: Succeeded | errors=0`。
> 根目录 **`鲸跃光轨.lnk` / `LumenLeap.lnk`** 都指向这个 exe（Excel/Edge 预览版已删除，只有 Unity v2）。
> 详细的移植与验证记录见 `Docs/UNITY_V2_PORT_HANDOFF.md` 与 `Docs/QA_REPORT.md` 8.5–8.7。

## 1. 直接运行

双击 `鲸跃光轨.lnk`、`LumenLeap.lnk`，或直接运行 `Build\Windows\LumenLeap.exe`。
默认 1920×1080 全屏窗口；也可用命令行指定窗口尺寸：

```powershell
Build\Windows\LumenLeap.exe -screen-width 1536 -screen-height 864 -screen-fullscreen 0
```

## 2. 在 Unity Editor 里打开

1. Unity Hub → Add → 选择工程根目录 `D:\github\鲸跃光轨`（包含 `Assets`/`Packages`/`ProjectSettings` 的那一层）。
2. 用本机 `D:\Unity\2022.3.56f1\Editor\Unity.exe`（2022.3.56f1c1）打开；首次导入可能 1–3 分钟。
3. 场景 `Assets/Scenes/Main.unity` 是空模板场景，`GameApp` 通过 `RuntimeInitializeOnLoadMethod` 运行时自建全部对象。
4. 点 **Play**，或使用菜单：
   - `LumenLeap > Configure Project`：产品名、图标、分辨率、Build Settings、贴图导入设置。
   - `LumenLeap > Validate Content`：检查 3 张谱面（v2 升级后的 notes/holds/lanes）、音频长度、必需美术与 Shader。
   - `LumenLeap > Build Windows x64`：生成 `Build/Windows/LumenLeap.exe`。

## 3. 命令行重建

双击根目录 `BuildWindows.bat`，或：

```powershell
& 'D:\Unity\2022.3.56f1\Editor\Unity.exe' -batchmode -nographics -quit `
  -projectPath 'D:\github\鲸跃光轨' `
  -executeMethod LumenLeap.EditorTools.LumenLeapBuild.BuildAll `
  -logFile 'D:\github\鲸跃光轨\Logs\build.log'
```

构建脚本：`BuildWindows.bat`（ASCII + CRLF，可用环境变量 `UNITY_EXE` 覆盖 Unity 路径）。
日志检查：`Logs\build.log` 中的 `[LumenLeap] Build result: Succeeded | errors=0`。

## 4. 构建后自检 / 实窗验收开关

| 开关 | 作用 |
|---|---|
| `--selftest` | 纯规则自检（判定窗口/相邻收窄/错色/边缘阈值/分数/实时 ACC/键位解析），退出码 0 = PASS（当前 42/42） |
| `--shots=<目录>` | 自动实窗截图：menu→songs→editor→settings→countdown→hold→gameplay→result，完成后自动退出 |
| `--demo=<chartId>` | 直接进入指定曲目的整曲 Autoplay（`neon-warmup` / `lumen-leap` / `overclock-nebula`） |
| `--diag` | 额外日志：`camPan ... forward=(x,y,z)` 相机平移采样、`modeB slash blue/red key=...` |
| `-logFile <路径>` | Unity 播放器日志输出位置 |

例：

```powershell
Build\Windows\LumenLeap.exe --selftest -logFile Logs\player_v2_selftest.log
Build\Windows\LumenLeap.exe --shots=Screenshots\unity_v2 -logFile Logs\player_v2_run.log -screen-width 1536 -screen-height 864 -screen-fullscreen 0
Build\Windows\LumenLeap.exe --demo=overclock-nebula -logFile Logs\player_v2_overclock-nebula.log
```

结果看日志里的 `[LumenLeap] Runfinished ...` / `[LumenLeap] SelfTest PASS ...` / `[LumenLeap] capture ...`。

## 5. 常见问题

- **许可**：许可证激活状态与账号绑定；正常打开 Unity Hub 已登录的账号即可，不需要把任何账号密码/验证码写进工程。
- **`Unable to resolve project`**：选错了目录，要选包含 `Assets`、`Packages`、`ProjectSettings` 的工程根，不要选 `Build` 或 `Library`。
- **快捷方式失效**（移动了工程目录）：先运行 `BuildWindows.bat`，再运行
  `powershell -ExecutionPolicy Bypass -File Tools/window_launcher/create_shortcuts.ps1` 重建（两个快捷方式都指向 `Build\Windows\LumenLeap.exe`）。
- **改了键位想恢复**：设置页「恢复默认」按钮；或关闭游戏后删除 PlayerPrefs 中的 `ll_key_*` / `ll_control_mode`（注册表 `HKCU\Software\LumenLeap Studio\鲸跃光轨` 下的同名哈希值）。
