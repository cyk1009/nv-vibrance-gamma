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

## 写入方式

优先走 **NVIDIA 驱动接口**（与 NVIDIA 控制面板相同的路径）：

- `NvAPI_Initialize` + `NvAPI_GPU_GetConnectedDisplayIds` 枚举 displayId
- `NvAPI_DISP_GetDisplayHandleFromDisplayId` + `NvAPI_GetAssociatedNvidiaDisplayName` 建立 displayId ↔ `\\.\DISPLAYx` 映射
- `NvAPI_DISP_SetTargetGammaCorrection(displayId, NV_GAMMA_CORRECTION_EX)` 写入 **3×1024 float** ramp

该接口未在公开 NVAPI 文档中提供（NVIDIA 控制面板使用同一实现），当驱动不提供、或显示器没有映射时自动回退到 GDI：

- 每台显示器一个 GDI DC：`CreateDC("DISPLAY", deviceName, NULL, NULL)`
- `SetDeviceGammaRamp(dc, ushort[768])`，随后 `GetDeviceGammaRamp` 读回逐项比对
- 退出、禁用、暂停、切换档案时写回基线 ramp

NVIDIA 路径没有公开的读回接口，因此只能检查调用状态，无法做 GDI 式逐项校验。

## 生命周期

| 时机 | 行为 |
| --- | --- |
| 应用启动 | 读取每显示器当前 GDI ramp 作为基线；NVIDIA 路径读不到时使用恒等基线 |
| 应用伽马 | NVIDIA：调用状态成功即视为写入；GDI：写 ramp → 读回校验 → 失败回滚 |
| 显示器事件（`WM_DISPLAYCHANGE`/`WM_DEVICECHANGE`） | 刷新 NVAPI 显示映射并重放当前设置 |
| 会话解锁 | 重放（部分驱动在锁屏时重置 ramp） |
| 正常退出 | `RestoreAll()` 通过当前后端写回基线 |
| 崩溃后启动 | 若 `gamma-baseline.json` 存在且伽马功能关闭，则尝试恢复基线 |
| 可选自动修复 | 仅 GDI 后端可用（每 5 s 比对 ramp）；NVIDIA 后端无读回，依赖事件重放 |

## 已知限制

1. **NVIDIA 私有接口**：`NvAPI_DISP_SetTargetGammaCorrection` 未公开，驱动更新可能改变或移除；失败时自动回退 GDI。NVIDIA 路径无法读回当前 ramp，因此没有 5 秒漂移修复，只在切屏/档案切换/显示器事件时重放。
2. **HDR / 高级颜色**：微软文档明确 `SetDeviceGammaRamp` 在 HDR 模式下行为未定义。应用通过 `DisplayConfigGetDeviceInfo(DISPLAYCONFIG_DEVICE_INFO_GET_ADVANCED_COLOR_INFO)` 检测 `advancedColorEnabled`，默认拒绝写入；设置项可强制尝试。
3. **Windows 11 ACM**：自动颜色管理开启时 `advancedColorEnabled` 也可能为 1（SDR），因此界面提示为「高级颜色」而非「HDR」。
4. **驱动启发式**：驱动可能静默拒绝「不可读」的 ramp（返回 TRUE 但不生效），只能靠读回校验发现。
5. **重置时机**：分辨率/刷新率切换、显示器插拔、驱动重启、远程会话切换都会重置 ramp，依赖事件重放。
6. **夜间模式冲突**：Windows 夜间模式同样使用 gamma ramp；同时开启时后写入者生效，自动修复会造成互相覆盖，默认关闭。
7. **虚拟/远程显示器**：部分虚拟显示器（如 USB Mobile Monitor）或 RDP 会话不支持硬件 ramp，应用按显示器单独提示，不影响其他屏。
8. **仅 SDR 桌面**：全屏独占游戏若自行设置 gamma，行为由游戏决定；本工具影响的是桌面输出。

## 为什么不用 DXGI `SetGammaControl`

`IDXGIOutput::SetGammaControl` 需要取得输出所有权且驱动支持不稳定（`DXGI_GAMMA_CONTROL_CAPABILITIES` 常为 0 个控制点）。GDI ramp 是 f.lux 等成熟工具的实际方案，且天然按显示器 DC 工作。后续若遇到 HDR 需求，再评估 DXGI/合成器路径。

## 与数字振动的关系

两者都优先走 NVIDIA 驱动：伽马通过 `NvAPI_DISP_SetTargetGammaCorrection`，数字振动通过 NVAPI DVC。游戏档案可同时携带两者；伽马失败会回退 GDI，不影响振动。
