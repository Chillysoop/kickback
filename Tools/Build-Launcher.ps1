[CmdletBinding()]
param([string]$Output = "$PSScriptRoot\..\Build\Package")
$ErrorActionPreference = 'Stop'
New-Item -ItemType Directory -Path $Output -Force | Out-Null
$source = Join-Path $PSScriptRoot '..\Launcher'
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $csc /nologo /target:winexe /optimize+ /platform:x64 "/out:$Output\Install-KICKBACK.exe" "/win32icon:$source\Kickback.ico" /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:Microsoft.CSharp.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll "$source\Launcher.cs"
if ($LASTEXITCODE) { throw 'Could not compile the launcher.' }

