# Vibrance Studio v1.0.4

伽马回到最初的 Windows GDI 方案，并精简了设置页。

## 变更

- **伽马回退到 Windows GDI**：重新使用 `SetDeviceGammaRamp` / `GetDeviceGammaRamp`，保留写后读回校验、失败回滚、5 秒自动修复与基线恢复。已移除未公开的 NVIDIA NVAPI 伽马路径
- **移除设置页重复的「切屏时自动调整颜色与伽马」总开关**：暂停仍由标题栏「自动/暂停」、托盘菜单和全局热键控制
- **保留「仅在游戏完全退出后恢复」**：切到桌面时保持游戏颜色，游戏进程退出后恢复
- 移除设置页残留的冗余控件与说明

## 验证

- 79 个单元测试通过，Windows 编译 0 warning / 0 error
- 实机确认设置页只剩「仅在游戏完全退出后恢复」
- 伽马页写回/恢复走 GDI，读回校验正常

## 系统要求

- Windows 11 x64，自包含（无需单独安装 .NET）
- NVIDIA 显卡及驱动（数字振动）；伽马不依赖 GPU 厂商

## 下载

| 文件 | 说明 |
| --- | --- |
| `VibranceStudio-Setup-1.0.4.exe` | 安装包：按用户安装，可选桌面快捷方式与登录自启，卸载保留设置 |
| `VibranceStudio-Release-win-x64.zip` | 免安装包：解压后运行 `VibranceStudio.exe` |
| `SHA256SUMS.txt` | 校验和 |

## 校验和

```text
ba275c460ab05eea0198ac5827649dca2f7a67cf6630e624843cbce4db2bb445  VibranceStudio-Release-win-x64.zip
1b6828953b3c0547fdbe1f0e6e3d63d02f05571a03bfc1ab50ad5459a23c8186  VibranceStudio-Setup-1.0.4.exe
```

## 已知限制

- `SetDeviceGammaRamp` 仅在 SDR 下可靠；HDR / Windows 11 自动颜色管理（ACM）下行为未定义，应用会探测并默认拒绝写入
- 数字振动仅支持 NVIDIA GPU 驱动的显示器
- 应用界面目前仅中文（安装器支持中/英）
- KVM/显示器输入源切换时 Windows 前台窗口不变，软件无法感知
