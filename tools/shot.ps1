param(
    [string]$ProcessName = 'InfoNote',
    [Parameter(Mandatory = $true)][string]$Out,
    [switch]$NoActivate,
    [switch]$Screen
)
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
Add-Type @"
using System;
using System.Runtime.InteropServices;
public class Win32Shot {
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr hWnd, IntPtr hdcBlt, uint nFlags);
    [DllImport("user32.dll")] public static extern bool BringWindowToTop(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
    [DllImport("user32.dll")] public static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);
    [DllImport("kernel32.dll")] public static extern uint GetCurrentThreadId();
    public struct RECT { public int Left, Top, Right, Bottom; }
}
"@
$p = Get-Process $ProcessName -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1
if (-not $p) { Write-Error "Process $ProcessName not found"; exit 1 }
$h = $p.MainWindowHandle
if (-not $NoActivate) {
    # Обходим ограничение Windows на смену активного окна: цепляемся к потоку текущего активного окна.
    $fg = [Win32Shot]::GetForegroundWindow()
    $fgPid = 0
    $fgThread = [Win32Shot]::GetWindowThreadProcessId($fg, [ref]$fgPid)
    $curThread = [Win32Shot]::GetCurrentThreadId()
    [Win32Shot]::AttachThreadInput($curThread, $fgThread, $true) | Out-Null
    [Win32Shot]::ShowWindow($h, 9) | Out-Null
    [Win32Shot]::BringWindowToTop($h) | Out-Null
    [Win32Shot]::SetForegroundWindow($h) | Out-Null
    [Win32Shot]::AttachThreadInput($curThread, $fgThread, $false) | Out-Null
    Start-Sleep -Milliseconds 700
}
$rect = New-Object Win32Shot+RECT
[Win32Shot]::GetWindowRect($h, [ref]$rect) | Out-Null
$w = $rect.Right - $rect.Left
$hh = $rect.Bottom - $rect.Top
if ($w -le 0 -or $hh -le 0) { Write-Error "Bad window rect $w x $hh"; exit 1 }
$bmp = New-Object System.Drawing.Bitmap $w, $hh
$g = [System.Drawing.Graphics]::FromImage($bmp)
if ($Screen) {
    $g.CopyFromScreen($rect.Left, $rect.Top, 0, 0, $bmp.Size)
} else {
    $hdc = $g.GetHdc()
    $okPw = [Win32Shot]::PrintWindow($h, $hdc, 2)
    $g.ReleaseHdc($hdc)
}
$g.Dispose()
$bmp.Save($Out, [System.Drawing.Imaging.ImageFormat]::Png)
$savedW = $bmp.Width; $savedH = $bmp.Height
$bmp.Dispose()
"Saved $Out (${savedW}x${savedH}) rect=$($rect.Left),$($rect.Top) foreground=$([Win32Shot]::GetForegroundWindow() -eq $h)"
