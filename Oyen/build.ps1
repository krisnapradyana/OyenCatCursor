# Builds bin\Oyen.exe with the C# compiler inside the .NET SDK.
# Works even though `dotnet build` is broken on this PC. Once the SDK is repaired, Oyen.csproj can be used instead.
param([string]$Out = "$PSScriptRoot\bin")
$ErrorActionPreference = 'Stop'
$dotnet = 'C:\Program Files\dotnet'
function Get-Newest($pattern) {
    $found = Get-ChildItem $pattern | Sort-Object { [version]($_.Name -replace '-.*') } | Select-Object -Last 1
    if (-not $found) { throw "Not found: $pattern" }
    $found.FullName
}
$csc  = Join-Path (Get-Newest "$dotnet\sdk\10.*") 'Roslyn\bincore\csc.dll'
$core = Get-Newest "$dotnet\packs\Microsoft.NETCore.App.Ref\10.*"
$desk = Get-Newest "$dotnet\packs\Microsoft.WindowsDesktop.App.Ref\10.*"
$apph = Join-Path (Get-Newest "$dotnet\packs\Microsoft.NETCore.App.Host.win-x64\10.*") 'runtimes\win-x64\native\apphost.exe'

$bin = $Out
New-Item -ItemType Directory -Force $bin | Out-Null
$rsp = @('-nologo', '-optimize+', '-unsafe+', '-langversion:latest', '-target:winexe', '-warnaserror+', "-out:`"$bin\Oyen.dll`"")
$rsp += Get-ChildItem "$core\ref\net10.0\*.dll", "$desk\ref\net10.0\*.dll" | ForEach-Object { "-r:`"$($_.FullName)`"" }
$rsp += Get-ChildItem "$PSScriptRoot\src\*.cs" | ForEach-Object { "`"$($_.FullName)`"" }
$rsp += Get-ChildItem "$PSScriptRoot\sounds\*.wav" | ForEach-Object { "-res:`"$($_.FullName)`",$($_.Name)" }
Set-Content "$bin\build.rsp" $rsp -Encoding utf8
& "$dotnet\dotnet.exe" exec $csc "@$bin\build.rsp"
if ($LASTEXITCODE) { throw 'Compile failed' }
Set-Content "$bin\Oyen.runtimeconfig.json" '{"runtimeOptions":{"tfm":"net10.0","framework":{"name":"Microsoft.WindowsDesktop.App","version":"10.0.0"},"configProperties":{"System.GC.Concurrent":false,"System.Runtime.TieredPGO":false}}}' -Encoding ascii

# Make Oyen.exe from Microsoft's standard launcher: write in the DLL name and mark it as a windowed app.
$bytes = [IO.File]::ReadAllBytes($apph)
$at = [Text.Encoding]::GetEncoding(28591).GetString($bytes).IndexOf('c3ab8ff13720e8ad9047dd39466b3c8974e592c2fa383d4a3960714caef0c4f2', [StringComparison]::Ordinal)
if ($at -lt 0) { throw 'Launcher placeholder not found' }
$name = [Text.Encoding]::UTF8.GetBytes('Oyen.dll')
[Array]::Clear($bytes, $at, 64)
[Array]::Copy($name, 0, $bytes, $at, $name.Length)
$pe = [BitConverter]::ToInt32($bytes, 0x3C)
$bytes[$pe + 0x5C] = 2
[IO.File]::WriteAllBytes("$bin\Oyen.exe", $bytes)
Write-Output "Built $bin\Oyen.exe"
