param([Parameter(Mandatory=$true)][string]$CoopDirectory,[string]$SdkVersion='9.0.321',[string]$Dotnet='dotnet')
$ErrorActionPreference = 'Stop'

$coop = (Resolve-Path -LiteralPath $CoopDirectory).Path
$runtime = Join-Path $coop 'runtime\shared\Microsoft.NETCore.App\9.0.15'
$sdk = & $Dotnet --list-sdks | Where-Object { $_ -match ('^' + [regex]::Escape($SdkVersion) + ' \[(.+)\]$') } | Select-Object -First 1
if (-not $sdk) { throw "Install the .NET $SdkVersion SDK (release builds use 9.0.321)." }
$sdkRoot = [regex]::Match($sdk, '\[(.+)\]').Groups[1].Value
$csc = Join-Path $sdkRoot "$SdkVersion\Roslyn\bincore\csc.dll"

$runtimeNames = 'System.Private.CoreLib','System.Runtime','System.Drawing.Primitives','System.Collections','System.Console','System.Security.Cryptography','System.Runtime.Loader','System.Runtime.InteropServices','System.Threading','System.IO.FileSystem','System.Linq','System.Memory','System.Private.Uri'
$references = foreach ($name in $runtimeNames) { Join-Path $runtime "$name.dll" }
$references += foreach ($name in 'RDR2Coop','RDR2Coop.Api','RDR2Coop.Core') { Join-Path $coop "$name.dll" }
foreach ($reference in $references) { if (-not (Test-Path -LiteralPath $reference -PathType Leaf)) { throw "Dependency missing: $reference" } }

$bin = Join-Path $PSScriptRoot 'bin'
$null = New-Item -ItemType Directory -Path $bin -Force
$output = Join-Path $bin 'JohnLook.dll'
$arguments = @('/nologo','/nostdlib+','/noconfig','/deterministic+','/parallel-','/optimize+','/unsafe+','/langversion:12','/target:library',"/out:$output")
$arguments += $references | ForEach-Object { "/r:$_" }
$arguments += Join-Path $PSScriptRoot 'JohnLook.cs'
& $Dotnet $csc @arguments
if ($LASTEXITCODE) { throw 'JohnLook build failed.' }
Get-FileHash -LiteralPath $output
