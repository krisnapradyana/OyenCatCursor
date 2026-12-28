# Installs a trial copy into a temporary folder, starts it every way people do, and uninstalls it again.
# Build it first with: installer\package.ps1 -Trial. An installed Oyen is not touched, but a running one is closed.
param([string]$Setup = "$PSScriptRoot\..\..\dist\OyenTrialSetup.exe", [string]$Dir = "$env:TEMP\OyenInstallTest")
$ErrorActionPreference = 'Stop'
$run = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$uninstall = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\{11111111-5C0B-4E0B-9B2E-0F5A6D3C9E41}_is1'
if (Test-Path $Dir) { throw "$Dir already exists" }
function Get-Cat { Get-CimInstance Win32_Process -Filter "Name='Oyen.exe'" | Where-Object { $_.ExecutablePath -eq "$Dir\Oyen.exe" -and $_.CommandLine -notmatch 'watchdog' } }
function Stop-Cat { Start-Process "$Dir\Oyen.exe" '--quit' -Wait; for ($i = 0; $i -lt 30 -and (Get-Process Oyen -ErrorAction SilentlyContinue); $i++) { Start-Sleep -Milliseconds 200 } }
$bad = 0
function Assert-That($name, $ok, $detail) { if (-not $ok) { $script:bad++ }; "{0}  {1}  {2}" -f $(if ($ok) {'PASS'} else {'FAIL'}), $name, $detail }
try {
    # Start a cat from the build folder first: installing must close it.
    $old = Start-Process "$PSScriptRoot\..\bin\Oyen.exe" -PassThru; Start-Sleep 2
    $w = [Diagnostics.Stopwatch]::StartNew()
    $p = Start-Process $Setup "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /CURRENTUSER /start=1 /TASKS=autostart /DIR=`"$Dir`"" -PassThru; [void]$p.Handle; [void]$p.WaitForExit(60000) # not -Wait: that also waits for the cat it starts
    Assert-That 'installs' ($p.ExitCode -eq 0 -and (Test-Path "$Dir\Oyen.exe")) "exit $($p.ExitCode), $([math]::Round($w.Elapsed.TotalSeconds)) s, $([math]::Round((Get-ChildItem $Dir -Recurse -File | Measure-Object Length -Sum).Sum / 1MB)) MB"
    Assert-That 'closes a running cat first' $old.HasExited ''
    Start-Sleep 3; Assert-That 'the installer starts the new cat' ([bool](Get-Cat)) ''; Stop-Cat
    Assert-That 'start with Windows is set' ((Get-ItemProperty $run).OyenTrial -eq "`"$Dir\Oyen.exe`"") ''
    Assert-That 'listed in installed apps' ((Get-ItemProperty $uninstall).DisplayName -eq 'OyenTrial') ''
    $env:DOTNET_ROOT = 'C:\nowhere'
    Start-Process "$([Environment]::GetFolderPath('Programs'))\OyenTrial.lnk"; Start-Sleep 3
    Assert-That 'starts from the Start menu' ([bool](Get-Cat)) ''; Stop-Cat
    Start-Process "$Dir\Oyen.exe" -WorkingDirectory "$env:SystemRoot\System32"; Start-Sleep 3
    Assert-That 'starts from another folder, as at sign-in' ([bool](Get-Cat)) ''; Stop-Cat
    $cat = Start-Process "$Dir\Oyen.exe" -WorkingDirectory $Dir -PassThru; Start-Sleep 3
    Assert-That 'starts from its own folder' (-not $cat.HasExited) ''
    $own = @((Get-Process -Id $cat.Id).Modules | Where-Object { $_.ModuleName -in 'coreclr.dll', 'System.Windows.Forms.dll' -and $_.FileName -like "$Dir\*" }).Count
    Assert-That 'runs with its own .NET' (-not $cat.HasExited -and $own -eq 2) ''
    Start-Process "$Dir\Oyen.exe" '--set design=Guguk yarn=true' -Wait
    Assert-That 'saves settings in its folder' (Test-Path "$Dir\oyen-settings.json") ''
    $p = Start-Process "$Dir\unins000.exe" '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART' -Wait -PassThru
    for ($i = 0; $i -lt 20 -and (Test-Path $Dir); $i++) { Start-Sleep -Milliseconds 500 }
    Assert-That 'uninstalls while the cat is running' ($p.ExitCode -eq 0 -and $cat.HasExited -and -not (Test-Path $Dir)) "exit $($p.ExitCode)"
    Assert-That 'leaves nothing behind' (-not (Test-Path $uninstall) -and -not (Get-ItemProperty $run).OyenTrial -and -not (Get-Process Oyen -ErrorAction SilentlyContinue)) ''
}
finally { Remove-ItemProperty $run OyenTrial -ErrorAction SilentlyContinue }
if ($bad) { "$bad FAILED"; exit 1 } else { 'ALL PASSED' }
