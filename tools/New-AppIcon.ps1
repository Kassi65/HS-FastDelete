#Requires -Version 5.1
<#
  Erzeugt das Programmsymbol (app.ico, 16–256 px, PNG-komprimiert) im HubeSoft-Stil:
  abgerundetes Quadrat mit blauem Verlauf, heller Papierkorb mit orangefarbenem Blitz.
  Beispiel:  .\tools\New-AppIcon.ps1 -Text 'N'
  Ein eigenes Motiv (z. B. Laufwerk mit Pfeil bei HS-Backup) im Block „Motiv“ zeichnen.
#>
param(
    [string]$Text = 'D',                                   # 1–2 Zeichen
    [string]$Ziel = (Join-Path $PSScriptRoot '..\src\HSFastDelete\app.ico'),
    # Projekt-Logo mit demselben Motiv (PNG, z. B. für SourceForge)
    [string]$Logo = (Join-Path $PSScriptRoot '..\docs\logo-512.png'),
    [int]$LogoGroesse = 512
)
Add-Type -AssemblyName System.Drawing
$groessen = 16, 24, 32, 48, 64, 128, 256

# HubeSoft-Farben (wie HS-Backup und HS-HEIC2JPG)
$verlaufStart = [System.Drawing.Color]::FromArgb(38, 166, 214)
$verlaufEnde  = [System.Drawing.Color]::FromArgb(25, 82, 170)
$hell         = [System.Drawing.Color]::FromArgb(245, 250, 255)
$akzent       = [System.Drawing.Color]::FromArgb(255, 122, 48)

function New-RundRechteck([float]$x, [float]$y, [float]$b, [float]$h, [float]$r) {
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = 2 * $r
    $p.AddArc($x, $y, $d, $d, 180, 90)
    $p.AddArc($x + $b - $d, $y, $d, $d, 270, 90)
    $p.AddArc($x + $b - $d, $y + $h - $d, $d, $d, 0, 90)
    $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $p.CloseFigure()
    $p
}

function New-SymbolPng([int]$s) {
    $bmp = New-Object System.Drawing.Bitmap($s, $s)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.TextRenderingHint = 'AntiAliasGridFit'
    $g.Clear([System.Drawing.Color]::Transparent)

    # Hintergrund: abgerundetes Quadrat mit Verlauf
    $rand = [Math]::Max(1, $s * 0.04)
    $bg = New-RundRechteck $rand $rand ($s - 2 * $rand) ($s - 2 * $rand) ($s * 0.18)
    $verlauf = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        (New-Object System.Drawing.PointF(0, 0)), (New-Object System.Drawing.PointF($s, $s)), $verlaufStart, $verlaufEnde)
    $g.FillPath($verlauf, $bg)

    # --- Motiv: Papierkorb (hell) mit orangefarbenem Blitz = schnelles Löschen ---
    $weiss = New-Object System.Drawing.SolidBrush($hell)
    # Griff und Deckel
    $g.FillPath($weiss, (New-RundRechteck ($s * 0.38) ($s * 0.17) ($s * 0.18) ([Math]::Max(2, $s * 0.08)) ([Math]::Max(1, $s * 0.03))))
    $g.FillPath($weiss, (New-RundRechteck ($s * 0.20) ($s * 0.23) ($s * 0.56) ([Math]::Max(2, $s * 0.08)) ([Math]::Max(1, $s * 0.03))))
    # Korpus: nach unten schmaler werdend
    $korpus = New-Object System.Drawing.Drawing2D.GraphicsPath
    $korpus.AddPolygon([System.Drawing.PointF[]]@(
        (New-Object System.Drawing.PointF(($s * 0.24), ($s * 0.35))),
        (New-Object System.Drawing.PointF(($s * 0.72), ($s * 0.35))),
        (New-Object System.Drawing.PointF(($s * 0.66), ($s * 0.83))),
        (New-Object System.Drawing.PointF(($s * 0.30), ($s * 0.83)))))
    $g.FillPath($weiss, $korpus)
    if ($s -ge 32) {
        # Rillen im Korpus in der Hintergrundfarbe
        $rille = New-Object System.Drawing.Pen($verlaufEnde, [float]([Math]::Max(1.5, $s * 0.035)))
        $rille.StartCap = 'Round'; $rille.EndCap = 'Round'
        foreach ($x in 0.38, 0.48) { $g.DrawLine($rille, [float]($s * $x), [float]($s * 0.43), [float]($s * ($x - 0.01)), [float]($s * 0.75)) }
    }
    # Blitz rechts unten, mit Rand in Hintergrundfarbe abgesetzt
    $blitz = New-Object System.Drawing.Drawing2D.GraphicsPath
    $blitz.AddPolygon([System.Drawing.PointF[]]@(
        (New-Object System.Drawing.PointF(($s * 0.70), ($s * 0.36))),
        (New-Object System.Drawing.PointF(($s * 0.54), ($s * 0.64))),
        (New-Object System.Drawing.PointF(($s * 0.66), ($s * 0.64))),
        (New-Object System.Drawing.PointF(($s * 0.58), ($s * 0.90))),
        (New-Object System.Drawing.PointF(($s * 0.84), ($s * 0.55))),
        (New-Object System.Drawing.PointF(($s * 0.71), ($s * 0.55))),
        (New-Object System.Drawing.PointF(($s * 0.80), ($s * 0.36)))))
    $randStift = New-Object System.Drawing.Pen($verlaufEnde, [float]([Math]::Max(1, $s * 0.05)))
    $randStift.LineJoin = 'Round'
    $g.DrawPath($randStift, $blitz)
    $g.FillPath((New-Object System.Drawing.SolidBrush($akzent)), $blitz)
    # --- Ende Motiv ---

    $g.Dispose()
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    , $ms.ToArray()
}

$pngs = foreach ($s in $groessen) { , (New-SymbolPng $s) }

# ICO-Datei zusammensetzen: Header, Verzeichnis, PNG-Daten
$out = New-Object System.IO.MemoryStream
$w = New-Object System.IO.BinaryWriter($out)
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$groessen.Count)
$offset = 6 + 16 * $groessen.Count
for ($i = 0; $i -lt $groessen.Count; $i++) {
    $s = $groessen[$i]; $daten = $pngs[$i]
    $w.Write([byte]($s % 256)); $w.Write([byte]($s % 256))   # 256 wird als 0 kodiert
    $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([uint16]1); $w.Write([uint16]32)
    $w.Write([uint32]$daten.Length); $w.Write([uint32]$offset)
    $offset += $daten.Length
}
foreach ($daten in $pngs) { $w.Write($daten) }
$w.Flush()
$pfad = [System.IO.Path]::GetFullPath($Ziel)
[System.IO.File]::WriteAllBytes($pfad, $out.ToArray())
Write-Host "Symbol geschrieben: $pfad"

$logoPfad = [System.IO.Path]::GetFullPath($Logo)
[System.IO.File]::WriteAllBytes($logoPfad, (New-SymbolPng $LogoGroesse))
Write-Host "Logo geschrieben: $logoPfad"
