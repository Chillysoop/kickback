# KICKBACK · Redline Refinery

Launch **KICKBACK** from the desktop shortcut. For a manual install, extract the entire Windows ZIP and run `KICKBACK.exe` inside it.

Click a switch or use **W/S** or **↑/↓** and **Enter**. Choose **Start Run** for solo combat, **Online Co-op** for the squad lobby or **Free Practice** for the full 360 m course without enemies. **Quit** closes the game.

## Controls

| Input | Action |
| --- | --- |
| A / D or ← / → | Run and steer in the air |
| Space, W or ↑ | Jump. Hold for more height |
| Right mouse or Shift | Thrust. Land and release to refuel |
| S or ↓ | Brake on land or fall faster |
| Mouse / left button | Aim freely / fire. Hold to repeat |
| 1 / 2 / 3 | Assault rifle / shotgun / rocket launcher |
| Q or wheel | Cycle weapons |
| F3 | Show position, velocity, movement state and frame rate |
| M / F11 / F12 | Toggle sound / fullscreen / capture a screenshot |

In **solo play**, **Esc** or **F1** opens the pause menu for movement tuning and **Main Menu**. **T** returns you to the checkpoint. **R** restarts and **F4** switches modes. Both reset the terrain.

Try firing the shotgun backwards in midair. Aim a rocket at your feet on the first bridge to launch yourself and open a tunnel. Striped pads boost you back up. Red drums can explode in chains. Ammunition is unlimited.

## Combat and HUD

Clear ten patrols from Intake to Launch Site. The top left shows your position. Follow the red marker to an offscreen enemy and move right when **Push Right** appears. Each clear restores two armour segments. A knockout returns you to the latest checkpoint with full armour.

* Scouts fire aimed shots, gunners fire spreads and bombers launch orbs that split into rings. Dodge leaping raiders and step out of a sniper’s aiming line before it fires.
* The final gunship, **The Warden**, has three phases. The top right shows its phase and health. Change direction after it locks on, weave through spirals and watch for missiles that blast through cover. Aim for the hull.
* The bottom left shows your six armour segments, jet fuel, selected weapon and shot cooldown. Online, teammate bars and edge markers match their suit colours.

## Online co-op

Use the same Windows build on **2–4 PCs**, one keyboard and mouse per player.

1. Choose **Online Co-op → Host Game**. Use **Copy Invite** to share an invite privately on your LAN or mesh VPN. The host listens on TCP port 47638.
2. Guests paste into **Address or Invite**, then select **Join**. You can also type a reachable address and the four-digit **PIN** separately. **Tab** moves between fields. **Esc** backs out.
3. Once everyone is listed, the host selects **Begin Run**. Each pilot has a separate camera. The squad shares terrain, enemies and checkpoints.
4. Rockets lift nearby teammates without hurting them. The gunship gains extra armour for a larger squad.
5. **Esc** opens the leave prompt while combat continues. Press **Enter** to leave or **Esc** to resume. If the host leaves, the session ends.

Use a trusted LAN or private mesh VPN. Traffic is unencrypted and high latency can delay input. This prototype has no relay, matchmaking, late join, reconnect, couch co-op or saved progress. See [network setup and troubleshooting](Kyle.md).

### Unity project

Open the repository in Unity **6000.3.27f1** with Windows Build Support. Open `Assets/Redline.unity` and press **Play**. The **Redline Refinery** root builds the world at runtime. Edit its Motor fields for permanent movement defaults.

Under `Assets/Code`, `Playground.cs` runs the 120 Hz simulation and camera.

* `Layout.cs`, `Ground.cs`, `Yard.cs` and `Art.cs` define waves, destructible terrain and scenery.
* `Motor.cs`, `Pilot.cs` and `Arsenal.cs` control movement, poses and weapons.
* `Hostiles.cs`, `Raiders.cs` and `Gunship.cs` control drones, ground enemies and the boss.
* `ShiftBoard.cs` and `Instruments.cs` draw menus and the HUD. `Squad.cs` and `SquadNet.cs` handle online play.

**Kickback → Build Windows** runs the physics and weapon tests before writing `Build/KICKBACK.exe`. Set `KICKBACK_BUILD` to override the destination. `Trial.cs` provides `-rangeCheck` for a scripted run and `-testHost` / `-testGuest` for loopback tests with a shared four-digit `KICKBACK_TEST_PIN`. See [publishing](Publishing.md) and [art notes](../ArtNotes.md).
