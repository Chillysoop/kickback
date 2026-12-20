# KICKBACK · Pilot guide

Open **KICKBACK** from the desktop shortcut or run `KICKBACK.exe` from the extracted Windows ZIP. Click a switch or use **W/S** or the arrows, then **Enter** or **Space**.

| Main menu | What opens |
| --- | --- |
| Start Run | Solo campaign from Redline Refinery through Skyward |
| Online Co-op | Host or join a squad of 2–4 pilots |
| Skyward | Start solo at level 2 |
| Free Practice | The whole refinery without enemies or patrol gates |
| Quit | Close the game |

## Controls

| Input | Action |
| --- | --- |
| A / D or ← / → | Run and steer in the air |
| Space, W or ↑ | Jump. Hold for height in the refinery or hover in Skyward |
| Right mouse or Shift | Thrust. Land and release to refuel in the refinery |
| S or ↓ | Brake on land or fall faster |
| Mouse / left button | Aim freely / fire. Hold to repeat |
| 1 / 2 / 3 | Assault rifle / shotgun / rocket launcher |
| Q or wheel | Cycle weapons |
| F3 | Toggle movement and frame-rate readouts |
| M / F11 / F12 | Toggle sound / fullscreen / take a screenshot |

**Solo only.** **Esc** or **F1** pauses for movement tuning, screen shake and **Main Menu**. **R** restarts the current level. **T** returns to the refinery checkpoint. **F4** switches between a fresh refinery run and practice, leaving Skyward if active.

The left rail keeps key bindings in view. The bottom panel shows six armour segments, jet fuel and all three weapons. Amber marks your selection. The bar above each gun refills as it cools down. Ammo is unlimited.

## Level 1 · Redline Refinery

Clear ten patrols over 360 m. The upper left tracks your zone and distance. Watch **Hostiles** at upper right, follow the red marker toward offscreen enemies and advance on **Push Right**. A clear restores two armour segments. A knockout returns you to the latest checkpoint with full armour.

* Shoot down at the first bridge with a rocket to launch yourself and open a tunnel. Try the striped jump pads, chain explosions from red drums and fire the shotgun backwards to gain speed.
* Scouts aim single shots, gunners fire spreads and bombers release rings. Dodge leaping raiders and step clear of sniper lines.
* The **Gunship** has three phases. Dodge after its cannon locks on. Missiles tear through cover. Hit the hull until **Lift Off** starts the ascent automatically.

## Level 2 · Skyward

**Unlimited jetpack. Stay above the rising bottom edge.** Hold **right mouse** to climb. Release thrust and hold **Space** to hover. Release both to drift down. Hover holds your altitude while the screen keeps rising. Climb when the lower edge flashes.

Clear the patrols at **65, 130 and 195 m** to resume climbing. At **260 m**, target the Mothership’s central reactor for extra damage. The upper right shows boss phase and health. **Orbit Clear** marks victory.

If you fall or lose all armour, **Pilot Lost** counts down to a return beside a surviving teammate. If everyone falls, including in solo play, the current section restarts.

## Online co-op

Use the same build on every PC. Friends in separate homes can join with a room code. No VPN, IP address or router setup is needed.

1. The host picks **Online Co-op → Host Room**, selects **01 Campaign** or **02 Skyward** and waits for the **Room Code**. Select **Copy Code** and share privately. Anyone with the code can try to join.
2. Guests copy the code, open **Online Co-op** and press **Ctrl+V** or select **Paste & Join**. To type the code, enter its ten characters and press **Enter** or click **Join**. **Tab** moves between controls.
3. Each guest selects **Ready** in the **Squad Room**. **Stand Down** withdraws that vote. Changing the starting level resets all guest votes. **Begin Run** unlocks for the host once at least one guest has joined and every guest is ready.
4. Armour bars and edge markers match each pilot’s suit. Terrain and checkpoints are shared. Rockets lift nearby teammates without hurting them.
5. In a run, **Esc** opens the leave prompt while combat continues. **Enter** confirms and **Esc** cancels. If the host leaves, the session ends.

Internet rooms use the public [Spark](https://spark.boqsc.eu/) relay. Delays and outages are possible. There is no matchmaking, late join, reconnect, couch co-op or saved progress.

**Optional LAN play.** On a trusted LAN or private mesh VPN, everyone selects **Online Co-op → LAN Mode**. The host picks **Host LAN → Copy Invite**. Guests use **Paste & Join** or enter the **Host Address** and four-digit **PIN** and click **Join**. Direct play requires a reachable host on TCP 47638 and sends unencrypted traffic. See [network setup and troubleshooting](Kyle.md).

### Unity project

Open the repository in Unity **6000.3.27f1** with Windows Build Support. Open `Assets/Redline.unity` and press **Play**. Edit the **Redline Refinery** root’s Motor fields for movement defaults.

Under `Assets/Code`, `Playground.cs` coordinates the 120 Hz simulation and camera.

* `Layout.cs`, `Ground.cs`, `Yard.cs` and `Art.cs` define terrain, refinery encounters and scenery. `Skyward.cs` and `SkyRoute.cs` handle the vertical stage.
* `Motor.cs`, `Pilot.cs` and `Arsenal.cs` control movement, poses and weapons. `Hostiles.cs`, `Raiders.cs`, `Gunship.cs` and `Mothership.cs` drive the enemies.
* `ShiftBoard.cs`, `Instruments.cs` and `Switchgear.cs` draw the menus and HUD. `Squad.cs` and `SquadNet.cs` coordinate multiplayer. `RoomRelay.cs` handles Internet rooms.

**Kickback → Build Windows** runs the physics and weapon tests before writing `Build/KICKBACK.exe`. Set `KICKBACK_BUILD` to override the destination. `Trial.cs` and `FlightChecks.cs` provide `-quickCheck`, `-rangeCheck` and loopback tests using `-testHost` and `-testGuest` with a shared four-digit `KICKBACK_TEST_PIN`. See [publishing](Publishing.md) and [art notes](../ArtNotes.md).
