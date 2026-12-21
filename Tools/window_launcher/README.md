# 窗口版快捷方式（非 Unity 构建）

根目录的 **`LumenLeap.lnk`** 与 **`鲸跃光轨.lnk`** 是 Windows 快捷方式，双击后以
Edge / Chrome 的 **app 窗口模式** 打开游戏：

- 独立窗口，约 1600×900（实测内容区 1538×865，16:9），只有标题栏，**没有标签页和地址栏**
- 页面加载 `Preview/index.html?appwin=1`，菜单标签显示 `WINDOW EDITION`
- 使用项目目录下的独立配置 `.window_profile`，不碰用户日常浏览器的标签、插件、登录状态
- `StartPreview.bat` 现在也是启动 `LumenLeap.lnk`（不再是“用默认浏览器打开 HTML”）
- 窗口标题与任务栏图标来自 `Assets/Icon/GameIcon.png` / `GameIcon.ico`

**这是独立窗口，但底层仍是系统 Edge/Chrome 的页面引擎（WebView 风格），不是 Unity Player**。
真正的 Unity 可执行文件仍需激活 Unity 许可证后运行 `BuildWindows.bat` 生成。

快捷方式内嵌本机绝对路径（`D:\github\鲸跃光轨`）。如果移动了工程目录，重新运行：

```powershell
powershell -ExecutionPolicy Bypass -File Tools/window_launcher/create_shortcuts.ps1
```

脚本仅使用 Windows 自带 PowerShell 5.1 与 WScript.Shell，无额外依赖。
