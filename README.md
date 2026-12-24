# WASDNav

Windows 上按住鼠标左键不动（**或按住你自定义的任意一个键**）、再用 `W/A/S/D` 当作方向键（↑←↓→）的小工具。界面用 **WinUI 3**（Windows App SDK，C#，net8.0），底层用 Win32 低级键盘/鼠标钩子 + `SendInput` 扫描码。

<img src="docs/screenshot.png" alt="WASDNav 设置面板" width="420">

## 下载与安装

到 [Releases](https://github.com/jiangleng/WASDNav/releases) 下载（需要 Windows 10 1809+ / Windows 11 x64）：

- **安装包（推荐）**：`WASDNav-Setup-<版本>.exe`（Inno Setup，约 45 MB）——双击安装，提供开始菜单/桌面快捷方式、卸载项，可选勾选「开机自启」；默认按当前用户安装（也可在向导里选择为所有用户安装），无需管理员权限
- **绿色版**：`WASDNav-v<版本>-win-x64.zip`——解压即用，运行里面的 `WASDNav.exe`
- 同页附带 `SHA256SUMS.txt` 校验值

> 安装包和主程序目前**未做代码签名**，首次运行时 Windows SmartScreen 可能提示「已保护你的电脑」，点「更多信息 → 仍要运行」即可。

## 行为

- 按住鼠标左键并**静止**（默认 150 ms）→ 进入导航模式：`W=↑ A=← S=↓ D=→`
- 鼠标移动超过容差（默认 4 px）→ 本次按下视为拖拽/框选，不进入导航模式
- 快速点击（未达到静止阈值）→ 永不触发
- 松开左键 → 立即退出导航模式；已经被接管的按键在 keyup 时一定会补发箭头抬起，不会粘键
- 按住 WASD 不放时，系统的按键重复会自然带出方向键连发（不需要自建定时器）
- **自定义触发键**：在设置里点击「设置触发按键」，按下任意一个键（空格、右 Ctrl、F1…；Esc 取消）即生效——按住这个键时 `W/A/S/D` 变成方向键，松开即恢复打字
- 两种触发方式（鼠标静止 / 触发按键）可各自开关，任意一种满足即可进入导航模式

## 使用

直接运行 `dist\WASDNav.exe` 或安装后的 `WASDNav.exe`（自包含，无需安装 Windows App SDK 运行时，目标 Windows 10 1809+ / Windows 11 x64）。

- 首次启动显示设置窗口：总开关、「触发方式」区（鼠标左键静止开关 / 自定义触发按键的捕获与清除）、静止阈值（50–500 ms）、位移容差（1–20 px）、开机自启、映射预览、实时状态指示
- 关闭窗口 = 最小化到系统托盘
- 托盘图标：左键单击打开设置；右键菜单可「打开设置 / 启用 WASD 导航 / 退出」
- 配置保存于 `%LOCALAPPDATA%\WASDNav\settings.json`，日志在 `%LOCALAPPDATA%\WASDNav\log.txt`

## 已知限制

- 钩子以普通权限运行（`asInvoker`）：**只在非管理员窗口生效**。如果需要在管理员程序里使用，请以管理员身份运行本程序（`app.manifest` 里可自行改成 `requireAdministrator`）。
- 没有做按应用白名单/黑名单（第二阶段可加）。
- 干净屏幕状态下没有 HUD 悬浮窗，生效状态通过托盘提示/设置窗口状态灯显示。
- 仅支持 W/A/S/D 四个键的方向映射（不支持 Q/E 翻页等扩展键）。
- 触发键本身在按住期间会被吞掉（不会输入字符），用于避免按住触发键时误输入；只按一下很短也不会输入该键。
- 在输入框里按住左键导航时，程序会替目标程序补发一次「左键抬起」让控件退出鼠标捕获（否则文字控件在按住鼠标期间会忽略方向键）。因此如果按住的是按钮这类控件，导航期间目标程序会提前收到一次点击；松开左键时的那次抬起会被吞掉避免重复触发。

## 图标

设计：深蓝圆角磁贴 + 四支向外指的圆角箭头键帽，分别写着 **W / A / S / D**，中心一颗暖色圆点（按下/激活的提示）。在 48px 以下（任务栏、托盘）自动省去字母，只保留箭头十字，保证小尺寸清晰。

- 源文件与产物：`WASDNav\Assets\WASDNav.ico`（16/20/24/32/40/48/64/128/256 多尺寸，≤48 为 32bpp DIB，≥64 为 PNG 条目）
- 效果预览：`WASDNav\Assets\icon-preview.png`（浅色/深色背景 + 多尺寸），大图 `WASDNav\Assets\AppIcon.png`（512px）
- 已接入：exe 图标（csproj `ApplicationIcon`）、窗口/任务栏图标（`AppWindow.SetIcon`）、托盘图标（`LoadImageW` 读 `Assets\WASDNav.ico`，失败回退系统默认图标）
- 重新生成：

```powershell
powershell -ExecutionPolicy Bypass -File tools\make-icon.ps1   # 用 GDI+ 渲染各尺寸到 .icon-build\
python tools\pack-ico.py .icon-build WASDNav\Assets\WASDNav.ico  # 打包多尺寸 ICO
```

## 构建

需要 .NET 8 SDK + Windows 10/11（x64）。

```powershell
cd D:\ai\wasd
dotnet build WASDNav\WASDNav.csproj -c Debug
dotnet build WASDNav\WASDNav.csproj -c Release
# 产物在 WASDNav\bin\Release\net8.0-windows10.0.19041.0\win-x64\
```

注意：直接用 `dotnet publish` 会丢掉 `App.xbf` / `WASDNav.pri` 导致运行时 XAML 解析失败，所以发布包直接拷贝 Release 构建输出目录（`dist\` 就是这么来的）。

体积说明：本应用不使用 Windows AI / Windows ML，csproj 里关闭了 ML 自动初始化并在构建后剔除了 `onnxruntime*.dll`、`DirectML.dll`、`Microsoft.ML.OnnxRuntime.dll`（约 40 MB）；`dist\` 约 171 MB、安装包约 45 MB。

### 本地生成安装包

需要 .NET 8 SDK + [Inno Setup 6](https://jrsoftware.org/isinfo.php)（`winget install JRSoftware.InnoSetup`）：

```powershell
powershell -ExecutionPolicy Bypass -File tools\build-installer.ps1          # 构建 + 同步 dist + 生成安装包
powershell -ExecutionPolicy Bypass -File tools\build-installer.ps1 -Zip     # 同时打绿色版 zip
powershell -ExecutionPolicy Bypass -File tools\build-installer.ps1 -SkipBuild  # 跳过构建，只用现有 dist
```

产物在 `installer\Output\WASDNav-Setup-<版本>.exe`（版本号取自 csproj 的 `<Version>`，也可用 `-Version 1.2.0` 覆盖）。安装包脚本是 `installer\WASDNav.iss`：默认按当前用户安装到 `%LOCALAPPDATA%\Programs\WASDNav`，带开始菜单快捷方式、卸载项，安装时可勾选「桌面快捷方式」「开机自启」；安装前会结束正在运行的 `WASDNav.exe` 以便覆盖升级。

## 发布新版本（GitHub Release 自动发布）

仓库带 `.github/workflows/release.yml`：推送 `v*` 标签（或在 Actions 里手动 `workflow_dispatch` 填版本号）时，自动在 `windows-latest` 上：

1. `dotnet build -c Release -p:Version=<版本>`
2. 把构建输出同步成 `dist\` 并打绿色版 `WASDNav-v<版本>-win-x64.zip`
3. 用 Inno Setup 生成 `WASDNav-Setup-<版本>.exe`
4. 生成 `SHA256SUMS.txt`，创建 GitHub Release 并上传以上三个文件

**Release 说明来自 `CHANGELOG.md`**：workflow 会从 `CHANGELOG.md` 中提取 `## [<版本>] - YYYY-MM-DD` 这一节作为 Release 正文，并自动追加下载说明（安装包 / 绿色版 / 校验值）。所以发版前先在 `CHANGELOG.md` 顶部新增一节，用 `### 新增` / `### 修复` / `### 改进` 分类写好本次变更：

```markdown
## [1.1.0] - 2026-12-30

### 新增
- ...

### 修复
- ...

### 改进
- ...
```

发版只需：

```bash
git tag v1.1.0
git push origin v1.1.0
```

（记得先把 csproj 里的 `<Version>` 改成同版本、并在 `CHANGELOG.md` 写好该版本一节后一起提交；workflow 会用标签版本覆盖编译版本号。若 `CHANGELOG.md` 缺少该版本节，Release 正文会给出提示而不是报错。）

## 项目结构

```
D:\ai\wasd\
├─ WASDNav.sln
├─ LICENSE                     # MIT
├─ .github\workflows\release.yml  # 打 v* 标签自动发 Release（zip + 安装包 + SHA256）
├─ docs\screenshot.png         # 设置面板截图（README 用）
├─ installer\WASDNav.iss       # Inno Setup 安装包脚本（产物在 installer\Output\，已忽略）
├─ WASDNav\
│  ├─ WASDNav.csproj           # WinUI 3, WindowsPackageType=None, SelfContained
│  ├─ Assets\
│  │  ├─ WASDNav.ico           # 应用图标（多尺寸）
│  │  ├─ AppIcon.png           # 512px 图标大图
│  │  └─ icon-preview.png      # 浅色/深色多尺寸预览图
│  ├─ app.manifest             # PerMonitorV2 DPI, asInvoker
│  ├─ App.xaml / App.xaml.cs    # 单实例、装配 hook/tray/window、--minimized 启动
│  ├─ Core\
│  │  ├─ AppSettings.cs        # 配置 JSON 持久化 + 开机自启联动
│  │  ├─ MouseStateTracker.cs  # 15ms 轮询左键：按下时刻/位移/Armed 判定
│  │  ├─ KeyNames.cs           # 虚拟键码 → 显示名（Space/右 Alt/F1…）
│  │  ├─ StartupManager.cs     # HKCU\...\Run 注册表
│  │  └─ Log.cs
│  ├─ Native\
│  │  ├─ Win32.cs              # P/Invoke 声明
│  │  ├─ KeyboardHook.cs       # WH_KEYBOARD_LL + 独立消息循环线程
│  │  ├─ MouseHook.cs          # WH_MOUSE_LL：物理左键状态，吞掉重复的抬起
│  │  ├─ InputSender.cs        # SendInput 扫描码发方向键 / 补发左键抬起
│  │  └─ TrayIcon.cs           # Shell_NotifyIcon + 隐藏窗口 + 右键菜单
│  ├─ Services\
│  │  └─ InputService.cs       # 装配 hook/tracker，吞键与补发 keyup
│  └─ UI\
│     ├─ MainWindow.xaml       # Mica 设置面板
│     └─ MainWindow.xaml.cs
├─ tools\
│  ├─ make-icon.ps1            # 图标 GDI+ 渲染脚本
│  ├─ pack-ico.py              # 多尺寸 ICO 打包脚本
│  └─ build-installer.ps1      # 本地一键构建 + 安装包 / zip
└─ dist\                       # 可直接运行的 Release 自包含输出
```

## 验证记录

用注入式测试脚本（已删除）在真实运行的本程序上验证过：

1. 按住左键静止 150 ms 以上按 W/A/S/D → 输出 ↑←↓→（扫描码 0x48/0x4B/0x50/0x4D，带 extended 标记），且前台 TextBox 里没有键入任何字母（原键被吞掉）
2. 按住左键拖动超过容差后按 W → 不产生方向键，W 正常输入
3. 快速点击后按 W → 不产生方向键，W 正常输入
4. 先松开左键再松开 W → 方向键按下/抬起成对发出，不粘键
5. 输入框（WinForms TextBox / RichTextBox）里按住左键静止后按 A → 光标左移一格并停在目标位置，不再跳回鼠标处（已修复：首次导航前补发左键抬起，并吞掉松开时的重复抬起）
6. 触发键设为空格时：按住空格 + A → 光标左移一格（发出 ↓0x41 ↓0x25 后成对抬起），文本框内容不变（空格被吞掉）；按住空格 + D → 光标右移一格；松开空格后按 D → 正常输入，不产生方向键；关闭鼠标触发后单靠按键触发同样生效

7. 安装包（Inno Setup 1.0.0）：静默安装到临时目录后 418 个文件齐全、`WASDNav.exe` FileVersion 为 1.0.0.0，启动正常；静默卸载后目录完全移除；未勾选「开机自启」时不会写入 HKCU Run 项
8. 裁剪 onnxruntime / DirectML 后启动正常（窗口与钩子均就绪）
