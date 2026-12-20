param([switch]$Strict)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$src = Join-Path $root 'src\luatool'
$skill = Join-Path $root 'umbrella-lua'
$out = Join-Path $skill 'scripts\luatool.exe'
$csc = @(
    "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe"
) | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if (!$csc) { throw 'csc.exe from .NET Framework 4 not found' }

$files = Get-ChildItem -LiteralPath $src -Filter '*.cs' -File | Sort-Object Name | ForEach-Object { $_.FullName }
$assets = 'qlocalizer.lua', 'template.lua', 'storage.lua' | ForEach-Object { "/resource:$src\assets\$_,$_" }
New-Item -ItemType Directory -Force -Path (Split-Path -Parent $out) | Out-Null
& $csc /nologo /optimize+ /target:exe /platform:anycpu /reference:System.Web.Extensions.dll "/out:$out" $assets $files
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }

$version = [Version](Get-Item -LiteralPath $out).VersionInfo.FileVersion
$num = $version.ToString(3)
"BUILT $out ($([math]::Round((Get-Item -LiteralPath $out).Length / 1KB)) KB)"
"VERSION $num"
$readme = [IO.File]::ReadAllText((Join-Path $root 'README.md'))
if (!$readme.Contains("**$num**")) {
    $message = "README.md does not show version **$num**"
    if ($Strict) { throw $message }
    Write-Warning $message
}
if ($Strict) {
    & (Join-Path $PSScriptRoot 'test.ps1') -Skill $skill
}
