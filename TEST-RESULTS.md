# LumaFlow 1.2 verification — 19 October 2026

- Self-contained Windows x64 release builds successfully with no warnings/errors.
- 128 isolated checks passed. All twelve presets rendered dynamic arrays at 0, 1, 32, 33, 300 and 1,500 simulated LEDs. No real hardware was written by these tests.
- Checked new-device automatic mapping, fixed subsection fallback, ring endpoint uniqueness, reverse wiring, serpentine grids, spatial screen interpolation, distinct per-LED screen colors, masked layers, additive blending, shipped preset validation, overlapping range rejection, nonfinite coordinates, screen crop bounds, and FFT signal/silence behavior.
- Existing native USB packet, per-LED override and fan safety fixture checks remain passing.
- Installed `/health` reports version 1.2.0, native-usb-hid and mapped-fields. Upgrade retains ASUS 12/12/8 and mouse 1/1 counts; these are migrated settings, not effect engine constants.
- Real authenticated API preview rendered all twelve presets across all 34 current addresses. Export schema, duplicate mapping HTTP 400, and unauthenticated studio HTTP 401 passed. Preview checks applied no scene and changed no hardware control.
- Browser's phone-sized viewport renders Effects studio, all five dynamic pieces, count=0 auto-expansion controls, all fourteen fields, and layered preset selection. Hardware output is distinct from software preview.
- Screen capture initializes PerMonitorV2 DPI awareness before reading display bounds, avoiding scaling-related cropping.
- Native runtime dependency remains in-process HID; no OpenRGB SDK connection was added. Existing fan control code and port separation remain intact. LumaFlow stays on 5278; ThermoLink's configuration and 5151 are untouched.

No physical phone or optical LED inspection was performed. Screen sampling is checked through synthetic spatial pixels and installed display geometry; protected video/secure desktops may not be capturable. Actual throughput depends on controller/address count. Current ASUS driver supports 500 addresses per header; a 1,500-point synthetic engine test is not a claim of unlimited electrical hardware capacity. USB topology changes pause output before rediscovery. Users must configure actual chain lengths and physical positions, and controllers with mirrored addresses cannot expose separate LEDs.

Reproduce: `dotnet run --project tests/LumaFlow.Tests.csproj -c Release`; with the installed app running locally, PowerShell 7 `tests/Studio-Api.ps1` runs software-only preview/authentication checks.

## Interface consolidation — 20 October 2026

Interface revision 1.2.1 reorganizes existing controls without a hardware-engine restart or settings migration. The native backend remains version 1.2.0.

- Installed and visually verified three main navigation entries: Overview, Lighting, Cooling.
- Lighting contains mutually exclusive expandable Scenes & devices, Individual LEDs, and Effects studio sections. All 34 current LED addresses render in the LED controls and mapped preview after expansion.
- Studio preview polling follows the open Effects studio section and stops when it is collapsed or another page is active.
- Cooling's Hardware sensors defaults collapsed. Expanding rendered 212 sensor rows; unmatched search produced the empty state and clearing search restored the table.
- Overview's Connect your phone defaults collapsed. The existing header shortcut opens it and the pairing QR image loads on demand. The section was collapsed again after verification.
- JavaScript syntax checks passed for app.js, studio.js, and workspace.js. Browser interactions checked expansion, mutual exclusion, sensor filtering, phone access, and mobile layout without applying hardware changes.
- Dashboard source, distributable assets, and installed web assets updated together; versioned asset references prevent old/new script mixing. The prior installed interface was backed up by Update-Interface.ps1.

## Shared studio canvas — interface 1.2.2

The separate Individual LEDs section was removed. The single Effects studio now switches its canvas between Arrange layout and Select LEDs. Its manual LED inspector, device/number/zone selection, color overrides, Identify, and header-count controls are inline below that canvas.

Browser verification: only Scenes & devices and Effects studio remain in Lighting; the shared canvas renders all 34 current addresses. A canvas tap selected ARGB header 1 / LED 1 and highlighted it. Selecting number 2 resolved to ARGB header 1 / LED 2, zone selection selected all 12 addresses in that header, and Clear selection reset it. No hardware write was made by these selection checks. JavaScript syntax checks passed. Preview mode uses simulated scene colors; LED-selection mode uses last commanded frame colors when available. A focused number input is not overwritten by periodic refresh.

## Efficiency release 1.3.0 — prepared 20 October 2026

- 218 non-hardware checks pass, including 72 exact pixel-output hashes captured before the renderer refactor, zero-allocation steady rendering, buffer reuse, compact/full preview equivalence and cache invalidation, all channel values at four override brightness levels, unchanged-frame USB suppression, bulk bitmap color order, summary/full sensor views, and the original fan-safety/native packet checks.
- A 200-frame benchmark with 1,500 LEDs and four layers improved from 215.3254 ms to 97.5766 ms. Core render allocation fell from 231,648,000 bytes to zero over those frames, excluding the 40-byte stopwatch. Scene compilation is outside this steady-state benchmark; hardware I/O, smoothing and capture still have their own work/allocations.
- The compressed self-contained executable passes --verify-package without opening sensors, taking native USB ownership, or starting an HTTP listener. It loads .NET 10.0.5, Windows display APIs, HidSharp 2.6.4, all 14 effect definitions, and the five bundled dashboard assets.
- A loopback-only, read-only preview verified the minified client against the existing backend: three tabs, eight fan controls, 28 temperature-source options, all 212 expanded sensors with search, 34 mapped LEDs, 14 effect options, layered presets, and individual LED selection. Its proxy refused every hardware/settings write. History polling stopped away from Overview; preview polling stopped with the studio collapsed. The original dashboard and installed hardware engine were not replaced or restarted.
- Default API schemas remain compatible; view/sensors, since, and compact are optional optimizations. Paused browser polling does not pause PC-side telemetry or cooling protection.
- Full installation and real HTTP compression/cache/header/delta verification are intentionally pending the user's return, because SETUP.cmd needs Windows administrator approval. tests/Verify-Upgrade.ps1 is a read-only post-install check.
- Generated local build caches remain excluded from distribution. Automatic approval review rejected their deletion with only 'blocked by policy'; those local caches were left intact.

## Installed verification — 21 October 2026

The prepared 1.3.0 build was installed after the user returned and approved Windows elevation. tests/Verify-Upgrade.ps1 passed on the real installed service: summary/full sensor views, all cooling temperature choices, incremental history, 14 effects, compact preview, gzip response compression, and immutable asset caching. Discovery reports administrator access, 212 sensors, eight fan controls, ASUS headers 12/12/8 plus Logitech zones 1/1, and no native driver errors. Browser checks confirmed all sensor rows and the shared 34-address canvas. Installed files total 66,564,890 bytes. No fan-speed or color override was applied by these checks. Port 5278 and separate ThermoLink resources were preserved.

## Overview quick controls 1.3.1 - 21 October 2026

Removed the decorative fan hero and its CSS. Overview now offers effect, color, brightness, Apply and Pause using the existing lighting API, while retaining the full workspace link. Installed dashboard verified in the browser, including current settings, native device availability and navigation to full lighting controls. No hardware output was changed during these UI checks. Backend remains 1.3.0; versioned dashboard assets use a fresh revision key.


## Dashboard and static fan 1.3.2 - 21 October 2026

Restored the compact CPU/GPU utilization panel alongside quick lighting. Removed slogans, promotional headings and redundant introductory copy. Added a per-piece Static fan mapping shape, with a fixed frame, blades and individually colored LED segments. Physical LED addresses use ring coordinates, support reversed order and rotation, and follow configured counts. Saved maps and exported scenes preserve the shape. The UI initializes a circular fan using the canvas aspect ratio; dimensions remain editable.

224 checks pass, including fan mappings for 1, 8, 12, 32 and 500 LEDs. Installed 1.3.2 passes Verify-Upgrade.ps1. Browser verification confirmed utilization, full controls, a 34-LED preview and the Static fan choice on ARGB header 1. Preview checks did not save mapping changes or write hardware output. Pairing and ports remain unchanged.


## Header counts and circular geometry 1.3.3 - 21 October 2026

230 checks pass. Added unknown/configured/device count provenance, first-use no-guessed-length checks, shrinking/growing header offset and override preservation checks, and one-diameter geometry for legacy stretched ring maps. Existing 72 exact renderer hashes remain unchanged. Installed API verification passes. The new browser control changed ARGB header 1 from 12 to 8, with headers 2/3 retained at 12/8 and Logitech 1/1: 30 mapped LEDs total. No effect or fan-speed command was applied during verification; count configuration occurred with RGB output paused. The ring preview has no fan artwork. The installed canvas measured 425.333 by 425.333 CSS pixels, and desktop/mobile rules both use aspect ratio 1. Existing fan maps retain their identifiers and render as plain rings.

Full setup was rejected by automatic approval review (blocked by policy). Update-App.ps1 successfully installed only six app files using the existing startup task after human UAC approval; settings, drivers and firewall registrations were retained.


## Scene override fix 1.3.4 - prepared 21 October 2026

Live diagnosis found seven saved orange manual overrides on ARGB header 1 with HonorOverrides enabled. The other LED followed the running scene. Cleared only this header's overrides through the normal RGB API; output remained active, no driver errors, and the user confirmed the fan now follows the effect. Other devices' individual colors were retained.

Prepared 1.3.4 adds saved overrides to full/compact studio previews when HonorOverrides is enabled, displays an override warning, and provides Return this header to scene. 234 non-hardware checks pass, including override preview fidelity, opt-out, clearing, and borrowed-buffer preservation. Build succeeds. Automatic approval review rejected the installation command (blocked by policy); this prepared build is not installed. UPDATE-APP.cmd invokes the existing backed-up app-file updater for manual installation. Installed service remains 1.3.3.


## Windows Classic interface — 25 October 2026

Saved the full pre-redesign project in a local Git repository at tag pre-retro-2026-10-25. The exact installed 1.3.3 executable and five web files are also preserved with SHA-256 hashes; no user settings or pairing tokens were added to Git. Classic changes are on retro-windows.

The installed interface uses CSS bevels, Windows system fonts and hand-authored pixel SVG icons. JavaScript is byte-identical to the installed pre-redesign version, all original element IDs remain present, and executable / driver / firewall / startup / settings files were unchanged. Normal full builds also include the Classic stylesheet and icons. The interface-only builder and installer explicitly target the preserved 1.3.3 baseline; the earlier 1.3.4 functional update remains prepared separately.

Browser checks passed for Overview with CPU/GPU utilization, the shared studio with 30 mapped LEDs and header count controls, and Cooling with eight fan controls. No fan or lighting command was applied by these checks. A 390px phone-width check showed no horizontal overflow; the viewport override was reset. Install-Classic.ps1 verified hashes of all copied web files. Restore-Modern.ps1 verifies original hashes and restores the five original web assets after backing up Classic. Git tag and source history provide an additional recovery path.

## Theme selector - 25 October 2026

Overview offers Windows Classic and Modern, persisted per browser and synchronized between same-origin tabs. Both themes share the original control code; the theme controller only changes presentation, browser theme color and its preference key. Inline bootstrap was rejected by the installed CSP, so theme-init.js now loads from self without weakening CSP. Verified the installed Modern selection survives reload. Scoped Classic CSS restores the original Modern appearance when disabled. Original UI IDs remain and the engine is unchanged.


## Overview fan cards and RPM control 1.4.0 — 25 October 2026

Replaced the averaged fan tile with independent header / physical-cluster cards. Each displays its own RPM sensor, duty and firmware/curve/fixed/RPM mode. Expandable quick controls apply an RPM target explicitly, with no hardware write from dragging. Feedback is restricted to the same controller channel; another header/controller cannot be used accidentally. Stale/missing telemetry disables Apply; a stopped sensor may be started at full output on explicit Apply. The controller holds full output if it remains stalled. Firmware restore remains available. Both Overview themes work and their saved preferences remain intact.

248 non-hardware checks passed, including controller-channel matching, rejection of zero/negative/nonfinite RPM targets, 30% output floors, missing temperature, critical temperature, missing/zero/invalid RPM, saturation and a deterministic fan feedback simulation. Existing native packet fixtures and exact renderer hashes still pass. No live fan-speed command was applied by verification.

Installed 1.4.0 passed Verify-Upgrade.ps1: cooling sources, sensor views, history deltas, all 14 effects, compact previews, compression and asset caching. Its real telemetry exposes eight correctly paired header cards; all were under firmware control during verification. Browser checks verified the 200 RPM slider minimum, expandable controls, one sensor choice per header, both themes and phone-width overflow. The restarted RGB service remains paused by its normal startup policy. Physical RPM target convergence has been simulated, not exercised on the user's fans. Normal mechanical output limits remain relevant. Theme and all hardware settings remain saved, and ThermoLink resources were not changed.

## Compact Overview 1.4.1 — 25 October 2026

Installed 1.4.1 using the existing backed-up app updater. Overview now has a small theme button and one fan selector instead of repeated header cards. Groups distinguish CPU, Case and GPU; Fan type saves shared metadata without changing fan output. The user identified Fan #2 as CPU; Fan #1 and Fan #3 were labeled Case. Four detected controls are shown by default. Headers #4–#7 remain accessible through Cooling's Show unused headers option.

258 non-hardware checks passed, including role validation/serialization, generic-name handling, unused-header filtering, retained stalled fans, and GPU fan-stop. Installed Verify-Upgrade.ps1 passed all sensor, source, history, effect, preview, compression and caching checks. Browser checks verified theme persistence, CPU/Case selection, role-save round trip, four versus eight Cooling controls, and no horizontal overflow at 390px. No live RPM, duty or lighting command was applied during verification. Existing CPU zero-speed protections remain unchanged. Known fans remain visible when stopped; tachometer data cannot guarantee physical disconnection detection. ThermoLink resources were unchanged.

## Slim Overview and fan modes 1.4.2 — 25 October 2026

Slimmed the CPU/GPU temperature tiles, fan panel and Quick lighting panel. Moved the theme button into the header's former PC-button position; it remains available across tabs. Utilization shows four compact rows within its existing area: CPU/GPU %, physical RAM used / total usable GB, and busiest-drive activity %. Overview sensor filtering includes memory load plus used/available values without requesting the full sensor table.

Added per-fan Manual RPM, Automatic curve and Firmware modes with explicit Apply. Curves reuse the selected fan's saved points/source/protection settings, with Balanced fallback. Existing zero-speed and feedback protections are retained. 258 non-hardware engine checks passed. OverviewFans.cjs exercises actual UI event handlers against fixtures and checks explicit Apply, independent fan modes, saved/default curves, RPM limits and firmware restore. It never opens a network connection or writes real hardware. Installed API verification passed; live RAM GB readings and four utilization rows were verified after the final memory-format update. Both themes and 390px/1265px layouts were checked, with no horizontal phone overflow. Automated verification applied no live speed or lighting commands. Existing firmware-on-start behavior remains unchanged.

## Role-based fan minimums 1.4.3 — 25 October 2026

Replaced the global 30% engine floor and 35% saved defaults with a 15% CPU floor and zero floor for other fan roles. Hardware bounds are still honored. Fixed/curve control allows zero; CPU outputs clamp to 15% and CPU zero RPM is rejected. An explicit case/GPU zero RPM target bypasses stall recovery and avoids an initial spin-up; critical/missing temperature still requests full output. Positive-target feedback loss retains restart behavior. Final ramp steps now reach exact targets even inside the output deadband. Role changes are checked on every controller tick.

A versioned migration updates old saved minimums once without changing targets/curve points. Live 1.4.3 API reports Case #1 0%, CPU #2 15%, Case #3 0%, GPU 0%; saved CPU/case minimums match. 267 non-hardware checks passed, including CPU fixed/curve floor, CPU stop rejection, intentional fan-stop, thermal override, role/hardware bounds and one-time migration. The UI handler fixture also checks zero target persistence, removal of the old saved floor for an explicit case stop, and CPU versus case slider bounds. Installed API verification passed. Browser inspection confirmed CPU help says 15%, case help says 0%, and Cooling inputs permit zero. No automated live stop or speed command was applied.

The installer was corrected to wait for the listener's actual process ID to exit before replacement, with bounded retry for transient executable locks; executable paths were unavailable for the elevated process. Existing settings, task, driver and firewall were retained.

## Requested text cleanup — 25 October 2026

Removed the Overview ThermoLink row and Ports explanation, the Scenes & devices subtitle, Native USB lighting explanation, and the global saved-LED override notice. The notice DOM and counting work were removed; header override controls and rendered colors remain intact. Interface-only update installed with a backup; engine, fan rules, pairing and lighting output were not restarted or changed. Verified the installed Scenes & devices heading and device controls, and Effects studio's 30-LED preview without the deleted notice. Versioned assets use revision text-1.

## Cooling selector cleanup — 25 October 2026

Replaced Cooling's repeated fan buttons with a single CPU/Case/GPU-grouped dropdown using the same role labels as Overview. Unused headers remain hidden by default and available through Show unused headers. The dropdown options are rebuilt only when header identities/roles change, avoiding polling resets. Selecting an option only loads the editor. Moved the shorter protection note below Apply and kept the selector panel compact instead of stretching it to the editor's height.

Installed the interface-only revision cooling-2 with backup. Browser checks confirmed CPU 15% and case 0% values, four detected fan choices versus eight with unused headers shown, preserved editor loading and no horizontal overflow at 390px. No live fan-speed command was applied; engine and fan control were not restarted.

## Separate component temperature graph 1.5.0 — 25 October 2026

Added a ten-minute component graph with independent per-sensor toggles for RAM, SSD and identified VRM channels. Main graph has CPU, GPU core, VRAM and hotspot toggles. Toggle preferences and optional VRM mapping are saved per browser; recording continues for hidden traces. History captures the original sampling cadence with per-ID component values, and API history deltas remain supported. CPU/GPU family traces are maximums within their own category, avoiding hotspot/VRAM contamination of the GPU core trace. Missing readings are gaps and empty selections show a prompt. Fixed limits/resolution are filtered out.

273 non-hardware engine checks passed, including separated core/hotspot/VRAM values, independent DIMMs, metadata filtering, no guessed VRM identification and missing-channel gaps. Installed Verify-Upgrade.ps1 passed. Live browser checks confirmed four main toggles, two DIMMs and three SSD channels; CPU/DIMM visibility survived reload. VRAM and hotspot were enabled during verification. Both canvases show live traces; the 390px layout has no horizontal overflow. The actual motherboard exposes only Temperature #1–#6, so VRM remains unassigned and the mapping dropdown offers these labels without choosing one. No live fan or lighting command was applied by verification.

Installed with the backed-up app updater. Source, binary and package remain recoverable through the local Git repository; existing fan safety rules, phone access and ThermoLink resources are unchanged.

## GPU core tile correction 1.5.1 — 25 October 2026

The GPU tile now uses the same core-only selector as the GPU graph and the caption comes from that exact sensor. Hotspot, VRAM and VR SoC readings cannot replace core temperature. Missing core readings show unavailable; multi-GPU systems choose the hottest valid core with its matching device name. Fan safety temperature selection remains unchanged and still considers hottest available GPU readings.

276 non-hardware checks passed, including hotter hotspot/VRAM exclusion, missing-core behavior and multiple GPU/device matching. Installed API and browser both showed GPU core 57°C while hotspot was about 69–70°C and VRAM 72°C. Installed through the backed-up updater; no automated fan or lighting command was applied.
