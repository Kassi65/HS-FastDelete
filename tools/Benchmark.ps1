#Requires -Version 5.1
<#
  Zeitmessung: HS-FastDelete gegen den Windows-Explorer.

  Für jedes Szenario werden frische Testdaten erzeugt und mit jeder Methode gelöscht:
    Explorer endgültig   – Umschalt+Entf: Windows-Shell (SHFileOperation/IFileOperation), wie der Explorer
    Explorer Papierkorb  – Entf: dasselbe mit Papierkorb
    rd /s /q             – klassischer Befehl der Eingabeaufforderung (nur endgültig, zum Vergleich)
    HS-fDel endgültig    – HS-fDel.exe /endgueltig /ja
    HS-fDel Papierkorb   – HS-fDel.exe /papierkorb
  Der Explorer zeigt beim Löschen zusätzlich ein Fortschrittsfenster; das entfällt hier – die
  Explorer-Werte sind also eher zu günstig.

  Beispiele:
    .\tools\Benchmark.ps1                                   # alle Szenarien, 3 Durchläufe, im TEMP-Ordner
    .\tools\Benchmark.ps1 -Ziel D:\Mess -Szenarien Klein -Wiederholungen 1
    .\tools\Benchmark.ps1 -Ziel \\server\freigabe\Mess -Szenarien Netz -OhnePapierkorb -Wiederholungen 1
    .\tools\Benchmark.ps1 -Varianten                        # interne Varianten (Methode, Threads) vergleichen

  Testeinträge im Papierkorb werden nach jeder Messung wieder entfernt (nur die eigenen).
  Bitte mit Windows PowerShell 5.1 (powershell.exe) ausführen.
#>
param(
    [string]$Ziel = (Join-Path $env:TEMP 'HS-FastDelete-Messung'),
    [ValidateSet('Klein', 'Gross', 'Entwickler', 'Netz')][string[]]$Szenarien = @('Klein', 'Gross', 'Entwickler'),
    [int]$Wiederholungen = 3,
    [string]$Exe,
    [switch]$Varianten,
    [switch]$OhnePapierkorb,
    [string]$Bericht
)
$ErrorActionPreference = 'Stop'
if (-not $Exe) {
    $Exe = @((Join-Path $PSScriptRoot '..\dist\HS-FastDelete\HS-fDel.exe'),
             (Join-Path $PSScriptRoot '..\src\HSFastDelete.Cli\bin\Release\HS-fDel.exe'),
             (Join-Path $PSScriptRoot '..\src\HSFastDelete.Cli\bin\Debug\HS-fDel.exe')) |
           Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
}
if (-not $Exe) { throw 'HS-fDel.exe nicht gefunden – bitte zuerst bauen oder -Exe angeben.' }
$Exe = (Resolve-Path -LiteralPath $Exe).Path
Add-Type -AssemblyName Microsoft.VisualBasic

Add-Type -TypeDefinition @'
using System;
using System.IO;
using System.Threading.Tasks;
public static class TestDaten
{
    // Baum: je Ebene "breite" Unterordner, "tiefe" Ebenen, in jedem Ordner "dateien" Dateien zwischen min und max Bytes
    public static long Erzeuge(string wurzel, int breite, int tiefe, int dateien, int min, int max)
    {
        Directory.CreateDirectory(wurzel);
        var ordner = new System.Collections.Generic.List<string> { wurzel };
        var ebene = new System.Collections.Generic.List<string> { wurzel };
        for (int t = 0; t < tiefe; t++)
        {
            var naechste = new System.Collections.Generic.List<string>();
            foreach (string o in ebene)
                for (int b = 0; b < breite; b++) { string n = Path.Combine(o, "ordner_" + b); Directory.CreateDirectory(n); naechste.Add(n); }
            ordner.AddRange(naechste);
            ebene = naechste;
        }
        long anzahl = 0;
        Parallel.ForEach(ordner, new ParallelOptions { MaxDegreeOfParallelism = 8 }, o =>
        {
            var rnd = new Random(o.GetHashCode());
            byte[] puffer = new byte[max];
            rnd.NextBytes(puffer);
            for (int i = 0; i < dateien; i++)
            {
                int groesse = min + rnd.Next(max - min + 1);
                using (var f = new FileStream(Path.Combine(o, "datei_" + i + ".dat"), FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096))
                    f.Write(puffer, 0, groesse);
                System.Threading.Interlocked.Increment(ref anzahl);
            }
        });
        return anzahl + ordner.Count;
    }
}
'@

$szenarioDaten = @{
    # 100.000 kleine Dateien (1–8 KB) in 1.111 Ordnern
    'Klein'      = @{ Text = '100.000 kleine Dateien (1–8 KB), 1.111 Ordner'; Breite = 10; Tiefe = 3; Dateien = 90; Min = 1024; Max = 8192 }
    # 1.100 Dateien à 2 MB in 11 Ordnern
    'Gross'      = @{ Text = '1.100 große Dateien (2 MB, 2,1 GB), 11 Ordner'; Breite = 10; Tiefe = 1; Dateien = 100; Min = 2MB; Max = 2MB }
    # tiefer, schmaler Baum wie node_modules: viele Ordner, wenige kleine Dateien je Ordner
    'Entwickler' = @{ Text = '29.500 kleine Dateien in 9.841 tief verschachtelten Ordnern'; Breite = 3; Tiefe = 8; Dateien = 3; Min = 200; Max = 4096 }
    # klein genug für langsame Netzlaufwerke/NAS (dort mit -OhnePapierkorb)
    'Netz'       = @{ Text = '1.560 kleine Dateien (1–8 KB), 156 Ordner'; Breite = 5; Tiefe = 3; Dateien = 10; Min = 1024; Max = 8192 }
}

function Neue-Daten($name) {
    $d = $szenarioDaten[$name]
    $pfad = Join-Path $Ziel ("$name-" + [guid]::NewGuid().ToString('N').Substring(0, 6))
    $n = [TestDaten]::Erzeuge($pfad, $d.Breite, $d.Tiefe, $d.Dateien, $d.Min, $d.Max)
    [GC]::Collect()
    Start-Sleep -Milliseconds 500   # Schreibcache etwas abklingen lassen
    return @{ Pfad = $pfad; Anzahl = $n }
}

# Nur die eigenen Testeinträge aus dem Papierkorb entfernen ($I-Datei nennt den Originalpfad)
function Papierkorb-Aufraeumen {
    $sid = [Security.Principal.WindowsIdentity]::GetCurrent().User.Value
    $lw = [IO.Path]::GetPathRoot((Resolve-Path -LiteralPath $Ziel).ProviderPath)
    $bin = Join-Path $lw "`$Recycle.Bin\$sid"
    if (-not (Test-Path -LiteralPath $bin)) { return }
    Get-ChildItem -LiteralPath $bin -Force -Filter '$I*' | ForEach-Object {
        $b = [IO.File]::ReadAllBytes($_.FullName)
        if ($b.Length -lt 30) { return }
        $orig = [Text.Encoding]::Unicode.GetString($b, 28, $b.Length - 30)
        if ($orig.StartsWith($Ziel, [StringComparison]::OrdinalIgnoreCase)) {
            $r = Join-Path $bin ('$R' + $_.Name.Substring(2))
            if (Test-Path -LiteralPath $r) { & $Exe $r /endgueltig /ja /ruhig /keinprotokoll | Out-Null }
            Remove-Item -LiteralPath $_.FullName -Force
        }
    }
}

function Miss($methode, $pfad) {
    $sw = [Diagnostics.Stopwatch]::StartNew()
    switch -Wildcard ($methode) {
        'Explorer endgültig'  { [Microsoft.VisualBasic.FileIO.FileSystem]::DeleteDirectory($pfad, 'OnlyErrorDialogs', 'DeletePermanently') }
        'Explorer Papierkorb' { [Microsoft.VisualBasic.FileIO.FileSystem]::DeleteDirectory($pfad, 'OnlyErrorDialogs', 'SendToRecycleBin') }
        'rd /s /q'            { cmd /c "rd /s /q `"$pfad`"" }
        'HS-fDel endgültig'   { & $Exe $pfad /endgueltig /ja /ruhig /keinprotokoll | Out-Null }
        'HS-fDel Papierkorb'  { & $Exe $pfad /papierkorb /ruhig /keinprotokoll | Out-Null }
        'Variante *'          { $a = $methode.Substring(9).Split(' '); & $Exe $pfad /endgueltig /ja /ruhig /keinprotokoll "/methode:$($a[0])" "/parallel:$($a[1])" | Out-Null }
    }
    $sw.Stop()
    if (Test-Path -LiteralPath $pfad) { throw "$methode hat '$pfad' nicht vollständig gelöscht." }
    return $sw.Elapsed.TotalSeconds
}

if ($Varianten) {
    $methoden = foreach ($m in 'NtRelativ', 'NtBeimSchliessen', 'Win32Pfad') { foreach ($p in 1, 4, 8, 16, 32) { "Variante $m $p" } }
} else {
    $methoden = @('Explorer endgültig', 'rd /s /q', 'HS-fDel endgültig')
    if (-not $OhnePapierkorb) { $methoden += 'Explorer Papierkorb', 'HS-fDel Papierkorb' }
}

New-Item -ItemType Directory -Force $Ziel | Out-Null
$Ziel = (Resolve-Path -LiteralPath $Ziel).ProviderPath
$cpu = (Get-CimInstance Win32_Processor | Select-Object -First 1).Name.Trim()
$disk = try { $p = Get-Partition -DriveLetter $Ziel[0] -ErrorAction Stop; (Get-Disk -Number $p.DiskNumber).FriendlyName } catch { '?' }
Write-Host "HS-FastDelete – Zeitmessung gegen den Explorer"
Write-Host "Rechner: $cpu, $([Environment]::ProcessorCount) logische Kerne; Datenträger: $disk; Ziel: $Ziel"
Write-Host "Programm: $Exe"
Write-Host ''

$ergebnisse = @()
foreach ($s in $Szenarien) {
    Write-Host "Szenario $s – $($szenarioDaten[$s].Text)"
    foreach ($m in $methoden) {
        $zeiten = @()
        for ($i = 1; $i -le $Wiederholungen; $i++) {
            $d = Neue-Daten $s
            $t = Miss $m $d.Pfad
            if ($m -like '*Papierkorb') { Papierkorb-Aufraeumen }
            $zeiten += $t
            Write-Host ("  {0,-30} Lauf {1}: {2,8:N2} s  ({3:N0} Elemente)" -f $m, $i, $t, $d.Anzahl)
        }
        $median = ($zeiten | Sort-Object)[[int][math]::Floor(($zeiten.Count - 1) / 2)]
        $ergebnisse += [pscustomobject]@{ Szenario = $s; Methode = $m; Median = $median; Elemente = $d.Anzahl }
    }
}

Write-Host ''
Write-Host 'Ergebnis (Median, Faktor = wie viel schneller als der Explorer mit derselben Löschart):'
$tabelle = foreach ($e in $ergebnisse) {
    $bezug = if ($e.Methode -like '*Papierkorb') { 'Explorer Papierkorb' } else { 'Explorer endgültig' }
    $ref = $ergebnisse | Where-Object { $_.Szenario -eq $e.Szenario -and $_.Methode -eq $bezug } | Select-Object -First 1
    [pscustomobject]@{
        Szenario = $e.Szenario
        Methode  = $e.Methode
        Sekunden = [math]::Round($e.Median, 2)
        'Elemente/s' = [math]::Round($e.Elemente / [math]::Max($e.Median, 0.001))
        Faktor   = if ($ref) { '{0:N1}×' -f ($ref.Median / [math]::Max($e.Median, 0.001)) } else { '' }
    }
}
$tabelle | Format-Table -AutoSize | Out-String | Write-Host
if ($Bericht) { $tabelle | Export-Csv -LiteralPath $Bericht -NoTypeInformation -Encoding UTF8 -Delimiter ';' }
Remove-Item -LiteralPath $Ziel -Recurse -Force -ErrorAction SilentlyContinue
