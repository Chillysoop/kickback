# Kyle’s guide to KICKBACK

## Set up the desktop shortcut once

1. On your Windows 10 or 11 x64 PC, [download Install-KICKBACK.exe](https://github.com/Chillysoop/kickback/releases/latest/download/Install-KICKBACK.exe). Use the **Install-KICKBACK.exe** asset under [Releases](https://github.com/Chillysoop/kickback/releases/latest), even if the other person sent you the repository link.
2. Confirm the repository is **Chillysoop/kickback**. This prototype is unsigned. Run the installer as your normal Windows user. It downloads the game, checks the file against the checksum on main, creates **KICKBACK** on your desktop and starts the game.
3. Use that shortcut from now on. You can remove the downloaded installer. Leave the installed folder in place. You don’t need Unity, Git, an administrator account or a GitHub account.

The shortcut checks for new Windows builds on **main** each time you open it. Close the game and open the shortcut again to pick up an update. It keeps working offline once a build is installed. If you used the standalone ZIP before, the shortcut can be installed independently. A shortcut to the game EXE inside a ZIP installation won’t check for updates.

## Play together

* Both of you should launch through your desktop shortcuts before joining. The same build must be installed on each PC.
* The easiest setup across homes is a shared private network that lets the PCs reach one another, such as a private mesh VPN. Use the host PC’s address on that network. On the same LAN, the host can run `ipconfig` and share the IPv4 address of the active adapter privately. An ordinary home LAN address alone won’t connect from another home.
* One player selects **Online Co-op → Host Game → Copy Invite**. Share the copied text privately with up to three other players. It contains a suggested network address and the four-digit PIN. The game prefers an active Tailscale or ZeroTier adapter, then a LAN address. If it picks the wrong adapter, share the reachable address and PIN manually.
* Each guest opens **Online Co-op**, pastes into **Address or Invite**, checks that the PIN filled in, then selects **Join**. You can also type an address and PIN separately. The host selects **Begin Run** when everyone is listed and keeps the game open. Every player has a separate view, fuel tank and armour bar. Terrain, enemy defeats, explosions and the boss are shared.
* Press **Esc** and then **Enter** to leave. If the host leaves, the session ends. Everyone joins in the lobby before a run. For a new player or a lost connection, set up a new lobby.

## If it doesn’t connect

Direct connections use **TCP 47638**. Check the PIN, host address and build first. If the connection times out, check that your private network allows inbound connections to the host game on that port. A public address only works if the host is already reachable. There’s no relay or automatic router configuration. The PIN is a lobby code. Session traffic is unencrypted, so use a trusted network with people you know.

If your build fails to update, open `%LOCALAPPDATA%\Kickback\launcher.log` to check the last download. Rerun the installer to restore the shortcut. If Windows has moved your Desktop into OneDrive, look there for the shortcut. To remove the installation, close the game, remove the shortcut and delete `%LOCALAPPDATA%\Kickback`. Earlier builds are stored in the versions folder. The current build’s folder name is in current.txt.

[Full controls](Controls.md)
