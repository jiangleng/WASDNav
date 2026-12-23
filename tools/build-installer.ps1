param(
    [string]$Version = "",
    [switch]$SkipBuild,
    [Alias("Zip")]
    [switch]$IncludeZip
)

# 本地一键打包：Release 构建 -> 同步 dist\ -> Inno Setup 生成安装包（可选同时打 zip）
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

if (-not $Version) {
    $m = Select-String -Path "WASDNav\WASDNav.csproj" -Pattern '<Version>([^<]+)</Version>'
    if (-not $m) { throw "Cannot read <Version> from WASDNav.csproj" }
    $Version = $m.Matches[0].Groups[1].Value
}

if (-not $SkipBuild) {
    dotnet build WASDNav\WASDNav.csproj -c Release --nologo -p:Version=$Version
    if ($LASTEXITCODE -ne 0) { throw "dotnet build failed" }

    $src = "WASDNav\bin\Release\net8.0-windows10.0.19041.0\win-x64"
    if (Test-Path dist) { Remove-Item dist -Recurse -Force }
    New-Item -ItemType Directory dist | Out-Null
    Copy-Item "$src\*" dist -Recurse -Force

    foreach ($f in "WASDNav.exe", "App.xbf", "WASDNav.pri", "Microsoft.WindowsAppRuntime.dll", "Assets\WASDNav.ico") {
        if (-not (Test-Path "dist\$f")) { throw "Missing $f in dist" }
    }
    Write-Host "Staged dist\ ($Version)"
}

$isccCandidates = @(
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
    "$env:ProgramFiles\Inno Setup 6\ISCC.exe"
)
$iscc = $isccCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) {
    throw "ISCC.exe not found. Install Inno Setup 6 (winget install JRSoftware.InnoSetup) first."
}

& $iscc "/DAppVersion=$Version" "/DSourceDir=$root\dist" "$root\installer\WASDNav.iss"
if ($LASTEXITCODE -ne 0) { throw "ISCC failed with exit code $LASTEXITCODE" }

$setup = "$root\installer\Output\WASDNav-Setup-$Version.exe"
if (-not (Test-Path $setup)) { throw "Installer not produced: $setup" }
$lines = @("$((Get-FileHash $setup -Algorithm SHA256).Hash.ToLower())  $(Split-Path $setup -Leaf)")

if ($IncludeZip) {
    $zip = "$root\WASDNav-v$Version-win-x64.zip"
    if (Test-Path $zip) { Remove-Item $zip -Force }
    Compress-Archive -Path "$root\dist\*" -DestinationPath $zip -CompressionLevel Optimal
    $lines += "$((Get-FileHash $zip -Algorithm SHA256).Hash.ToLower())  $(Split-Path $zip -Leaf)"
    Write-Host "Zip:       $zip"
}

$lines | Out-File -FilePath "$root\installer\Output\SHA256SUMS.txt" -Encoding ascii
Write-Host "Installer: $setup"
Write-Host "SHA256:"
$lines | ForEach-Object { Write-Host "  $_" }
