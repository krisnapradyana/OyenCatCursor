# Checks "Type along with me" on the running cat, with the yarn out and the mouse left alone.
# Presses F24 only: a key no keyboard has and nothing reacts to, so no text is typed anywhere.
$ErrorActionPreference = 'Stop'
Add-Type @'
using System; using System.Runtime.InteropServices;
public static class K {
  [StructLayout(LayoutKind.Sequential)] public struct P { public int X, Y; }
  [StructLayout(LayoutKind.Sequential)] public struct R { public int L, T, Rt, B; }
  [DllImport("user32.dll")] public static extern void keybd_event(byte k, byte s, int f, IntPtr e);
  [DllImport("user32.dll")] public static extern bool GetCursorPos(out P p);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowW(string c, string n);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out R r);
  public static void Tap() { keybd_event(0x87, 0, 0, IntPtr.Zero); keybd_event(0x87, 0, 2, IntPtr.Zero); }
  public static string Mouse() { P p; GetCursorPos(out p); return p.X + "," + p.Y; }
  public static int Distance() { P p; R r; GetCursorPos(out p); GetWindowRect(FindWindowW(null, "Oyen"), out r); double x = (r.L + r.Rt) / 2.0 - p.X, y = r.T + (r.B - r.T) * 0.7 - p.Y; return (int)Math.Sqrt(x * x + y * y); }
}
'@
$cat = Get-Process Oyen | Sort-Object { $_.CPU } -Descending | Select-Object -First 1
$cores = [Environment]::ProcessorCount
function Measure-Cat($name, $seconds, [scriptblock]$each) {
    $mouse = [K]::Mouse(); $cat.Refresh(); $cpu = $cat.TotalProcessorTime.TotalSeconds; $clock = [Diagnostics.Stopwatch]::StartNew(); $far = 0
    while ($clock.Elapsed.TotalSeconds -lt $seconds) { & $each; Start-Sleep -Milliseconds 110; $far = [Math]::Max($far, [K]::Distance()) }
    $cat.Refresh(); $used = ($cat.TotalProcessorTime.TotalSeconds - $cpu) / $clock.Elapsed.TotalSeconds
    '{0}: {1:P2} of the whole CPU, farthest from the pointer {2} px{3}' -f $name, ($used / $cores), $far, $(if ([K]::Mouse() -ne $mouse) { '  (the mouse was moved)' })
}
Start-Sleep 9
Measure-Cat 'left alone' 12 { }
1..25 | ForEach-Object { [K]::Tap(); Start-Sleep -Milliseconds 110 } # time to come back and take a seat
Measure-Cat 'typing' 12 { [K]::Tap() }
Measure-Cat 'after typing' 12 { }
