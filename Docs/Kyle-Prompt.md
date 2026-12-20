# Kyle’s KICKBACK setup prompt

Paste this entire block into a coding assistant that can work on your Windows PC and access your GitHub account.

```text
I’m Kyle. Set up KICKBACK on this Windows PC for me to play online with Chillysoop and collaborate on https://github.com/Chillysoop/kickback. Please do the work, verify it and open the game. Ask me only for personal login, 2FA or required approvals. Never ask me to paste a token.

Install the game first. From that repo’s latest official GitHub release, download Install-KICKBACK.exe and verify its SHA-256 against the release asset digest. I authorize running the verified unsigned installer as my regular user with --sync-only. Verify the KICKBACK desktop shortcut points to %LOCALAPPDATA%\Kickback\KickbackLauncher.exe and current.txt in that folder matches windows.sha256 on main. Check launcher.log if needed. Open the game through that shortcut so it checks for updates every launch. No admin, VPN, port forwarding or firewall changes.

Using my signed-in GitHub account, accept only the pending Chillysoop/kickback invitation if present and check my collaborator access. Clone main into a separate development folder or verify origin, fetch main and fast-forward a clean main checkout. Preserve all work and branches. Missing GitHub access or dev tools shouldn’t block play. Don’t change game files, push or publish.

Read README.md, Docs/Handoff.md, Docs/Kyle.md, Docs/Controls.md, Docs/Publishing.md and ArtNotes.md from current main. Use them as project context for future work. Brief me on the illustrated Unity shooter, both levels, movement, destructible terrain, co-op and fast tests. Report the fetched commit, installed build, shortcut and anything blocked.

Show me how to join my friend’s private room with Online Co-op → Paste & Join → Ready. The host clicks Begin Run. Leave the game open for me.
```
