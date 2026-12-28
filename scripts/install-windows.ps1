<#
.SYNOPSIS
    1-click Windows installer/updater for Valheim Prop Hunt.

.DESCRIPTION
    Compatible with Windows PowerShell 5.1+ and PowerShell 7+.
    Auto-discovers active r2modman profiles, Gale profiles, or Steam Valheim installs,
    installs/updates ValheimPropHunt.dll (and any Arenas/*.blueprint files), and verifies
    or guides/fetches BepInExPack_Valheim and Jotunn (2.30.3+).

.PARAMETER ProfilePath
    Explicit path to an r2modman/Gale profile directory (contains BepInEx/).

.PARAMETER ZipPath
    Explicit path to a local ValheimPropHunt-*.zip release archive.

.PARAMETER Version
    Release version to install when downloading from GitHub Releases (default: "latest", or e.g. "1.0.0").

.PARAMETER GameDir
    Explicit path to a Steam Valheim installation directory.

.PARAMETER DryRun
    Show resolved target, source, and dependency plan without downloading or modifying any files.

.EXAMPLE
    .\scripts\install-windows.ps1

.EXAMPLE
    .\scripts\install-windows.ps1 -ProfilePath "$env:APPDATA\r2modmanPlus-local\Valheim\profiles\PropHunt"

.EXAMPLE
    .\scripts\install-windows.ps1 -ZipPath ".\dist\ValheimPropHunt-1.0.0.zip" -DryRun
#>

[CmdletBinding()]
param(
    [string]$ProfilePath,
    [string]$ZipPath,
    [string]$Version = "latest",
    [string]$GameDir,
    [switch]$DryRun
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

# Ensure TLS 1.2+ on Windows PowerShell 5.1.
try {
    [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
} catch {
    # Ignore on runtimes that manage TLS automatically.
}

Add-Type -AssemblyName System.IO.Compression.FileSystem

$GitHubRepo = "NickHarder/valheim-prop-hunt"
$MinJotunnVersion = [Version]"2.30.3"
$ThunderstoreBepInExApi = "https://thunderstore.io/api/experimental/package/denikson/BepInExPack_Valheim/"
$ThunderstoreJotunnApi = "https://thunderstore.io/api/experimental/package/ValheimModding/Jotunn/"
$UserAgent = "ValheimPropHunt-WindowsInstaller/1.0"

function Write-Info {
    param([string]$Message)
    Write-Host "[install] $Message" -ForegroundColor Cyan
}

function Write-Ok {
    param([string]$Message)
    Write-Host "[install][OK] $Message" -ForegroundColor Green
}

function Write-Warn {
    param([string]$Message)
    Write-Host "[install][WARN] $Message" -ForegroundColor Yellow
}

function Get-FileSha256Hex {
    param([string]$Path)
    return (Get-FileHash -Path $Path -Algorithm SHA256).Hash.ToLowerInvariant()
}

function Parse-VersionSafe {
    param([string]$Raw)
    if ([string]::IsNullOrWhiteSpace($Raw)) {
        return $null
    }
    $m = [regex]::Match($Raw, '(\d+\.\d+\.\d+(?:\.\d+)?)')
    if (-not $m.Success) {
        return $null
    }
    try {
        return [Version]$m.Groups[1].Value
    } catch {
        return $null
    }
}

function Get-JotunnStatus {
    param([string]$TargetRoot)
    $pluginsDir = Join-Path $TargetRoot "BepInEx\plugins"
    if (-not (Test-Path -LiteralPath $pluginsDir -PathType Container)) {
        return [PSCustomObject]@{ Found = $false; Path = $null; Version = $null; MeetsMin = $false }
    }

    $found = Get-ChildItem -LiteralPath $pluginsDir -Recurse -Filter "Jotunn.dll" -File -ErrorAction SilentlyContinue |
        Select-Object -First 1
    if ($null -eq $found) {
        return [PSCustomObject]@{ Found = $false; Path = $null; Version = $null; MeetsMin = $false }
    }

    $verInfo = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($found.FullName)
    $ver = Parse-VersionSafe $verInfo.FileVersion
    if ($null -eq $ver) {
        $ver = Parse-VersionSafe $verInfo.ProductVersion
    }

    $meets = $false
    if ($null -ne $ver -and $ver -ge $MinJotunnVersion) {
        $meets = $true
    }

    return [PSCustomObject]@{
        Found    = $true
        Path     = $found.FullName
        Version  = $ver
        MeetsMin = $meets
    }
}

function Test-BepInExPresent {
    param([string]$TargetRoot)
    $preloader = Join-Path $TargetRoot "BepInEx\core\BepInEx.Preloader.dll"
    return (Test-Path -LiteralPath $preloader -PathType Leaf)
}

function Find-SteamValheimDirs {
    $dirs = New-Object System.Collections.Generic.List[string]
    $defaultSteam = "C:\Program Files (x86)\Steam\steamapps\common\Valheim"
    if (Test-Path -LiteralPath $defaultSteam -PathType Container) {
        $dirs.Add($defaultSteam)
    }

    $vdfPath = "C:\Program Files (x86)\Steam\steamapps\libraryfolders.vdf"
    if (Test-Path -LiteralPath $vdfPath -PathType Leaf) {
        try {
            $vdfContent = Get-Content -LiteralPath $vdfPath -Raw
            $matches = [regex]::Matches($vdfContent, '"path"\s+"([^"]+)"')
            foreach ($m in $matches) {
                $libRoot = $m.Groups[1].Value -replace '\\\\', '\'
                $candidate = Join-Path $libRoot "steamapps\common\Valheim"
                if ((Test-Path -LiteralPath $candidate -PathType Container) -and (-not $dirs.Contains($candidate))) {
                    $dirs.Add($candidate)
                }
            }
        } catch {
            # Ignore malformed libraryfolders.vdf.
        }
    }

    return $dirs
}

function Find-ValheimTargets {
    $targets = New-Object System.Collections.Generic.List[PSCustomObject]

    if (-not [string]::IsNullOrWhiteSpace($env:APPDATA)) {
        $r2Root = Join-Path $env:APPDATA "r2modmanPlus-local\Valheim\profiles"
        if (Test-Path -LiteralPath $r2Root -PathType Container) {
            foreach ($dir in @(Get-ChildItem -LiteralPath $r2Root -Directory -ErrorAction SilentlyContinue)) {
                $targets.Add([PSCustomObject]@{
                    Type       = "r2modman"
                    Name       = $dir.Name
                    Path       = $dir.FullName
                    HasBepInEx = (Test-BepInExPresent $dir.FullName)
                    Jotunn     = (Get-JotunnStatus $dir.FullName)
                })
            }
        }

        $galeRoot = Join-Path $env:APPDATA "com.kesomannen.gale\valheim\profiles"
        if (Test-Path -LiteralPath $galeRoot -PathType Container) {
            foreach ($dir in @(Get-ChildItem -LiteralPath $galeRoot -Directory -ErrorAction SilentlyContinue)) {
                $targets.Add([PSCustomObject]@{
                    Type       = "Gale"
                    Name       = $dir.Name
                    Path       = $dir.FullName
                    HasBepInEx = (Test-BepInExPresent $dir.FullName)
                    Jotunn     = (Get-JotunnStatus $dir.FullName)
                })
            }
        }
    }

    foreach ($steamDir in (Find-SteamValheimDirs)) {
        $targets.Add([PSCustomObject]@{
            Type       = "Steam"
            Name       = "Valheim (Direct Steam)"
            Path       = $steamDir
            HasBepInEx = (Test-BepInExPresent $steamDir)
            Jotunn     = (Get-JotunnStatus $steamDir)
        })
    }

    return $targets
}

function Resolve-TargetProfile {
    if (-not [string]::IsNullOrWhiteSpace($ProfilePath)) {
        return [PSCustomObject]@{
            Type = "CustomProfile"
            Name = (Split-Path -Leaf $ProfilePath)
            Path = $ProfilePath
        }
    }

    if (-not [string]::IsNullOrWhiteSpace($GameDir)) {
        return [PSCustomObject]@{
            Type = "Steam"
            Name = "Valheim (GameDir)"
            Path = $GameDir
        }
    }

    $candidates = @(Find-ValheimTargets)
    if ($candidates.Count -eq 0) {
        throw "Could not auto-discover any r2modman, Gale, or Steam Valheim installation. Re-run with -ProfilePath <path> or -GameDir <path>."
    }

    if ($candidates.Count -eq 1) {
        $chosen = $candidates[0]
        Write-Info "Auto-selected [$($chosen.Type)] $($chosen.Name): $($chosen.Path)"
        return $chosen
    }

    Write-Host ""
    Write-Host "Discovered Valheim profiles / installations:" -ForegroundColor White
    for ($i = 0; $i -lt $candidates.Count; $i++) {
        $c = $candidates[$i]
        $bepText = if ($c.HasBepInEx) { "BepInEx:OK" } else { "BepInEx:missing" }
        $jotText = if ($c.Jotunn.Found) {
            if ($c.Jotunn.Version) { "Jotunn:$($c.Jotunn.Version)" } else { "Jotunn:present" }
        } else {
            "Jotunn:missing"
        }
        Write-Host ("  [{0}] ({1}) {2}  [{3}, {4}]`n      {5}" -f ($i + 1), $c.Type, $c.Name, $bepText, $jotText, $c.Path)
    }
    Write-Host ""

    if ($DryRun) {
        Write-Info "DryRun mode: previewing selection [1] ($($candidates[0].Path)). Pass -ProfilePath to target another."
        return $candidates[0]
    }

    $selection = Read-Host "Select target number [1-$($candidates.Count)] (default: 1)"
    if ([string]::IsNullOrWhiteSpace($selection)) {
        return $candidates[0]
    }

    $idx = 0
    if (-not [int]::TryParse($selection.Trim(), [ref]$idx) -or $idx -lt 1 -or $idx -gt $candidates.Count) {
        throw "Invalid selection '$selection'. Expected a number between 1 and $($candidates.Count)."
    }
    return $candidates[$idx - 1]
}

function Find-LocalDistZip {
    param([string]$RequestedVersion)
    $scriptRoot = $PSScriptRoot
    if ([string]::IsNullOrWhiteSpace($scriptRoot)) {
        return $null
    }
    $repoRoot = Split-Path -Parent $scriptRoot
    $distDir = Join-Path $repoRoot "dist"
    if (-not (Test-Path -LiteralPath $distDir -PathType Container)) {
        return $null
    }

    if ($RequestedVersion -ne "latest") {
        $cleanVer = $RequestedVersion.TrimStart('v', 'V')
        $exact = Join-Path $distDir "ValheimPropHunt-$cleanVer.zip"
        if (Test-Path -LiteralPath $exact -PathType Leaf) {
            return $exact
        }
        return $null
    }

    $newest = Get-ChildItem -LiteralPath $distDir -Filter "ValheimPropHunt-*.zip" -File -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTimeUtc -Descending |
        Select-Object -First 1
    if ($null -ne $newest) {
        return $newest.FullName
    }
    return $null
}

function Resolve-ReleaseArchive {
    param([string]$TempDir)

    if (-not [string]::IsNullOrWhiteSpace($ZipPath)) {
        if (-not (Test-Path -LiteralPath $ZipPath -PathType Leaf)) {
            throw "Specified -ZipPath does not exist: $ZipPath"
        }
        $resolved = (Resolve-Path -LiteralPath $ZipPath).Path
        return [PSCustomObject]@{
            Source      = "LocalZip (-ZipPath)"
            LocalZip    = $resolved
            DownloadUrl = $null
            Sha256Url   = $null
            ReleaseTag  = $null
        }
    }

    $localDist = Find-LocalDistZip -RequestedVersion $Version
    if (-not [string]::IsNullOrWhiteSpace($localDist)) {
        return [PSCustomObject]@{
            Source      = "Local dist archive"
            LocalZip    = $localDist
            DownloadUrl = $null
            Sha256Url   = $null
            ReleaseTag  = $null
        }
    }

    $apiUrl = if ($Version -eq "latest") {
        "https://api.github.com/repos/$GitHubRepo/releases/latest"
    } else {
        $cleanVer = $Version.TrimStart('v', 'V')
        "https://api.github.com/repos/$GitHubRepo/releases/tags/v$cleanVer"
    }

    Write-Info "Querying GitHub Releases API: $apiUrl"
    if ($DryRun) {
        return [PSCustomObject]@{
            Source      = "GitHub Release ($Version)"
            LocalZip    = $null
            DownloadUrl = $apiUrl
            Sha256Url   = $null
            ReleaseTag  = $Version
        }
    }

    $headers = @{
        "Accept"     = "application/vnd.github+json"
        "User-Agent" = $UserAgent
    }
    $release = Invoke-RestMethod -Uri $apiUrl -Headers $headers -UseBasicParsing
    $zipAsset = $release.assets | Where-Object { $_.name -like "ValheimPropHunt-*.zip" } | Select-Object -First 1
    if ($null -eq $zipAsset) {
        throw "No ValheimPropHunt-*.zip asset found in GitHub release '$($release.tag_name)'."
    }
    $shaAsset = $release.assets | Where-Object { $_.name -eq ($zipAsset.name + ".sha256") } | Select-Object -First 1

    $downloadedZip = Join-Path $TempDir $zipAsset.name
    Write-Info "Downloading $($zipAsset.name) from $($zipAsset.browser_download_url)..."
    Invoke-WebRequest -Uri $zipAsset.browser_download_url -OutFile $downloadedZip -Headers @{ "User-Agent" = $UserAgent } -UseBasicParsing

    if ($null -ne $shaAsset) {
        $shaFile = Join-Path $TempDir $shaAsset.name
        Invoke-WebRequest -Uri $shaAsset.browser_download_url -OutFile $shaFile -Headers @{ "User-Agent" = $UserAgent } -UseBasicParsing
        $expectedSha = ((Get-Content -LiteralPath $shaFile -Raw).Trim() -split '\s+')[0].ToLowerInvariant()
        $actualSha = Get-FileSha256Hex -Path $downloadedZip
        if ($actualSha -ne $expectedSha) {
            throw "SHA-256 verification failed for $($zipAsset.name)! Expected $expectedSha, got $actualSha."
        }
        Write-Ok "Verified release archive SHA-256 ($actualSha)"
    }

    return [PSCustomObject]@{
        Source      = "GitHub Release ($($release.tag_name))"
        LocalZip    = $downloadedZip
        DownloadUrl = $zipAsset.browser_download_url
        Sha256Url   = if ($null -ne $shaAsset) { $shaAsset.browser_download_url } else { $null }
        ReleaseTag  = $release.tag_name
    }
}

function Install-ThunderstoreBepInEx {
    param([string]$TargetRoot, [string]$TempDir)
    Write-Info "Fetching latest denikson-BepInExPack_Valheim from Thunderstore..."
    $pkg = Invoke-RestMethod -Uri $ThunderstoreBepInExApi -Headers @{ "User-Agent" = $UserAgent } -UseBasicParsing
    $url = $pkg.latest.download_url
    if ([string]::IsNullOrWhiteSpace($url)) {
        throw "Thunderstore API did not return a download_url for denikson-BepInExPack_Valheim."
    }

    $bepZip = Join-Path $TempDir "BepInExPack_Valheim.zip"
    $bepExtract = Join-Path $TempDir "bepinex_extract"
    Invoke-WebRequest -Uri $url -OutFile $bepZip -Headers @{ "User-Agent" = $UserAgent } -UseBasicParsing
    [System.IO.Compression.ZipFile]::ExtractToDirectory($bepZip, $bepExtract)

    $packRoot = Join-Path $bepExtract "BepInExPack_Valheim"
    if (-not (Test-Path -LiteralPath $packRoot -PathType Container)) {
        $packRoot = $bepExtract
    }

    Copy-Item -Path (Join-Path $packRoot "*") -Destination $TargetRoot -Recurse -Force
    Write-Ok "Installed denikson-BepInExPack_Valheim ($($pkg.latest.version_number)) into $TargetRoot"
}

function Install-ThunderstoreJotunn {
    param([string]$TargetRoot, [string]$TempDir)
    Write-Info "Fetching ValheimModding-Jotunn from Thunderstore..."
    $pkg = Invoke-RestMethod -Uri $ThunderstoreJotunnApi -Headers @{ "User-Agent" = $UserAgent } -UseBasicParsing
    $url = $pkg.latest.download_url
    if ([string]::IsNullOrWhiteSpace($url)) {
        throw "Thunderstore API did not return a download_url for ValheimModding-Jotunn."
    }

    $jotZip = Join-Path $TempDir "ValheimModding-Jotunn.zip"
    $jotExtract = Join-Path $TempDir "jotunn_extract"
    Invoke-WebRequest -Uri $url -OutFile $jotZip -Headers @{ "User-Agent" = $UserAgent } -UseBasicParsing
    [System.IO.Compression.ZipFile]::ExtractToDirectory($jotZip, $jotExtract)

    $jotDestDir = Join-Path $TargetRoot "BepInEx\plugins\ValheimModding-Jotunn"
    New-Item -ItemType Directory -Path $jotDestDir -Force | Out-Null

    $jotPluginsSrc = Join-Path $jotExtract "plugins"
    if (Test-Path -LiteralPath $jotPluginsSrc -PathType Container) {
        Copy-Item -Path (Join-Path $jotPluginsSrc "*") -Destination $jotDestDir -Recurse -Force
    } else {
        $dlls = @(Get-ChildItem -LiteralPath $jotExtract -Recurse -Filter "Jotunn.dll" -File)
        if ($dlls.Count -eq 0) {
            throw "Downloaded Jotunn archive did not contain Jotunn.dll."
        }
        Copy-Item -Path $dlls[0].FullName -Destination (Join-Path $jotDestDir "Jotunn.dll") -Force
    }
    Write-Ok "Installed ValheimModding-Jotunn ($($pkg.latest.version_number)) into $jotDestDir"
}

function Prompt-YesNo {
    param([string]$Question, [bool]$DefaultYes = $true)
    $hint = if ($DefaultYes) { "[Y/n]" } else { "[y/N]" }
    $ans = Read-Host "$Question $hint"
    if ([string]::IsNullOrWhiteSpace($ans)) {
        return $DefaultYes
    }
    return ($ans.Trim().ToLowerInvariant().StartsWith("y"))
}

# ==============================================================================
# Main Installation Flow
# ==============================================================================
Write-Host "========================================================================" -ForegroundColor White
Write-Host " Valheim Prop Hunt — Windows 1-Click Installer" -ForegroundColor White
Write-Host "========================================================================" -ForegroundColor White

$target = Resolve-TargetProfile
$targetRoot = $target.Path
$pluginDestDir = Join-Path $targetRoot "BepInEx\plugins\ValheimPropHunt"
$pluginDestDll = Join-Path $pluginDestDir "ValheimPropHunt.dll"
$arenasDestDir = Join-Path $targetRoot "BepInEx\config\ValheimPropHunt\Arenas"

$tempDir = Join-Path ([System.IO.Path]::GetTempPath()) ("ValheimPropHunt-Install-" + [Guid]::NewGuid().ToString("N"))

try {
    if (-not $DryRun) {
        New-Item -ItemType Directory -Path $tempDir -Force | Out-Null
    }

    $archiveInfo = Resolve-ReleaseArchive -TempDir $tempDir
    $hasBepInEx = Test-BepInExPresent -TargetRoot $targetRoot
    $jotunnStatus = Get-JotunnStatus -TargetRoot $targetRoot

    if ($DryRun) {
        Write-Host ""
        Write-Host "DRY-RUN PLAN (no files downloaded or modified):" -ForegroundColor Yellow
        Write-Host "  Target Profile   : [$($target.Type)] $targetRoot"
        Write-Host "  Mod Source       : $($archiveInfo.Source)"
        if ($archiveInfo.LocalZip) {
            Write-Host "  Archive Path     : $($archiveInfo.LocalZip)"
        } elseif ($archiveInfo.DownloadUrl) {
            Write-Host "  Release Endpoint : $($archiveInfo.DownloadUrl)"
        }
        Write-Host "  Plugin Dest      : $pluginDestDll"
        Write-Host "  Blueprints Dest  : $arenasDestDir"
        Write-Host ("  BepInEx Status   : " + $(if ($hasBepInEx) { "INSTALLED" } else { "MISSING (will offer to install denikson-BepInExPack_Valheim)" }))
        Write-Host ("  Jotunn 2.30.3+   : " + $(if ($jotunnStatus.MeetsMin) { "INSTALLED ($($jotunnStatus.Version) at $($jotunnStatus.Path))" } elseif ($jotunnStatus.Found) { "OUTDATED ($($jotunnStatus.Version) < $MinJotunnVersion)" } else { "MISSING (will offer to install ValheimModding-Jotunn)" }))
        Write-Host "========================================================================" -ForegroundColor White
        exit 0
    }

    # 1. Extract ValheimPropHunt.dll and any Arenas/*.blueprint files from archive.
    New-Item -ItemType Directory -Path $pluginDestDir -Force | Out-Null

    $zip = [System.IO.Compression.ZipFile]::OpenRead($archiveInfo.LocalZip)
    $dllInstalled = $false
    $blueprintsCopied = 0

    try {
        foreach ($entry in $zip.Entries) {
            $norm = $entry.FullName -replace '\\', '/'
            if ($norm.EndsWith("/")) {
                continue
            }

            if ($norm -ieq "plugins/ValheimPropHunt/ValheimPropHunt.dll" -or (Split-Path -Leaf $norm) -ieq "ValheimPropHunt.dll") {
                [System.IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $pluginDestDll, $true)
                $dllInstalled = $true
            } elseif ($norm -like "*.blueprint") {
                New-Item -ItemType Directory -Path $arenasDestDir -Force | Out-Null
                $bpName = Split-Path -Leaf $norm
                $bpDest = Join-Path $arenasDestDir $bpName
                [System.IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $bpDest, $true)
                $blueprintsCopied++
            }
        }
    } finally {
        $zip.Dispose()
    }

    if (-not $dllInstalled) {
        throw "Archive '$($archiveInfo.LocalZip)' did not contain ValheimPropHunt.dll."
    }

    # Also copy any local Arenas/*.blueprint sitting beside the zip or in repo Arenas/.
    $extraArenaDirs = @()
    $zipDir = Split-Path -Parent $archiveInfo.LocalZip
    if ($zipDir) {
        $extraArenaDirs += (Join-Path $zipDir "Arenas")
    }
    if (-not [string]::IsNullOrWhiteSpace($PSScriptRoot)) {
        $repoRoot = Split-Path -Parent $PSScriptRoot
        $extraArenaDirs += (Join-Path $repoRoot "Arenas")
    }
    foreach ($arenaDir in ($extraArenaDirs | Select-Object -Unique)) {
        if (Test-Path -LiteralPath $arenaDir -PathType Container) {
            $bps = @(Get-ChildItem -LiteralPath $arenaDir -Filter "*.blueprint" -File -ErrorAction SilentlyContinue)
            if ($bps.Count -gt 0) {
                New-Item -ItemType Directory -Path $arenasDestDir -Force | Out-Null
                foreach ($bp in $bps) {
                    Copy-Item -LiteralPath $bp.FullName -Destination (Join-Path $arenasDestDir $bp.Name) -Force
                    $blueprintsCopied++
                }
            }
        }
    }

    $installedSha = Get-FileSha256Hex -Path $pluginDestDll
    Write-Ok "Installed ValheimPropHunt.dll -> $pluginDestDll (sha256:$($installedSha.Substring(0,12)))"
    if ($blueprintsCopied -gt 0) {
        Write-Ok "Installed $blueprintsCopied arena blueprint(s) -> $arenasDestDir"
    }

    # 2. Check / install BepInExPack_Valheim.
    if (-not $hasBepInEx) {
        Write-Warn "BepInExPack_Valheim is not installed in '$targetRoot'."
        if (Prompt-YesNo "Download and install latest denikson-BepInExPack_Valheim from Thunderstore now?" $true) {
            try {
                Install-ThunderstoreBepInEx -TargetRoot $targetRoot -TempDir $tempDir
                $hasBepInEx = Test-BepInExPresent -TargetRoot $targetRoot
            } catch {
                Write-Warn "Automatic BepInEx download failed: $($_.Exception.Message)"
                Write-Warn "Please install 'denikson-BepInExPack_Valheim' via r2modman/Gale or https://thunderstore.io/c/valheim/p/denikson/BepInExPack_Valheim/"
            }
        } else {
            Write-Warn "Skipped BepInEx install. Install 'denikson-BepInExPack_Valheim' before launching."
        }
    } else {
        Write-Ok "BepInExPack_Valheim detected."
    }

    # 3. Check / install Jotunn 2.30.3+.
    $jotunnStatus = Get-JotunnStatus -TargetRoot $targetRoot
    if (-not $jotunnStatus.MeetsMin) {
        if ($jotunnStatus.Found) {
            Write-Warn "Found Jotunn.dll ($($jotunnStatus.Version)) at '$($jotunnStatus.Path)', which is older than required $MinJotunnVersion."
        } else {
            Write-Warn "Jotunn ($MinJotunnVersion+) was not found under '$targetRoot\BepInEx\plugins'."
        }

        if (Prompt-YesNo "Download and install latest ValheimModding-Jotunn from Thunderstore now?" $true) {
            try {
                Install-ThunderstoreJotunn -TargetRoot $targetRoot -TempDir $tempDir
                $jotunnStatus = Get-JotunnStatus -TargetRoot $targetRoot
            } catch {
                Write-Warn "Automatic Jotunn download failed: $($_.Exception.Message)"
                Write-Warn "Please install 'ValheimModding-Jotunn' ($MinJotunnVersion+) via r2modman/Gale or https://thunderstore.io/c/valheim/p/ValheimModding/Jotunn/"
            }
        } else {
            Write-Warn "Skipped Jotunn install. Install 'ValheimModding-Jotunn' ($MinJotunnVersion+) before launching."
        }
    } else {
        Write-Ok "Jotunn $($jotunnStatus.Version) detected ($($jotunnStatus.Path))."
    }

    # 4. Print final summary.
    Write-Host ""
    Write-Host "========================================================================" -ForegroundColor White
    Write-Host " Installation Summary" -ForegroundColor White
    Write-Host "========================================================================" -ForegroundColor White
    Write-Host " Target Profile  : [$($target.Type)] $targetRoot"
    Write-Host " ValheimPropHunt : $pluginDestDll"
    Write-Host " DLL SHA-256     : $installedSha"
    Write-Host " Blueprints      : $blueprintsCopied installed"
    Write-Host (" BepInEx         : " + $(if ($hasBepInEx) { "READY" } else { "ACTION NEEDED" }))
    Write-Host (" Jotunn 2.30.3+  : " + $(if ($jotunnStatus.MeetsMin) { "READY ($($jotunnStatus.Version))" } else { "ACTION NEEDED" }))
    Write-Host ""
    if ($target.Type -eq "r2modman" -or $target.Type -eq "Gale") {
        Write-Host " Next step: Launch Valheim Modded from $($target.Type) using profile '$($target.Name)'." -ForegroundColor Green
    } else {
        Write-Host " Next step: Launch Valheim via Steam. Press [F4] in-game to open the Prop Hunt menu!" -ForegroundColor Green
    }
    Write-Host "========================================================================" -ForegroundColor White
} finally {
    if (Test-Path -LiteralPath $tempDir) {
        Remove-Item -LiteralPath $tempDir -Recurse -Force -ErrorAction SilentlyContinue
    }
}
