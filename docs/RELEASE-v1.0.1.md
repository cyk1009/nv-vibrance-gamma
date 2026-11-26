# Vibrance Studio v1.0.1

修复 v1.0.0 之后发现的稳定性与自动化问题，功能范围不变。

## 相对 v1.0.0 的修复

- **「浏览 exe」闪退**：WinRT `FileOpenPicker` 在非打包 WinUI 中抛 `E_FAIL` 导致进程崩溃，改为 Win32 `GetOpenFileNameW`
- **新建档案默认振动 100%**：改为 **50%（驱动默认）**
- **修改档案数值不生效**：编辑正在生效的档案会立即重新套用；切换回游戏时也使用新值
- **切回桌面伽马不恢复**：桌面伽马为中性时也会写回 Windows 基线
- **档案开关串行/闪退**：切换某一行不再重建整个列表，也不会改到相邻档案
- **外部修改 `profiles.json` 不生效**：新增文件监听（500ms 去抖），外部删除/禁用当前档案会立即恢复桌面
- **切屏不触发**：增加 1.5 秒前台窗口轮询与虚拟桌面切换事件（Alt+Tab / Alt+Shift+Tab 已实测）
- **标题栏「自动/暂停」开关点不动**：重新划分拖动区，开关可点击并与暂停联动
- **快捷键设置入口**：设置页可选 关闭 / Ctrl+Alt+V / Ctrl+Alt+G，立即生效
- **数值输入框**：档案编辑对话框的振动与伽马支持直接输入
- **提权游戏匹配回退**：无法读取进程路径时按窗口标题匹配

## 系统要求

- Windows 11 x64，自包含（无需单独安装 .NET）
- NVIDIA 显卡及驱动（数字振动）；伽马不依赖 GPU 厂商

## 下载

| 文件 | 说明 |
| --- | --- |
| `VibranceStudio-Setup-1.0.1.exe` | 安装包：按用户安装，可选桌面快捷方式与登录自启，卸载保留设置 |
| `VibranceStudio-Release-win-x64.zip` | 免安装包：解压后运行 `VibranceStudio.exe` |
| `SHA256SUMS.txt` | 校验和 |

## 校验和

```text
984bb82114a316f49863c3b72820c5202ed4289e9a8c7b00df08a0faec3f5408  VibranceStudio-Release-win-x64.zip
a58fe398798ad83cf12fe7c3572f36375078093db559c7f5eacc1aafc9808f50  VibranceStudio-Setup-1.0.1.exe
```

## 已知限制

- `SetDeviceGammaRamp` 仅在 SDR 有效；HDR/ACM 下行为未定义，应用会提示并默认拒绝写入
- 数字振动仅支持 NVIDIA GPU 驱动的显示器
- 应用界面目前仅中文（安装器支持中/英）
- KVM/显示器输入源切换时 Windows 前台窗口不变，软件无法感知
