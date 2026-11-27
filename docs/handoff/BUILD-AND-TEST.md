# Build, run and verify

## Environment

Windows x64 for native UI and hardware qualification. .NET SDK 10.0.201 (global.json permits latest patch), Node 24, pnpm 11.25.0. Restore requires network access; dependency caches are intentionally absent. C#/.NET/ASP.NET Core and Windows Forms implement the host; vanilla JavaScript/HTML/CSS/SVG implement the website; PowerShell/CMD implement delivery. C++ headers/source under vendor are protocol references, not another required running RGB application.

Start in the extracted LumaFlow directory. Source already matches the bundled preview.4 build. Do not rebuild over a running app/LumaFlow.exe; Build.ps1 replaces app/. Stop only the instance you own after considering fan/lighting restoration. Do not stop ThermoLink or unrelated hardware tools automatically.

```powershell
# Compile + bundle a self-contained app
./Build.ps1
# Fast engine/adapter fixtures; no hosted hardware access
dotnet run --project tests/LumaFlow.Tests.csproj -c Release
node tests/ClientCore.mjs
node tests/OverviewFans.cjs
# HTTP integration on a separate diagnostic loopback instance
./tests/Refactor-Api.ps1
# Interactive native layout/preset checks, hardware workers disabled
# Opens temporary windows: run on an interactive Windows desktop.
dotnet run --project tests/LumaFlow.Tests.csproj -c Release -- --native-layout
# Produce normal distribution, then inspect/rebuild from extraction
./Package.ps1
./tests/Release-Smoke.ps1 -Rebuild
```

Check each command's exit code; do not hide earlier failures in a shell pipeline or multi-command script. Release checks test corruption detection, recovery, malformed input, limits, port collisions and shutdown. Read tests before running scripts that mention physical hardware or administrator access. Measure-NativePerformance.ps1 and Hardware-Session.ps1 are supervised local experiments, not unit tests.

## Inspect without hardware

Use a verified free port such as 58401 and a NEW disposable data directory; do not reuse the normal profile. AppOptions source is authoritative for flags.

```powershell
./app/LumaFlow.exe --diagnostics-only --desktop-preview --port 58401 --data-directory "$env:TEMP\LumaFlow-Claude-Diagnostic"
# Website for that diagnostic instance: http://localhost:58401/
```

Diagnostic mode shows no real devices by design. Do not mistake that for failure to detect the owner's hardware. Creating a diagnostics profile does not import physical counts or phone credentials.

## Install / real hardware

Read README.md and Setup.ps1. SETUP.cmd installs the bundle under Program Files with appropriate administrator approval and owned startup/firewall configuration. It starts local-only unless LAN access is explicitly enabled. START.cmd/Start.ps1 or the installed shortcut opens the native app; closing the window leaves the tray engine running. Use Connect phone for a fresh QR; a GitHub or Claude attachment cannot carry a working pairing key.

Use default LumaFlow port 5278 only when free and appropriate. Never displace ThermoLink 5151. Bindings, LED counts, CPU/case assignments and RPM confirmations belong to the target machine. A 15% CPU policy does not prove every fan spins at that duty. Keep firmware thermal protections.

## Artifact integrity

app/package-manifest.json hashes runtime files and records its version. FILES.sha256 hashes migration ZIP contents (except the hash file itself). The adjacent .zip.sha256 hashes the complete archive. These detect modification/corruption; they are not a publisher signature. Preserve LICENSE, notices, upstream reference commit and corresponding source when redistributing.
