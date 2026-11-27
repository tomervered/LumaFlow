# Classic interface and rollback

This directory is a local Git repository. No GitHub repository was created or published.

Before the redesign, tag `pre-retro-2026-10-25` saved the complete source and prepared build. `recovery/installed-1.3.3` additionally contains the exact executable and five dashboard files that were installed on 25 October, with SHA-256 hashes. It contains no pairing keys or user settings. The redesign is on branch `retro-windows`.

The Classic interface uses Tahoma / MS Sans Serif system fonts, CSS bevels, and manually written pixel SVG icons. No image generator, font downloads or additional runtime libraries are used. The interface-only builder preserves the installed JavaScript byte for byte; telemetry, cooling, lighting and phone pairing behavior stay unchanged. Build it with `node tools/build-retro-interface.mjs`.

To inspect the prior source without changing the current checkout:

```powershell
git show pre-retro-2026-10-25:src/wwwroot/index.html
```

Run `RESTORE-MODERN.cmd` to restore the previous dashboard after Windows administrator approval. It copies the five original web files only, keeps a backup of the Classic interface, and does not restart hardware control or alter settings. Source history remains available on both branches.

Install Classic with INSTALL-CLASSIC.cmd. The current installed engine and its interface baseline are 1.3.3; the earlier functional 1.3.4 build remains prepared separately in app/. Future full builds include the Classic styling too. For a portable copy of the entire Git history, use the sibling LumaFlow-Repository.bundle file.


The prepared full app in app/ also contains the Classic design and the previously prepared 1.3.4 functionality. INSTALL-CLASSIC.cmd was used for this session to change only the existing 1.3.3 dashboard. The installed executable hash still matches the pre-retro snapshot.


Overview now includes a Theme selector for Classic and Modern. Theme preferences are browser-local. The interface has a sixth, self-hosted theme-init.js asset because the existing security policy disallows inline scripts. The original control code is retained as a prefix of ui.js, followed by an appearance-only controller. The original appearance is available directly from Overview as well as through RESTORE-MODERN.cmd.

