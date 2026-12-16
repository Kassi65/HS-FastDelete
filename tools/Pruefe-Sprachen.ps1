#Requires -Version 5.1
<#
  Prüft die Texte des Programms:
    - Jede <Name>.resx (Englisch) hat <Name>.de.resx, .es.resx und .fr.resx mit denselben Schlüsseln.
    - Die Platzhalter {0}, {1} … stimmen in allen Sprachen überein, kein Text ist leer.
    - Jeder im Code verwendete Schlüssel (T("…"), F("…")) ist vorhanden.
  Hinweis (kein Fehler): Schlüssel, die im Code nirgends vorkommen.
  Beispiel:  .\tools\Pruefe-Sprachen.ps1
#>
param([string]$Wurzel = (Split-Path $PSScriptRoot))
$ErrorActionPreference = 'Stop'
$fehler = New-Object System.Collections.Generic.List[string]

function Get-Texte([string]$Pfad) {
    $texte = [ordered]@{}
    $xml = [xml](Get-Content -LiteralPath $Pfad -Raw -Encoding UTF8)
    foreach ($d in $xml.root.data) { if ($d) { $texte[$d.name] = [string]$d.value } }
    $texte
}

function Get-Platzhalter([string]$Text) {
    ([regex]::Matches($Text, '\{(\d+)[^}]*\}') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique) -join ','
}

$ohne = '\\(bin|obj|dist|_lokal|legacy)\\'
$quellen = @(Join-Path $Wurzel 'src')
# In der Vorlage liegen die Design-Dateien außerhalb (HS-CoopDesign\design)
$design = Join-Path $Wurzel '..\design'
if (Test-Path -LiteralPath $design) { $quellen += $design }

$dateien = Get-ChildItem -LiteralPath $quellen -Recurse -File | Where-Object { $_.FullName -notmatch $ohne }
$neutral = $dateien | Where-Object { $_.Name -like '*.resx' -and $_.Name -notmatch '\.(de|es|fr)\.resx$' }
if (-not $neutral) { throw "Keine .resx-Dateien unter '$Wurzel' gefunden." }

$alle = @{}
foreach ($datei in $neutral) {
    $en = Get-Texte $datei.FullName
    foreach ($k in $en.Keys) { $alle[$k] = $datei.Name }
    foreach ($sprache in 'de', 'es', 'fr') {
        $pfad = $datei.FullName -replace '\.resx$', ".$sprache.resx"
        if (-not (Test-Path -LiteralPath $pfad)) { $fehler.Add("$($datei.Name): Datei für '$sprache' fehlt."); continue }
        $andere = Get-Texte $pfad
        foreach ($k in $en.Keys) {
            if (-not $andere.Contains($k)) { $fehler.Add("$($datei.Name) [$sprache]: Schlüssel '$k' fehlt."); continue }
            if (-not $andere[$k] -and $en[$k]) { $fehler.Add("$($datei.Name) [$sprache]: '$k' ist leer.") }
            if ((Get-Platzhalter $en[$k]) -ne (Get-Platzhalter $andere[$k])) {
                $fehler.Add("$($datei.Name) [$sprache]: '$k' hat andere Platzhalter als die englische Fassung.")
            }
        }
        foreach ($k in $andere.Keys) { if (-not $en.Contains($k)) { $fehler.Add("$($datei.Name) [$sprache]: '$k' gibt es auf Englisch nicht.") } }
    }
}

$code = ($dateien | Where-Object { $_.Extension -in '.cs', '.xaml' } |
         ForEach-Object { Get-Content -LiteralPath $_.FullName -Raw -Encoding UTF8 }) -join "`n"
foreach ($m in [regex]::Matches($code, '(?<![\w.])(?:DesignTexte\.|Texte\.)?[TF]\("(\w+)"')) {
    $k = $m.Groups[1].Value
    if (-not $k.EndsWith('_') -and -not $alle.ContainsKey($k)) { $fehler.Add("Im Code verwendet, aber nicht vorhanden: '$k'.") }
}
# unbenutzt: weder als "Schlüssel" noch als Anfang eines zusammengesetzten Schlüssels ("Praefix_" + …) im Code
$praefixe = [regex]::Matches($code, '"(\w+_)"') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique
$unbenutzt = foreach ($k in $alle.Keys) {
    if ($code.Contains("`"$k`"")) { continue }
    if ($praefixe | Where-Object { $k.StartsWith($_) }) { continue }
    $k
}
if ($unbenutzt) { Write-Host "Hinweis – im Code nicht gefunden: $(($unbenutzt | Sort-Object) -join ', ')" }

if ($fehler.Count) {
    $fehler | Sort-Object -Unique | ForEach-Object { Write-Host $_ -ForegroundColor Red }
    throw "Sprachprüfung fehlgeschlagen ($($fehler.Count) Fehler)."
}
Write-Host "Sprachen geprüft: $($alle.Count) Texte in de, en, es, fr."
