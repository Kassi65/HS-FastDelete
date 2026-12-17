#Requires -Version 5.1
<#
  Listet für alle Kindfenster eines laufenden Programms die MSAA-Angaben auf:
  Rolle | Name | Tastenkürzel | Beschreibung.
  (UI Automation zeigt WinForms-Steuerelemente oft nur als „Pane“ ohne Namen – MSAA ist aussagekräftiger.)
  Beispiel:  .\tools\Pruefe-Barrierefreiheit.ps1 -ProcessId 1234 [-Filter 'Ziel|Format']
  Prüfen: Jedes Bedienelement hat einen Namen, Eingabefelder melden das Kürzel ihrer Bezeichnung.
#>
param([Parameter(Mandatory)][int]$ProcessId, [string]$Filter = '.')
Add-Type -ReferencedAssemblies Accessibility -TypeDefinition @"
using System; using System.Runtime.InteropServices; using System.Collections.Generic; using Accessibility;
public static class Msaa {
  [DllImport("oleacc.dll")] static extern int AccessibleObjectFromWindow(IntPtr h, uint id, ref Guid g, [MarshalAs(UnmanagedType.Interface)] out IAccessible o);
  delegate bool EnumProc(IntPtr h, IntPtr l);
  [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr p, EnumProc f, IntPtr l);
  public static List<string> Dump(IntPtr top) {
    var res = new List<string>(); Guid g = new Guid("618736E0-3C3D-11CF-810C-00AA00389B71");
    EnumChildWindows(top, (h, l) => { IAccessible a; if (AccessibleObjectFromWindow(h, 0xFFFFFFFC, ref g, out a) == 0 && a != null) {
        string n = null, k = null, d = null; object r = null;
        try { n = a.get_accName(0); } catch {} try { k = a.get_accKeyboardShortcut(0); } catch {} try { d = a.get_accDescription(0); } catch {} try { r = a.get_accRole(0); } catch {}
        res.Add(r + " | " + n + " | " + k + " | " + d); }
      return true; }, IntPtr.Zero);
    return res; } }
"@
$p = Get-Process -Id $ProcessId
# Direkt nach dem Start gibt es noch kein Hauptfenster. Mit Handle 0 würde EnumChildWindows alle Fenster
# des Desktops durchsuchen und an einem nicht reagierenden hängen bleiben.
$bis = (Get-Date).AddSeconds(10)
while ($p.MainWindowHandle -eq [IntPtr]::Zero -and -not $p.HasExited -and (Get-Date) -lt $bis) { Start-Sleep -Milliseconds 200; $p.Refresh() }
if ($p.MainWindowHandle -eq [IntPtr]::Zero) { throw "Prozess $ProcessId ($($p.ProcessName)) hat kein sichtbares Hauptfenster." }
[Msaa]::Dump($p.MainWindowHandle) | Where-Object { $_ -match $Filter }
