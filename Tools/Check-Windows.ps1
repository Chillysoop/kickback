#requires -Version 5.1
<#
.SYNOPSIS
Build and test KICKBACK. Network tests use loopback unless -Internet is set.
.EXAMPLE
.\Tools\Check-Windows.ps1
.EXAMPLE
.\Tools\Check-Windows.ps1 -SkipBuild -GamePath .\Build
.EXAMPLE
.\Tools\Check-Windows.ps1 -Full -Package
.EXAMPLE
.\Tools\Check-Windows.ps1 -Internet
#>
[CmdletBinding()]
param(
    [string] $Project = (Join-Path $PSScriptRoot '..'),
    [string] $GamePath,
    [string] $Unity,
    [switch] $SkipBuild,
    [switch] $Rebuild,
    [switch] $Full,
    [switch] $Internet,
    [switch] $Package
)

$ErrorActionPreference = 'Stop'
$elapsed = [Diagnostics.Stopwatch]::StartNew()
$Project = (Get-Item -LiteralPath $Project).FullName
$build = Join-Path $Project 'Build'
if (!$GamePath) { $GamePath = $build }
$GamePath = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($GamePath)
$stamp = (Get-Date -Format 'yyyyMMdd-HHmmss') + '-' + [Guid]::NewGuid().ToString('N').Substring(0,8)
$logs = Join-Path $build "checks-$stamp"
$stage = Join-Path $build "release-$stamp"
$null = [IO.Directory]::CreateDirectory($logs)
Write-Host "Logs in $logs"

# Cache only a successful editor build. Hash the project inputs plus the
# actual Windows player. No assumptions about checkout or file timestamps.
function Get-KickbackDigest {
    param([string]$Root, [string[]]$Items)
    $entries = foreach ($name in $Items) {
        $item = Join-Path $Root $name
        if (!(Test-Path -LiteralPath $item)) { return 'missing' }
        foreach ($f in (Get-ChildItem -LiteralPath $item -Recurse -File -Force | Sort-Object FullName)) {
            $f.FullName.Substring($Root.Length) + ' ' + (Get-FileHash -LiteralPath $f.FullName -Algorithm SHA256).Hash
        }
    }
    $hash = [Security.Cryptography.SHA256]::Create()
    try { return [BitConverter]::ToString($hash.ComputeHash([Text.Encoding]::UTF8.GetBytes(($entries -join "`n")))).Replace('-','') }
    finally { $hash.Dispose() }
}
function Get-KickbackBuildKey {
    $source = Get-KickbackDigest $Project @('Assets','Packages','ProjectSettings')
    $player = Get-KickbackDigest $GamePath @('KICKBACK.exe','KICKBACK_Data','D3D12','UnityPlayer.dll','MonoBleedingEdge','UnityCrashHandler64.exe')
    if ($source -eq 'missing' -or $player -eq 'missing') { return '' }
    return "$source $player $Unity"
}

# Track only our own child processes. A failed check must leave other game
# sessions and any running editor alone.
$children = New-Object System.Collections.ArrayList
function Start-KickbackProcess {
    param([string]$Name, [string]$File, [string]$Flags, [string]$Folder)
    $log = Join-Path $logs "$Name.log"
    $arguments = $Flags + ' -logFile "' + $log + '"'
    $process = Start-Process -FilePath $File -WorkingDirectory $Folder -ArgumentList $arguments -WindowStyle Hidden -PassThru
    $child = [pscustomobject]@{ Name=$Name; Process=$process; Log=$log; Done=$false; Lines=@() }
    $null = $children.Add($child)
    # Keep a process handle for ExitCode on Windows PowerShell 5.1.
    $null = $process.Handle
    return $child
}

function Confirm-KickbackExit {
    param($Child)
    if ($Child.Done -or !$Child.Process.HasExited) { return }
    $Child.Process.WaitForExit()
    $Child.Done = $true
    $code = $Child.Process.ExitCode
    if ($null -eq $code -or $code -ne 0) { throw "$($Child.Name) exited with code $code. See $($Child.Log)" }
    if (!(Test-Path -LiteralPath $Child.Log -PathType Leaf)) { throw "Missing log $($Child.Log)" }
    if ($Child.Name -eq 'editor') {
        if (!(Select-String -LiteralPath $Child.Log -Pattern 'Build Finished, Result: Success|Build Successful' -Quiet)) {
            throw "The editor did not confirm a successful build. See $($Child.Log)"
        }
        return
    }
    $Child.Lines = @(Get-Content -LiteralPath $Child.Log -Encoding UTF8)
    $fail = '^\s*(?:error\b|fatal\b|assertion failed|crash!!!|link timeout|out of sync|invalid game data|host disconnected|quick fail)|\b[\w.]*Exception\b|\[error\]'
    $problem = @($Child.Lines -match $fail)
    if ($problem.Count) { throw "$($problem[0])  See $($Child.Log)" }
    if ($Child.Name -eq 'quick' -and !($Child.Lines -match '^QUICK PASS\b')) {
        throw "The smoke test did not report QUICK PASS. See $($Child.Log)"
    }
}

function Wait-KickbackChecks {
    param([int]$TimeoutSeconds)
    $timer = [Diagnostics.Stopwatch]::StartNew()
    do {
        $waiting = @()
        foreach ($child in $children) {
            Confirm-KickbackExit $child
            if (!$child.Done) { $waiting += $child.Name }
        }
        if (!$waiting.Count) { return }
        if ($timer.Elapsed.TotalSeconds -gt $TimeoutSeconds) {
            throw "Timeout waiting for $($waiting -join ', '). See $logs"
        }
        Start-Sleep -Milliseconds 100
    } while ($true)
}

function Confirm-KickbackPeers {
    param([object[]]$Peers)
    $reference = @()
    foreach ($peer in $Peers) {
        if ($Full) {
            $rows = @($peer.Lines -cmatch '^RUN ')
            if (!$rows.Count -or $rows[-1] -cnotmatch '^RUN \d+ \d+ True [A-Fa-f0-9]{8} 15$' -or
                ($rows -cnotmatch '^RUN \d+ \d+ (?:False|True) [A-Fa-f0-9]{8} 15$')) {
                throw "Missing four-player campaign completion or invalid RUN data in $($peer.Log)"
            }
        }
        else {
            $rows = @($peer.Lines -cmatch '^SYNC ')
            if ($rows.Count -ne 7) { throw "Expected seven SYNC lines in $($peer.Log), found $($rows.Count)." }
            for ($i = 0; $i -lt 7; $i++) {
                $frame = 60 * ($i + 1)
                if ($rows[$i] -cnotmatch "^SYNC $frame 3 .+") {
                    throw "Missing two-player SYNC at frame $frame in $($peer.Log)"
                }
            }
        }
        if (!$reference.Count) { $reference = $rows; continue }
        if ($rows.Count -ne $reference.Count) { throw "Checkpoint count differs from host in $($peer.Log)" }
        for ($i = 0; $i -lt $reference.Count; $i++) {
            if ($rows[$i] -cne $reference[$i]) {
                throw "Divergence in $($peer.Log) at checkpoint $($i+1). Host [$($reference[$i])] Peer [$($rows[$i])]"
            }
        }
    }
    Write-Host "Matched $($reference.Count) checkpoints across $($Peers.Count) processes."
}

$saved = @{}
foreach ($name in 'KICKBACK_BUILD','KICKBACK_CHECKS','KICKBACK_TEST_PIN','KICKBACK_TEST_FOUR','KICKBACK_TEST_CODE') {
    $saved[$name] = [Environment]::GetEnvironmentVariable($name,'Process')
}
try {
    $exe = Join-Path $GamePath 'KICKBACK.exe'
    if ($Rebuild -and $SkipBuild) { throw 'Choose either -Rebuild or -SkipBuild.' }
    $cache = Join-Path $build 'kickback-inputs.txt'
    if (!$SkipBuild) {
        if (!$Unity) {
            $settings = Get-Content -LiteralPath (Join-Path $Project 'ProjectSettings\ProjectVersion.txt') -Raw
            if ($settings -notmatch '(?m)^m_EditorVersion:\s*([\w.]+)') { throw 'Cannot detect Unity version. Pass -Unity with the path to Unity.exe.' }
            $Unity = Join-Path $env:ProgramFiles "Unity\Hub\Editor\$($Matches[1])\Editor\Unity.exe"
        }
        if (!(Test-Path -LiteralPath $Unity -PathType Leaf)) { throw "Unity not found at $Unity. Specify -Unity or use -SkipBuild with an existing player." }
        $Unity = (Get-Item -LiteralPath $Unity).FullName
        if (!$Rebuild -and (Test-Path -LiteralPath $cache)) {
            $key = Get-KickbackBuildKey
            if ($key -and (Get-Content -LiteralPath $cache -Raw).Trim() -eq $key) {
                Write-Host 'Editor inputs and player contents match the successful build. Reusing it.'
                $SkipBuild = $true
            }
        }
    }
    if (!$SkipBuild) {
        $null = [IO.Directory]::CreateDirectory($GamePath)
        $env:KICKBACK_BUILD = $exe
        Write-Host 'Building the Windows player and running editor checks...'
        $flags = '-batchmode -nographics -quit -projectPath "' + $Project + '" -buildTarget Win64 -executeMethod Kickback.Make.Build'
        $null = Start-KickbackProcess 'editor' $Unity $flags $Project
        Wait-KickbackChecks 600
        $key = Get-KickbackBuildKey
        if (!$key) { throw "Missing player or project files after build." }
        Set-Content -LiteralPath $cache -Value $key -Encoding UTF8
    }
    if (!(Test-Path -LiteralPath $exe -PathType Leaf)) { throw "Missing player $exe. Supply its directory with -GamePath." }
    if ($Package) {
        & (Join-Path $PSScriptRoot 'Package-Windows.ps1') -GamePath $GamePath -Output $stage
        & (Join-Path $PSScriptRoot 'Build-Launcher.ps1') -Output $stage
        $GamePath = Join-Path $stage 'KICKBACK'
        $exe = Join-Path $GamePath 'KICKBACK.exe'
        foreach ($file in 'KICKBACK\KICKBACK.exe','Install-KICKBACK.exe','KICKBACK-Windows.zip','windows.sha256') {
            if (!(Test-Path -LiteralPath (Join-Path $stage $file) -PathType Leaf)) { throw "Missing staged file $file" }
        }
        $pin = (Get-Content -LiteralPath (Join-Path $stage 'windows.sha256') -Raw).Trim()
        $zip = Get-FileHash -LiteralPath (Join-Path $stage 'KICKBACK-Windows.zip') -Algorithm SHA256
        if ($pin -ne $zip.Hash) { throw 'Staged archive failed SHA-256 verification.' }
    }

    $env:KICKBACK_CHECKS = $logs
    $env:KICKBACK_TEST_PIN = (Get-Random -Minimum 1000 -Maximum 10000).ToString()
    $env:KICKBACK_TEST_FOUR = if ($Full) { 'yes' } else { 'no' }
    $mode = if ($Full) { '-testCourse' } else { '-testSkyward' }
    if ($Internet) {
        $env:KICKBACK_TEST_CODE = -join (1..10 | ForEach-Object { 'ABCDEFGHJKLMNPQRSTUVWXYZ23456789'[(Get-Random -Maximum 32)] })
        $mode = "-testInternet $mode"
    }
    $seats = if ($Full) { 4 } else { 2 }
    $size = '-screen-width 960 -screen-height 540 -screen-fullscreen 0'
    Write-Host "Running smoke checks and $seats local players with $mode..."
    # A hidden window can pause before Quit when a failed connection returns
    # to the menu. Batch mode lets that final frame and the error exit run.
    $server = Start-KickbackProcess 'pilot0' $exe "-batchmode -testHost $mode $size" $GamePath
    $quick = Start-KickbackProcess 'quick' $exe "-quickCheck $size" $GamePath
    $peers = @($server)
    $startup = [Diagnostics.Stopwatch]::StartNew()
    while ($true) {
        Confirm-KickbackExit $server
        Confirm-KickbackExit $quick
        if ($server.Done -or $startup.Elapsed.TotalSeconds -gt 35) {
            throw "Test host did not start. See $($server.Log)"
        }
        if ((Test-Path -LiteralPath $server.Log) -and
            (Select-String -LiteralPath $server.Log -Pattern 'Link test waiting' -Quiet -ErrorAction SilentlyContinue)) { break }
        Start-Sleep -Milliseconds 75
    }
    for ($i=1; $i -lt $seats; $i++) {
        $peers += Start-KickbackProcess "pilot$i" $exe "-batchmode -testGuest $mode $size" $GamePath
    }
    if ($Full) {
        $range = Start-KickbackProcess 'range' $exe '-rangeCheck -screen-width 1600 -screen-height 900 -screen-fullscreen 0' $GamePath
        if ($Internet) { Wait-KickbackChecks 330 } else { Wait-KickbackChecks 250 }
        $images = @(Get-ChildItem -LiteralPath (Join-Path $logs 'Checks') -Filter '*.png' -File)
        if (!($range.Lines -match '^Captures saved') -or !$images.Count -or ($images | Where-Object { $_.Length -lt 100 })) {
            throw "Range capture failed. See $($range.Log)"
        }
        Write-Host "Captured $($images.Count) screenshots in $logs\Checks"
    }
    else { Wait-KickbackChecks 65 }
    Confirm-KickbackPeers $peers
    Write-Host ("PASS in {0:N1}s. Tested {1}" -f $elapsed.Elapsed.TotalSeconds,$exe)
    if ($Package) { Write-Host "Verified local package in $stage" }
}
finally {
    foreach ($name in $saved.Keys) {
        [Environment]::SetEnvironmentVariable($name,$saved[$name],'Process')
    }
    foreach ($child in $children) {
        try {
            if (!$child.Process.HasExited) {
                $child.Process.Kill()
                $null = $child.Process.WaitForExit(5000)
            }
        }
        catch { Write-Warning "Could not close $($child.Name) (PID $($child.Process.Id))." }
        finally { $child.Process.Dispose() }
    }
}
