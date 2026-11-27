# Native desktop and performance preview

Version: 1.7.0-preview.1. Branch: performance-native-desktop. Rollback tag: pre-native-performance-2026-11-13. This is a new preview, not a claim that every quality metric is 9/10.

## Desktop and phone

The desktop uses Windows Forms controls, a native tray icon and a custom lightweight LED/temperature canvas. It directly calls the same application services as the authenticated phone website. It does not embed a browser or add Electron, WebView2, React or a downloaded desktop UI runtime.

Overview includes temperatures, utilization, selectable main/component graphs, expandable sensor readings and a native phone-pairing QR dialog. Lighting includes presets, scene/map/layer property editors, device selection, physical header counts, individual LED color/clear/locate actions and scene import/export. Cooling provides classification, confirmed tachometer binding, manual/curve/RPM modes and firmware restore through the existing safety policy. The native editor currently uses standard property grids for detailed scene parameters; its workflow differs from the phone's drag-and-drop editor.

Login starts in the tray with the full desktop window created only on demand. Closing/minimizing the window stops its telemetry/preview timers. Closing the window retains the engine; Exit in the tray shuts it down. A duplicate launch requests the existing desktop window through the authenticated loopback endpoint. --background starts hidden, --headless runs the web/engine without desktop, and --diagnostics-only --desktop-preview permits isolated UI checks without hardware access.

The phone's Modern theme uses neutral surfaces, compact borders, system Segoe UI typography and native HTML controls. It takes typography/layout guidance from [Fluent typography](https://fluent2.microsoft.design/typography) and [Fluent layout](https://fluent2.microsoft.design/layout), without bundling that UI framework. Classic remains available.

## Engine changes

- No active fan rule, thermal lighting or visible client: sensor sampling slows from once per second to once per fifteen seconds. A visible client wakes it. Active fan protection and thermal effects keep one-second sampling.
- Paused/static/zero-brightness lighting no longer runs a 50 ms loop. Commands and HID topology events wake it; a fifteen-second fallback checks recovery. Dynamic effects retain a 50 ms frame budget.
- The frame budget subtracts work time rather than adding a full 50 ms delay after rendering and USB I/O.
- Non-thermal effects no longer query temperatures each frame. Temperature reads use a short publication lock rather than waiting behind slow hardware enumeration.
- Published frames, smoothing outputs and FFT buffers are reused. Audio window coefficients and frequency-bin bounds are precomputed; audio endpoint names are cached.
- Screen capture downsamples directly through Windows GDI into its 64×36 surface instead of retaining a full-resolution desktop bitmap. On a 4K screen, the removed full-size 32-bit surface alone represents roughly 32 MiB of image storage. --verify-capture tests the capture path without starting hardware services or saving screen images.
- Workstation GC replaces server GC for this small desktop/background workload. There is no periodic forced collection or artificial working-set trimming.
- Hidden web clients stop their refresh timers; the studio preview timer runs only while its view is visible. Native readouts consume typed telemetry directly instead of serializing and parsing JSON.

Idle does not mean suspending an active fan rule or freezing a running animation. Kernel socket listening remains available so a phone can reconnect.

## Verification and measurement scope

383 engine/adapter checks pass, including dormant-demand transitions, active-fan overrides, static/paused pacing, unchanged renderer reference frames, zero-allocation steady FFT/frame publication, and writable native audio parameters. Browser controller fixtures and hardware-disabled HTTP checks pass. Native window construction, lighting editor, graphs, close-to-tray and continued web availability were inspected with the Windows computer-use workflow.

A live capture smoke test returned a valid 64×36 frame; the first cold capture measured about 55 ms on this PC. That is not a steady-state capture benchmark or multi-display qualification.

Before changes, the 1.6 preview measured about 2.54% of one CPU core with active audio lighting, and 1.72% with lighting paused; working set was about 251 MiB and private memory about 131 MiB. These are short local measurements, not whole-system percentages.

With hardware services disabled, the new tray-only preview measured approximately 0.19% of one core before opening the window. After opening/closing the editor and allowing startup work to settle, a ten-second sample measured 0% core CPU. Memory after that editor session was about 214 MiB working set / 97 MiB private. These diagnostic samples do not include hardware sampling and cannot be used as a before/after hardware comparison.

The full hardware comparison requires Windows elevation, runs on an isolated loopback port/profile, and restores the installed daily application afterward. Its final results and remaining limits are recorded below when available. Clean-Windows installer qualification, multiple GPUs/displays, sleep/resume and broader accessibility tests remain necessary.

## Windows 95 native interface — 1.7.0-preview.2

The native desktop now uses classic Windows controls with gray panels, inset fields, blue section headers and Tahoma text. Overview separates CPU, GPU, memory and disk into compact readouts. Cooling uses an aligned two-column form above its curve editor; the protection note stays beneath it. Lighting separates primary scene actions from device and LED tools and replaces the developer property grid with labeled native fields, dropdowns, color dialogs and bounded numeric inputs. Audio controls follow the selected effect. Edits still apply to drafts until the user applies the scene.

No GUI package, embedded browser, image assets or animation timers were added. Existing demand-driven background scheduling and fan safeguards remain in place. The phone website is retained. The isolated hardware-disabled native preview was visually inspected across all three tabs; final physical hardware verification remains separate from these UI checks. The build has zero compiler warnings; all 383 engine checks, browser fixtures and hardware-disabled HTTP checks pass.

## Responsive alignment — 1.7.0-preview.3

Fixed premature DPI scaling during form construction, which made the window and its controls use inconsistent dimensions on a 225% desktop. The form now finishes building before scaling; tab sizes follow DPI changes. Buttons may shrink to their preferred text size instead of retaining enlarged autosize bounds. Labels and inputs use aligned table columns; runtime effect editors no longer truncate labels to an unscaled width. Chart margins and tick labels now account for display DPI.

Overview, Cooling and Lighting use explicit layout rows. Lighting stacks its preview and editor at narrow widths; secondary commands use a native overflow toolbar. Scrollable content retains usable control sizes in short windows. The cooling protection text wraps inside the available width.

Validation: 383 engine checks, browser fixtures and isolated HTTP checks pass. The native layout matrix (`dotnet run --project tests/LumaFlow.Tests.csproj -c Release -- --native-layout`) checks all three tabs at 740×500, 900×600, 1180×800, 1600×1000 and back to compact, including regenerated audio fields, label sizes and overlapping/escaping table children. Sizes are logical pixels at the current display DPI, subject to the form minimum. Wide and compact native screenshots were inspected at 225% scaling. Other monitor DPI values and transitions still require physical qualification.

## Native scene application — 1.7.0-preview.4

Selecting a preset now loads the editable scene immediately; Apply scene no longer silently applies the previous draft after a different preset is selected. The editor initializes brightness, speed and device selection from live settings, shows target device names, and reports the applied scene. Preview colors respect the chosen device filter. Scene, mapping and output-target validity are checked before the editor pauses lighting. Existing per-device selection remains available; an empty or unconfigured target fails with an explicit error.

During live diagnosis, only the mouse was selected, excluding the ASUS controller. Re-enabled all connected targets and confirmed 28 ASUS plus 2 mouse frame outputs without driver errors. The saved 8/12/8 LED counts were preserved. The native regression suite now exercises direct preset selection and initialization from live brightness/speed values, in addition to the resize matrix. Physical LED response still requires user confirmation.
