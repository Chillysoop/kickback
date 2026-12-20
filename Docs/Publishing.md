# Publishing a Windows build

The desktop launcher reads the lowercase SHA-256 in `windows.sha256` on **main**. It uses the first 16 hexadecimal characters to locate a release tagged `windows-<prefix>`, verifies the entire archive before extracting, and switches builds only after the files are present. Source-only commits don’t change the game on players’ computers.

## Maintainer workflow

1. Commit the tested Unity source on main. In the editor, choose **Kickback → Build Windows**. This runs the physics and weapon checks first. Keep the player output in Build.
2. In PowerShell at the repository root, run the following. Use a fresh staging folder for each version.

```powershell
$dest = Join-Path $PWD ("Build\release-" + (Get-Date -Format yyyyMMdd-HHmmss))
.\Tools\Package-Windows.ps1 -Output $dest
.\Tools\Build-Launcher.ps1 -Output $dest
$hash = (Get-Content "$dest\windows.sha256" -Raw).Trim()
$tag = 'windows-' + $hash.Substring(0,16)
```

3. Play the staged KICKBACK build. Running it with `-rangeCheck` exercises the course and boss. Test the lobby using two copies from that same build.
4. Publish **KICKBACK-Windows.zip** and **Install-KICKBACK.exe** under that new tag using GitHub Releases. With a signed-in GitHub CLI and the tested commit already pushed, you can run this from the same shell.

```powershell
gh release create $tag "$dest\KICKBACK-Windows.zip" "$dest\Install-KICKBACK.exe" --target (git rev-parse HEAD) --title "KICKBACK $tag" --generate-notes --latest
```

5. Confirm that both assets are downloadable. Copy the new pin and commit it to main.

```powershell
Copy-Item -LiteralPath "$dest\windows.sha256" -Destination .\windows.sha256
git add windows.sha256
git commit -m "Select $tag for Windows players"
git push origin main
```

Every subsequent shortcut launch checks that pin. To roll back, restore the previous pin on main. Keep the referenced release available. The bootstrapper itself changes only when someone reruns the installer. The [launcher source](../Launcher/Launcher.cs) builds using the Windows .NET Framework compiler. Change its repository constants before distributing a fork.

## Checking multiplayer locally

After packaging, run these commands in the same PowerShell window. This starts four copies on the loopback interface and drives them through the course. It uses a temporary test PIN. The tests run in the background and should exit automatically within three minutes.

```powershell
$env:KICKBACK_TEST_PIN = (Get-Random -Minimum 1000 -Maximum 10000).ToString()
$env:KICKBACK_TEST_FOUR = 'yes'
$exe = "$dest\KICKBACK\KICKBACK.exe"
foreach ($slot in 0..3) {
    $role = if ($slot -eq 0) { '-testHost' } else { '-testGuest' }
    $log = Join-Path $dest "pilot$slot.log"
    Start-Process -WindowStyle Hidden -FilePath $exe -ArgumentList "$role -testCourse -screen-width 960 -screen-height 540 -screen-fullscreen 0 -logFile `"$log`""
    if ($slot -eq 0) {
        for ($i = 0; $i -lt 80; $i++) {
            Start-Sleep -Milliseconds 250
            if ((Test-Path $log) -and (Select-String -Quiet 'Link test waiting' -Path $log)) { break }
        }
    }
}
```

Read `pilot0.log` through `pilot3.log` in the staging directory. Every ten seconds each process logs a `RUN` line containing the network frame, kill count, completion flag, world checksum and active player mask. The four logs should match through a final line containing `50 True` and ending in `15`. For a quick test, omit `-testCourse` and compare the seven `SYNC` lines instead. This shorter mode skips ahead to the gunship. Neither test measures public internet latency.
