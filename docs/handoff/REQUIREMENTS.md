# Product requirements and preferences

## Purpose

One lightweight Windows program for native RGB control, programmable lighting, safe fan control and temperature/utilization monitoring, controllable locally through a native desktop and remotely through a phone on the same trusted LAN. Original source/feature references: https://github.com/CalcProgrammer1/OpenRGB and https://github.com/Rem0o/FanControl.Releases; SignalRGB and ASUS Aura were feature references. They are not runtime dependencies. The current adapters cover only a small subset of OpenRGB hardware.

## Required behavior

- Universal spatial effects: map a device/header once and render arbitrary LED counts without a 32-LED assumption. Lines, circular fan/rings, grids and points; ordering/reversal, layers, blending and individual LED overrides.
- Chases, waves, breathing, comets, scanner, sparkles, fire, ripples, temperature fields, audio and screen ambience. Colors, brightness, motion and audio behavior editable by users.
- Audio should respond to changes inside bass, mid and treble independently, with separate gains and level/changes/hybrid responses. The owner rejected busy orange/purple rainbow/comet effects; blue/cyan is a calmer starting point, not a restriction on configurable colors.
- Screen sampling follows mapped LED positions and respects Windows display scaling. Physical LEDs do not rotate; fan graphics must stay static and circular at all aspect ratios.
- Selecting a native preset should load the scene that Apply will use. Clearly show selected devices and application status. Excluding a device must not imply it is being controlled.
- Per-connected-fan selection; CPU/case distinction and saved explicit roles. Manual duty, optional confirmed-feedback target RPM, automatic curves and firmware restoration. CPU minimum 15%, other fans allow zero subject to real limits. No accidental CPU stop.
- Main temperature graph: independently toggle CPU core, GPU core, VRAM and hotspot. GPU core must never silently substitute hotspot. Secondary graph: toggle RAM, SSD, VRM/board readings individually.
- Compact Overview: temperatures, CPU/GPU utilization, RAM used/total GB plus percentage, disk activity, quick lighting and fan controls. A compact theme switch in the top bar. Phone connection expandable. Cooling sensors expandable. Lighting, mapping and effects should feel like one tidy workflow, not duplicate tabs.
- Same-Wi-Fi access through discovery/QR/link pairing. LumaFlow 5278 and ThermoLink 5151 remain independent. Pairing tickets expire and are one-use; clients can be revoked.
- Modern/classic web themes; native UI should match the browser's Windows 95 theme. Text and controls aligned on resize and high-DPI displays. Avoid decorative fan photos, spinning animations, marketing filler and large explanatory blocks.
- Minimize idle work, allocations, footprint and duplication. Preserve active protection and running effects. No generative image assets, Electron/WebView substitution, or external RGB server.

## Scope of existing implementation

The browser is the more complete dashboard. The native client implements Overview telemetry/graphs/phone pairing, Lighting studio/device/map/LED actions and Cooling controls, but does not yet reproduce every browser convenience. Native quick Overview fan/lighting controls and theme controls are examples to audit. Requirements above are the intended product contract, not a claim that every native feature is complete.

## Hardware example, not defaults

On the owner's tested PC: Nuvoton NCT6701D, Fan #2 explicitly identified as CPU, Fan #1/#3 as case; ASUS Aura USB VID:PID 0B05:19AF with three configured chains of 8/12/8 LEDs; Logitech G502 HERO SE 046D:C08B with two fixed LEDs. Do not copy machine identifiers, role assumptions or counts onto a new PC. ARGB wiring generally cannot report chain length reliably; mirrored splitters cannot create independent addresses.
