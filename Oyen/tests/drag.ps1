# Grabs the yarn with the real mouse, drags it, holds, then throws it. Moves the pointer for about 5 seconds.
# With -Portal it instead lets the cat play, moves the pointer away and takes pictures of the trip.
# Use -Bin to test another copy. Its settings are put back afterwards.
param([string]$Bin = "$PSScriptRoot\..\bin", [string]$Size = 'Small', [string]$Shot, [int]$Miss = 0, [switch]$Portal)
if (Get-Process Oyen -ErrorAction SilentlyContinue) { throw 'Oyen is already running. Quit it first.' }
$exe = (Resolve-Path "$Bin\Oyen.exe").Path; $home0 = $env:SystemRoot
Add-Type -AssemblyName System.Drawing
Add-Type @'
using System; using System.Runtime.InteropServices;
public static class Y {
  [StructLayout(LayoutKind.Sequential)] public struct R { public int L, T, Rt, B; }
  [StructLayout(LayoutKind.Sequential)] public struct P { public int X, Y; }
  [StructLayout(LayoutKind.Sequential)] struct I { public int Size; public uint Time; }
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string t);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out R r);
  [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(P p);
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern bool GetCursorPos(out P p);
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  [DllImport("user32.dll")] static extern void mouse_event(int f, int x, int y, int d, IntPtr e);
  [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref I i);
  public static void Down() { mouse_event(2, 0, 0, 0, IntPtr.Zero); }
  public static void Up() { mouse_event(4, 0, 0, 0, IntPtr.Zero); }
  public static double Idle() { var i = new I { Size = 8 }; GetLastInputInfo(ref i); return unchecked((uint)Environment.TickCount - i.Time) / 1000.0; }
}
'@
[void][Y]::SetProcessDPIAware()
$file = Join-Path (Split-Path $exe) 'oyen-settings.json'; $kept = if (Test-Path $file) { [IO.File]::ReadAllBytes($file) }
$bad = 0
function Assert-That($name, $ok, $detail) { if (-not $ok) { $script:bad++ }; "{0}  {1}  {2}" -f $(if ($ok) {'PASS'} else {'FAIL'}), $name, $detail }
function Get-Ball { $r = New-Object Y+R; [void][Y]::GetWindowRect($h, [ref]$r); [pscustomobject]@{ X = ($r.L + $r.Rt) / 2; Y = $r.T + ($r.B - $r.T) * 0.5; W = $r.Rt - $r.L; R = $r } }
function Move-To($x, $y, $steps) { $p = New-Object Y+P; [void][Y]::GetCursorPos([ref]$p); for ($i = 1; $i -le $steps; $i++) { [void][Y]::SetCursorPos($p.X + ($x - $p.X) * $i / $steps, $p.Y + ($y - $p.Y) * $i / $steps); Start-Sleep -Milliseconds 12 } }
$start = New-Object Y+P; [void][Y]::GetCursorPos([ref]$start)
try {
    for ($i = 0; $i -lt 40 -and [Y]::Idle() -lt 1.5; $i++) { Start-Sleep -Milliseconds 500 }
    Start-Process $exe "--set `"size=$Size`" yarn=true" -WorkingDirectory $home0 -Wait
    [void][Y]::SetCursorPos(700, 500)
    $cat = Start-Process $exe -WorkingDirectory $home0 -PassThru; Start-Sleep -Milliseconds 2200
    $h = [Y]::FindWindow([NullString]::Value, 'Oyen yarn')
    if ($Portal) {
        [void][Y]::SetCursorPos(900, 520); Start-Sleep 5 # the game starts after 2.5 s at rest
        $w = [Y]::FindWindow([NullString]::Value, 'Oyen'); function Get-Cat { $r = New-Object Y+R; [void][Y]::GetWindowRect($w, [ref]$r); [pscustomobject]@{ X = ($r.L + $r.Rt) / 2; Y = $r.T + ($r.B - $r.T) * 0.7 } }
        $from = Get-Cat; $to = if ($from.X -gt 960) { 300 } else { 1500 }
        $m = New-Object Drawing.Bitmap 1440, 480; $g = [Drawing.Graphics]::FromImage($m); $left = $null
        $clock = [Diagnostics.Stopwatch]::StartNew(); [void][Y]::SetCursorPos($to, 620); $n = 0; $moved = $null
        foreach ($at in 120, 230, 330, 420, 480, 560, 640, 700, 760, 850, 950, 1100) {
            while ($clock.ElapsedMilliseconds -lt $at) { }
            $c = Get-Cat; if (-not $moved -and [math]::Abs($c.X - $from.X) -gt 150) { $moved = $clock.ElapsedMilliseconds }
            $g.CopyFromScreen($c.X - 120, $c.Y - 150, ($n % 6) * 240, [math]::Floor($n / 6) * 240, (New-Object Drawing.Size 236, 236)); $n++
        }
        if ($Shot) { $m.Save($Shot) }; $g.Dispose(); Start-Sleep -Milliseconds 900; $c = Get-Cat
        Assert-That 'cat went through the portal' ($moved -gt 350) "switched after about $moved ms"
        Assert-That 'and is beside the pointer' ([math]::Abs($c.X - $to) -lt 90 -and [math]::Abs($c.Y - 620) -lt 90) "$([math]::Round($c.X - $to)), $([math]::Round($c.Y - 620)) px away"
        return
    }
    $a = Get-Ball; Move-To ($a.X + $Miss) $a.Y 30; Start-Sleep -Milliseconds 400
    $b = Get-Ball; $p = New-Object Y+P; [void][Y]::GetCursorPos([ref]$p)
    $on = [Y]::WindowFromPoint($p) -eq $h
    Assert-That 'pointer reaches the yarn' $on "ball moved $([math]::Round([math]::Abs($b.X - $a.X) + [math]::Abs($b.Y - $a.Y))) px while approaching"
    if ($on) { # never press on anything but the yarn
        [Y]::Down(); Start-Sleep -Milliseconds 120
        Move-To ($p.X + 320) ($p.Y + 160) 45; Start-Sleep -Milliseconds 350
        $c = Get-Ball; $gap = [math]::Round([math]::Sqrt([math]::Pow($c.X - $p.X - 320, 2) + [math]::Pow($c.Y - $p.Y - 160, 2)))
        if ($Shot) { $m = New-Object Drawing.Bitmap 260, 200; $g = [Drawing.Graphics]::FromImage($m); $g.CopyFromScreen($p.X + 320 - 150, $p.Y + 160 - 120, 0, 0, $m.Size); $m.Save($Shot); $g.Dispose() }
        Assert-That 'yarn follows the drag' ($gap -lt 25) "$gap px from the pointer"
        Move-To ($p.X + 120) ($p.Y + 40) 10; [Y]::Up(); $d = Get-Ball; Start-Sleep -Milliseconds 900; $e = Get-Ball
        Assert-That 'letting go while moving throws it' ($d.X - $e.X -gt 30) "rolled on $([math]::Round($d.X - $e.X)) px"
    }
    if ($cat.HasExited) { Assert-That 'cat still running' $false '' }
}
finally {
    [Y]::Up(); [void][Y]::SetCursorPos($start.X, $start.Y)
    Start-Process $exe '--quit' -WorkingDirectory $home0 -Wait; for ($i = 0; $i -lt 30 -and (Get-Process Oyen -ErrorAction SilentlyContinue); $i++) { Start-Sleep -Milliseconds 200 }
    if ($kept) { [IO.File]::WriteAllBytes($file, $kept) } elseif (Test-Path $file) { Remove-Item $file }
}
if ($bad) { "$bad FAILED"; exit 1 } else { 'ALL PASSED' }
