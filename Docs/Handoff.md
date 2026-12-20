# KICKBACK · Kyle’s handoff

**Skyward build** · [Play on Windows](https://github.com/Chillysoop/kickback/releases/latest/download/Install-KICKBACK.exe) · [Give this prompt to your AI](Kyle-Prompt.md) · [Controls](Controls.md) · [Build and test](Publishing.md)

## First session

1. **Accept the repository invitation.** Sign in to the GitHub account that received it. Check your GitHub notifications or invitation email, verify **Chillysoop/kickback**, open the invitation and accept it. If it’s missing, check whether you already have write access and ask the owner for a fresh invite if needed. Reading this public repo or cloning it alone doesn’t verify collaborator access. [GitHub’s collaborator guide](https://docs.github.com/en/repositories/managing-your-repositorys-settings-and-features/repository-access-and-collaboration/inviting-collaborators-to-a-personal-repository)
2. **Install the Windows game.** Follow [the desktop and online guide](Kyle.md). Run the unsigned **Install-KICKBACK.exe** once as your regular user. Open the **KICKBACK** shortcut from then on. It checks the build selected by main at startup. An extracted ZIP or a shortcut directly to KICKBACK.exe skips updates.
3. **Try a squad run.** Both players should reopen the shortcut. Use a shared trusted LAN or mesh VPN with a reachable host on TCP 47638. The host chooses **Online Co-op → Host Room**, selects a starting level and shares **Copy Invite** privately. Guests press **Ctrl+V** in Online Co-op, then **Ready**. The host chooses **Begin Run**. A level change cancels ready votes.
4. **Get the source** in a development directory, separate from the installed game. Pick the applicable command block. Open the project with Unity **6000.3.27f1** and Windows Build Support, then play `Assets/Redline.unity`.

For a first checkout, run these commands from the parent directory.

```powershell
git clone --branch main https://github.com/Chillysoop/kickback.git
Set-Location kickback
git status --short --branch
git rev-parse HEAD
```

For an existing checkout, inspect the remote, changes and branch before updating.

```powershell
git remote get-url origin
git status --short --branch
git fetch origin main
git log -1 --oneline origin/main
```

On a clean checkout of this repository, update local main with a fast-forward. If there are local edits, unpushed commits or divergent history, preserve them and reconcile with the owner. Avoid an automatic reset.

```powershell
git switch main
git merge --ff-only origin/main
git rev-parse HEAD origin/main
```

## Build identity

The handoff release is [windows-1370c3825ec0cbb8](https://github.com/Chillysoop/kickback/releases/tag/windows-1370c3825ec0cbb8). Its full ZIP checksum is `1370c3825ec0cbb8663c94b2d0b65acab70e7b968d199a64a6c92c18f552bd21`. Future releases can supersede this snapshot. Read `git show origin/main:windows.sha256` for the live selection and compare it with `%LOCALAPPDATA%\Kickback\current.txt`. The tracker is the ZIP hash, separate from the Git commit ID. A source change needs a released build and a new pin before it reaches players.

![The staging room with the two starting levels](Squad.png)

## What the team is building

**Simple inputs. Complex interactions. Ridiculous outcomes.** KICKBACK is an original illustrated 2D co-op run-and-gun bullet hell. The core question is whether moving and firing feels good even without enemies. Preserve the Soldat-inspired free aim, momentum, jet movement and arcade spectacle. Let the player dodge a pattern, blast a shortcut or launch a friend to safety. Weapons are traversal tools. Make the attack readable before it becomes dangerous.

* **Redline Refinery** is one continuous 360 m run. Ten patrols gate movement to the right. Scouts, spread gunners, bombers, hounds and snipers lead into the three-phase Warden gunship. Terrain persists. The rifle chips cover, the shotgun kicks you backwards and rockets carve craters and lift nearby squadmates. Jump pads, tunnels and exploding fuel drums open alternative routes. Free Practice removes the patrols.
* **Skyward** begins over the same launch site after the gunship. A separate menu option starts here directly. Fly 260 m past mountains, snow and asteroids into a star field. Right mouse or Shift supplies unlimited thrust, Space steadies the pilot in air, and releasing both lets you drift. S accelerates descent. The rising lower edge kills. Three patrol stops break the climb into four legs. Solo deaths and squad wipes relaunch the current leg. A lone casualty rejoins a survivor. The three-phase mothership fires fans, crossing volleys, rotating patterns and bursting seeds. Hit its eye for extra damage.
* **Visual language** combines painterly scenery, crisp outlines, readable pink enemy rounds, bright warm tracers, red enemy contours and colour-coded pilots. Mount worn metal instruments along the perimeter. Keep a slim key legend, three gun silhouettes with independent cooldowns, armour and fuel visible. Preserve the launch warning and the low-altitude alarm. Keep the action readable on both bright sky and dark space.

![Unlimited thrust and the launch warning](Skyward.png)

## Engineering map

| Area | Where to start |
| --- | --- |
| Simulation | `Assets/Code/Playground.cs`, `Motor.cs`, `Arsenal.cs` run the 120 Hz capsule, recoil, camera and firing. Keep frame-dependent rendering out of physics. |
| Terrain | `Ground.cs` stores a 16-sample-per-metre field for collision, projectile sweeps and the Canyon shader. `Layout.cs` and `Yard.cs` build the refinery. `SkyRoute.cs` lays out the narrow upper field. |
| Level flow | `Skyward.cs` transfers the launch site, drives the camera, deaths and checkpoint patrols. `Hostiles.cs`, `Raiders.cs`, `Gunship.cs` and `Mothership.cs` handle combat. |
| UI and art | `ShiftBoard.cs`, `Switchgear.cs`, `Instruments.cs`, `Pilot.cs`, `Art.cs`, `Assets/Resources` and [art notes](../ArtNotes.md). |
| Networking | `SquadNet.cs` handles direct TCP, build checks, PIN and readiness. `Squad.cs` runs ordered commands at 60 Hz with two physics ticks each. Use stable slot order. Include new gameplay state in `WorldDigest`. |
| Verification and delivery | `Trial.cs`, `FlightChecks.cs`, `Assets/Editor`, `Tools/Check-Windows.ps1`, `Launcher/Launcher.cs` and [the release guide](Publishing.md). |

## What still needs field testing

The Skyward release candidate passed the editor physics and weapon suites, a solo ascent including a forced fall and restart, a two-player Skyward room and an accelerated four-player run from the refinery through the mothership. All four recorded matching state at 16 checkpoints, ending at frame 9,524 with 85 defeats and checksum `F1D0731F`. Different inputs or timing can produce other valid scores.

The Windows prototype supports solo and 2–4 online players, one keyboard and mouse per PC. It has no hosted relay, matchmaking, late joining, reconnect, campaign saving or couch co-op. Session traffic is unencrypted. Test real connections between different homes before drawing conclusions about delay. A local loopback test verifies synchronization on this machine only.

For your first playtest, try a rocket rescue near the rising edge and a solo recovery at each checkpoint. Look for snagging on crater lips, overlapping HUD text or a player missing a vote reset. Record the build hash, player count and repeatable steps with each finding. The larger weapon roster, gear pickups, additional bosses and local co-op remain design ideas.
