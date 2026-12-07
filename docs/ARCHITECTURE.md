# 架构说明

## 分层

```
┌─────────────────────────────────────────────┐
│ NvVibranceGamma.App（WinUI 3, x64）           │
│  MainWindow · Pages · ViewModels · TrayService│
└───────────────▲─────────────────────────────┘
                │ 普通 .NET 调用
┌───────────────┴─────────────────────────────┐
│ NvVibranceGamma.Core（net10.0，纯逻辑）        │
│  Gamma · Profiles · Monitoring · Platform    │
│  Interop（NVAPI / GDI / Win32）              │
└─────────────────────────────────────────────┘
```

设计约束：

1. **UI 层不直接 P/Invoke**。所有驱动与 Win32 交互都在 Core，App 只消费接口，便于单测与替换假实现。
2. **Core 目标 `net10.0`**，只使用 BCL + P/Invoke；平台专属代码标注 `[SupportedOSPlatform("windows")]`，从而可以在 Linux 上编译并运行纯逻辑测试。
3. **单一组合根**：`AppHost` 负责加载设置与后续服务的创建；页面通过构造参数或属性取得依赖，不使用服务定位器。

## 关键类型

| 类型 | 职责 |
| --- | --- |
| `AppPaths` | `%LOCALAPPDATA%\NvVibranceGamma` 下的所有路径；legacy 目录只读 |
| `Log` | 线程安全的滚动文件日志（1 MB × 6），永不抛异常 |
| `GammaSettings` | 参数模型（亮度/对比度/主伽马/RGB 伽马），`Normalized()` 负责边界与 NaN |
| `GammaCurve` | 纯函数：参数 → 256×3 LUT |
| `GammaRamp` | 不可变 ramp，支持比较、base64 持久化 |
| `HiddenMessageWindow` | 消息窗口：显示器/设备/电源/会话事件、托盘回调、单实例激活 |
| `TrayIcon` | `Shell_NotifyIcon` 封装 + 原生右键菜单 |
| `SingleInstance` | 命名 Mutex + 转发激活到已有实例 |
| `StartupRegistration` | `HKCU\...\Run` 读写与路径校验 |
| `AppSettings` / `GameProfile` | 持久化模型 |
| `JsonFileStore` | 原子写、`.bak` 备份、损坏文件隔离 |
| `SettingsStore` / `ProfileStore` | 校验、去重、默认值 |

已实现：`DisplayService`、`GdiGammaRampAccess` / `GammaService`、`NvApiNative` / `NvApiVibranceBackend`、
`ForegroundWatcher`、`ProfileMatcher`，以及 App 层的 `VibranceService` / `AutomationService`。

`AutomationService`：前台事件 → 150ms 去抖 → 路径/进程名匹配档案 → 写入游戏振动 + 档案伽马；
无匹配或切回自身时恢复桌面振动 + 桌面伽马。首次启动读取当前 DVC level 作为桌面值（只采纳、不写入）。

## 伽马流水线

```
用户拖动滑块
   │  (UI 线程, 80ms 去抖)
   ▼
GammaSettings.Normalized()
   │
   ▼
GammaCurve.Build()  ──►  ushort[3][256]
   │
   ▼
GdiGammaRampAccess.Write(deviceName, ramp)   [CreateDC → SetDeviceGammaRamp]
   │
   ├─ 读回 GetDeviceGammaRamp 比对（容差 0 = 精确）
   │      ├─ 一致 → 记录成功
   │      └─ 不一致 → 回滚上一份 ramp，上报失败
   ▼
事件驱动重放：WM_DISPLAYCHANGE / WM_DEVICECHANGE / 会话解锁
```

- 基线读取发生在首次触碰某显示器时；写入内存与 `gamma-baseline.json`，用于「恢复默认」与崩溃恢复。
- 「自动修复」是可选项（默认关），避免与 Windows 夜间模式互相覆盖。

## 线程模型

- UI 线程：WinUI 消息泵、`HiddenMessageWindow`（`SetWinEventHook` 回调也在此线程派发）、所有 UI 更新。
- 驱动调用（NVAPI/GDI）在 UI 线程同步执行（单次 <5 ms），若 P3 实测出现卡顿再迁移到串行后台队列。
- `ProfileCoordinator` 的上下文切换去抖使用 `DispatcherQueueTimer`，避免前台事件风暴。

## 配置存储

`%LOCALAPPDATA%\NvVibranceGamma\`

| 文件 | 内容 |
| --- | --- |
| `settings.json` | 后端偏好、启动行为、桌面振动/伽马、每显示器覆盖 |
| `profiles.json` | 游戏档案数组 |
| `gamma-baseline.json` | 每显示器基线 ramp（base64） |
| `logs/app.log` | 运行日志（滚动） |

写入策略：临时文件 + `File.Replace`，失败回退 `File.Move`；解析失败时把文件改名为 `.corrupt-<时间戳>` 并使用默认值。

## 阶段扩展点

- P1：`Displays/DisplayService`、`Gamma/*Service`、`Interop/Gdi/*`；`HiddenMessageWindow` 已就绪。
- P2：`Controls/GammaCurveControl`、`GradientPreview`、`ViewModels/GammaViewModel`。
- P3：`Interop/NvApi/*`、`Monitoring/*`、`Views/GamesPage` 的增删改。
- P4：`.resw` 本地化、设置页绑定、`LegacyImport`。
