# 构建指南

## 前置条件

| 环境 | 要求 |
| --- | --- |
| Linux / WSL | .NET 10 SDK（`scripts/install-wsl-sdk.sh` 装到工作区 `.tools/`）、Python 3（XAML 校验） |
| Windows 11 x64 | .NET 10 SDK（`winget install --id Microsoft.DotNet.SDK.10 --exact`） |
| GPU | NVIDIA RTX 系列（数字振动）；伽马不依赖 GPU 厂商 |

WinUI 3 的 XAML 编译器（`Microsoft.UI.Xaml.Markup.Compiler`）只能在 Windows 运行，因此：

- **Linux/WSL**：构建 `NvVibranceGamma.Core`、运行单元测试、静态校验 XAML。
- **Windows**：构建 `NvVibranceGamma.App` 并运行应用。

## Linux / WSL

```bash
cd nv-vibrance-gamma
scripts/install-wsl-sdk.sh        # 首次
source scripts/dev-env.sh

dotnet build src/NvVibranceGamma.Core/NvVibranceGamma.Core.csproj
dotnet test tests/NvVibranceGamma.Core.Tests
python3 scripts/validate-xaml.py --verbose
```

`dev-env.sh` 会设置 `DOTNET_ROOT`、`NUGET_PACKAGES`、`DOTNET_CLI_HOME` 到工作区 `.tools/`，并在缺少 libicu 时启用 invariant globalization。

### 自包含发布（必须在本地磁盘）

WinAppSDK 的 `mt.exe` 清单合并无法从 `\\wsl.localhost` 运行，因此提供了在本地磁盘完成全部步骤的脚本：

```powershell
.\scripts\publish-local.ps1 `
    -RepoSource '\\wsl.localhost\Ubuntu\home\<you>\nv-vibrance-gamma' `
    -SdkSource  '\\wsl.localhost\Ubuntu\home\<you>\.tools\win-dotnet'

# 默认工作目录：$env:USERPROFILE\nv-vibrance-gamma-build
# 输出 dist\win-x64\NvVibranceGamma.exe + NvVibranceGamma-Release-win-x64.zip
```

脚本会：复制源码（排除 bin/obj/.git）到 `%USERPROFILE%\nv-vibrance-gamma-build\src`、
按需复制 Windows .NET SDK 到 `dotnet\`、使用本地 NuGet 缓存完成 `dotnet publish -r win-x64 --self-contained true`。

### 安装包（Inno Setup 7）

```powershell
# 一次性安装编译器（可装到用户目录，无需管理员）
# https://jrsoftware.org/isdl.php  ->  innosetup-7.1.1-x64.exe

ISCC.exe installer\NvVibranceGamma.iss `
    /DSourceDir=$env:USERPROFILE\nv-vibrance-gamma-build\dist\win-x64 `
    /DOutputDir=$env:USERPROFILE\nv-vibrance-gamma-build\installer `
    /DIconFile=$env:USERPROFILE\nv-vibrance-gamma-build\AppIcon.ico `
    /DMyAppVersion=1.0.7
```

安装包按用户安装（`PrivilegesRequired=lowest`，`{localappdata}\Programs\NvVibranceGamma`），
可选桌面快捷方式与「登录时启动」，卸载时保留 `%LOCALAPPDATA%\NvVibranceGamma` 里的设置。

### 硬件自检命令

```powershell
.\scripts\run-smoke.ps1 --list-displays      # 显示器 / HDR 状态
.\scripts\run-smoke.ps1 --gamma-test         # 伽马写入 → 读回 → 恢复
.\scripts\run-smoke.ps1 --vibrance-test      # NVIDIA DVC：读范围、设 80%、还原
.\scripts\run-smoke.ps1 --vibrance-probe     # 逐档打印 legacy / Ex DVC 数值（诊断）
.\scripts\run-smoke.ps1 --vibrance-set 90    # 把数字振动设为 90%
.\scripts\run-smoke.ps1 --restore-baseline   # 崩溃恢复：写回捕获的 Windows 伽马基线
```

### 不要尝试的事

- 在 Linux 上 `dotnet build` 整个解决方案：`Microsoft.WindowsAppSDK` 的 XAML 编译任务仅支持 Windows，必然失败。
- 在 Linux 上 `dotnet restore` App 工程失败时，检查网络与 NuGet 缓存；不影响 Core 与测试。

## Windows

```powershell
winget install --id Microsoft.DotNet.SDK.10 --exact
dotnet --version            # 需 10.0.x

cd nv-vibrance-gamma
.\scripts\build-windows.ps1                          # Debug/Release 构建整个解决方案
.\scripts\build-windows.ps1 -Configuration Release -Publish   # 自包含发布
.\scripts\run-smoke.ps1                              # 硬件自检
```

发布产物：

```
dist\win-x64\NvVibranceGamma.exe
dist\NvVibranceGamma-Release-win-x64.zip
```

自包含发布约 150–250 MB（含 .NET 与 Windows App SDK 运行时），解压即用，无需安装、无 UAC。

### 从 WSL 调用 Windows 构建

若只想在 WSL 内操作，可以让 Windows 侧的 dotnet 构建位于 `\\wsl.localhost\` 的源码，但不推荐用于日常开发（XAML 编译器对 UNC 路径支持较差）。推荐工作流：

1. Windows 上直接编辑/构建 `C:\...` 的克隆副本；
2. 或使用 `git clone` / `robocopy` 把本仓库同步到 Windows 分区再构建。

### 从 WSL 做编译检查（可选，已验证可用）

如果暂时不想在 Windows 上配环境，可以用 Windows 版 .NET SDK 对 WSL 中的源码做 **C# + XAML 编译检查**：

```bash
# 一次性：下载 Windows SDK zip 并解压到 <workspace>/.tools/win-dotnet
bash scripts/verify-windows-from-wsl.sh
```

脚本会：用 `pushd` 把 `\\wsl.localhost\...` 映射成盘符（避免 UNC 当前目录问题）、把 NuGet 缓存指向工作区、并以
`-p:WindowsAppSDKSelfContained=false -p:SelfContained=false` 构建 App。

**限制**：无法完成自包含发布——Windows App SDK 会用 `mt.exe` 合并 SxS 清单，而该原生工具无法从 `\\wsl.localhost` 加载。
因此「自包含发布 + 实际运行」必须在 Windows 本地磁盘上执行 `build-windows.ps1 -Publish`。

另外，WSL 的 9p 共享区分大小写，而 WinUI XAML 编译器会请求小写的 `genxbf.dll`；脚本会自动在 NuGet 缓存里补一份同名副本。

**不要直接从 `\\wsl.localhost\...` 运行 WinUI 应用**：Windows 会阻止从网络路径加载部分原生 DLL（实测 `mt.exe`、WinUI 应用的启动均受影响）。请把 `dist\win-x64\` 复制到本地磁盘（如 `%USERPROFILE%\Apps\NvVibranceGamma`）后再运行。

## 常见问题

| 现象 | 处理 |
| --- | --- |
| `Couldn't find a valid ICU package` | `export DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1`（`dev-env.sh` 已自动处理） |
| `NETSDK1100 / 找不到 Windows 运行时包` | 确认在 Windows 构建 App；Linux 只构建 Core/测试 |
| XAML 编译报 `XamlCompiler` 错误 | 优先运行 `python3 scripts/validate-xaml.py` 排查结构问题，再贴出完整错误 |
| `Microsoft.WindowsAppSDK 2.7.0` 还原失败 | 检查 `nuget.org` 访问；必要时在 `NvVibranceGamma.App.csproj` 里改用已验证的 2.6.5 并记录 |
| 应用启动提示缺少 Windows App Runtime | 使用 `-Publish` 自包含发布；框架依赖模式需安装对应运行时 |
| 托盘图标不出现 | 查看 `%LOCALAPPDATA%\NvVibranceGamma\logs\app.log` |
| 伽马无效 | 检查显示器是否处于 HDR/ACM；虚拟显示器与远程会话可能拒绝 ramp |

## 验证顺序

1. `dotnet test` 全绿（Linux 即可）；
2. `python3 scripts/validate-xaml.py` 无 ERROR；
3. Windows `build-windows.ps1` 成功；
4. 启动应用，出现窗口与托盘图标；
5. `run-smoke.ps1`（P1 起提供 `--list-displays` / `--gamma-test`）；
6. 按 `docs/ACCEPTANCE.md` 手工验收。
