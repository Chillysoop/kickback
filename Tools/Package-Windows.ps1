# Creates a clean, new staging directory and a release ZIP. The editor output stays intact.
[CmdletBinding()]
param([string]$GamePath = "$PSScriptRoot\..\Build", [string]$Output = "$PSScriptRoot\..\Build\Package")
$ErrorActionPreference = 'Stop'
if (Test-Path -LiteralPath $Output) { throw "Choose an unused output directory with -Output." }
$target = (New-Item -ItemType Directory -Path "$Output\KICKBACK" -Force).FullName
foreach ($item in 'KICKBACK.exe','KICKBACK_Data','MonoBleedingEdge','UnityCrashHandler64.exe','UnityPlayer.dll','D3D12') {
    Copy-Item -LiteralPath (Join-Path $GamePath $item) -Destination $target -Recurse
}
$controls = Get-Content "$PSScriptRoot\..\Docs\Controls.md" -Raw -Encoding UTF8
Copy-Item -LiteralPath "$PSScriptRoot\..\Docs\Kyle.md" -Destination $target
($controls -split '### Unity project')[0] | Set-Content -LiteralPath "$target\Controls.md" -Encoding UTF8

# Unity includes an absolute CodeView path even in release builds. Keep the PDB
# file name, record length, signature and GUID, omitting the local working directory.
$dll = "$target\KICKBACK_Data\Managed\Assembly-CSharp.dll"
$bytes = [System.IO.File]::ReadAllBytes($dll)
$text = [System.Text.Encoding]::ASCII.GetString($bytes)
$offset = $text.LastIndexOf('RSDS', [StringComparison]::Ordinal) + 24
if ($offset -ge 24 -and $offset -lt $bytes.Length) {
    $end = $text.IndexOf([char]0, $offset)
    if ($end -gt $offset -and $text.Substring($offset,$end-$offset) -match '[\\/]Assembly-CSharp\.pdb$') {
        [Array]::Clear($bytes, $offset, $end-$offset)
        [Text.Encoding]::ASCII.GetBytes('Assembly-CSharp.pdb').CopyTo($bytes,$offset)
        [System.IO.File]::WriteAllBytes($dll,$bytes)
    }
}
if ([Text.Encoding]::ASCII.GetString($bytes) -match '(?i)[A-Z]:[\\/]Users[\\/]') {
    throw 'Local profile path detected in Assembly-CSharp.dll. Check debug records before packaging.'
}
$archive = "$Output\KICKBACK-Windows.zip"
tar.exe -acf $archive -C $Output KICKBACK
if ($LASTEXITCODE) { throw 'Could not create the ZIP.' }
$sha = (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash.ToLowerInvariant()
$sha | Set-Content -LiteralPath "$Output\windows.sha256" -Encoding ascii
Write-Output "Ready for release windows-$($sha.Substring(0,16)) in $Output"

