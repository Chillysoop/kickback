# Kyle’s guide to KICKBACK

[Start with the handoff brief](https://github.com/Chillysoop/kickback/blob/main/Docs/Handoff.md) · [Copy the AI prompt](https://github.com/Chillysoop/kickback/blob/main/Docs/Kyle-Prompt.md) · [Current game build](https://github.com/Chillysoop/kickback/releases/latest)

## Install once on Windows x64

1. [Download Install-KICKBACK.exe](https://github.com/Chillysoop/kickback/releases/latest/download/Install-KICKBACK.exe) from **Chillysoop/kickback**. The installer and game are unsigned. Check the source before opening.
2. Run it as your regular Windows user. It checks the Windows build on main, verifies the downloaded ZIP, installs the files under `%LOCALAPPDATA%\Kickback`, creates the **KICKBACK** desktop shortcut and launches the game.
3. Close the game and use **that desktop shortcut** each time. It checks for updates before launch and keeps the last good build for offline play. Both players need the same build. A shortcut to the raw game EXE skips updates.

You can play without installing Git or Unity. Collaborating on the code also requires accepting the GitHub invitation. The [handoff brief](https://github.com/Chillysoop/kickback/blob/main/Docs/Handoff.md) walks you through it.

## Meet in the squad room

Use the same build on 2–4 PCs. You can play from separate homes with just a room code. You don’t need a VPN, an IP address or any router changes.

1. **Host** opens **Online Co-op → Host Room**. Pick **01 Campaign** for both levels or **02 Skyward** to start the climb. Wait for the ten-character **Room Code**, click **Copy Code** and send it privately. Anyone with the code can try to join.
2. **Guests** copy the code, open **Online Co-op** and press **Ctrl+V** or select **Paste & Join**. To type it, enter the **Room Code** and press **Enter** or click **Join**. The hyphen is optional.
3. **Guests** check the starting level and select **Ready**. Select **Stand Down** to withdraw. Changing the level clears guest votes.
4. **Host** selects **Begin Run** once at least one guest has joined and all guests are ready. To exit during play, press **Esc**, then **Enter**. Leaving as host ends the session for everyone.

## Optional direct LAN play

On a shared trusted LAN or private mesh VPN, everyone can choose **Online Co-op → LAN Mode**. The host selects **Host LAN → Copy Invite** and shares the address and four-digit PIN privately. Guests copy the full invite and select **Paste & Join** or press **Ctrl+V**. Ready up as above. Select **Internet** to return to room codes.

## First flight

Start with the rifle. Aim at the ground with the rocket launcher to open a tunnel or launch teammates. Once the gunship falls, you have unlimited fuel. Hold right mouse to climb, hold Space to hover, release both to descend. Stay above the lower edge. Shoot the mothership’s central eye. [Pilot guide](Controls.md)

## Troubleshooting

**Room won’t open or join** — Internet rooms use the public [Spark](https://spark.boqsc.eu/) relay. Delays and outages are possible. Check that the host is still in the squad room and everyone is using the current code in Internet mode. If the relay is unavailable, try again later or use LAN Mode on a shared network.

**LAN connection failed** — Direct play needs a reachable host on TCP 47638. The invite prefers a Tailscale or ZeroTier address, then LAN, then the computer name. If it picked the wrong adapter, enter the reachable **Host Address** and **PIN** manually and select **Join**. Direct LAN traffic is unencrypted. Use a trusted network.

**Someone missed launch** — Create a new room. Late join and reconnect are unavailable.

**Different builds** — Relaunch from the desktop after closing the game. Check `%LOCALAPPDATA%\Kickback\current.txt` against [main’s Windows checksum](https://github.com/Chillysoop/kickback/blob/main/windows.sha256). Read `launcher.log` in the same folder for update errors. A source commit changes the installed game only once a maintainer releases a new build and updates that checksum.

**Missing shortcut** — Rerun the installer. Look on your Windows desktop, including a OneDrive-managed desktop. To uninstall, close the game, remove the shortcut and delete the Kickback folder under LocalAppData.
