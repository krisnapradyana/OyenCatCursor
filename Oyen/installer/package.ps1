# Makes dist\OyenSetup.exe: one file to share. It contains the .NET runtime, so nothing else is needed.
param([switch]$Trial, [string]$Work = "$PSScriptRoot\..\..\dist")
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$dotnet = 'C:\Program Files\dotnet'
$version = '10.0.8'
$iscc = 'C:\Program Files (x86)\Inno Setup 6\ISCC.exe'
New-Item -ItemType Directory -Force $Work | Out-Null
$Work = (Resolve-Path $Work).Path
$app = Join-Path $Work 'app'
if (Test-Path $app) { Remove-Item $app -Recurse -Force }

& "$root\build.ps1" -Out $app
Remove-Item "$app\build.rsp"

# A checked copy of the runtime is kept in dist\runtime, so later builds do not depend on this PC's .NET folder.
$cache = Join-Path $Work 'runtime'
$out = $app; $app = $cache
if (-not (Test-Path "$cache\Oyen.deps.json")) {
New-Item -ItemType Directory -Force $cache | Out-Null
# The runtime, minus WPF, debugging helpers and translations, which Oyen never uses.
$core = "$dotnet\shared\Microsoft.NETCore.App\$version"; $desk = "$dotnet\shared\Microsoft.WindowsDesktop.App\$version"
$skip = '^(Presentation|wpfgfx|PenImc|D3DCompiler|WindowsFormsIntegration|WindowsBase|ReachFramework|System\.Windows\.(Controls\.Ribbon|Input\.Manipulations|Presentation)|System\.Printing|System\.Xaml|UIAutomation|DirectWriteForwarder|vcruntime140_cor3|mscordac|mscordbi|Microsoft\.(DiaSymReader|VisualBasic)|createdump|.*\.(deps\.json|runtimeconfig\.json|version)$)'
Get-ChildItem $core, $desk -File | Where-Object { $_.Name -notmatch $skip } | Copy-Item -Destination $app
Copy-Item "$dotnet\host\fxr\$version\hostfxr.dll" $app
Copy-Item "$dotnet\LICENSE.txt" "$app\dotnet-license.txt"
Copy-Item "$dotnet\ThirdPartyNotices.txt" "$app\dotnet-third-party-notices.txt"
$config = @{ runtimeOptions = [ordered]@{ tfm = 'net10.0'
    includedFrameworks = @(@{ name = 'Microsoft.NETCore.App'; version = $version }, @{ name = 'Microsoft.WindowsDesktop.App'; version = $version })
    configProperties = [ordered]@{ 'System.GC.Concurrent' = $false; 'System.Runtime.TieredPGO' = $false } } }
[IO.File]::WriteAllText("$app\Oyen.runtimeconfig.json", ($config | ConvertTo-Json -Depth 5))

# List of bundled files. Without it the launcher mistakes Oyen.exe for the general dotnet command
# whenever it is started from its own folder, and exits at once.
$target = '.NETCoreApp,Version=v10.0/win-x64'
$packages = [ordered]@{}; $libraries = [ordered]@{}; $needs = [ordered]@{}
foreach ($part in @('Microsoft.NETCore.App', $core), @('Microsoft.WindowsDesktop.App', $desk)) {
    $known = (Get-Content "$($part[1])\$($part[0]).deps.json" -Raw | ConvertFrom-Json).targets.$target.PSObject.Properties | Select-Object -First 1
    $entry = [ordered]@{}
    foreach ($kind in 'runtime', 'native') {
        $list = [ordered]@{}
        foreach ($f in $known.Value.$kind.PSObject.Properties) { $leaf = Split-Path $f.Name -Leaf; if (Test-Path "$app\$leaf") { $list[$leaf] = $f.Value } }
        $entry[$kind] = $list
    }
    $name = "runtimepack.$($part[0]).Runtime.win-x64"
    $packages["$name/$version"] = $entry
    $libraries["$name/$version"] = [ordered]@{ type = 'runtimepack'; serviceable = $false; sha512 = '' }
    $needs[$name] = $version
}
$all = [ordered]@{ 'Oyen/1.0.0' = [ordered]@{ dependencies = $needs; runtime = @{ 'Oyen.dll' = @{} } } }
foreach ($k in $packages.Keys) { $all[$k] = $packages[$k] }
$known = [ordered]@{ 'Oyen/1.0.0' = [ordered]@{ type = 'project'; serviceable = $false; sha512 = '' } }
foreach ($k in $libraries.Keys) { $known[$k] = $libraries[$k] }
$deps = [ordered]@{ runtimeTarget = [ordered]@{ name = $target; signature = '' }; compilationOptions = @{}; targets = [ordered]@{ '.NETCoreApp,Version=v10.0' = @{}; $target = $all }; libraries = $known }
[IO.File]::WriteAllText("$app\Oyen.deps.json", ($deps | ConvertTo-Json -Depth 8))

}
$app = $out
Copy-Item "$cache\*" $app
# Every Microsoft file must still carry a valid signature. This catches files damaged on disk.
$damaged = Get-ChildItem $app -Filter *.dll | Where-Object { $_.Name -ne 'Oyen.dll' } | Where-Object { (Get-AuthenticodeSignature $_.FullName).Status -ne 'Valid' }
if ($damaged) { throw "Damaged runtime files: $($damaged.Name -join ', ')" }

# Give Oyen.exe its icon. Also proves that the bundled runtime can start the program.
Start-Process "$app\Oyen.exe" "--icon `"$Work\oyen.ico`"" -Wait
if (-not (Test-Path "$Work\oyen.ico")) { throw 'Icon was not made' }
Add-Type @'
using System; using System.ComponentModel; using System.IO; using System.Runtime.InteropServices;
public static class ExeIcon {
  [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)] static extern IntPtr BeginUpdateResource(string f, bool del);
  [DllImport("kernel32.dll", SetLastError=true)] static extern bool UpdateResource(IntPtr h, IntPtr type, IntPtr name, ushort lang, byte[] data, int size);
  [DllImport("kernel32.dll", SetLastError=true)] static extern bool EndUpdateResource(IntPtr h, bool discard);
  public static void Set(string exe, string ico) {
    byte[] b = File.ReadAllBytes(ico); int n = BitConverter.ToInt16(b, 4);
    IntPtr h = BeginUpdateResource(exe, false); if (h == IntPtr.Zero) throw new Win32Exception();
    byte[] group = new byte[6 + 14 * n]; Array.Copy(b, group, 6);
    for (int i = 0; i < n; i++) {
      int e = 6 + 16 * i, size = BitConverter.ToInt32(b, e + 8), at = BitConverter.ToInt32(b, e + 12);
      byte[] image = new byte[size]; Array.Copy(b, at, image, 0, size);
      Array.Copy(b, e, group, 6 + 14 * i, 12); group[6 + 14 * i + 12] = (byte)(i + 1);
      if (!UpdateResource(h, (IntPtr)3, (IntPtr)(i + 1), 0, image, size)) throw new Win32Exception();
    }
    if (!UpdateResource(h, (IntPtr)14, (IntPtr)1, 0, group, group.Length)) throw new Win32Exception();
    if (!EndUpdateResource(h, false)) throw new Win32Exception();
  }
}
'@
[ExeIcon]::Set("$app\Oyen.exe", "$Work\oyen.ico")
"Program folder: $([math]::Round((Get-ChildItem $app -File | Measure-Object Length -Sum).Sum / 1MB)) MB, $((Get-ChildItem $app -File).Count) files"
# -Trial makes a quick test installer under another name, which never touches an installed Oyen.
$name = if ($Trial) { 'OyenTrial' } else { 'Oyen' }
$extra = if ($Trial) { '/DTrial' }
& $iscc /Q "/DWork=$Work" $extra "$PSScriptRoot\oyen.iss"
if ($LASTEXITCODE) { throw 'Installer build failed' }
"Installer: $Work\${name}Setup.exe, $([math]::Round((Get-Item "$Work\${name}Setup.exe").Length / 1MB)) MB"
