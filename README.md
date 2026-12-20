# KICKBACK

**Redline Refinery** is a continuous side-scrolling shooter for Windows x64. Cut through the rock, ride a blast into the air and climb through ten patrols to the gunship. Play alone, fly through the course in free practice, or take a squad of up to four PCs online.

[Download the desktop installer](https://github.com/Chillysoop/kickback/releases/latest/download/Install-KICKBACK.exe) · [Kyle's setup and online guide](Docs/Kyle.md) · [Controls](Docs/Controls.md)

![The refinery](Docs/Redline.png)

## Play

Run **Install-KICKBACK.exe** once. Open **KICKBACK** on your desktop for future sessions. The shortcut checks [the Windows build selected on main](windows.sha256) each time. Players need neither Git nor Unity. With no connection, the last installed build still opens.

The installer and game are unsigned. Confirm the download comes from the Chillysoop/kickback repository. [Windows ZIP](https://github.com/Chillysoop/kickback/releases/latest/download/KICKBACK-Windows.zip) is also available for manual installation.

**A/D** to steer, **Space** to jump, **right mouse** to fly and **left mouse** to fire. Select the rifle, shotgun or launcher with **1–3**. Aim a rocket at your feet for a boost. Touch down to refuel.

## Online co-op

Select **Online Co-op → Host Game → Copy Invite**. Share privately on your LAN or mesh VPN. Guests paste the invite into **Address or Invite** and select **Join**. You can also use a reachable IP or hostname and the four-digit PIN. Choose **Begin Run** once everyone is in the lobby. [Network setup and troubleshooting](Docs/Kyle.md) covers playing from different locations and version checks.

![Where to host or paste an invite](Docs/Online.png)

## Development

Open this repository in Unity 6000.3.27f1 with Windows Build Support, then open [Redline.unity](Assets/Redline.unity) and press Play. The scene builds the 360 m world at runtime. The **Kickback** editor menu runs movement and weapon tests and builds Windows. [Release instructions](Docs/Publishing.md) explain how to update the build that shortcuts use. [Art notes](ArtNotes.md) describe the environment textures.

The current build is a prototype. Online uses a player host and a shared command stream. There is no public matchmaking, hosted relay, reconnect, late join, save system or split-screen play.
