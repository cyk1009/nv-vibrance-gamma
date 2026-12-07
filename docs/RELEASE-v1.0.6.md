# Vibrance Studio v1.0.6

标题栏开关改为色彩效果总开关，并精简设置页。

## 变更

- **色彩效果总开关（标题栏「效果 / 默认」）**
  - 关闭：数字振动恢复 NVIDIA 驱动默认 **50%**，伽马写回 Windows 基线，并暂停自动切换
  - 打开：按当前前台窗口重新套用游戏档案；没有游戏时应用桌面设置
  - 托盘菜单同步为「关闭色彩效果（恢复默认）」，全局热键同样生效
- **移除设置页「自动切换」分区**
  - 删除「仅在游戏完全退出后恢复」选项及对应的进程退出跟踪
  - 现在切出游戏会立即恢复桌面颜色
- **状态胶囊修复**：从托盘恢复窗口后不再残留「已从通知区域恢复」，始终显示真实状态
- 设置页「暂停快捷键」说明改为开关色彩效果

## 验证

- 伽马 1.5（midtone 161%）→ 关闭效果 → identity 128% → 打开 → 161%
- 75 个单元测试通过，Windows 编译 0 warning / 0 error
- 设置页与标题栏截图已更新

## 系统要求

- Windows 11 x64，自包含（无需单独安装 .NET）
- NVIDIA 显卡及驱动（数字振动）；伽马不依赖 GPU 厂商

## 下载

| 文件 | 说明 |
| --- | --- |
| `VibranceStudio-Setup-1.0.6.exe` | 安装包：按用户安装，可选桌面快捷方式与登录自启，卸载保留设置 |
| `VibranceStudio-Release-win-x64.zip` | 免安装包：解压后运行 `VibranceStudio.exe` |
| `SHA256SUMS.txt` | 校验和 |

## 校验和

```text
1692e91a1880f2246d6feb1ea29e33bd94b1ec5addad957f2c40499849297710  VibranceStudio-Release-win-x64.zip
0c4b64595d0e7334efac2987215f477355b61c8e4d01ea947a5208789fdeb5c8  VibranceStudio-Setup-1.0.6.exe
```

## 已知限制

- `SetDeviceGammaRamp` 仅在 SDR 下可靠；HDR / Windows 11 自动颜色管理（ACM）下行为未定义，应用会探测并默认拒绝写入
- 数字振动仅支持 NVIDIA GPU 驱动的显示器
- 应用界面目前仅中文（安装器支持中/英）
- KVM/显示器输入源切换时 Windows 前台窗口不变，软件无法感知
