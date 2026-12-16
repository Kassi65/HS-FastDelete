#Requires -Version 5.1
<#
  Baut HS-FastDelete.exe (64 Bit) und erstellt die Weitergabe-Pakete:
    dist\HS-FastDelete\             (HS-FastDelete.exe, HS-fDel.exe, HSFastDelete.Core.dll, LICENSE.txt, ReadMe*.txt je Sprache)
    dist\HS-FastDelete.zip          (portable Version)
    dist\HS-FastDelete_Setup.exe    (Installationsprogramm, benötigt Inno Setup 6)
  Die Dateinamen enthalten bewusst keine Versionsnummer; ein neuer Build ersetzt den alten.
  Programmname (<AssemblyName>) steht in src\HSFastDelete\HSFastDelete.csproj, die Version (<Version>)
  ausschließlich in src\Directory.Build.props.
  -OhneTests überspringt die Tests (falls ein Ordner tests\ existiert), -OhneSetup das Installationsprogramm.
#>
param([switch]$OhneTests, [switch]$OhneSetup)
$ErrorActionPreference = 'Stop'
$root    = $PSScriptRoot
$projekt = Join-Path $root 'src\HSFastDelete\HSFastDelete.csproj'
$cli     = Join-Path $root 'src\HSFastDelete.Cli\HSFastDelete.Cli.csproj'
$props   = Join-Path $root 'src\Directory.Build.props'

$version = ([xml](Get-Content -LiteralPath $props -Raw -Encoding UTF8)).Project.PropertyGroup.Version |
           Where-Object { $_ } | Select-Object -First 1
$prog    = ([xml](Get-Content -LiteralPath $projekt -Raw -Encoding UTF8)).Project.PropertyGroup.AssemblyName |
           Where-Object { $_ } | Select-Object -First 1
if (-not $version) { throw "<Version> fehlt in $props." }
if (-not $prog)    { throw "<AssemblyName> fehlt in $projekt." }

# Alle vier ReadMe-Dateien müssen zur Version passen (Kopfzeile und Versionsliste)
$v = [regex]::Escape($version)
foreach ($datei in 'ReadMe.txt', 'ReadMe.de.txt', 'ReadMe.es.txt', 'ReadMe.fr.txt') {
    $readme = Get-Content -LiteralPath (Join-Path $root $datei) -Raw -Encoding UTF8
    if ($readme -notmatch "(?m)^$([regex]::Escape($prog)) $v\s*$" -or $readme -notmatch "(?m)^$v\s") {
        throw "$datei nennt '$prog $version' nicht in Kopfzeile und Versionsliste – bitte nachtragen."
    }
}

# Texte: alle Schlüssel in allen vier Sprachen, gleiche Platzhalter
& (Join-Path $root 'tools\Pruefe-Sprachen.ps1')

$tests = Join-Path $root 'tests'
if (-not $OhneTests -and (Test-Path -LiteralPath $tests)) {
    Write-Host 'Führe Tests aus …'
    Get-ChildItem -LiteralPath $tests -Directory | ForEach-Object {
        & dotnet test $_.FullName --nologo -v quiet
        if ($LASTEXITCODE -ne 0) { throw "Tests fehlgeschlagen (Exitcode $LASTEXITCODE)." }
    }
}

$dist  = Join-Path $root 'dist'
$paket = Join-Path $dist $prog
if (Test-Path -LiteralPath $paket) { Remove-Item -LiteralPath $paket -Recurse -Force }

Write-Host "Baue $prog $version …"
& dotnet build $projekt -c Release -o $paket --nologo -v minimal
if ($LASTEXITCODE -ne 0) { throw "dotnet build fehlgeschlagen (Exitcode $LASTEXITCODE)." }
# Befehlszeile HS-fDel.exe in denselben Ordner (teilt sich HSFastDelete.Core.dll mit der Oberfläche)
& dotnet build $cli -c Release -o $paket --nologo -v minimal
if ($LASTEXITCODE -ne 0) { throw "dotnet build (Befehlszeile) fehlgeschlagen (Exitcode $LASTEXITCODE)." }

# Nur weitergeben, was zum Ausführen nötig ist (die .exe.config bleibt)
Get-ChildItem -LiteralPath $paket -File |
    Where-Object { $_.Extension -in '.pdb', '.config' -and $_.Name -notlike '*.exe.config' } |
    Remove-Item -Force

$zip = "$paket.zip"
if (Test-Path -LiteralPath $zip) { Remove-Item -LiteralPath $zip -Force }
Compress-Archive -Path $paket -DestinationPath $zip

if ($OhneSetup) { Write-Host "Fertig: $paket`n        $zip"; return }

# Installationsprogramm mit Inno Setup 6 (https://jrsoftware.org/isinfo.php)
$iscc = @("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
          "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
          "$env:ProgramFiles\Inno Setup 6\ISCC.exe") |
        Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if (-not $iscc) { throw 'Inno Setup 6 nicht gefunden (ISCC.exe). Installieren: winget install JRSoftware.InnoSetup --scope user' }

$setup = Join-Path $dist "${prog}_Setup.exe"
if (Test-Path -LiteralPath $setup) { Remove-Item -LiteralPath $setup -Force }
Write-Host "Erstelle Installationsprogramm …"
& $iscc /Q "/DAppVersion=$version" "/DSourceDir=$paket" "/DOutputDir=$dist" (Join-Path $root 'installer\HS-FastDelete.iss')
if ($LASTEXITCODE -ne 0) { throw "Inno Setup fehlgeschlagen (Exitcode $LASTEXITCODE)." }

Write-Host "Fertig: $paket"
Write-Host "        $zip"
Write-Host "        $setup"
