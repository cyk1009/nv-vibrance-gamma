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
- [ ] **UI 目视验收**（需在 Windows 本地磁盘运行，见下）
- [ ] 显示器切换立即生效，曲线与渐变条随参数实时变化
- [ ] 滑块拖动流畅（去抖 80 ms），键盘微调可用
- [ ] 「恢复 Windows 默认」写回基线
- [ ] HDR/ACM 显示器显示警告并阻止写入（除非开启强制）
- [ ] 退出应用后显示器恢复基线
- [ ] 重启应用后设置保留

## P3（振动与档案）

- [ ] 检测到 RTX 4070 SUPER，显示驱动版本与可控制显示器
- [ ] 桌面振动级别与 NVIDIA 控制面板百分比一致
- [ ] 添加任意 exe 档案后，切换到该窗口 300 ms 内生效；切走恢复
- [ ] 档案伽马覆盖生效；无覆盖时使用桌面伽马
- [ ] 退出应用后振动恢复桌面值
- [ ] 托盘暂停时，切换窗口不改变任何设置

## P4（设置、本地化、收尾）

- [ ] 设置页所有开关持久化并即时生效（自启、关闭到托盘、自动修复、HDR 强制）
- [ ] 中/英切换（重启后生效），浅/深色跟随系统
- [ ] 首次运行提示与错误 InfoBar 文案完整
- [ ] 旧版 `%APPDATA%\vibranceGUI` 档案可导入且原文件不变
- [ ] 日志滚动、崩溃不丢配置

## 通用

- [ ] 全程无管理员权限要求
- [ ] 只写 `%LOCALAPPDATA%\VibranceStudio\` 与 `HKCU\...\Run`
- [ ] 125% / 150% / 175% DPI 下布局正常
- [ ] 键盘可完成全部主要操作，控件有 AutomationProperties
