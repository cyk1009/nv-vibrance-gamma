# Vibrance Studio v1.0.0

WinUI 3 重写的 Windows 11 显卡色彩工具：自动切换 **NVIDIA 数字振动**，并为每台显示器叠加 **可实时预览的伽马校正**。游戏进入前台时套用档案设置，切回桌面时恢复。

## 功能

- **NVIDIA 数字振动**：x64 直接调用 NVAPI DVC 接口，按驱动实际范围（0–63）映射为 50%–100%，支持多显示器
- **每显示器伽马**：亮度 / 对比度 / 主伽马 + RGB 三通道，写后读回校验，失败自动回滚
- **曲线与预览**：实时响应曲线 + 按 LUT 逐像素生成的「调整前 / 调整后」渐变条
- **游戏档案**：按可执行文件路径匹配前台窗口（提权游戏回退窗口标题），每个档案可覆盖振动与伽马，退出/切走自动恢复桌面
- **托盘与启动**：关闭到托盘、开机自启（HKCU Run）、单实例、全局热键 `Ctrl+Alt+V`（可在设置中更换/关闭）
- **可靠性**：伽马基线持久化、显示器事件后重放、可选 5 秒自动修复、HDR/ACM 探测与提示
- **界面**：Mica、NavigationView、浅/深色主题；应用界面为中文（英文资源待补）

## 系统要求

- Windows 11 x64（Windows App SDK 2.7 / .NET 10，自包含，无需单独安装 .NET）
- NVIDIA 显卡及驱动（数字振动）；伽马功能不依赖 GPU 厂商

## 下载

| 文件 | 说明 |
| --- | --- |
| `VibranceStudio-Setup-1.0.0.exe` | 安装包：按用户安装到 `%LOCALAPPDATA%\Programs\VibranceStudio`，可选桌面快捷方式与登录自启，卸载保留设置 |
| `VibranceStudio-Release-win-x64.zip` | 免安装包：解压后运行 `VibranceStudio.exe` |
| `SHA256SUMS.txt` | 校验和 |

> 安装包未签名，SmartScreen 可能提示未知发布者；请用 SHA256 校验后运行。

## 已知限制

- `SetDeviceGammaRamp` 仅在 SDR 下有效；HDR / Windows 11 自动颜色管理（ACM）下行为未定义，应用默认拒绝写入并提示。
- 数字振动仅支持由 NVIDIA GPU 驱动的显示器。
- UWP / Game Pass 游戏由 `ApplicationFrameHost` 托管，主要依赖窗口标题回退匹配。
- 应用界面目前仅中文；安装器支持中/英。

## 校验和

```text
5d2bb1abca6b2270fece6522d2696ec34d1d1738fd1ddf190c093564165c9d28  VibranceStudio-Release-win-x64.zip
89e2c1cd0cee9265effee2f0f53480c1ce0551f386e3c7fbadac87478b883661  VibranceStudio-Setup-1.0.0.exe
```
