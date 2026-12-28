# Watches the running cat and its yarn for 40 seconds without touching the mouse or keyboard.
# Reports CPU use, and how often the yarn and cat windows were stacked the wrong way round
# (the one lower on the screen must be in front).
$ErrorActionPreference = 'Stop'
Add-Type @'
using System; using System.Runtime.InteropServices;
public static class Z {
  [StructLayout(LayoutKind.Sequential)] public struct R { public int L, T, Rt, B; }
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowW(string c, string n);
  [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out R r);
  [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, int how);
  [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
  static float Foot(IntPtr h, float origin) { R r; GetWindowRect(h, out r); return r.T + (r.B - r.T) * origin; }
  // 1 = wrong order, 0 = right, -1 = too close together to say, -2 = no yarn
  public static int Wrong(out float apart) {
    IntPtr cat = FindWindowW(null, "Oyen"), yarn = FindWindowW(null, "Oyen yarn"); apart = 0;
    if (cat == IntPtr.Zero || yarn == IntPtr.Zero || !IsWindowVisible(yarn)) return -2;
    bool yarnAbove = false; IntPtr h = yarn;
    for (int i = 0; i < 400 && h != IntPtr.Zero; i++) { h = GetWindow(h, 2); if (h == cat) { yarnAbove = true; break; } }
    apart = Foot(yarn, 0.62f) - Foot(cat, 0.70f);
    if (Math.Abs(apart) < 12) return -1;
    return (apart > 0) == yarnAbove ? 0 : 1;
  }
}
'@
$cat = Get-Process Oyen | Sort-Object { $_.CPU } -Descending | Select-Object -First 1
$cat.Refresh(); $cpu = $cat.TotalProcessorTime.TotalSeconds; $clock = [Diagnostics.Stopwatch]::StartNew()
$wrong = 0; $right = 0; $close = 0; $none = 0; $apart = 0.0
while ($clock.Elapsed.TotalSeconds -lt 40) {
    switch ([Z]::Wrong([ref]$apart)) { 1 { $wrong++ } 0 { $right++ } -1 { $close++ } -2 { $none++ } }
    Start-Sleep -Milliseconds 3
}
$cat.Refresh(); $used = ($cat.TotalProcessorTime.TotalSeconds - $cpu) / $clock.Elapsed.TotalSeconds
'looks: {0} right order, {1} wrong order, {2} too close to say, {3} without yarn' -f $right, $wrong, $close, $none
'CPU over 40 seconds: {0:P2} of the whole CPU ({1:P1} of one core)' -f ($used / [Environment]::ProcessorCount), $used
"error log: $(Test-Path (Join-Path (Split-Path $cat.Path) 'oyen-error.log'))"
