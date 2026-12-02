# Vibrance Studio

面向 Windows 11 的显卡色彩工具：用显卡驱动的公开接口自动切换 **NVIDIA 数字振动**，并在每台显示器上叠加 **可实时预览的伽马校正**。界面使用 WinUI 3（Windows App SDK 2.7 + .NET 10）重写，托盘常驻、开机自启、中文界面（英文资源待补）。

功能原型来自 [vibranceGUIx](https://github.com/M-ax/vibranceGUIx)（[juv/vibranceGUI](https://github.com/juv/vibranceGUI) 的独立分支）。本项目为独立实现：**不复制其源码或 `vibranceDLL.dll`**，NVIDIA 侧改为 x64 直接调用 NVAPI。

[![CI](https://github.com/cyk1009/vibrance-studio/actions/workflows/ci.yml/badge.svg)](https://github.com/cyk1009/vibrance-studio/actions/workflows/ci.yml)

![应用图标](docs/icon-preview.png)

## 界面预览

| 主页 | 伽马页 | 游戏档案 | 设置 |
| --- | --- | --- | --- |
| ![主页](docs/screenshots/home.png) | ![伽马](docs/screenshots/gamma.png) | ![游戏](docs/screenshots/games.png) | ![设置](docs/screenshots/settings.png) |

## 当前状态

| 阶段 | 内容 | 状态 |
| --- | --- | --- |
| P0 | 工程骨架、WinUI 3 外壳、托盘/单实例/自启注册、伽马数学与配置持久化 + 单元测试 | ✅ 已完成（WSL 测试 + Windows C#/XAML 编译通过） |
| P1 | 显示器枚举 / HDR 检测 / GDI 伽马引擎 / 基线恢复 | ✅ 已完成（实机 smoke test 通过） |
| P2 | 伽马页：曲线、实时渐变预览、每显示器设置 | ✅ 已实现（编译通过；UI 目视待你在 Windows 上确认） |
| P3 | NVAPI 数字振动、游戏档案自动切换、档案伽马 | ✅ 完成并实机验证 |
| P4 | 设置页接线、主题、伽马自动修复、自包含发布 | ✅ 已完成（英文资源待补） |

> 已通过「WSL 源码 + Windows SDK」的整份解决方案编译（0 warning / 0 error），并在本机 `Q24G4`（2560×1440@180Hz）上实测：
> 显示器枚举 + HDR 检测正确；`--gamma-test` 写入/读回/恢复 PASS；`--vibrance-test` 识别 RTX 4070 SUPER + 驱动 610.88，
> DVC 0–63 映射 50–100% 写入与还原 PASS。前台窗口监听实机验证：打开记事本 → 自动切到 100%，切回应用 → 恢复桌面 90%。
> WinUI 实机运行、托盘隐藏、单实例、恢复默认均已验证。
> 应用不能从 `\\wsl.localhost\...` 直接运行，需先复制到本地磁盘（见构建文档）。

## 功能规划

- **NVIDIA 数字振动**：x64 直连 `nvapi64.dll` 的 DVC 接口，按驱动实际范围取值，多显示器独立控制。
- **游戏档案**：按可执行文件匹配前台窗口，进入游戏自动套用游戏内振动与伽马，切走/退出恢复桌面值。
- **伽马**：每显示器亮度 / 对比度 / 主伽马 + RGB 三通道，曲线图与按当前 LUT 生成的「调整前/后」渐变条。
- **可靠性**：写入后读回校验、显示器事件后自动重放、退出与崩溃后恢复 Windows 基线。
- **托盘与启动**：关闭到托盘、`HKCU\...\Run` 开机自启（最小化启动）、单实例激活。
- **界面**：NavigationView + Mica、浅/深色跟随系统、中/英资源（P4）。

明确不做：AMD/Intel 饱和度、分辨率切换、全局热键、自定义 LUT、MSIX/安装包、Windows 10 支持。

## 工程结构

```
src/VibranceStudio.Core      net10.0，纯逻辑 + P/Invoke（可在 Linux 编译与测试）
src/VibranceStudio.App       net10.0-windows10.0.26100.0，WinUI 3 外壳（须在 Windows 构建）
tests/VibranceStudio.Core.Tests   xUnit；当前 39 个用例
tools/VibranceStudio.SmokeTest    硬件自检控制台（后续阶段扩展）
scripts/                     构建、环境、图标、XAML 校验脚本
docs/                        构建、架构、验收文档
```

## 快速开始

### 1. Linux / WSL：编译并运行单元测试

```bash
scripts/install-wsl-sdk.sh      # 把 .NET 10 SDK 装到工作区内的 .tools/，无需 root
source scripts/dev-env.sh
dotnet test tests/VibranceStudio.Core.Tests
python3 scripts/validate-xaml.py
```

> WSL 镜像缺少 `libicu` 时，`scripts/dev-env.sh` 会自动设置 `DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1`。

### 2. 自包含发布（本地磁盘）

```powershell
# 从 WSL 源码复制并发布到本地磁盘（会复制 Windows .NET SDK 到同目录）
.\scripts\publish-local.ps1 `
    -RepoSource '\\wsl.localhost\Ubuntu\home\<you>\vibrance-studio' `
    -SdkSource  '\\wsl.localhost\Ubuntu\home\<you>\.tools\win-dotnet'

# 产物（默认在 $env:USERPROFILE\vibrance-studio-build）
$env:USERPROFILE\vibrance-studio-build\dist\win-x64\VibranceStudio.exe
$env:USERPROFILE\vibrance-studio-build\VibranceStudio-Release-win-x64.zip   # 免安装 zip
$env:USERPROFILE\vibrance-studio-build\installer\VibranceStudio-Setup-1.0.3.exe  # 安装包
```

### 3. Windows：常规构建

```powershell
winget install --id Microsoft.DotNet.SDK.10 --exact   # 只需一次
.\scripts\build-windows.ps1                            # 或 -Publish 生成自包含包
.\scripts\run-smoke.ps1                                # 硬件自检
```

WinUI 3 的 XAML 编译器只在 Windows 上可用，因此 App 无法在 WSL 中直接构建；`scripts/validate-xaml.py` 用于在 Linux 侧提前发现 XAML 结构错误。若想先在 WSL 内做编译检查，见 `scripts/verify-windows-from-wsl.sh`（需要把 Windows 版 .NET SDK 解压到 `.tools/win-dotnet`）。

## 文档

- [构建与故障排查](docs/BUILD.md)
- [架构说明](docs/ARCHITECTURE.md)
- [验收清单](docs/ACCEPTANCE.md)
- [伽马实现与限制](docs/GAMMA.md)

## 已知限制

- NVIDIA 伽马使用未公开的 `NvAPI_DISP_SetTargetGammaCorrection`（NVIDIA 控制面板同路径），驱动更新可能改变行为；不可用时自动回退 `SetDeviceGammaRamp`。
- 伽马只在 SDR 下可靠；HDR / Windows 11 自动颜色管理（ACM）下行为未定义，应用会探测并默认拒绝写入。
- 显示器模式切换、驱动重置、锁屏后系统会重置 ramp，应用会在这些事件后重放。
- 数字振动仅支持由 NVIDIA GPU 驱动的显示器；Intel 不提供公开接口。
- UWP / Game Pass 游戏由 `ApplicationFrameHost` 托管，只能按进程名回退匹配。

## 致谢

- 功能原型：[vibranceGUIx](https://github.com/M-ax/vibranceGUIx)、[vibranceGUI](https://github.com/juv/vibranceGUI)
- NVAPI 接口编号参考了公开的 NVAPI 文档与社区封装（NvAPIWrapper、AutoHotkey NvAPI 类），未复制其代码。

本项目采用 [MIT License](LICENSE)。
