#Requires -Version 5.1
<#
  Nimmt das Programmfenster als PNG auf (per PrintWindow – fremde Fenster landen nicht im Bild).
  Darstellung und Sprache werden vorübergehend in einstellungen.ini gesetzt und danach wiederhergestellt.
  Beispiel:  .\tools\Screenshot.ps1 -Darstellung Dunkel -Sprache en
  Für veröffentlichte Bilder nur neutrale Demo-Inhalte zeigen (keine Benutzernamen, privaten Pfade).
#>
param(
    [ValidateSet('System', 'Hell', 'Dunkel')][string]$Darstellung = 'Hell',
    [ValidateSet('de', 'en', 'es', 'fr')][string]$Sprache = 'de',
    [string]$Ziel = (Join-Path $PSScriptRoot "..\docs\screenshot-$Sprache-$($Darstellung.ToLower()).png"),
    [string]$Exe = (Join-Path $PSScriptRoot '..\dist\HS-FastDelete\HS-FastDelete.exe'),
    [string]$Argumente = '',
    [int]$Wartezeit = 4
)
$ErrorActionPreference = 'Stop'
$name = [IO.Path]::GetFileNameWithoutExtension($Exe)
$ini = Join-Path $env:APPDATA "HubeSoft\$name\einstellungen.ini"
$vorher = if (Test-Path -LiteralPath $ini) { [IO.File]::ReadAllText($ini) } else { $null }

Add-Type -AssemblyName System.Drawing
Add-Type @"
using System; using System.Runtime.InteropServices;
public static class Fenster {
  [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int a, out RECT r, int s);
  [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc f, IntPtr l);
  [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
  [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
  delegate bool EnumProc(IntPtr h, IntPtr l);
  public struct RECT { public int L, T, R, B; }
  // Größtes sichtbares Fenster des Prozesses (MainWindowHandle trifft sonst auch Tooltips)
  public static IntPtr Haupt(int prozess) {
    IntPtr best = IntPtr.Zero; long flaeche = 0;
    EnumWindows((h, l) => { uint pid; GetWindowThreadProcessId(h, out pid);
      if (pid == prozess && IsWindowVisible(h)) { RECT r; GetWindowRect(h, out r);
        long a = (long)(r.R - r.L) * (r.B - r.T); if (a > flaeche) { flaeche = a; best = h; } }
      return true; }, IntPtr.Zero);
    return best; } }
"@
try {
    New-Item -ItemType Directory -Force (Split-Path $ini) | Out-Null
    $zeilen = if ($vorher) { $vorher -split "`r?`n" | Where-Object { $_ -and $_ -notmatch '^(Darstellung|Sprache)=' } } else { @() }
    [IO.File]::WriteAllLines($ini, @($zeilen) + "Darstellung=$Darstellung" + "Sprache=$Sprache")

    $p = if ($Argumente) { Start-Process $Exe -ArgumentList $Argumente -PassThru } else { Start-Process $Exe -PassThru }
    Start-Sleep $Wartezeit; $h = [Fenster]::Haupt($p.Id)
    $r = New-Object Fenster+RECT; [Fenster]::GetWindowRect($h, [ref]$r) | Out-Null
    $f = New-Object Fenster+RECT; [Fenster]::DwmGetWindowAttribute($h, 9, [ref]$f, 16) | Out-Null   # sichtbarer Rahmen ohne Schatten
    $bmp = New-Object Drawing.Bitmap ($r.R - $r.L), ($r.B - $r.T)
    $g = [Drawing.Graphics]::FromImage($bmp); $dc = $g.GetHdc()
    [Fenster]::PrintWindow($h, $dc, 2) | Out-Null
    $g.ReleaseHdc($dc); $g.Dispose()
    $ausschnitt = New-Object Drawing.Rectangle ($f.L - $r.L), ($f.T - $r.T), ($f.R - $f.L), ($f.B - $f.T)
    New-Item -ItemType Directory -Force (Split-Path ([IO.Path]::GetFullPath($Ziel))) | Out-Null
    $bmp.Clone($ausschnitt, $bmp.PixelFormat).Save([IO.Path]::GetFullPath($Ziel), [Drawing.Imaging.ImageFormat]::Png)
    $p.CloseMainWindow() | Out-Null; Start-Sleep 1; if (!$p.HasExited) { $p.Kill() }
    Write-Host "Aufgenommen: $([IO.Path]::GetFullPath($Ziel))"
}
finally {
    if ($null -ne $vorher) { [IO.File]::WriteAllText($ini, $vorher) } else { Remove-Item -LiteralPath $ini -ErrorAction SilentlyContinue }
}
