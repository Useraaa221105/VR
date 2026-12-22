# Run from any working directory after opening/importing this Unity project.
# Reuses the project's active defines/references but scans current runtime sources.
param([string] $UnityData, [string] $ScratchRoot = $env:TEMP)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
if (!$UnityData) {
    $version = (Select-String -Path (Join-Path $root 'ProjectSettings/ProjectVersion.txt') -Pattern '^m_EditorVersion: (.+)$').Matches[0].Groups[1].Value
    $UnityData = Join-Path $env:ProgramFiles "Unity/Hub/Editor/$version/Editor/Data"
}
$rsp = Get-ChildItem (Join-Path $root 'Library/Bee/artifacts') -Recurse -Filter Assembly-CSharp.rsp | Sort-Object LastWriteTime -Descending | Select-Object -First 1
if (!$rsp) { throw 'Open the project in Unity first: no imported runtime assembly references found.' }
$csc = Get-ChildItem (Join-Path $UnityData 'DotNetSdk/sdk') -Filter csc.dll -Recurse | Where-Object { $_.FullName -match 'Roslyn[\\/]bincore' } | Select-Object -First 1
if (!$csc) { throw 'Unity Roslyn compiler not found; provide -UnityData.' }
# Some Unity Mono versions cannot open entry assemblies located in a non-ASCII path.
$run = Join-Path (Resolve-Path $ScratchRoot).Path ('KitchenBoardQA-' + [Guid]::NewGuid().ToString('N'))
if ($run -match '[^\x00-\x7F]') { throw 'Select a writable ASCII-only -ScratchRoot.' }
New-Item -ItemType Directory -Path $run | Out-Null
$out = Join-Path $run 'KitchenBoardChecks.exe'
$argsFile = Join-Path $run 'compile.rsp'
$opts = @((Get-Content -LiteralPath $rsp.FullName -Encoding UTF8) | Where-Object { $_ -match '^(-define:|-r:|-langversion:|/nowarn:|/nologo|/utf8output)' })
$files = @(Get-ChildItem (Join-Path $root 'Assets/Game') -Recurse -Filter '*.cs' | Where-Object { $_.FullName -notmatch '[\\/]Editor[\\/]' } | ForEach-Object { '"' + $_.FullName + '"' })
$opts += @('/target:exe', '/main:BoardMotionCheck', ('/out:"' + $out + '"'), ('"' + (Join-Path $PSScriptRoot 'KitchenBoardMotionTests.cs') + '"'))
[IO.File]::WriteAllLines($argsFile, [string[]]($opts + $files), [Text.UTF8Encoding]::new($true))
$oldMono = $env:MONO_PATH
Push-Location $root
try {
    & (Join-Path $UnityData 'DotNetSdk/dotnet.exe') $csc.FullName "@$argsFile"
    if ($LASTEXITCODE) { throw "Compilation failed ($LASTEXITCODE)." }
    Set-Location -LiteralPath $run
    $env:MONO_PATH = (Join-Path $UnityData 'Managed/UnityEngine') + ';' + (Join-Path $UnityData 'Managed')
    & (Join-Path $UnityData 'MonoBleedingEdge/bin/mono.exe') $out
    if ($LASTEXITCODE) { throw "Gesture tests failed ($LASTEXITCODE)." }
} finally {
    $env:MONO_PATH = $oldMono
    Pop-Location
}
