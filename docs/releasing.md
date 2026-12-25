# Making a release

GitHub builds everything. Players get it by themselves: the app looks at the newest release when it opens and every three hours, the menu in the game shows an Update button, and the website looks every 20 minutes.

**Just push to `main`.** Every push that changes SantaKit, a mod, the app or the Studio becomes a release, and the last number counts up by itself: 1.0.0, 1.0.1, 1.0.2. A mod that changed gets a higher number too. A push that only changes documents makes no release. The text of the release is the list of commits, so write commit messages that players understand.

For a bigger step, change `Version` in `src/SantaKit/Kit.cs`, for example to 1.1.0, and add a `## 1.1.0` part to `CHANGELOG.md`. That becomes the text of the release instead.

The **release** workflow tests, compiles, signs and publishes:

| | |
|---|---|
| `SantaKit-Setup.exe` | the app. Also what the app updates itself with |
| `SantaKit-1.1.0.zip` | SantaKit and its mods, for the app and for people who install by hand |
| `SantaKit-Studio.zip` | the 3D Studio, for the app and the website |
| `SHA256SUMS.txt` | checksums |

Every download is checked against the checksum GitHub gives. Anyone can also check that a file was built here from this source: `gh attestation verify SantaKit-Setup.exe -R SG3xHERO/SantaKit`.

To try all of it on your own PC first, run `.\santa release` and look in `dist`.

## Set up once

All of this is under **Settings > Secrets and variables > Actions**.

### Reference files (needed)

C# mods are compiled against the game, and GitHub does not have the game. `.\santa refs` makes `build\santakit-refs.zip`, an outline with every name and no working code. It comes from the game, so do not put it in this repository. Keep it somewhere private that GitHub can download from, and set two secrets:

- `REFS_URL`: the address of the zip
- `REFS_TOKEN`: an access token that may only read it. It is sent as `Authorization: token ...`

Make it again when the game gets an update.

### Signing

Without a certificate everything works, but Windows warns people that the publisher is unknown. A certificate is tied to a person or a company, so the owner of the project has to get it. The workflow takes either kind:

**Azure Artifact Signing.** A subscription from Microsoft. See [their page](https://learn.microsoft.com/azure/artifact-signing/) for who can get it and what it costs.

- Secrets: `AZURE_TENANT_ID`, `AZURE_CLIENT_ID`, `AZURE_CLIENT_SECRET`
- Variables: `AZURE_SIGNING_ENDPOINT`, `AZURE_SIGNING_ACCOUNT`, `AZURE_SIGNING_PROFILE`

**A `.pfx` file.**

- Secrets: `SIGN_PFX` (the file as base64) and `SIGN_PFX_PASSWORD`

New certificates from most shops now live on a USB key or in the shop's cloud and cannot be a file. [SignPath Foundation](https://signpath.org/) signs open source projects for free, but works through its own service, so its step would have to be added to the workflow.

A signed app only installs updates signed under the same name. If the name on the certificate ever changes, people have to download the app once by hand.
