# Security

## What players are protected from

- Only the host may tell others what happens. Players can only send messages about their own Santa.
- Downloads come only from the host of the room you asked to join, and must match the fingerprint in the list you agreed to.
- SantaKit checks whether a download contains a program by looking at the files. If the host said something else, it is refused.
- Programs you have not agreed to before need a yes. On public servers run by people who are not your Steam friends, they are never downloaded.
- The app installs only files that match the checksum GitHub or the website gave. Once releases are signed, it refuses updates signed by anybody else.
- A link on a web page can open the app, but the app always asks before it installs a mod.
- The Studio, opened from the app, talks to a server that only your own PC can reach, and needs a new secret key every time.
- File names in downloads and zips cannot leave the mod's folder, and only known kinds of file are unpacked.

## What nobody is protected from

A mod with a `.dll` runs with your full rights once you allow it. There is no sandbox. Only allow programs from people you trust.

## Reporting a problem

Please do not open a public issue. Use "Report a vulnerability" on the repository's Security tab.
