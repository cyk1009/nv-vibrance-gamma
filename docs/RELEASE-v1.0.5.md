# Vibrance Studio v1.0.5

伽马页新增只读的显示器原生伽马信息。

## 新增

- 伽马页显示器下拉框显示 EDID 原生伽马，例如
  `2560×1440 @ 60 Hz · SDR（支持高级颜色）· 原生伽马 2.20（EDID）`
- 读取 EDID 第 `0x17` 字节：`gamma = (byte + 100) / 100`
- `0x00` / `0xFF` 表示 EDID 未声明，界面不显示该段
- 只做展示，不改变伽马写入；程序默认伽马 1.0 表示不额外校正

## 验证

- 本机 Q24G4：EDID 伽马 **2.20**，界面与 smoke 测试一致
- 79 个单元测试通过，Windows 编译 0 warning / 0 error
- 伽马仍使用 Windows GDI 方案（写后读回校验、失败回滚、自动修复）

## 系统要求

- Windows 11 x64，自包含（无需单独安装 .NET）
- NVIDIA 显卡及驱动（数字振动）；伽马不依赖 GPU 厂商

## 下载

| 文件 | 说明 |
| --- | --- |
| `VibranceStudio-Setup-1.0.5.exe` | 安装包：按用户安装，可选桌面快捷方式与登录自启，卸载保留设置 |
| `VibranceStudio-Release-win-x64.zip` | 免安装包：解压后运行 `VibranceStudio.exe` |
| `SHA256SUMS.txt` | 校验和 |

## 校验和

```text
26af63fa0127cbc0eac4223eaad020e93ce916b99ebba02b3d13ab10eaab0896  VibranceStudio-Release-win-x64.zip
c5fa50cb728d1d0af97d12e2988887282636e00501e376e5149c11f92bc298db  VibranceStudio-Setup-1.0.5.exe
```

## 已知限制

- `SetDeviceGammaRamp` 仅在 SDR 下可靠；HDR / Windows 11 自动颜色管理（ACM）下行为未定义，应用会探测并默认拒绝写入
- 数字振动仅支持 NVIDIA GPU 驱动的显示器
- 应用界面目前仅中文（安装器支持中/英）
- KVM/显示器输入源切换时 Windows 前台窗口不变，软件无法感知
