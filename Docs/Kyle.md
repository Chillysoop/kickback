# Kyle’s guide to KICKBACK

[Start with the handoff brief](https://github.com/Chillysoop/kickback/blob/main/Docs/Handoff.md) · [Copy the AI prompt](https://github.com/Chillysoop/kickback/blob/main/Docs/Kyle-Prompt.md) · [Current game build](https://github.com/Chillysoop/kickback/releases/latest)

## Install once on Windows x64

1. [Download Install-KICKBACK.exe](https://github.com/Chillysoop/kickback/releases/latest/download/Install-KICKBACK.exe) from **Chillysoop/kickback**. The installer and game are unsigned. Check the source before opening.
2. Run it as your regular Windows user. It checks the Windows build on main, verifies the downloaded ZIP, installs the files under `%LOCALAPPDATA%\Kickback`, creates the **KICKBACK** desktop shortcut and launches the game.
3. Close the game and use **that desktop shortcut** each time. It checks for updates before launch and keeps the last good build for offline play. Both players need the same build. A shortcut to the raw game EXE skips updates.

You can play without installing Git or Unity. Collaborating on the code also requires accepting the GitHub invitation. The [handoff brief](https://github.com/Chillysoop/kickback/blob/main/Docs/Handoff.md) walks you through it.

## Meet in the squad room

* Connect both PCs to the same trusted LAN or private mesh VPN. If you are in separate homes, make sure the PCs can reach each other on the shared private network first.
* **Host** opens **Online Co-op → Host Room**. Pick **01 Campaign** for both levels or **02 Skyward** to start the climb. Click **Copy Invite** and share privately. The invite combines a suggested address and a four-digit PIN.
* **Guests** copy the invite, open **Online Co-op** and press **Ctrl+V** or **Paste & Join**. Check your starting level, then select **Ready**. You can select **Stand Down** to withdraw.
* **Host** selects **Begin Run** when all guests are ready. Changing the level clears guest votes. The host stays in the game. To exit, press **Esc**, then **Enter**. Leaving as host ends the session for everyone.

## First flight

Start with the rifle. Aim at the ground with the rocket launcher to open a tunnel or launch teammates. Once the gunship falls, you have unlimited fuel. Hold right mouse to climb, hold Space to hover, release both to descend. Stay above the lower edge. Shoot the mothership’s central eye. [Pilot guide](Controls.md)

## Troubleshooting

**No connection** — Direct play needs a reachable host on TCP 47638. The invite prefers a Tailscale or ZeroTier address, then LAN, then the computer name. If the wrong adapter was selected, enter the host’s reachable address and PIN manually. The PIN controls admission. Traffic is unencrypted. Use a trusted network. There is no relay or automatic router configuration.

**Someone missed launch** — Create a new room. Late join and reconnect are unavailable.

**Different builds** — Relaunch from the desktop after closing the game. Check `%LOCALAPPDATA%\Kickback\current.txt` against [main’s Windows checksum](https://github.com/Chillysoop/kickback/blob/main/windows.sha256). Read `launcher.log` in the same folder for update errors. A source commit changes the installed game only once a maintainer releases a new build and updates that checksum.

**Missing shortcut** — Rerun the installer. Look on your Windows desktop, including a OneDrive-managed desktop. To uninstall, close the game, remove the shortcut and delete the Kickback folder under LocalAppData.
