# Runs every self-test. The parts run at the same time, except the speed measurement, which
# comes last and alone so that the others cannot slow it down. Exit code: number of failed parts.
param([string]$Exe = "$PSScriptRoot\..\bin\Oyen.exe", [string]$Out = "$env:TEMP\oyen-selftest")
$Exe = (Resolve-Path $Exe).Path
New-Item -ItemType Directory -Force $Out | Out-Null
function Start-Part($name) {
    $p = Start-Process $Exe "--selftest `"$Out\t.png`" $name" -PassThru -RedirectStandardOutput "$Out\$name.txt" -RedirectStandardError "$Out\$name.err"
    [void]$p.Handle; [pscustomobject]@{ Name = $name; Process = $p; Clock = [Diagnostics.Stopwatch]::StartNew() }
}
$failed = 0; $passed = 0
function Complete-Part($part) {
    if (-not $part.Process.WaitForExit(240000)) { $part.Process.Kill(); "FAIL  $($part.Name): did not finish"; $script:failed++; return }
    $lines = @(Get-Content "$Out\$($part.Name).txt")
    $script:passed += @($lines -match '^PASS').Count
    if ($part.Process.ExitCode -or $lines[-1] -ne 'ALL PASSED') { $script:failed++; "FAIL  part $($part.Name)"; $lines -match '^FAIL'; Get-Content "$Out\$($part.Name).err" | Select-Object -First 8 }
}
$parts = 'basic', 'layers', 'typing', 'yarn', 'house', 'care', 'reactions' | ForEach-Object { Start-Part $_ }
$parts | ForEach-Object { Complete-Part $_ }
Complete-Part (Start-Part 'speed')
if ($failed) { "$failed parts FAILED, $passed checks passed" } else { "ALL PASSED, $passed checks" }
exit $failed
