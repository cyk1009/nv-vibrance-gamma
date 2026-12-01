# 验收清单

## P0（骨架）

### Linux / WSL

- [x] `scripts/install-wsl-sdk.sh` 安装 SDK 到工作区 `.tools/`
- [x] `dotnet build src/VibranceStudio.Core` 0 warning / 0 error
- [x] `dotnet test tests/VibranceStudio.Core.Tests` 39/39 通过
- [x] `python3 scripts/validate-xaml.py` 无 ERROR
- [x] `AppIcon.ico` 生成且 `file` 识别为 7 个尺寸的 32bpp 图标

### Windows（待你执行一次）

- [ ] `winget install --id Microsoft.DotNet.SDK.10 --exact` 成功，`dotnet --version` 为 10.0.x
- [x] App 的 C# + XAML 编译通过（`scripts/verify-windows-from-wsl.sh`，0 warning / 0 error，框架依赖模式）
- [ ] `.\scripts\build-windows.ps1` 构建成功（App + Core + Tests + SmokeTest）
- [ ] `.\scripts\build-windows.ps1 -Publish` 生成自包含包并在真实 Windows 磁盘运行（`mt.exe` 步骤无法跨 9p 完成）
- [ ] 启动 `VibranceStudio.exe`：出现主窗口、标题栏、NavigationView 五项、Mica 背景
- [ ] 通知区域出现图标，右键有「打开 / 暂停自动切换 / 退出」
- [ ] 关闭窗口 → 隐藏到托盘；托盘「打开」恢复；「退出」进程结束
- [ ] 双击 exe 第二次 → 不产生新进程，已有窗口被激活
- [ ] 标题栏开关可在「自动 / 暂停」间切换，托盘提示文字同步
- [ ] `%LOCALAPPDATA%\VibranceStudio\settings.json` 与 `logs\app.log` 生成

## P1（显示器与伽马内核）

- [x] `--list-displays`：识别 `Q24G4`（AOC），2560×1440 @ 180 Hz，主屏，`SDR（支持高级颜色）`，monitor path 正确
- [x] `--gamma-test`：基线读取 → 应用 gamma 1.2 + 亮度 5 → 读回逐项一致 → 恢复基线，PASS
- [x] `GammaService` 单元测试覆盖：HDR 跳过、读回失败回滚、禁用恢复、基线跨实例复用（57/57 通过）
- [ ] 拔插显示器 / 改变分辨率后由 UI 自动刷新（已接 `WM_DISPLAYCHANGE`，待 UI 实机确认）

## P2（伽马界面）

- [x] 伽马页已实现：显示器下拉、6 个参数滑块、RGB 展开区、曲线控件、LUT 渐变预览、恢复默认
- [x] C# + XAML 编译通过（0 warning / 0 error）
- [x] **UI 目视验收**：主页/伽马页渲染正常，显示器选择、滑块、曲线、LUT 渐变预览、恢复默认、关闭到托盘、单实例均已实机确认
- [ ] 显示器切换立即生效，曲线与渐变条随参数实时变化
- [ ] 滑块拖动流畅（去抖 80 ms），键盘微调可用
- [ ] 「恢复 Windows 默认」写回基线
- [ ] HDR/ACM 显示器显示警告并阻止写入（除非开启强制）
- [ ] 退出应用后显示器恢复基线
- [ ] 重启应用后设置保留

## P3（振动与档案）

- [x] `--vibrance-test`：识别 RTX 4070 SUPER、驱动 610.88、1 台可控显示器（`\\.\DISPLAY1`）
- [x] DVC 真实范围 0–63 → UI 50–100%；设置 80% → level 38 → 读回一致 → 还原 90%（level 50）PASS
- [x] 桌面振动值已恢复到最初读取的 90%（level 50），未留在测试值
- [x] 档案 UI：添加（运行中进程 / 文件选择）、编辑（名称/振动/启用/伽马覆盖）、删除
- [x] 前台窗口监听 + 自动切换实机验证：Notepad 前台 → 振动 100%（level 63），切回应用 → 恢复桌面 90%（level 50）
- [x] 修复 `SKIPOWNPROCESS` 导致切回自身不恢复的问题
- [x] 首次运行只采纳当前振动值、不写驱动（避免覆盖你的 90%），已验证日志 `Adopted ... (90%, level 50)`
- [x] 档案伽马覆盖代码路径已接通（编辑对话框可设伽马/开关覆盖），待用真实游戏确认
- [ ] 退出应用后振动恢复桌面值（已实现于 AutomationService.Dispose，待用托盘「退出」确认）
- [x] 切回桌面时伽马恢复：Notepad 档案 γ1.5 生效（midtone 161%）→ 切回应用后 identity=True
- [x] 编辑对话框提供数字输入框（振动 60、伽马 1.5 双向同步）
- [ ] 托盘暂停时，切换窗口不改变任何设置（已接线，待目视确认）

## 稳定性修复（2026-11-26）

- [x] 修复「浏览 exe」崩溃：WinRT FileOpenPicker 在非打包应用抛出 E_FAIL（combase 0x80004005）
      导致进程闪退；改为 Win32 `GetOpenFileNameW`，实测浏览后可正常取消且进程存活
- [x] 新建档案默认数字振动 50%（驱动默认），而不是 100%
- [x] 修改档案数值后立即生效（若该档案正前台）或下次前台切换时生效（实测 80% → level 38）
- [x] 切回桌面时振动与伽马都恢复（γ1.5 → identity）
- [x] 设置页新增「暂停快捷键」入口（关闭 / Ctrl+Alt+V / Ctrl+Alt+G，立即生效）
- [x] 修复切换档案「开/关」串到另一行：切换不再重建列表，仅增删改后刷新；
      关闭正在生效的档案会立即恢复桌面（实测 Tarkov=On、QQ=Off，互不影响）
- [x] 提权游戏无法读取进程路径时，回退按窗口标题匹配档案

## 显示拓扑变化重放（2026-12-01）

- [x] 拓扑变化/驱动重置后先刷新 NVAPI 显示器句柄，再重放**当前状态**（活动档案或桌面），不再用桌面值覆盖活动档案
- [x] 实测：Notepad 档案 80%（level 38）激活后，用 `--vibrance-set 50` 把驱动 DVC 重置为 level 0
- [x] 广播 `WM_DISPLAYCHANGE` 后日志 `Re-applied profile 'Notepad' after display change.`，level 恢复 38
- [x] 桌面状态同样重放（振动 + 伽马），无需重新切换档案

## 自动切换策略（2026-11-30）

- [x] 设置页「切屏时自动调整颜色与伽马」总开关：关闭即暂停并恢复桌面，标题栏开关/托盘同步
- [x] 设置页「仅在游戏完全退出后恢复」：默认关闭，保持旧行为
- [x] 实测（Notepad 档案 80%）：聚焦后 level 38；切到应用后日志 `Keeping game colours until the game process exits`，level 保持 38
- [x] 结束 Notepad 进程后 1 秒内 `Game process ... exited` + `Restored desktop colour settings`，level 回到 0
- [x] 关闭总开关后 settings.automation.enabled=false、标题栏切到「暂停」；再开启恢复
- [x] 关闭「退出后恢复」开关立即写回 false，行为回到切走即恢复
- [ ] 多游戏同时运行时的档案切换（逻辑已实现，待真实游戏验证）

## P4（设置、本地化、收尾）

- [x] 设置页接线：后端偏好、开机自启（HKCU Run）、启动最小化、关闭到托盘、自动修复伽马、HDR 强制、主题
- [x] 自动修复：5 秒校验 ramp，被覆盖时重放
- [x] 主题：跟随系统 / 浅色 / 深色，立即生效并记忆
- [x] 打开日志文件夹、重置全部设置
- [x] 全局热键 `Ctrl+Alt+V` 暂停/恢复自动切换
- [x] 托盘气泡：后端不可用时启动提示
- [x] Inno Setup 安装包脚本与编译产物（按用户安装、可选自启、卸载保留设置）
- [ ] 中/英资源切换（当前仅中文资源，英文待补）
- [ ] 旧版 `%APPDATA%\vibranceGUI` 档案导入
- [x] 自包含发布包实机运行确认（234 MB，`<build dir>\VibranceStudio-Release-win-x64.zip`）

## 通用

- [ ] 全程无管理员权限要求
- [ ] 只写 `%LOCALAPPDATA%\VibranceStudio\` 与 `HKCU\...\Run`
- [ ] 125% / 150% / 175% DPI 下布局正常
- [ ] 键盘可完成全部主要操作，控件有 AutomationProperties
