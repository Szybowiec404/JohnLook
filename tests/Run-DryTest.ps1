param([Parameter(Mandatory=$true)][string]$CoopDirectory,[Parameter(Mandatory=$true)][string]$DataDirectory,[string]$DotnetHost='dotnet',[string]$SdkVersion='9.0.321')
# Compiles DryTest.cs against bin\JohnLook.dll and runs it on the Co-op .NET 9 runtime folder.
$ErrorActionPreference='Stop'
$coop=(Resolve-Path -LiteralPath $CoopDirectory).Path
$runtime=Join-Path $coop 'runtime\shared\Microsoft.NETCore.App\9.0.15'
$sdk=& $DotnetHost --list-sdks | Where-Object { $_ -match ('^'+[regex]::Escape($SdkVersion)+' \[(.+)\]$') } | Select-Object -First 1
$csc=Join-Path ([regex]::Match($sdk,'\[(.+)\]').Groups[1].Value) "$SdkVersion\Roslyn\bincore\csc.dll"
$work=Join-Path ([IO.Path]::GetTempPath()) ('jl-dry-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $work | Out-Null
try {
    Copy-Item "$coop\*.dll" $work
    Copy-Item (Join-Path $PSScriptRoot '..\bin\JohnLook.dll') $work -Force
    $refs=('System.Private.CoreLib','System.Runtime','System.Collections','System.Console','System.Linq','System.Runtime.Loader','System.IO.FileSystem' | ForEach-Object { "/r:$runtime\$_.dll" }) + "/r:$coop\RDR2Coop.dll"
    & $DotnetHost $csc /nologo /nostdlib+ /noconfig /langversion:12 /target:exe "/out:$work\DryTest.dll" @refs (Join-Path $PSScriptRoot 'DryTest.cs')
    if ($LASTEXITCODE) { throw 'DryTest build failed' }
    Set-Content "$work\DryTest.runtimeconfig.json" '{"runtimeOptions":{"tfm":"net9.0","framework":{"name":"Microsoft.NETCore.App","version":"9.0.15"}}}'
    & $DotnetHost "$work\DryTest.dll" "$work\JohnLook.dll" $DataDirectory
    exit $LASTEXITCODE
} finally { Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue }
