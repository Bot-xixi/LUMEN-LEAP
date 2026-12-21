# 用 Unity 打开并构建窗口版 · 你这边要做的全过程

> 当前状态复核（2026-12-21）：本机已装 `D:\Unity\2022.3.56f1\Editor\Unity.exe`（2022.3.56f1c1，中国版），
> `ProjectSettings\ProjectVersion.txt` 为 `2022.3.56f1`；Unity Hub 3.22.6 在 `D:\UnityHub\Unity Hub.exe`；
> `%LOCALAPPDATA%\Unity\licenses` 里还没有许可证，`Build\Windows\LumenLeap.exe` 还不存在。
>
> **重要**：Unity 工程目前仍是上一版四轨玩法；刚完成的窗口版 v2（新判定、长条、11 列、入场修正等）在 `Preview/` 中，尚未移植到 Unity C#。
> 这份指南只解决「用 Unity 引擎打开工程 / 构建窗口 exe」；打开后看到的玩法会是旧版规则。

## 0. 准备什么

- 一个 **Unity 账号**（建议用 Unity 中国账号，因为本机编辑器是 c1 中国版；国际账号需配国际版编辑器，不能混用）。
- 正常联网（能打开 unity.cn / unity.com 和 Unity 许可服务），系统时间准确。
- 一个可接收验证码的邮箱。**不要把账号密码或验证码发给我**，只在官方 Unity Hub 窗口里登录。
- 免费 **Unity Personal** 个人版许可证（在 Unity 条款下免费；不要下载任何破解/离线注册机）。

## 1. 让 Unity Hub 能正常登录（约 3–5 分钟）

1. 先试打开 `D:\UnityHub\Unity Hub.exe`。
2. 本机旧 Hub 3.22.6 之前启动时崩溃过；若仍然打不开，按下面做：
   - 到 Windows 设置 → 应用 → 已安装的应用，卸载 `Unity Hub`；
   - 从 Unity 官网下载最新版 **Unity Hub**（中国账号用 unity.cn 的中国版 Hub；国际账号用 unity.com 的 Hub）；
   - 重新安装并启动。
3. 在 Hub 里点 **Sign in / 登录**，浏览器会打开 Unity 登录页；输入账号、邮箱验证码并同意条款，完成登录后浏览器会提示返回 Hub。
4. 若登录页打不开或一直转圈：换一个能正常访问 Unity 的网络，退出 Hub 重新打开；不要开未知代理。

## 2. 领取免费 Personal 许可证（约 1 分钟）

1. Hub 右上角头像/齿轮 → **Licenses / 许可证**（部分版本叫「管理许可证」）。
2. 点 **Add license / 添加许可证** → 选 **Get a free personal license / 获取免费个人版许可证**（或“使用 Unity 账号激活”）。
3. 选择 **Personal / 个人版**，同意许可条款，点确认/领取。
4. 许可证页面应显示 Personal（个人版）+ 到期/席位信息。网络正常时这是自动完成的，不需要序列号。
5. 失败时：退出 Hub 重登、确认账号是 `unity.cn` 中国账号并配中国版 Hub；若反复提示 `No valid Unity Editor license found`，在 Hub 许可页面删除旧条目再领取一次。

## 3. 把本机已安装的编辑器加进 Hub（约 1 分钟）

1. Hub → **Installs / 安装** → 点 **Add / 添加**，找 **Locate an existing installation / 查找已安装的编辑器**（不同版本文字略有不同）。
2. 选 `D:\Unity\2022.3.56f1\Editor\Unity.exe`。Hub 应识别为 **2022.3.56f1c1**。
3. 如果 Hub 不接受这个文件夹：
   - 在 Installs 里新增安装，选 Unity **2022.3.56f1**（Windows），勾选 Windows Build Support；
   - 装完后在项目里用 Hub 新装的编辑器即可；已有的 `D:\Unity\2022.3.56f1` 可以先留着。

## 4. 把工程加进 Hub 并用 Unity 打开（约 1 分钟；首次导入可能数分钟）

1. Hub → **Projects / 项目** → **Add / 添加** → 选择文件夹 **`D:\github\鲸跃光轨`**。
   - 要选包含 `Assets`、`Packages`、`ProjectSettings` 的工程根目录；
   - 不要选 `Preview`，也不要选 `_build\鲸跃光轨`。
2. 打开它；如果弹出版本选择，选刚才已装好的 2022.3.56f1c1。
3. 等待 Unity 导入资源、编译脚本（右下角有进度；第一次可能要几分钟，别中途强退）。
   - 若询问是否进入 Safe Mode：没有明显编译错误就点正常打开/忽略；
   - 若弹许可错误则回到第 2 步。
4. 启动成功标志：Unity 主窗口打开、顶部菜单出现 `LumenLeap`，Console 没有红色编译错误。

## 5. 在 Unity 引擎里运行游戏窗口

### 5.1 先在编辑器里看

1. Project 窗口 → `Assets/Scenes/Main.unity`，双击打开场景。
2. 顶部点 **Play ▶**。Game 视图标签页就是 Unity 渲染的游戏窗口。
3. Game 视图顶部 `Aspect` 可选 `16:9` / `1920×1080` 或 `1600×900` 看效果；第一次点画面后音频才会播放。

### 5.2 生成真正独立的 Unity 窗口 exe

1. 在 Unity 顶部菜单点 **`LumenLeap → Build Windows x64`**；
2. 或者关闭编辑器后，双击工程根目录的 **`BuildWindows.bat`**（命令行自动构建，日志写到 `Logs\build.log`）；
3. 第一次等 1–5 分钟。成功后会得到：

   ```
   D:\github\鲸跃光轨\Build\Windows\LumenLeap.exe
   ```

4. 双击这个 `LumenLeap.exe` —— 这才是 Unity 播放器开出的窗口，不是浏览器/Edge 窗口。

如果手动跑命令行（等价于 BuildWindows.bat）：

```powershell
& 'D:\Unity\2022.3.56f1\Editor\Unity.exe' -batchmode -nographics -quit `
  -projectPath 'D:\github\鲸跃光轨' `
  -executeMethod LumenLeap.EditorTools.LumenLeapBuild.BuildAll `
  -logFile 'D:\github\鲸跃光轨\Logs\build.log'
```

## 6. 做到哪一步告诉我即可

- 最省事：完成 **第 2 步许可证显示 Personal** 后告我「已登录并激活」，我可以帮你跑构建并查看 `Logs\build.log`。
- 若想自己玩：完成第 5.1 步按 Play 即可；要把独立 exe 发给我检查，就做第 5.2 步。
- 常见失败：`No valid Unity Editor license found` → 许可证没领成功/账号与 Hub 版本不匹配；`Unable to resolve project` → 选错了目录；Hub 崩溃 → 重装最新 Hub；构建失败 → 把 `Logs\build.log` 最后 50 行发我，不要整段含账号信息的内容。
