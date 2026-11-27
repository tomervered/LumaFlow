# Logic and architecture

See docs/ARCHITECTURE.md for the concise module map. The desktop and website share one engine, not separate hardware controllers.

```text
Native Windows Forms ---- direct service calls ----+
                                                  |
Phone/browser -- authenticated HTTP --> Web routes +--> HardwareService --> FanControlService --> IFanActuator
                                                  |         |                    |
                                                  |   telemetry/history       regulator/safety
                                                  |
                                                  +--> LightingService --> mapped SceneRenderer --> NativeRgbEngine --> USB HID
                                                              |
                                                        audio / screen / thermal inputs
```

## Startup and ownership

Program.cs resolves AppOptions and Settings, builds ASP.NET Core services and conditionally starts hardware, RGB and discovery workers. Normal mode also starts DesktopHost's STA message loop and tray icon. The full window is created lazily. Closing the window hides it; tray Exit shuts the engine down. A normal second launch requests the existing native window if the running instance advertises desktop support. An older installed instance may not support that activation path: do not assume launching an EXE upgrades it.

--background starts without opening the window. --headless omits desktop UI. --diagnostics-only disables hosted hardware/discovery workers; add --desktop-preview to inspect the native GUI without controller access. --port and --data-directory isolate a diagnostic instance. --verify-capture tests capture separately; --verify-package reports runtime/assets. Inspect AppOptions before introducing new switches.

## Lighting flow

LightingService owns enabled state, targets, brightness/speed, layout, scene, input capture and render scheduling under a gate. Native StudioPanel edits cloned drafts. Preset selection now loads the draft immediately; Apply validates, pauses, saves mapping, applies the studio state and reports success. These are multiple service operations, not an atomic transaction; failure handling is a follow-up area.

SceneConfig contains layers, smoothing, gamma, monitor/crop and whether individual overrides are honored. LayoutConfig contains MapGroup pieces bound to stable device keys and zones. Count 0 in a mapping means remaining LEDs in a configured zone; it does NOT configure a physical chain of zero/unknown length. Physical counts are separately stored in RgbZoneCounts. LedMapping resolves coordinates, path order and physical destinations; effects consume those points rather than hard-coded addresses. Uncovered addresses receive fallback points. Overlaps are rejected.

SceneRenderer prepares colors/masks/destinations and returns borrowed reusable buffers. LightingService applies smoothing, overrides and identification flashes, then publishes through FrameStore and writes changed output through NativeRgbEngine. Do not retain or publish borrowed arrays without the existing synchronization/copy contract. Selected output targets are significant: a mouse-only selection deliberately excludes motherboard LEDs.

NativeRgbEngine handles discovery, exclusive ownership, identity migration and supported transports. Actual adapters are AsusAuraDevice and LogitechG502Device; packet/reference fixtures are in tests. OpenRGB C++ references and upstream commit/license are in vendor/OpenRGB. Adding devices requires tested adapters, not assuming every ASUS controller uses the same packets.

## Fan and telemetry flow

HardwareService serializes hardware sampling and publishes typed snapshots/history. LibreHardwareMonitor provides sensors and control endpoints. IFanActuator isolates hardware writes; FanControlService handles roles, active rules, feedback association and release. FanRegulator/Curve own output policy, interpolation/ramping and failure response. Generic connector numbers are not sufficient to infer CPU/case roles. Positive tach evidence and role rules determine which connected controls are shown; GPU fan-stop remains visible.

CPU output floor is 15% policy, subject to device constraints; percentages cannot guarantee physical rotation. Missing/critical temperatures force full output for controlled fans. RPM feedback must be confirmed and stay on the same controller; intentional case zero is distinct from a stalled positive RPM target. Pumps stay on firmware. Normal shutdown restores firmware; abrupt power loss/crashes cannot guarantee restoration.

Telemetry helpers separate CPU/GPU core/hotspot/VRAM and component sensors. Follow the selected GPU's related readings. Metadata such as maximum/limit/distance-to-throttle must not become live temperature values. History is bounded and browser merging preserves ordering.

## Idle behavior

RuntimeDemand gives visible clients a short lease. Sensors poll approximately every 15 seconds without demand; visible clients, active fan rules or thermal effects keep approximately one-second sampling. LightingSchedule wakes commands/topology changes and uses a 15-second fallback for paused/static/zero-brightness work; active effects use a 50 ms budget and thermal-only effects approximately one second. Work time is subtracted from the frame budget. Hidden native/browser views stop UI timers. Audio FFT/window/bin/output arrays and frame buffers are reused. GDI downsamples screen capture directly into 64×36 instead of keeping a full 4K bitmap. Workstation GC is enabled. These are implemented mechanisms, not proof of a cross-machine speedup.

## Web and security

Web route modules cover dashboard/history, cooling, lighting/studio and connection management. ApiSecurity checks credentials, Host and Origin and restricts local privileged routes. Local bootstrap is not a phone login mechanism. PairingService issues short-lived one-use tickets and independent hashed browser credentials with revocation. Discovery supplies LAN identity; router isolation/mDNS support can still prevent discovery, so IP pairing remains necessary. HTTP is unencrypted and the engine may be elevated: privilege separation, local-account isolation and transport security remain public-release concerns.

## Delivery and source boundaries

Build.ps1 publishes the self-contained net10.0-windows x64 application and bundles vanilla JS/CSS through esbuild. The readable client source is src/wwwroot, not generated app/wwwroot/ui.js. Installer.Common.ps1 verifies manifests and shares setup/update/start/stop behavior. Package.ps1 is an allowlist; it omits private state and historical artifacts. This migration archive additionally contains handoff documents and tracked historical source assets, with old executable copies excluded.

