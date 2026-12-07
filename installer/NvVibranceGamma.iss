; NV数字亮丽+伽马值调整 installer (Inno Setup 7).
; Build from a Windows shell:
;   ISCC.exe installer\NvVibranceGamma.iss /DSourceDir=<publish dir> /DOutputDir=<output dir> /DIconFile=<app.ico> /DMyAppVersion=1.0.0
#ifndef MyAppVersion
  #define MyAppVersion "1.0.0"
#endif
#ifndef SourceDir
  #define SourceDir "..\dist\win-x64"
#endif
#ifndef OutputDir
  #define OutputDir "..\dist\installer"
#endif
#ifndef IconFile
  #define IconFile "..\src\NvVibranceGamma.App\Assets\AppIcon.ico"
#endif
#define MyAppName "NV数字亮丽+伽马值调整"
#define MyAppExeName "NvVibranceGamma.exe"
#define MyAppPublisher "cyk1009"

[Setup]
AppId={{A7C4E1D2-9B3F-4E6A-8C5D-2F1B0A9E7C63}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={localappdata}\Programs\NvVibranceGamma
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
OutputDir={#OutputDir}
OutputBaseFilename=NvVibranceGamma-Setup-{#MyAppVersion}
SetupIconFile={#IconFile}
UninstallDisplayIcon={app}\{#MyAppExeName}
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
CloseApplications=yes
RestartApplications=no
VersionInfoVersion={#MyAppVersion}
VersionInfoDescription={#MyAppName} setup

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "chinesesimp"; MessagesFile: "compiler:Languages\ChineseSimplified.isl"

[CustomMessages]
english.StartupTask=Launch minimized to the notification area at sign-in
chinesesimp.StartupTask=登录时启动（最小化到通知区域）
english.DesktopTask=Create a desktop shortcut
chinesesimp.DesktopTask=创建桌面快捷方式
english.LaunchApp=Launch {#MyAppName}
chinesesimp.LaunchApp=启动 {#MyAppName}

[Tasks]
Name: "desktopicon"; Description: "{cm:DesktopTask}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked
Name: "startup"; Description: "{cm:StartupTask}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Code]
function InitializeSetup(): Boolean;
var
  OldExe: string;
begin
  OldExe := ExpandConstant('{localappdata}\Programs\VibranceStudio\VibranceStudio.exe');
  if FileExists(OldExe) then
  begin
    Result := MsgBox(
      '检测到旧版 Vibrance Studio。' + #13#10 +
      '建议先卸载旧版，避免两个版本同时写入颜色。' + #13#10 +
      '仍要继续安装吗？',
      mbConfirmation, MB_YESNO) = IDYES;
  end
  else
    Result := True;
end;

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{group}\{cm:UninstallProgram,{#MyAppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "NvVibranceGamma"; ValueData: """{app}\{#MyAppExeName}"" -minimized"; Flags: uninsdeletevalue; Tasks: startup

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchApp}"; Flags: nowait postinstall skipifsilent

; User settings in %LOCALAPPDATA%\NvVibranceGamma are intentionally kept on uninstall.
