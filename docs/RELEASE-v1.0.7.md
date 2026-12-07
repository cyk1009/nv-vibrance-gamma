# NV数字亮丽+伽马值调整 v1.0.7

项目正式更名，并包含标题栏色彩效果总开关、设置页精简与状态修复。

## 更名

| 项目 | 新名称 |
| --- | --- |
| 应用/安装器显示名 | **NV数字亮丽+伽马值调整** |
| 程序 | `NvVibranceGamma.exe` |
| 数据目录 | `%LOCALAPPDATA%\NvVibranceGamma` |
| 安装目录 | `%LOCALAPPDATA%\Programs\NvVibranceGamma` |
| 仓库 | `cyk1009/nv-vibrance-gamma` |

### 从旧版迁移

- 首次启动会自动把旧数据目录 `%LOCALAPPDATA%\VibranceStudio` 中的
  `settings.json`、`profiles.json`、`gamma-baseline.json` 复制到新目录
- 不覆盖新目录已有文件，不删除旧目录
- 旧的开机自启注册项会被清理；如果设置里开启了自启，会以新程序名重新注册
- 安装器使用新的 AppId：请先卸载旧版 **Vibrance Studio**，再安装本版本
- 新旧程序使用不同单实例标识；若旧版仍在运行，新版会提示先退出旧版

## 功能变更

- **标题栏「效果 / 默认」总开关**
  - 关闭：数字振动回驱动默认 50%、伽马回 Windows 基线、暂停自动切换
  - 打开：重新套用游戏档案或桌面设置
  - 托盘与全局热键同步
- **移除设置页「自动切换」分区**及「仅游戏完全退出后恢复」选项；切出游戏立即恢复桌面
- 从托盘恢复窗口后，状态胶囊不再残留「已从通知区域恢复」

## 验证

- 75 个单元测试通过，Windows 编译 0 warning / 0 error
- 旧数据迁移实测：新目录生成 settings/profiles/gamma-baseline，旧目录保留
- 旧启动项清理后新 Run 值为空（当前未开启自启）
- 标题栏、托盘、安装器、快捷方式显示新名称

## 系统要求

- Windows 11 x64，自包含（无需单独安装 .NET）
- NVIDIA 显卡及驱动（数字振动）；伽马不依赖 GPU 厂商

## 下载

| 文件 | 说明 |
| --- | --- |
| `NvVibranceGamma-Setup-1.0.7.exe` | 安装包：按用户安装，可选桌面快捷方式与登录自启，卸载保留设置 |
| `NvVibranceGamma-Release-win-x64.zip` | 免安装包：解压后运行 `NvVibranceGamma.exe` |
| `SHA256SUMS.txt` | 校验和 |

## 校验和

```text
bdf6b1c5842009d88260f9d79b4e4b28501c272564c445acfab05f62fac80ca5  NvVibranceGamma-Release-win-x64.zip
3e9256272ca255f8d9b1d489d9befd3e2e253ffbe2be0d4b0b38748e1b1eaace  NvVibranceGamma-Setup-1.0.7.exe
```

## 已知限制

- `SetDeviceGammaRamp` 仅在 SDR 下可靠；HDR / Windows 11 自动颜色管理（ACM）下行为未定义，应用会探测并默认拒绝写入
- 数字振动仅支持 NVIDIA GPU 驱动的显示器
- 应用界面目前仅中文（安装器支持中/英）
- KVM/显示器输入源切换时 Windows 前台窗口不变，软件无法感知
