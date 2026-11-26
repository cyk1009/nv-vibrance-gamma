# 第三方与致谢

## 功能原型

- **vibranceGUIx** — https://github.com/M-ax/vibranceGUIx
- **vibranceGUI**（原始项目）— https://github.com/juv/vibranceGUI
- 原始 NVIDIA 工作：juvlarN；原始 AMD 工作：juRiiir3

本项目为独立实现：仅参考其公开行为与界面结构，**未复制**其源码、资源或 `vibranceDLL.dll`。

## 接口与文档参考

- NVIDIA NVAPI 公开文档（Display / DVC 接口）
- 社区对 NVAPI 接口编号的公开整理（NvAPIWrapper、AutoHotkey NvAPI 类）——仅参考函数 ID 与结构布局，未复制代码
- Microsoft Learn：`SetDeviceGammaRamp`、`DisplayConfigGetDeviceInfo`、Windows App SDK、WinUI 3 文档

## NuGet 依赖

| 包 | 用途 |
| --- | --- |
| `Microsoft.WindowsAppSDK.WinUI` / `.Runtime` 2.7.0 | WinUI 3 / 窗口 / Mica / 自包含运行时 |
| `Microsoft.Windows.SDK.BuildTools` 10.0.26100.x | Windows SDK 构建工具 |
| `CommunityToolkit.Mvvm` 8.4.2 | MVVM |
| `xunit` / `Microsoft.NET.Test.Sdk` | 单元测试 |

各依赖按其自身许可证分发。

## 许可证

本项目采用 [MIT License](LICENSE)。
