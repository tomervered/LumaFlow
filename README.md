# LumaFlow 1.7.0-preview.4

Windows x64 native desktop application and phone dashboard for native USB RGB control, spatial per-LED effects, fan control and temperature monitoring. No external OpenRGB process or SDK server is required. This preview supports a limited set of controllers, not every OpenRGB device.

## Features and hardware

Effects studio includes variable LED counts, line/ring/grid/point mappings, blended layers, screen ambience, audio spectrum and individual colors. Overview contains temperature graphs, utilization and quick lighting/fan controls. Cooling provides manual duty, confirmed-feedback RPM control and editable curves. Modern/classic themes and phone pairing remain available.

For audio tuning, load Music flow in Effects studio and select its Audio spectrum layer. Edit Bass color, Treble color, Audio sensitivity and the separate bass/mid/treble gains. Frequency response selects band level, changes within each band, or both; a zero band gain mutes that region. Original scenes retain their previous level response by default. Motion speed is directly editable in the studio and also scales its software preview.

Native RGB adapters support ASUS Aura USB **0B05:19AF** and Logitech G502 HERO/SE **046D:C08B**. Sensors and writable fan controls depend on LibreHardwareMonitor and driver support. Configure physical ARGB chain lengths: these controllers cannot reliably detect them. Mirrored parallel wiring cannot provide independent LED addresses.

Generic fan controls require a CPU/case/pump assignment before software control. Pumps remain under firmware. CPU output has a 15% policy floor; case/GPU roles allow zero subject to hardware limits. Percentages do not guarantee rotation: verify physical operation. RPM mode requires confirming its tachometer in Cooling. Missing temperatures, lost feedback or critical temperature request full output. Normal shutdown restores managed fans; crashes cannot guarantee this. Keep firmware thermal protection enabled.

## Install and connect

Extract the entire package and run SETUP.cmd from the intended administrator account. New installations are local-only. To enable trusted-LAN phone access, run elevated PowerShell in the extracted directory:

```powershell
./Setup.ps1 -EnableLan
# Optional custom port and verified driver installation:
./Setup.ps1 -EnableLan -Port 5278 -InstallDriver
```

Runtime files install under Program Files; settings/backups use the installing user's `%LOCALAPPDATA%\LumaFlow`. Supplying a different administrator identity is rejected. Existing LAN mode is retained on upgrade unless explicitly changed. Driver download is optional; reboot if requested.

Open LumaFlow using its desktop shortcut or START.cmd. The desktop window uses Windows Forms controls; closing it leaves the engine in the tray. Exit from the tray or STOP.cmd shuts it down and restores managed fans. Login startup begins in the tray without constructing the full editor window. The phone website remains at http://localhost:5278/ (or the selected port). UNINSTALL.cmd removes owned installation files and startup/firewall entries; settings are retained by default. Setup/update recovery still needs clean-VM qualification.

Use Connect phone in the native Overview for its QR code, or expand Connect your phone in the web Overview and scan a fresh QR on the same trusted network. Tickets expire after ten minutes and work once. Revoke individual browsers from the PC. Old shared-token phone pairings need one fresh pairing after upgrade. HTTP is unencrypted; never expose this service to the Internet. See [security policy](SECURITY.md).

Lighting starts paused and fans start under firmware after restart. Close competing hardware-control applications before applying commands. Set header lengths, map LEDs, then start lighting. Clear individual overrides to return those LEDs to the scene.

## Build and verify

Use the SDK in global.json, Node 24 and pnpm 11.25.0:

```powershell
./Build.ps1
dotnet run --project tests/LumaFlow.Tests.csproj -c Release
node tests/ClientCore.mjs
node tests/OverviewFans.cjs
./tests/Refactor-Api.ps1
./Package.ps1
./tests/Release-Smoke.ps1 -Rebuild
```

API fixtures run an isolated loopback process with hardware services disabled. They do not qualify real hardware. Packaging includes source, notices and a hashed runtime manifest, excluding settings, scratch directories, dependency caches and old recovery artifacts. Checksums detect corruption, not publisher identity; binaries are unsigned.

See [native client and performance notes](docs/NATIVE-PERFORMANCE.md), [architecture](docs/ARCHITECTURE.md), [refactor log](docs/REFACTOR-LOG.md), [quality gates](docs/QUALITY-GATES.md) and [public-release checklist](docs/BEFORE-PUBLIC-RELEASE.md).

GPL-3.0 distribution terms apply. See LICENSE and THIRD-PARTY-NOTICES.md for adapted OpenRGB code and dependencies. FanControl, SignalRGB and ASUS Aura were feature references; their proprietary applications are not bundled or required.
