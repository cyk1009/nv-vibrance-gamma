# 伽马实现与限制

## 参数与公式

| 参数 | 范围 | 默认 | 含义 |
| --- | --- | --- | --- |
| `Brightness` | −50 … +50 | 0 | 加性偏移，换算为 `±0.5` 的归一化偏移（`value/100*0.5`） |
| `Contrast` | 0 … 200 | 100 | 围绕 0.5 中点的线性缩放（`value/100`） |
| `Gamma` | 0.5 … 3.0 | 1.0 | 主伽马，`out = y^(1/γ)`；>1 提亮中间调 |
| `RedGamma`/`GreenGamma`/`BlueGamma` | 0.5 … 3.0 | 1.0 | 通道伽马，与主伽马相乘；有效值夹在 0.2 … 9.0 |

```
y  = clamp((x - 0.5) * Contrast/100 + 0.5 + Brightness/100 * 0.5, 0, 1)
out = clamp(y ^ (1 / (Gamma * ChannelGamma)), 0, 1)
ramp[i] = round(out * 65535)
```

默认参数必须得到精确恒等 ramp（`i * 257`），单元测试已覆盖。

## 显示器原生伽马（EDID）

伽马页显示器下拉框会显示 EDID 中的原生伽马（通常 2.20）。读取方式：

- 由 `DISPLAYCONFIG_TARGET_DEVICE_NAME.monitorDevicePath` 拼出
  `HKLM\SYSTEM\CurrentControlSet\Enum\...\Device Parameters`
- 读取 `EDID` 二进制值的第 `0x17` 字节：`gamma = (byte + 100) / 100`
- `0x00` 或 `0xFF` 视为未声明，界面不显示

这只影响显示信息，不改变写入的 ramp；应用默认伽马 1.0 表示在显示器原生伽马上不做额外校正。

## 写入方式

- 每台显示器一个 GDI DC：`CreateDC("DISPLAY", deviceName, NULL, NULL)`，`deviceName` 形如 `\\.\DISPLAY1`。
- `SetDeviceGammaRamp(dc, ushort[768])`，随后 `GetDeviceGammaRamp` 读回逐项比对。
- 退出、禁用、暂停、切换档案时写回基线 ramp。

## 生命周期

| 时机 | 行为 |
| --- | --- |
| 应用启动 | 读取每显示器当前 ramp 作为基线（内存 + `gamma-baseline.json`） |
| 应用伽马 | 写 ramp → 读回校验 → 失败回滚并上报 |
| 显示器事件（`WM_DISPLAYCHANGE`/`WM_DEVICECHANGE`） | 刷新显示器列表并重放当前设置 |
| 会话解锁 | 重放（部分驱动在锁屏时重置 ramp） |
| 正常退出 | `RestoreAll()` 写回基线 |
| 崩溃后启动 | 若 `gamma-baseline.json` 存在且伽马功能关闭，则尝试恢复基线 |
| 可选自动修复 | 每 5 s 比对 ramp 哈希，漂移时重放（默认关闭） |

## 已知限制

1. **HDR / 高级颜色**：微软文档明确 `SetDeviceGammaRamp` 在 HDR 模式下行为未定义。应用通过 `DisplayConfigGetDeviceInfo(DISPLAYCONFIG_DEVICE_INFO_GET_ADVANCED_COLOR_INFO)` 检测 `advancedColorEnabled`，默认拒绝写入；设置项可强制尝试。
2. **Windows 11 ACM**：自动颜色管理开启时 `advancedColorEnabled` 也可能为 1（SDR），因此界面提示为「高级颜色」而非「HDR」。
3. **驱启发式**：驱动可能静默拒绝「不可读」的 ramp（返回 TRUE 但不生效），只能靠读回校验发现。
4. **重置时机**：分辨率/刷新率切换、显示器插拔、驱动重启、远程会话切换都会重置 ramp，依赖事件重放。
5. **夜间模式冲突**：Windows 夜间模式同样使用 gamma ramp；同时开启时后写入者生效，自动修复会造成互相覆盖，默认关闭。
6. **虚拟/远程显示器**：部分虚拟显示器（如 USB Mobile Monitor）或 RDP 会话不支持硬件 ramp，应用按显示器单独提示，不影响其他屏。
7. **仅 SDR 桌面**：全屏独占游戏若自行设置 gamma，行为由游戏决定；本工具影响的是桌面输出。

## 为什么不用 DXGI `SetGammaControl`

`IDXGIOutput::SetGammaControl` 需要取得输出所有权且驱动支持不稳定（`DXGI_GAMMA_CONTROL_CAPABILITIES` 常为 0 个控制点）。GDI ramp 是 f.lux 等成熟工具的实际方案，且天然按显示器 DC 工作。后续若遇到 HDR 需求，再评估 DXGI/合成器路径。

## 与数字振动的关系

两者独立：伽马通过 GDI 写入显示器 LUT，数字振动通过 NVAPI 修改 NVIDIA 驱动的 DVC 值。游戏档案可同时携带两者；伽马在某显示器失败不影响振动，反之亦然。
