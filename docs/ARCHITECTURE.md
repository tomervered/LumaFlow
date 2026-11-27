# Architecture

Program.cs composes services and middleware. Endpoint modules validate HTTP input and delegate to application services.

- Configuration: AppOptions centralizes runtime scope; SettingsStore normalizes/migrates data, writes atomically and recovers backups.
- Cooling: IFanActuator isolates hardware writes. FanRegulator owns target/ramp policy. FanControlService owns active rules, feedback bindings, per-channel failures and firmware release. HardwareService samples sensors and publishes a consistent snapshot.
- Telemetry: SensorIdentity supplies controller boundaries. ThermalHistory and TelemetrySummary distinguish GPU core/hotspot/VRAM and exclude temperature metadata. Related readings follow one selected GPU.
- Lighting: LightingService owns scene lifecycle. Effects contains spatial rendering and live inputs. NativeRgb contains explicitly supported adapters, transports and identity migration.
- Security/Web: ApiSecurity validates authentication, Host and Origin. PairingService issues expiring tickets and hashed per-browser credentials. Dashboard, cooling, lighting and connection routes are separate modules.
- Browser: core/api-client.js owns transport and bounded authentication retry; core/history-store.js merges history; cooling-controller.js owns Cooling interactions. Overview, studio, mapping and chart controllers remain. app.js still coordinates several views and is a future extraction candidate.
- Delivery: Build.ps1 bundles the runtime; Installer.Common.ps1 shares package/start/stop routines; Package.ps1 allowlists distribution files.
- Desktop: DesktopHost owns the STA message loop, lazy tray/window lifecycle and activation. MainWindow composes separate FanPanel, StudioPanel, TemperaturePanel and PhoneDialog controls. They call the existing services directly; the web routes remain the phone client. Draft studio records are cloned before editing.
- Runtime: RuntimeDemand tracks short-lived visible-client demand and thermal-lighting demand. Active fan rules override dormant polling. LightingSchedule separates static/paused work from active effects. FrameStore owns reusable, synchronized publication buffers independently of borrowed renderer arrays.

New fan adapters should implement IFanActuator and lifecycle fixtures rather than bypass safety policy. RGB adapters require transport/packet fixtures. Effects consume mapped coordinates instead of a fixed LED count. Permanent identities must not use discovery indexes.

This refactor establishes useful boundaries; it does not eliminate every large method. Extract further controllers where they reduce coupling and enable meaningful tests, rather than introducing abstractions without a distinct responsibility.
