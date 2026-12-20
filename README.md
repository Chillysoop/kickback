# KICKBACK

![KICKBACK in orbit at the end of Skyward](Docs/Orbit.png)

**[Download the Windows installer](https://github.com/Chillysoop/kickback/releases/latest/download/Install-KICKBACK.exe)** · [Windows ZIP](https://github.com/Chillysoop/kickback/releases/latest/download/KICKBACK-Windows.zip) · [Setup and online play](Docs/Kyle.md) · [Controls](Docs/Controls.md)

KICKBACK is a physics-driven shooter for Windows x64. Play solo or bring up to three friends online. Blast a hole through a bridge, launch the squad with a rocket and use shotgun recoil to dodge a volley in midair.

## Get started

Run **Install-KICKBACK.exe** once and use the **KICKBACK** desktop shortcut after that. Each launch checks [which Windows build is on main](windows.sha256). The last installed build also works offline. For a manual install, extract the whole ZIP and run `KICKBACK.exe`. Both the installer and game are unsigned. Check that your download comes from **Chillysoop/kickback**.

## Two levels, one run

**Start Run** opens Redline Refinery. Push through ten patrols across 360 m of destructible terrain. Steer with **A/D**, jump with **Space**, thrust with **right mouse** and fire with **left mouse**. Switch weapons with **1–3**. To try a rocket jump without incoming fire, choose **Free Practice**.

![The Warden firing a spread across the refinery launch site](Docs/Redline.png)

Down the gunship and the camera starts climbing. **Skyward** also launches level 2 directly from the main menu. Your jetpack now has unlimited fuel. Hold **right mouse** to climb, switch to **Space** to hover and release both to drift down. Stay above the rising bottom edge, clear three aerial patrols and hit the Mothership’s central reactor at 260 m.

## Online co-op

Use the same build on **2–4 PCs**. Friends in different homes only need a room code. No VPN, IP address or router setup is needed.

1. The host opens **Online Co-op → Host Room**, chooses **01 Campaign** or **02 Skyward** and waits for the room code. Select **Copy Code** and send it privately to the crew.
2. Guests copy the code, open **Online Co-op** and select **Paste & Join** or press **Ctrl+V**. To type it instead, enter the **Room Code** and select **Join**.
3. Each guest selects **Ready**. The host selects **Begin Run** when everyone is ready. Changing the starting level resets guest readiness.

![The Online Co-op panel with a room code field and Paste & Join](Docs/Online.png)

The host runs the session. The public [Spark](https://spark.boqsc.eu/) relay carries game traffic between PCs, so delays and outages are possible. Keep the code private. Anyone with it can try to join before launch.

For a direct connection on a trusted network, choose **Online Co-op → LAN Mode** and follow [Kyle’s setup guide](Docs/Kyle.md). The prototype has no matchmaking, late join, reconnect, couch co-op or persistent saves.

## Development

Open this repository in Unity **6000.3.27f1** with Windows Build Support, open [Redline.unity](Assets/Redline.unity) and press **Play**. Both levels are built at runtime. The **Kickback** editor menu runs movement and weapon tests and builds Windows.

[Kyle’s handoff brief](Docs/Handoff.md) · [Copy the AI prompt](Docs/Kyle-Prompt.md) · [Project layout](Docs/Controls.md#unity-project) · [Fast checks and releases](Docs/Publishing.md) · [Art notes](ArtNotes.md)
