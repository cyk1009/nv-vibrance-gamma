# Vibrance Studio v1.0.3

修复切屏/显示拓扑变化后伽马或数字振动偶尔失效的问题。

## 修复

- **切屏后不再丢失游戏档案**：显示模式/拓扑变化时，旧逻辑只重放桌面伽马，随后 `Reevaluate` 因为档案未变而直接返回，导致活动档案被桌面值覆盖，数字振动也没有重放
- **重新枚举 NVAPI 显示器**：显示器重连或模式切换后句柄可能失效，现在会刷新设备映射再写入
- **按当前状态重放**：有活动档案时重写该档案的振动 + 伽马；没有档案时重放桌面值
- **后台返回时重放**：开启「仅在游戏完全退出后恢复」时，从后台切回游戏会重新套用档案（游戏可能已重置 ramp）

## 验证

- Notepad 档案 80%，驱动 level 38
- 用 `--vibrance-set 50` 把驱动 DVC 强制重置为 level 0
- 广播 `WM_DISPLAYCHANGE` 后日志 `Re-applied profile 'Notepad' after display change.`，level 恢复 38
- 桌面状态同样会重放振动 + 伽马
- 79 个单元测试通过，Windows 编译 0 warning

## 系统要求

- Windows 11 x64，自包含（无需单独安装 .NET）
- NVIDIA 显卡及驱动（数字振动）；伽马不依赖 GPU 厂商

## 下载

| 文件 | 说明 |
| --- | --- |
| `VibranceStudio-Setup-1.0.3.exe` | 安装包：按用户安装，可选桌面快捷方式与登录自启，卸载保留设置 |
| `VibranceStudio-Release-win-x64.zip` | 免安装包：解压后运行 `VibranceStudio.exe` |
| `SHA256SUMS.txt` | 校验和 |

## 校验和

```text
fbd607fc8930250de177483f8644f4676e94fad4fbf56cb792ee103cd87650ae  VibranceStudio-Release-win-x64.zip
c949ec185e3e94e4c9d11265452e3a398b0a296349ea7f0df3e7992e7f2ef025  VibranceStudio-Setup-1.0.3.exe
```

## 已知限制

- `SetDeviceGammaRamp` 仅在 SDR 有效；HDR/ACM 下行为未定义，应用会提示并默认拒绝写入
- 数字振动仅支持 NVIDIA GPU 驱动的显示器
- 应用界面目前仅中文（安装器支持中/英）
- KVM/显示器输入源切换时 Windows 前台窗口不变，软件无法感知
- 应用异常退出时不会主动恢复颜色；下次正常启动按桌面设置处理
