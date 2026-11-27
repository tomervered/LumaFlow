# Current state, decisions and next steps

## Evidence as of this handoff

- Source/runtime version 1.7.0-preview.4. Last implementation commit 21ecf75. No implementation refactor was performed for this handoff.
- Re-ran 383 engine/adapter checks and both browser fixture suites on 2026-11-16: passed without starting hardware workers.
- Previous preview.4 verification: native preset/live-level regression, 15 page/size combinations at 225% DPI, and 26 extracted release checks passed. Those are historical unless a handoff verification file explicitly records a newer run.
- On 2026-11-13 the owner confirmed real per-LED output, chase, screen ambience, clearer per-band audio response, phone pairing, and later that physical fan lighting responded after the target-selection repair. The last reply confirms the physical response; the older NATIVE-PERFORMANCE.md paragraph still says confirmation pending and is superseded by this note.
- Hardware qualifications apply to the tested PC, not all Windows hardware. CI is authored, but successful GitHub execution and a clean-VM install matrix are not established here.
- Existing scores in docs/QUALITY-GATES.md are historical subjective estimates. Do not represent the app as universally compatible, production hardened, or 9/10 across metrics.

## Decisions and fixes from the latest work

1. Native GUI is Windows Forms, sharing the engine with a separate browser client. The owner explicitly rejected a browser-only native substitute and wanted the browser's Windows 95 look.
2. UI scaling was occurring prematurely: a 225% monitor produced inconsistent control sizes. MainWindow now suspends layout during construction; layouts use tables, compact button autosizing, bounded scrolling and narrow studio stacking. Runtime labels no longer use an unscaled width limit; custom chart spacing scales with DPI. Other DPI transitions still need qualification.
3. Temporary preview profiles lost physical RGB chain counts and fan-role mappings. The controller still enumerated, but all ARGB counts became zero. Restored counts 8/12/8 and the fan map from a matching saved profile. These values are deliberately NOT product defaults. A new machine must configure its own counts.
4. Apply scene appeared ineffective because only the mouse was selected. Re-enabled all targets, verified 28 ASUS and 2 mouse outputs without driver errors, and obtained the user's physical confirmation.
5. Selecting a preset previously changed the dropdown while leaving the old draft loaded. Preview.4 automatically loads the selected preset, initializes levels/targets from live settings, displays targets, and shows an applied/saved status. Load preset remains available as a reload action.
6. CPU minimum 15%, other roles permit zero subject to hardware limits; unknown roles require assignment; pumps remain firmware-controlled. Keep these policies centralized and tested.
7. No external OpenRGB connection. Only selected protocol code/reference material was adapted; FanControl/SignalRGB/Aura were references, not bundled proprietary dependencies.

## Highest-priority follow-up

- Audit native/browser feature parity. The native Overview currently omits browser quick fan/lighting conveniences and utilization/theme details. README descriptions sometimes mix both clients; turn the requirements into a verified parity matrix before calling native complete.
- Make device setup and missing LED counts obvious in the UI. Unknown chain lengths must not look like successful detection with an empty canvas. Preserve settings intentionally across preview, install, upgrade and restart.
- Audit native draft synchronization: external phone/API changes can leave the already-open native StudioPanel draft stale. Topology changes currently refresh counts but can preserve an older local mapping. Avoid silently overwriting either remote changes or unsaved edits.
- Replace cached discovery-index native target selections with stable-key/rebind handling across topology changes. Backend persisted selection already uses keys, but StudioPanel caches numeric IDs while open.
- Make the pause/map/apply operation transactional or recover the previous live state on failure; avoid leaving lighting paused after a later operation fails. Prevent overlapping repeated Apply operations and provide accurate completion/error state.
- Add meaningful end-to-end native action tests with fake RGB devices. Layout tests and preset-draft checks do not prove a USB write from every GUI action. Do not equate software preview pixels with physical success.
- Review missing/zero-count device UI, per-header count editing, per-LED selection/visibility at high DPI, accessibility and keyboard flows. Keep all controls reachable on narrow windows/phones.
- Separate elevated hardware access from the web/UI process; resolve authenticated local-user and encrypted LAN transport model. Keep public networking disabled by default.
- Benchmark actual hardware idle, active audio/screen, memory and USB on several machines. Prior dormant diagnostics excluded hardware and cannot support broad percentage improvement claims.
- Complete clean Windows install/update/uninstall/rollback, driver reboot, account handling, sleep/resume, endpoint changes and serialless device reassignment qualification.
- Review all adapted-source/license obligations, publisher signing, provenance and vulnerability reporting before public release.

## Local operational trap

The development PC's installed daily version was 1.5.1 under Program Files, while 1.7 previews ran separately with a copied profile and a two-hour watchdog. Expiry restores the older app; launching the new EXE against that older occupied port can appear to do nothing. tests/Hardware-Session.ps1 explicitly expects 1.5.1 and must not be treated as a universal installer. Package installation has not been permanently performed by this handoff. Do not assume any preview is still running on a later date.

Historical details: docs/REFACTOR-LOG.md, docs/TEST-RESULTS.md, docs/NATIVE-PERFORMANCE.md, EFFECTS-STUDIO.md and PERFORMANCE.md. These are engineering notes, not a complete transcript of every chat message or abandoned experiment.
