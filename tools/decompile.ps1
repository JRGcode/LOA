<#
.SYNOPSIS
    Decompiles the pinned Bannerlord version into refs/<version>/ so agents can read the game's code.

.DESCRIPTION
    Runs ilspycmd (installed as a repo tool, see dotnet-tools.json) over the game's managed
    assemblies: TaleWorlds.*, SandBox* and StoryMode* from the game's bin folder and its
    official modules. Each assembly becomes a folder of .cs files under refs/<version>/.

    refs/ is git-ignored. Decompiled game code is copyrighted and is never committed.

    Works in Windows PowerShell 5.1 and PowerShell 7.

.PARAMETER GameFolder
    The game's install folder. Defaults to GameFolder in Directory.Build.user.props.

.PARAMETER Assemblies
    File name patterns of the assemblies to decompile.

.PARAMETER Force
    Decompile again even if an assembly's folder already exists, and continue even if the
    installed game version differs from the version pinned in Directory.Build.props.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File tools/decompile.ps1

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File tools/decompile.ps1 -Assemblies TaleWorlds.Core.dll,TaleWorlds.CampaignSystem.dll
#>
[CmdletBinding()]
param(
    [string]$GameFolder,
    [string[]]$Assemblies = @('TaleWorlds.*.dll', 'SandBox*.dll', 'StoryMode*.dll'),
    [switch]$Force
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot

# With -File, a list arrives as one comma-separated string, so split it here.
$Assemblies = @($Assemblies | ForEach-Object { $_ -split ',' } | ForEach-Object { $_.Trim() } | Where-Object { $_ })

function Get-PropertyValue([string]$file, [string]$name) {
    if (-not (Test-Path $file)) { return $null }
    [xml]$xml = Get-Content -Raw -LiteralPath $file
    $node = $xml.SelectSingleNode("//*[local-name()='$name']")
    if ($null -eq $node) { return $null }
    return $node.InnerText.Trim()
}

$version = Get-PropertyValue (Join-Path $repo 'Directory.Build.props') 'GameVersion'
if (-not $version) { throw 'GameVersion is not set in Directory.Build.props.' }

if (-not $GameFolder) {
    $GameFolder = Get-PropertyValue (Join-Path $repo 'Directory.Build.user.props') 'GameFolder'
}
if (-not $GameFolder -or -not (Test-Path -LiteralPath $GameFolder)) {
    throw 'Game folder not found. Pass -GameFolder or set GameFolder in Directory.Build.user.props.'
}

# Check the installed game matches the pinned version, so refs/ never holds the wrong code.
$versionFile = Join-Path $GameFolder 'bin\Win64_Shipping_Client\Version.xml'
$installed = $null
if (Test-Path -LiteralPath $versionFile) {
    [xml]$versionXml = Get-Content -Raw -LiteralPath $versionFile
    $installed = $versionXml.Version.Singleplayer.Value
}
if ($installed -ne "v$version") {
    $message = "Installed game is '$installed' but Directory.Build.props pins 'v$version'."
    if (-not $Force) { throw "$message Decompiling would put the wrong code in refs/. Use -Force to continue anyway." }
    Write-Warning $message
}

# Folders that hold the game's managed assemblies: the main bin folder and the official modules.
$binFolders = @(Join-Path $GameFolder 'bin\Win64_Shipping_Client')
foreach ($module in 'Native', 'SandBoxCore', 'SandBox', 'StoryMode', 'CustomBattle', 'BirthAndDeath', 'NavalDLC') {
    $folder = Join-Path $GameFolder "Modules\$module\bin\Win64_Shipping_Client"
    if (Test-Path -LiteralPath $folder) { $binFolders += $folder }
}

$files = @()
$seen = @{}
foreach ($folder in $binFolders) {
    foreach ($pattern in $Assemblies) {
        foreach ($file in Get-ChildItem -LiteralPath $folder -Filter $pattern -File) {
            # TaleWorlds.Native.dll is a native wrapper with nothing useful to decompile.
            if ($file.Name -eq 'TaleWorlds.Native.dll') { continue }
            if ($seen.ContainsKey($file.Name)) { continue }
            $seen[$file.Name] = $true
            $files += $file
        }
    }
}
if ($files.Count -eq 0) { throw "No assemblies matched: $($Assemblies -join ', ')" }

Push-Location $repo
try {
    & dotnet tool restore | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'dotnet tool restore failed.' }

    $outRoot = Join-Path $repo "refs\$version"
    New-Item -ItemType Directory -Force -Path $outRoot | Out-Null

    $referenceArgs = @()
    foreach ($folder in $binFolders) { $referenceArgs += @('-r', $folder) }

    $done = 0; $skipped = 0; $failed = @()
    foreach ($file in $files) {
        $out = Join-Path $outRoot $file.BaseName
        if ((Test-Path -LiteralPath $out) -and -not $Force) { $skipped++; continue }
        if (Test-Path -LiteralPath $out) { Remove-Item -Recurse -Force -LiteralPath $out }

        Write-Host "Decompiling $($file.Name)"
        & dotnet ilspycmd -p -o $out @referenceArgs $file.FullName | Out-Null
        if ($LASTEXITCODE -ne 0) {
            $failed += $file.Name
            if (Test-Path -LiteralPath $out) { Remove-Item -Recurse -Force -LiteralPath $out }
            continue
        }
        $done++
    }

    Write-Host "Decompiled $done, skipped $skipped already present, failed $($failed.Count). Output: $outRoot"
    if ($failed.Count -gt 0) { Write-Warning "Failed: $($failed -join ', ')" }
}
finally {
    Pop-Location
}
