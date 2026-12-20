# Windows checks and releases

Run these commands in PowerShell from the repository root. The checker expects Unity **6000.3.27f1** with Windows Build Support. Close the editor for this checkout before a batch build. `-Unity` accepts a custom path to Unity.exe. The scripts use the Windows .NET Framework compiler, tar.exe and Git. Publishing via the example below also uses the GitHub CLI.

## Routine change

```powershell
.\Tools\Check-Windows.ps1
```

The first invocation builds once using Unity’s incremental build cache and runs the editor physics and weapon tests. On later runs the script hashes Assets, Packages, ProjectSettings and the Windows player files and compares the editor path. A match skips Unity entirely. A changed input or player triggers a new build. Use `-Rebuild` after changing editor modules or when investigating a bad cache. Keep the source unchanged during a build.

The quick path runs a render-independent smoke test alongside two real Windows players using a loopback-only lobby. It checks the level transition, crater transfer, unlimited thrust, falling death, relaunch, flight through the upper route, both bosses and seven matched Skyward network checkpoints. An error, missing result or disagreement fails the run. Logs live in `Build/checks-*`. Local timing for the Skyward release was 9.7 seconds on a warm cache. Actual times depend on hardware and editor state.

* For documentation-only edits, inspect links and use `git diff --check`. Leave the Windows pin unchanged.
* For a player already built elsewhere run `.\Tools\Check-Windows.ps1 -SkipBuild -GamePath 'C:\path\to\player'`. This explicitly trusts the chosen build. It cannot establish that it matches current source.
* For an interactive change, play the affected section. In solo, use **Skyward** or **Free Practice** to skip the rest. **F12** captures the HUD. Check the room before distributing any networking change.

## Check internet rooms

Run `.\Tools\Check-Windows.ps1 -Internet` to exercise the public Spark relay. This starts two local game clients, creates a temporary room with a random code, joins it, exchanges ready votes and compares seven simulation checkpoints including the mothership. Guest logs include the round-trip time in milliseconds. Add `-Full` to test four players through both levels in real time. The regular checks stay on loopback. These tests can detect relay failures and divergence on one PC. Include a separate playtest from different homes to evaluate each player’s actual connection.

## Release candidate

```powershell
.\Tools\Check-Windows.ps1 -Full -Package
```

This reuses the same validated build if possible. It packages a clean copy, removes the local CodeView path, compiles the launcher, verifies the archive checksum, then runs the smoke check, screenshot course and four-player campaign concurrently on the staged player. It checks that all four record identical RUN results through victory, including the final mask of 15. It runs the scripted network simulation faster than real time. Timing on the Skyward release was 71 seconds with a cached build. These checks use one PC. Test the actual connection between homes separately.

The final output prints the verified directory under `Build/release-*`. Keep the exact ZIP you tested. Repacking it can change the hash. Don’t commit generated builds, caches, test logs or private invites. If the project changed during testing, rerun the command before publishing.

## Publish the tested files

First review and push the exact tested source to main with the owner’s authorization. Leave the current `windows.sha256` in place until the new assets are available. In a clean checkout of that commit, set `$dest` to the verified folder printed above.

```powershell
$dest = Read-Host 'Verified release directory'
$zip = Join-Path $dest 'KICKBACK-Windows.zip'
$installer = Join-Path $dest 'Install-KICKBACK.exe'
$hash = (Get-Content (Join-Path $dest 'windows.sha256') -Raw).Trim()
if ($hash -ne (Get-FileHash $zip -Algorithm SHA256).Hash) { throw 'ZIP changed' }
$tag = 'windows-' + $hash.Substring(0,16)
git fetch origin main
if ($LASTEXITCODE -or (git branch --show-current) -ne 'main' -or (git status --porcelain) -or (git rev-parse HEAD) -ne (git rev-parse origin/main)) { throw 'Check main first' }
gh release create $tag $zip $installer --repo Chillysoop/kickback --target (git rev-parse HEAD) --title "KICKBACK $tag" --generate-notes --latest
if ($LASTEXITCODE) { throw 'Release failed' }
$published = gh api "repos/Chillysoop/kickback/releases/tags/$tag" | ConvertFrom-Json
foreach ($file in $zip, $installer) {
    $asset = $published.assets | Where-Object { $_.name -eq (Split-Path -Leaf $file) }
    if ($asset.digest -ne ('sha256:' + (Get-FileHash $file).Hash)) { throw "Check release asset $file" }
}
Copy-Item -LiteralPath (Join-Path $dest 'windows.sha256') -Destination .\windows.sha256
git add windows.sha256
git commit -m "Select $tag for Windows players"
if ($LASTEXITCODE) { throw 'Check the pin commit' }
git push origin main
```

Verify the public release and the pin on main. On a test PC, launch the shortcut or run the installed launcher with `--sync-only`. Check its `current.txt` against main. A source commit alone does not update desktop clients.

The launcher reads the public checksum on main, checks the complete ZIP before extraction and switches versions after staging succeeds. It keeps the current build for offline use. To roll back, restore the previous checksum with a new commit and keep its matching release available. Updating the bootstrapper itself requires rerunning the installer.
