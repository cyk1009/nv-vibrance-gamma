<#
.SYNOPSIS
  Development helper: drives the running Vibrance Studio window via UI Automation
  (bring to front, scroll the gamma page, screenshot the window, click reset, quit).
  Only used while verifying the UI on Windows.
#>
[CmdletBinding()]
param(
    [int]$PageIndex = -1,
    [switch]$ScrollToBottom,
    [string]$ScreenshotPath,
    [switch]$ClickRestore,
    [switch]$Quit
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing, System.Windows.Forms
Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class NativeWin {
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int cmd);
}
"@

$process = Get-Process VibranceStudio -ErrorAction Stop | Select-Object -First 1
$handle = $process.MainWindowHandle
if ($handle -eq [IntPtr]::Zero) { throw 'The app has no main window yet.' }

[NativeWin]::ShowWindow($handle, 9) | Out-Null
[NativeWin]::SetForegroundWindow($handle) | Out-Null
Start-Sleep -Milliseconds 600

$window = [System.Windows.Automation.AutomationElement]::FromHandle($handle)

if ($PageIndex -ge 0) {
    $items = $window.FindAll(
        [System.Windows.Automation.TreeScope]::Descendants,
        (New-Object System.Windows.Automation.PropertyCondition(
            [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
            [System.Windows.Automation.ControlType]::ListItem)))
    if ($PageIndex -lt $items.Count) {
        try {
            $items[$PageIndex].GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
            Write-Host "navigated to item $PageIndex"
        } catch { Write-Host "navigation failed: $_" }
        Start-Sleep -Milliseconds 1200
    }
}

if ($ScrollToBottom) {
    $scrollables = $window.FindAll(
        [System.Windows.Automation.TreeScope]::Descendants,
        (New-Object System.Windows.Automation.PropertyCondition(
            [System.Windows.Automation.AutomationElement]::IsScrollPatternAvailableProperty, $true)))

    foreach ($element in $scrollables) {
        try {
            $pattern = $element.GetCurrentPattern([System.Windows.Automation.ScrollPattern]::Pattern)
            if ($pattern.Current.VerticallyScrollable) {
                $pattern.SetScrollPercent(-1, 100)
            }
        } catch { }
    }
    Start-Sleep -Milliseconds 800
}

if ($ScreenshotPath) {
    $rect = New-Object NativeWin+RECT
    [NativeWin]::GetWindowRect($handle, [ref]$rect) | Out-Null
    $width = $rect.Right - $rect.Left
    $height = $rect.Bottom - $rect.Top
    $bitmap = New-Object System.Drawing.Bitmap $width, $height
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $graphics.CopyFromScreen($rect.Left, $rect.Top, 0, 0, (New-Object System.Drawing.Size $width, $height))
    $bitmap.Save($ScreenshotPath, [System.Drawing.Imaging.ImageFormat]::Png)
    $graphics.Dispose()
    $bitmap.Dispose()
    Write-Host "screenshot: $ScreenshotPath ($width x $height)"
}

if ($ClickRestore) {
    # Scroll back to the top so the reset button is reachable.
    $scrollables = $window.FindAll(
        [System.Windows.Automation.TreeScope]::Descendants,
        (New-Object System.Windows.Automation.PropertyCondition(
            [System.Windows.Automation.AutomationElement]::IsScrollPatternAvailableProperty, $true)))
    foreach ($element in $scrollables) {
        try {
            $pattern = $element.GetCurrentPattern([System.Windows.Automation.ScrollPattern]::Pattern)
            if ($pattern.Current.VerticallyScrollable) { $pattern.SetScrollPercent(-1, 0) }
        } catch { }
    }
    Start-Sleep -Milliseconds 600

    $buttons = $window.FindAll(
        [System.Windows.Automation.TreeScope]::Descendants,
        (New-Object System.Windows.Automation.PropertyCondition(
            [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
            [System.Windows.Automation.ControlType]::Button)))

    foreach ($button in $buttons) {
        if ($button.Current.Name -like '*Windows*') {
            $button.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
            Write-Host "clicked: $($button.Current.Name)"
            break
        }
    }
    Start-Sleep -Milliseconds 600
}

if ($Quit) {
    Stop-Process -Id $process.Id -Force
    Write-Host 'process stopped'
}
