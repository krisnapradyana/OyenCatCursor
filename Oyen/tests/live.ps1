# Runs the real app on the desktop for about a minute. Never moves the mouse.
# The input part clicks and scrolls, but only on a test window it opens under the pointer.
param([string]$Bin = "$PSScriptRoot\..\bin", [string]$Shot, [ValidateSet("all", "basics", "input", "cpu", "settings")][string]$Only = "all")
$exe = (Resolve-Path "$Bin\Oyen.exe").Path
if (Get-Process Oyen -ErrorAction SilentlyContinue) { throw 'Oyen is already running. Quit it first.' }
Add-Type -AssemblyName System.Drawing
Add-Type @'
using System; using System.Runtime.InteropServices;
public static class T {
  [StructLayout(LayoutKind.Sequential)] public struct II { public int Icon, X, Y; public IntPtr Mask, Color; }
  [StructLayout(LayoutKind.Sequential)] public struct R { public int L, T, Rt, B; }
  [StructLayout(LayoutKind.Sequential)] public struct P { public int X, Y; }
  [DllImport("user32.dll")] static extern IntPtr LoadCursor(IntPtr h, int id);
  [DllImport("user32.dll")] static extern bool GetIconInfo(IntPtr h, out II i);
  [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string t);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out R r);
  [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(P p);
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  public static string Arrow() { II i; if (!GetIconInfo(LoadCursor(IntPtr.Zero, 32512), out i)) return "error"; DeleteObject(i.Mask); DeleteObject(i.Color); return i.X + "," + i.Y; }
}
'@
[void][T]::SetProcessDPIAware()
$script:bad = 0
function Assert-That($name, $ok, $detail) { if (-not $ok) { $script:bad++ }; "{0}  {1}  {2}" -f $(if ($ok) {'PASS'} else {'FAIL'}), $name, $detail }
function Get-Cpu($p, $sec) { $p.Refresh(); $a = $p.TotalProcessorTime; $w = [Diagnostics.Stopwatch]::StartNew(); Start-Sleep $sec; $p.Refresh(); [math]::Round(($p.TotalProcessorTime - $a).TotalSeconds / $w.Elapsed.TotalSeconds * 100, 1) }

$normal = [T]::Arrow()
if ($Only -in 'all', 'basics') {
$cat = Start-Process $exe -PassThru; Start-Sleep 3
Assert-That 'arrow becomes the dot' ([T]::Arrow() -ne $normal) "hotspot $normal -> $([T]::Arrow())"
$h = [T]::FindWindow([NullString]::Value, 'Oyen'); $r = New-Object T+R; [void][T]::GetWindowRect($h, [ref]$r)
$p = New-Object T+P; $p.X = ($r.L + $r.Rt) / 2; $p.Y = $r.T + ($r.B - $r.T) * 0.55
Assert-That 'clicks pass through the cat' ($h -ne [IntPtr]::Zero -and [T]::WindowFromPoint($p) -ne $h) "window $($r.Rt - $r.L)x$($r.B - $r.T)"
if ($Shot) { $b = New-Object Drawing.Bitmap ($r.Rt - $r.L), ($r.B - $r.T); $g = [Drawing.Graphics]::FromImage($b); $g.CopyFromScreen($r.L, $r.T, 0, 0, $b.Size); $b.Save($Shot); $g.Dispose() }
Start-Process $exe '--pause' -Wait; Start-Sleep 1
Assert-That 'pause hides cat and restores arrow' (-not [T]::IsWindowVisible($h) -and [T]::Arrow() -eq $normal) ''
Start-Process $exe '--pause' -Wait; Start-Sleep 1
Assert-That 'resume brings both back' ([T]::IsWindowVisible($h) -and [T]::Arrow() -ne $normal) ''
Start-Process $exe '--quit' -Wait; [void]$cat.WaitForExit(4000); Start-Sleep 1
Assert-That 'quit restores arrow and leaves nothing running' ($cat.HasExited -and [T]::Arrow() -eq $normal -and -not (Get-Process Oyen -ErrorAction SilentlyContinue)) ''

$cat = Start-Process $exe -PassThru; Start-Sleep 2; $dot = [T]::Arrow()
Stop-Process -Id $cat.Id -Force; Start-Sleep 2
Assert-That 'forced kill restores arrow' ($dot -ne $normal -and [T]::Arrow() -eq $normal -and -not (Get-Process Oyen -ErrorAction SilentlyContinue)) ''

}
if ($Only -in 'all', 'cpu') {
$cores = [Environment]::ProcessorCount
$cat = Start-Process $exe '--demo 15' -PassThru -RedirectStandardOutput "$env:TEMP\oyen-demo.txt"; Start-Sleep 7
$cpu = Get-Cpu $cat 7; [void]$cat.WaitForExit(6000)
Assert-That "constant motion under 1% of the whole CPU ($cores threads)" ($cpu / $cores -lt 1) "$([math]::Round($cpu / $cores, 2))% of the CPU, $cpu% of one core, $(Get-Content "$env:TEMP\oyen-demo.txt")"
$cat = Start-Process $exe '--still 21' -PassThru; Start-Sleep 9 # let .NET finish compiling first

$cpu = Get-Cpu $cat 10; $ram = [math]::Round($cat.WorkingSet64/1MB); [void]$cat.WaitForExit(6000)
Assert-That 'resting CPU under 2% of a core' ($cpu -lt 2) "$cpu%  RAM $ram MB"
$cat = Start-Process $exe '--nap 19' -PassThru; Start-Sleep 9
$cpu = Get-Cpu $cat 8; [void]$cat.WaitForExit(6000)
Assert-That 'napping CPU under 1% of a core' ($cpu -lt 1) "$cpu%"
}
if ($Only -in 'all', 'input') {
# Real mouse events, caught by our own window.
Add-Type -AssemblyName System.Windows.Forms
Add-Type @'
using System; using System.Runtime.InteropServices;
public static class M {
  [DllImport("user32.dll")] public static extern void mouse_event(int f, int x, int y, int d, IntPtr e);
  [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr h, int f);
  [StructLayout(LayoutKind.Sequential)] struct L { public int Size; public uint Time; }
  [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref L l);
  public static double Idle() { var l = new L { Size = 8 }; GetLastInputInfo(ref l); return unchecked((uint)Environment.TickCount - l.Time) / 1000.0; }
}
'@
for ($i = 0; $i -lt 80 -and [M]::Idle() -lt 3; $i++) { Start-Sleep -Milliseconds 500 } # wait for the user to pause
if ([M]::Idle() -lt 3) { 'SKIPPED  input test: the PC is in use'; exit 2 }
$log = "$env:TEMP\oyen-log.txt"
$cat = Start-Process $exe '--log' -PassThru -RedirectStandardOutput $log; Start-Sleep 2
$script:clicks = 0; $sent = 0
$form = New-Object Windows.Forms.Form -Property @{ Text = 'Oyen input test'; TopMost = $true; FormBorderStyle = 'None'; StartPosition = 'Manual'; Size = '700,700' }
$form.Add_MouseDown({ $script:clicks++ })
$todo = New-Object Collections.Queue
(2, 4, 0), (8, 16, 0), (32, 64, 0), (0x800, 0, -120) | ForEach-Object { $todo.Enqueue($_) }
for ($try = 0; $todo.Count -and $try -lt 60; $try++) {
    [Windows.Forms.Application]::DoEvents()
    if ($sent -eq 0 -and [M]::Idle() -lt 1) { Start-Sleep -Milliseconds 500; continue }
    $q = [Windows.Forms.Cursor]::Position
    $form.Location = New-Object Drawing.Point ($q.X - 350), ($q.Y - 350)
    $form.Show(); $form.Activate(); [Windows.Forms.Application]::DoEvents(); Start-Sleep -Milliseconds 150
    $q = [Windows.Forms.Cursor]::Position; $u = New-Object T+P; $u.X = $q.X; $u.Y = $q.Y
    if ([M]::GetAncestor([T]::WindowFromPoint($u), 2) -ne $form.Handle) { continue } # never click on anything else
    $e = $todo.Dequeue()
    [M]::mouse_event($e[0], 0, 0, $e[2], [IntPtr]::Zero); if ($e[1]) { [M]::mouse_event($e[1], 0, 0, 0, [IntPtr]::Zero) }
    $sent++
    for ($i = 0; $i -lt 5; $i++) { [Windows.Forms.Application]::DoEvents(); Start-Sleep -Milliseconds 40 }
}
$form.Close()
Start-Process $exe '--quit' -Wait; [void]$cat.WaitForExit(4000)
$seen = @(Get-Content $log); $all = -not (@('Left down', 'Left up', 'Right down', 'Right up', 'Middle down', 'Middle up', 'scroll') | Where-Object { $seen -notcontains $_ })
Assert-That 'cat hears clicks and scroll' ($sent -eq 4 -and $all) "$sent of 4 sent, idle $([math]::Round([M]::Idle(),1)) s; heard: $($seen -join ', ')"
Assert-That 'the window underneath still gets every click' ($script:clicks -ge 3) "$($script:clicks) clicks"

}
if ($Only -in 'all', 'settings') {
# The user's own settings are put back afterwards.
$file = Join-Path (Split-Path $exe) 'oyen-settings.json'; $kept = if (Test-Path $file) { [IO.File]::ReadAllBytes($file) }
Add-Type -AssemblyName System.Windows.Forms
Add-Type 'using System; using System.Runtime.InteropServices; public static class F { [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow(); [DllImport("user32.dll")] public static extern void mouse_event(int f, int x, int y, int d, IntPtr e); }'
function Get-Width { $h = [T]::FindWindow([NullString]::Value, 'Oyen'); $r = New-Object T+R; [void][T]::GetWindowRect($h, [ref]$r); $r.Rt - $r.L }
try {
    Start-Process $exe '--set design=Bakpao "coat=Grey tabby" size=Medium sounds=Off hideinfullscreen=true' -Wait
    $cat = Start-Process $exe -PassThru; Start-Sleep 2; $w1 = Get-Width
    Start-Process $exe '--set design=Anggora coat=Calico "size=Extra large"' -Wait; Start-Sleep 1; $w2 = Get-Width
    Assert-That 'size changes while running' ($w2 -gt $w1 * 1.8 -and -not $cat.HasExited) "$w1 -> $w2 px"
    if ($Shot) { $h = [T]::FindWindow([NullString]::Value, 'Oyen'); $r = New-Object T+R; [void][T]::GetWindowRect($h, [ref]$r); $b = New-Object Drawing.Bitmap ($r.Rt - $r.L), ($r.B - $r.T); $g = [Drawing.Graphics]::FromImage($b); $g.CopyFromScreen($r.L, $r.T, 0, 0, $b.Size); $b.Save($Shot); $g.Dispose() }
    Start-Process $exe '--quit' -Wait; [void]$cat.WaitForExit(4000)
    $cat = Start-Process $exe -PassThru; Start-Sleep 2
    Assert-That 'settings kept after a restart' ((Get-Width) -eq $w2) "$(Get-Width) px"

    # Yarn: the ball can be grabbed, the space beside it cannot.
    Start-Process $exe '--set yarn=true size=Medium' -Wait; Start-Sleep 3
    $y = [T]::FindWindow([NullString]::Value, 'Oyen yarn'); $r = New-Object T+R; [void][T]::GetWindowRect($y, [ref]$r); $n = $r.Rt - $r.L
    $mid = New-Object T+P; $mid.X = $r.L + $n * 0.5; $mid.Y = $r.T + $n * 0.5; $side = New-Object T+P; $side.X = $r.L + 1; $side.Y = $r.T + 1
    Assert-That 'yarn can be grabbed, clicks beside it pass' ([T]::IsWindowVisible($y) -and [T]::WindowFromPoint($mid) -eq $y -and [T]::WindowFromPoint($side) -ne $y) "$n px"
    if ($Shot) { $b = New-Object Drawing.Bitmap $n, $n; $g = [Drawing.Graphics]::FromImage($b); $g.CopyFromScreen($r.L, $r.T, 0, 0, $b.Size); $b.Save(($Shot -replace '\.png$', '-yarn.png')); $g.Dispose() }
    Start-Process $exe '--pause' -Wait; Start-Sleep 1; $hid = -not [T]::IsWindowVisible($y)
    Start-Process $exe '--pause' -Wait; Start-Sleep 1; $back = [T]::IsWindowVisible($y)
    Start-Process $exe '--set yarn=false' -Wait; Start-Sleep 1
    Assert-That 'pause hides the yarn too, and it can be put away' ($hid -and $back -and -not [T]::IsWindowVisible($y)) ''

    # A plain fullscreen window for two seconds.
    $f = New-Object Windows.Forms.Form -Property @{ Text = 'Oyen fullscreen test'; FormBorderStyle = 'None'; StartPosition = 'Manual'; BackColor = 'Black'; Bounds = [Windows.Forms.Screen]::PrimaryScreen.Bounds; TopMost = $true }
    $f.Show(); $f.Activate(); [Windows.Forms.Application]::DoEvents(); Start-Sleep -Milliseconds 200
    $q = [Windows.Forms.Cursor]::Position; $u = New-Object T+P; $u.X = $q.X; $u.Y = $q.Y
    if ([F]::GetForegroundWindow() -ne $f.Handle -and [T]::WindowFromPoint($u) -eq $f.Handle) { [F]::mouse_event(2, 0, 0, 0, [IntPtr]::Zero); [F]::mouse_event(4, 0, 0, 0, [IntPtr]::Zero) } # click our own window to activate it
    for ($i = 0; $i -lt 40; $i++) { [Windows.Forms.Application]::DoEvents(); Start-Sleep -Milliseconds 50 }
    $h = [T]::FindWindow([NullString]::Value, 'Oyen')
    $front = [F]::GetForegroundWindow() -eq $f.Handle; $gone = -not [T]::IsWindowVisible($h); $arrow = [T]::Arrow() -eq $normal
    $f.Close(); [Windows.Forms.Application]::DoEvents(); Start-Sleep 2
    if ($front) { Assert-That 'hides for a fullscreen app, then returns' ($gone -and $arrow -and [T]::IsWindowVisible($h) -and [T]::Arrow() -ne $normal) "hidden $gone, arrow back $arrow" }
    else { 'SKIPPED  fullscreen: Windows did not bring the test window to the front' }
    Start-Process $exe '--quit' -Wait; [void]$cat.WaitForExit(4000)
}
finally { if ($kept) { [IO.File]::WriteAllBytes($file, $kept) } elseif (Test-Path $file) { Remove-Item $file } }
}
if ($script:bad) { "$($script:bad) FAILED"; exit 1 } else { 'ALL PASSED' }
