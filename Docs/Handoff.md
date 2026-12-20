# KICKBACK · Kyle’s handoff

**Internet room codes** · [Play on Windows](https://github.com/Chillysoop/kickback/releases/latest/download/Install-KICKBACK.exe) · [Give this prompt to your AI](Kyle-Prompt.md) · [Controls](Controls.md) · [Build and test](Publishing.md)

## First session

The game and updates are public. A GitHub account is only needed to accept a collaborator invite or contribute code. You can install and play while you wait for access.

1. **Accept the repository invitation.** Sign in to the GitHub account that received it. Check your GitHub notifications or invitation email, verify **Chillysoop/kickback**, open the invitation and accept it. If it’s missing, check whether you already have write access and ask the owner for a fresh invite if needed. Reading this public repo or cloning it alone doesn’t verify collaborator access. [GitHub’s collaborator guide](https://docs.github.com/en/repositories/managing-your-repositorys-settings-and-features/repository-access-and-collaboration/inviting-collaborators-to-a-personal-repository)
2. **Install the Windows game.** Follow [the desktop and online guide](Kyle.md). Run the unsigned **Install-KICKBACK.exe** once as your regular user. Open the **KICKBACK** shortcut from then on. It checks the build selected by main at startup. An extracted ZIP or a shortcut directly to KICKBACK.exe skips updates.
3. **Try a squad run.** Both players should reopen the desktop shortcut. The host chooses **Online Co-op → Host Room**, picks **01 Campaign** or **02 Skyward**, then selects **Copy Code** and sends it privately. Guests copy the ten-character code, open **Online Co-op** and press **Ctrl+V** or select **Paste & Join**. Each guest selects **Ready**. The host chooses **Begin Run**. Changing levels clears the votes. No VPN, public IP address or port forwarding is needed.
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

The handoff release is [windows-96750da3decbe7f6](https://github.com/Chillysoop/kickback/releases/tag/windows-96750da3decbe7f6). Its full ZIP checksum is `96750da3decbe7f69fb133ba022d644a92c022b528c90f76e661cf1a54bc632c`. Future releases can supersede this snapshot. Read `git show origin/main:windows.sha256` for the live selection and compare it with `%LOCALAPPDATA%\Kickback\current.txt`. The tracker is the ZIP hash, separate from the Git commit ID. A source change needs a released build and a new pin before it reaches players.

![The staging room with a sample room code and both starting levels](Squad.png)

The screenshot shows an expired test room. Each new room gets a fresh code.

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
| Networking | `RoomRelay.cs` handles the outbound WebSocket connection and code. `SquadNet.cs` handles both transports, build checks and readiness. `Prediction.cs` gives guests an immediate movement preview. `Squad.cs` runs ordered commands at 60 Hz with two physics ticks each. Use stable slot order. Include new gameplay state in `WorldDigest`. |
| Verification and delivery | `Trial.cs`, `FlightChecks.cs`, `Assets/Editor`, `Tools/Check-Windows.ps1`, `Launcher/Launcher.cs` and [the release guide](Publishing.md). |

## Internet rooms

Both PCs connect outbound to the public [Spark relay](https://spark.boqsc.eu/) over TLS. The service can see connection addresses and gameplay traffic. It receives a hash-derived room name and authenticated game packets. The ten-character code stays in the game until you choose to copy it. Share it only with friends. Anyone with it can attempt to join until launch. Availability and latency depend on the service and route. The host runs the game, so leaving as host ends the session. **LAN Mode** keeps the older direct TCP option for a trusted network.

The guest previews steering, jet thrust, aiming and recoil using the same capsule solver. The shared simulation decides enemy attacks, damage, terrain, respawns and distant explosions. Keep visual corrections out of `WorldDigest`. At higher round-trip times the guest may see a delay before shots hit or a correction after a rocket blast.

## Playtest notes

Run `Tools/Check-Windows.ps1` for the fast local check. Add `-Internet` for a live room. The packaged build passed the two-player Skyward relay test at seven checkpoints and the four-player campaign on both loopback and the public relay. All four relay players finished both levels with matching state at 17 checkpoints, including victory at frame 9,971 with 85 defeats and checksum `D7662878`. The three guests measured 424–469 ms round trip early in the run. These are observations from four clients on one Windows PC. The next field test is a session between homes.

For the first run, check the time from accepting the code to entering the room, guest responsiveness, vote resets after a level change and a rocket rescue near the rising edge. Record the build hash, player count, who hosted and repeatable steps for each issue.

The prototype supports solo play and 2–4 online players with one keyboard and mouse per PC. There is no late join, reconnect, public matchmaking, couch co-op or saved campaign. The larger weapon roster, gear pickups and additional bosses remain design ideas.
