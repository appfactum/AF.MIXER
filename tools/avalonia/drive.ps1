# Bedient AF.MIXER mit echter Maus und Tastatur und hält jeden Schritt als Bild fest. Läuft gleich für die WPF- und die
# Avalonia-Fassung; so zeigt der Vergleich der Bilder jeden Unterschied.
param([string]$Program, [string]$Output)
New-Item -ItemType Directory -Force $Output | Out-Null
Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing @'
using System; using System.Drawing; using System.Drawing.Imaging; using System.Runtime.InteropServices; using System.Text; using System.Collections.Generic;
public static class Native {
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern void mouse_event(uint flags, int x, int y, int data, IntPtr extra);
  [DllImport("user32.dll")] public static extern void keybd_event(byte key, byte scan, uint flags, IntPtr extra);
  [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr w, IntPtr a, int x, int y, int cx, int cy, uint f);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr w);
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr w, int c);
  [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr w, uint m, IntPtr a, IntPtr b);
  [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr w);
  [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr w);
  [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr w);
  [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr w, out uint p);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetWindowTextW(IntPtr w, StringBuilder t, int n);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr w, out R r);
  public delegate bool E(IntPtr w, IntPtr l);
  [DllImport("user32.dll")] public static extern bool EnumWindows(E e, IntPtr l);
  public struct R { public int L, T, Ri, B; }
  // Anteil der Bildpunkte in Promille, die sich zwischen zwei Aufnahmen eines Ausschnitts geändert haben.
  public static int Changed(int x, int y, int w, int h, int wait) { int[] a = Grab(x, y, w, h); System.Threading.Thread.Sleep(wait); int[] b = Grab(x, y, w, h); long n = 0; for (int i = 0; i < a.Length; i++) { int d = Math.Abs((a[i] & 255) - (b[i] & 255)) + Math.Abs((a[i] >> 8 & 255) - (b[i] >> 8 & 255)) + Math.Abs((a[i] >> 16 & 255) - (b[i] >> 16 & 255)); if (d > 24) n++; } return (int)(n * 1000 / a.Length); }
  static int[] Grab(int x, int y, int w, int h) { using (var p = new Bitmap(w, h, PixelFormat.Format32bppRgb)) { using (var g = Graphics.FromImage(p)) g.CopyFromScreen(x, y, 0, 0, p.Size); var d = p.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb); var r = new int[w * h]; Marshal.Copy(d.Scan0, r, 0, r.Length); p.UnlockBits(d); return r; } }
  public static List<string> Windows(uint pid) { var result = new List<string>(); EnumWindows((w, l) => { uint p; GetWindowThreadProcessId(w, out p); if (p == pid && IsWindowVisible(w)) { var t = new StringBuilder(300); GetWindowTextW(w, t, 300); R r; GetWindowRect(w, out r); result.Add(w + "|" + t + "|" + r.L + "," + r.T + "," + (r.Ri - r.L) + "x" + (r.B - r.T)); } return true; }, IntPtr.Zero); return result; }
}
'@
[Native]::SetProcessDPIAware() | Out-Null
$log = Join-Path $Output 'lauf.txt'
function Note($text) { "$text" | Out-File $log -Append -Encoding utf8; Write-Host $text }
$script:number = 0
function Shot($name) {
  $script:number++
  $picture = New-Object Drawing.Bitmap 1600, 950
  $graphics = [Drawing.Graphics]::FromImage($picture)
  $graphics.CopyFromScreen(0, 0, 0, 0, $picture.Size)
  $picture.Save((Join-Path $Output ('{0:00}-{1}.png' -f $script:number, $name)))
  $graphics.Dispose(); $picture.Dispose()
  Note ("{0:00} {1}: {2}" -f $script:number, $name, (([Native]::Windows($process.Id)) -join '  '))
}
function MoveMouse($x, $y) { [Native]::SetCursorPos($x, $y) | Out-Null; [Native]::mouse_event(1, 1, 0, 0, [IntPtr]::Zero); [Native]::mouse_event(1, -1, 0, 0, [IntPtr]::Zero); Start-Sleep -Milliseconds 60 }
function Click($x, $y, $count = 1) { MoveMouse $x $y; for ($i = 0; $i -lt $count; $i++) { [Native]::mouse_event(2, 0, 0, 0, [IntPtr]::Zero); Start-Sleep -Milliseconds 30; [Native]::mouse_event(4, 0, 0, 0, [IntPtr]::Zero); Start-Sleep -Milliseconds 60 }; Start-Sleep -Milliseconds 700 }
function RightClick($x, $y) { MoveMouse $x $y; [Native]::mouse_event(8, 0, 0, 0, [IntPtr]::Zero); Start-Sleep -Milliseconds 30; [Native]::mouse_event(16, 0, 0, 0, [IntPtr]::Zero); Start-Sleep -Milliseconds 800 }
function Drag($x1, $y1, $x2, $y2, $shotName = '') {
  MoveMouse $x1 $y1; [Native]::mouse_event(2, 0, 0, 0, [IntPtr]::Zero); Start-Sleep -Milliseconds 120
  for ($i = 1; $i -le 20; $i++) { MoveMouse ([int]($x1 + ($x2 - $x1) * $i / 20)) ([int]($y1 + ($y2 - $y1) * $i / 20)) }
  Start-Sleep -Milliseconds 300; if ($shotName) { Shot $shotName }
  [Native]::mouse_event(4, 0, 0, 0, [IntPtr]::Zero); Start-Sleep -Milliseconds 800
}
function Key([byte[]]$keys) { foreach ($k in $keys) { [Native]::keybd_event($k, 0, 0, [IntPtr]::Zero) }; Start-Sleep -Milliseconds 50; [array]::Reverse($keys); foreach ($k in $keys) { [Native]::keybd_event($k, 0, 2, [IntPtr]::Zero) }; Start-Sleep -Milliseconds 600 }
function Motion($name, $x, $y, $w, $h) { $parts = foreach ($pass in 1..6) { [Native]::Changed($x, $y, $w, $h, 180) }; Note ("Bewegung {0}: {1} Promille" -f $name, ($parts -join ' ')) }
function Load($name) { $process.Refresh(); $before = $process.TotalProcessorTime; $start = Get-Date; Start-Sleep -Seconds 6; $process.Refresh(); $share = ($process.TotalProcessorTime - $before).TotalSeconds / ((Get-Date) - $start).TotalSeconds * 100; Note ("Last {0}: {1:0.0} % eines Kerns, {2:0} MB" -f $name, $share, ($process.WorkingSet64 / 1MB))
  # Hängt die Oberfläche, sagt die Aufrufkette, woran.
  if ($share -gt 80 -and (Get-Command dotnet-stack -ErrorAction SilentlyContinue)) { for ($pass = 1; $pass -le 3; $pass++) { dotnet-stack report -p $process.Id | Out-File (Join-Path $Output "stapel-$name-$pass.txt") -Encoding utf8; Start-Sleep -Milliseconds 300 } } }

$folder = Join-Path $env:APPDATA 'AF.MIXER'
New-Item -ItemType Directory -Force $folder | Out-Null
'{"IsFirstRunCompleted":true,"ShowStartPage":false,"ScanPluginsOnStart":false,"DesignGeneration":1,"PerformanceGeneration":1,"Language":"de","Theme":"Dark","IsPrecomputeEnabled":false,"CheckForUpdates":false,"IsDiagnosticsLogEnabled":true}' | Set-Content "$folder\settings.json"
Remove-Item "$env:LOCALAPPDATA\AF.MIXER\diagnose.txt" -ErrorAction SilentlyContinue
$clock = [Diagnostics.Stopwatch]::StartNew()
$process = Start-Process $Program -PassThru
foreach ($moment in 1..4) { Start-Sleep -Milliseconds 900; Shot "start-$moment" }
$window = $null
while ($clock.Elapsed.TotalSeconds -lt 60 -and -not $window) { Start-Sleep -Milliseconds 100; $window = [Native]::Windows($process.Id) | Where-Object { $_ -match 'x' -and [int](($_ -split '\|')[2] -split '[,x]')[2] -gt 900 } | Select-Object -First 1 }
Note ("Hauptfenster nach {0:0} ms: {1}" -f $clock.ElapsedMilliseconds, $window)
if ($window) {
  $handle = [IntPtr][long]($window -split '\|')[0]
  Start-Sleep -Seconds 6
  # Avalonia-Fenster haben unter Windows einen unsichtbaren Rand von 8 Punkten; der sichtbare Teil soll gleich liegen.
  $border = if ($window -match '1456x') { 8 } else { 0 }
  $top = if ($window -match 'x916') { 8 } else { 0 }
  [Native]::SetWindowPos($handle, [IntPtr]::Zero, -$border, -$top, 1600 + 2 * $border, 950 + $border + $top, 0x40) | Out-Null
  [Native]::SetForegroundWindow($handle) | Out-Null
  Start-Sleep -Seconds 3; MoveMouse 760 700; Shot 'hauptfenster'; Load 'Ruhe'
  # Bewegung bei laufender Wiedergabe
  Click 50 75; Click 84 75; Start-Sleep -Seconds 9; Shot 'spielt'
  Motion 'Arrangement' 430 230 880 260; Motion 'Mixer' 250 540 700 180; Motion 'Anzeige' 1000 590 290 120; Load 'Wiedergabe im Arrangement'
  Click 50 75; Click 490 123; Start-Sleep -Seconds 12; Shot 'visualizer-spielt'; Motion 'Visualizer' 290 160 720 400; Load 'Visualizer bei Wiedergabe'
  foreach ($style in 1..4) { Click (110 + 162 * $style) 640; Start-Sleep -Seconds 2; Shot "visualizer-stil-$style"; Motion "Visualizer Stil $style" 290 160 720 400; if ($style -eq 2) { Click 50 75 } }
  Click 124 75; Click 62 123; Start-Sleep -Seconds 1
  foreach ($instrument in 'NEBULA', 'MATERIA', 'VECTOR', 'PRISMA', 'SCHWARM') {
    Click 1460 225; Key 0x11, 0x41; foreach ($letter in $instrument.ToCharArray()) { [Native]::keybd_event([byte]$letter, 0, 0, [IntPtr]::Zero); [Native]::keybd_event([byte]$letter, 0, 2, [IntPtr]::Zero); Start-Sleep -Milliseconds 40 }
    Start-Sleep -Seconds 1; Click 1450 405; Click 1492 692; Start-Sleep -Seconds 3; Key 0x11, 0x10, 0x45; Start-Sleep -Seconds 4
    $editor = [Native]::Windows($process.Id) | Where-Object { -not $_.StartsWith("$handle|") -and [int](($_ -split '\|')[2] -split '[,x]')[2] -gt 600 } | Select-Object -First 1
    Note "Fenster ${instrument}: $editor"
    if ($editor) {
      $editorHandle = [IntPtr][long]($editor -split '\|')[0]
      [Native]::SetWindowPos($editorHandle, [IntPtr]::Zero, 0, 0, 1480, 1040, 0x40) | Out-Null; Start-Sleep -Seconds 1
      Click 745 80; Start-Sleep -Seconds 2; Shot "instrument-$instrument"; Motion $instrument 40 250 1300 300; Load $instrument
      [Native]::SetForegroundWindow($editorHandle) | Out-Null; $null = [Native]::PostMessage($editorHandle, 0x10, [IntPtr]::Zero, [IntPtr]::Zero); Start-Sleep -Seconds 1
    }
    [Native]::SetForegroundWindow($handle) | Out-Null; Start-Sleep -Milliseconds 500
  }
  Click 1460 225; Key 0x11, 0x41; Key 0x2E; Click 50 75
  Click 62 21; Shot 'menue-projekt'; Key 0x1B; Key 0x1B
  MoveMouse 205 75; Start-Sleep -Milliseconds 1500; Shot 'tooltip'
  Click 300 275; Shot 'spur-gewaehlt'
  Drag 313 612 313 590 'fader-ziehen'; Shot 'fader-danach'
  RightClick 1100 290; Shot 'clip-rechtsklick'; Key 0x1B
  Click 620 350 2; Shot 'doppelklick-spur'; Key 0x1B
  Drag 1420 440 700 370 'klang-ziehen'; Shot 'klang-abgelegt'
  Click 84 75; Start-Sleep -Seconds 1; Shot 'wiedergabe'; Load 'Wiedergabe'; Click 124 75
  Click 145 123; Start-Sleep -Seconds 1; Shot 'mixer'; Click 1128 222; Shot 'anzeige-liste'; Click 1100 300; Start-Sleep -Milliseconds 500; Shot 'anzeige-gewaehlt'
  Click 242 123; Start-Sleep -Seconds 1; Shot 'spielplatz'
  Click 330 123; Start-Sleep -Seconds 1; Shot 'automation'
  Click 412 123; Start-Sleep -Seconds 1; Shot 'routing'
  Click 490 123; Start-Sleep -Seconds 1; Shot 'routing-2'; Click 570 123; Start-Sleep -Seconds 4; Start-Sleep -Seconds 4; Shot 'visualizer'; Load 'Visualizer'
  Click 62 123; Start-Sleep -Seconds 1
  Click 388 302; Start-Sleep -Seconds 3; Shot 'instrument'
  $editor = [Native]::Windows($process.Id) | Where-Object { -not $_.StartsWith("$handle|") -and [int](($_ -split '\|')[2] -split '[,x]')[2] -gt 600 } | Select-Object -First 1
  if ($editor) {
    $editorHandle = [IntPtr][long]($editor -split '\|')[0]
    [Native]::SetWindowPos($editorHandle, [IntPtr]::Zero, 0, 0, 0, 0, 0x41) | Out-Null; Start-Sleep -Seconds 1; Shot 'instrument-vorn'
    [Native]::SetWindowPos($editorHandle, [IntPtr]::Zero, 0, 0, 0, 0, 0x83) | Out-Null; Start-Sleep -Seconds 1
  }
  [Native]::SetForegroundWindow($handle) | Out-Null
  Click 1390 21; Start-Sleep -Seconds 2; Shot 'einstellungen'
  Key 0x1B; Key 0x11, 0x5A; Shot 'rueckgaengig'
  Click 1018 75; foreach ($letter in 0x4D, 0x49, 0x58) { Key $letter }; Shot 'befehlssuche'; Key 0x1B
  Key 0x1B; Key 0x11, 0x31; Shot 'arrangement-taste'; Click 50 76; Click 30 140; Click 62 123; Start-Sleep -Seconds 1; Shot 'arrangement'
  Click 1180 275 2; Start-Sleep -Seconds 2; Shot 'drum-editor'
  Drag 700 640 760 640; Shot 'drum-gemalt'
  RightClick 700 700; Shot 'drum-menue'; Key 0x1B
  Click 1180 365 2; Start-Sleep -Seconds 1; Shot 'piano-roll'
  Click 100 232; Shot 'klangwahl'; Key 0x28; Key 0x28; Shot 'klangwahl-tasten'; Key 0x1B; Shot 'klangwahl-zu'
  Key 0x11, 0x10, 0x50; Start-Sleep -Seconds 2; Shot 'projekt-einstellungen'; Key 0x1B; Start-Sleep -Seconds 1
  Key 0x11, 0x4F; Start-Sleep -Seconds 6; Shot 'datei-oeffnen'; Key 0x1B; Start-Sleep -Seconds 1; Shot 'datei-zu'
  Key 0x11, 0x45; Start-Sleep -Seconds 2; Shot 'export'; Key 0x1B; Start-Sleep -Seconds 1; Shot 'export-zu'
  Click 760 21 2; Start-Sleep -Seconds 2; Shot 'maximiert'; Click 760 21 2; Start-Sleep -Seconds 2; Shot 'wiederhergestellt'
  Drag 760 21 800 60; Shot 'fenster-verschoben'; MoveMouse 800 60; Drag 800 60 760 21; MoveMouse 1420 21; Start-Sleep -Milliseconds 800; MoveMouse 1535 21; Start-Sleep -Seconds 2; Shot 'maximieren-auswahl'; MoveMouse 800 500; Start-Sleep -Seconds 1; Drag 1599 500 1500 500; Shot 'schmaler'; Drag 1499 500 1599 500
  Click 1232 21; Start-Sleep -Seconds 2; Shot 'hell'; Click 145 123; Start-Sleep -Seconds 1; Shot 'hell-mixer'; Click 1355 21; Start-Sleep -Seconds 2; Shot 'englisch'; Click 1517 75; Start-Sleep -Seconds 1; Click 62 123; Start-Sleep -Seconds 1; Shot 'experte'
  Click 1232 21
  # Textfeld: Tippen, Markieren, Löschen; danach die Seiten der Einstellungen
  Key 0x1B; Key 0x11, 0xBC; Start-Sleep -Seconds 1
  $row = 181; foreach ($page in 1..12) { Click 110 $row; Shot "einstellung-$page"; $row += 35 }
  Click 30 140; Click 62 123; Start-Sleep -Seconds 1
  # Fenster „MIDI-Geräte und SysEx“ über die Befehlssuche
  Key 0x11, 0x4B; foreach ($letter in 0x53, 0x59, 0x53, 0x45, 0x58) { Key $letter }; Key 0x0D; Start-Sleep -Seconds 2; Shot 'sysex'; Key 0x1B; Start-Sleep -Seconds 1
  Click 1460 225; foreach ($letter in 0x42, 0x41, 0x53, 0x53) { Key $letter }; Start-Sleep -Seconds 1; Shot 'suche'
  Key 0x11, 0x41; Key 0x2E; Shot 'suche-leer'
  Click 1420 184; Start-Sleep -Seconds 1; Shot 'loops'
  Click 1485 184; Start-Sleep -Seconds 1; Shot 'dateien'
  Click 1545 184; Start-Sleep -Seconds 1; Shot 'plugins'
  Click 1410 184; Click 1385 328; Shot 'filter-liste'; Click 1385 425; Shot 'filter-gewaehlt'
  Click 1535 21; Start-Sleep -Seconds 1; Note "maximiert: $([Native]::IsZoomed($handle))"; Click 1855 21; Start-Sleep -Seconds 1; Note "wieder normal: $(-not [Native]::IsZoomed($handle))"
  Click 1490 21; Start-Sleep -Seconds 1; Note "minimiert: $([Native]::IsIconic($handle))"; [Native]::ShowWindow($handle, 9) | Out-Null; Start-Sleep -Seconds 1; [Native]::SetForegroundWindow($handle) | Out-Null
  $process.Refresh(); Note "läuft noch: $(-not $process.HasExited)"
  if (-not $process.HasExited) { Click 1580 21; Start-Sleep -Seconds 4; Shot 'schliessen'; $process.Refresh(); Note "geschlossen mit X: $($process.HasExited)"; if (-not $process.HasExited) { $process.CloseMainWindow() | Out-Null; Start-Sleep -Seconds 4 } }
}
$diagnose = "$env:LOCALAPPDATA\AF.MIXER\diagnose.txt"
if (Test-Path $diagnose) { Copy-Item $diagnose (Join-Path $Output 'diagnose.txt') }
$process.Refresh(); if (-not $process.HasExited) { Stop-Process -Id $process.Id -Force } else { Note "Ende: $($process.ExitCode)" }
Get-WinEvent -FilterHashtable @{ LogName = 'Application'; ProviderName = '.NET Runtime' } -MaxEvents 3 -ErrorAction SilentlyContinue | ForEach-Object { Note $_.Message }
exit 0
