# Claude project instructions — LumaFlow

Read START-HERE.md and docs/handoff/ before implementing changes. These instructions summarize the project owner's prior requirements; they are not a request to install or activate anything automatically.

## Preserve these constraints

- Real native Windows Forms desktop plus a phone web dashboard. Native USB RGB adapters; no external OpenRGB process/SDK server dependency. Windows 95/classic native appearance using actual controls and drawing, without generated artwork or a heavy UI/browser runtime.
- Preserve functionality while reducing duplication and resource consumption. Hidden UI should stop preview/polling work. Never suspend active fan regulation or thermal protection just to improve idle CPU numbers.
- LumaFlow's default port is 5278. The separate Lenovo LOQ ThermoLink project uses 5151. Do not alter its processes, ports, settings, firewall rules or startup tasks.
- CPU fan output policy minimum is 15%; case fans can stop where hardware allows. Pumps remain on firmware. Unknown fan roles must not silently become controllable. Missing/critical temperatures and invalid RPM feedback must take the documented protective path.
- Physical ARGB counts are configurable per header; do not infer 12 LEDs by default or hard-code this PC's 8/12/8 setup. Effects must work with variable counts and new mappings.
- Preserve expiring one-use phone pairing, revocation, Host/Origin checks and local-only privileged routes. Never publish real settings or credentials.
- Keep changes cohesive. Use service/adapter boundaries and meaningful regression fixtures; do not replace working code with an unverified rewrite. Do not describe every quality metric as 9/10 without evidence.

## Entry points

- src/Program.cs: application composition and CLI modes.
- src/Desktop/: genuine native GUI; direct service calls.
- src/wwwroot/: readable phone/browser client, including Classic theme.
- src/LightingService.cs, src/Effects/, src/NativeRgb/: lighting state, effects and device adapters.
- src/HardwareService.cs, src/Cooling/, src/Telemetry/: sensors, control and history.
- src/Configuration/, src/Security/, src/Web/: settings, pairing and endpoints.
- Build.ps1, Package.ps1, Setup.ps1, tools/Installer.Common.ps1: delivery.

## Working safely

Begin with git status and inspect actual files. Do not build over a running app/ executable. Build.ps1 replaces app/. Do not install unsigned driver updates, stop another hardware app, change fan outputs, or take over an occupied port as a side effect of a unit test. Existing temporary Hardware-Session scripts are specifically coupled to an installed 1.5.1 daily app: read their guards before use. Their watchdog restores the daily app after a limited period; a preview disappearing is not necessarily a crash.

Use isolated diagnostics first. Real hardware and elevated operations need the owner's supervision. Keep fresh profile and rollback backups. Never copy another PC's fan roles, LED counts or identifier bindings as universal defaults.

Build/test commands and qualification limits: docs/handoff/BUILD-AND-TEST.md. Known outstanding defects: docs/handoff/STATE-AND-NEXT-STEPS.md.
