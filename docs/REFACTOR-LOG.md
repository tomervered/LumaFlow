# Refactor log — 13 November 2026

Baseline: 1.5.1 at 0cf0a26. Rollback tag: pre-refactor-2026-11-13. Branch: refactor-release-readiness. Candidate: 1.6.0-preview.1. The daily installed application was not replaced.

## Changes and decisions

- Split startup/routes, configuration persistence, fan policy/actuators, telemetry and pairing into explicit modules; formatted readable sources while retaining compact delivery.
- Require generic fan classification and confirmed RPM feedback. Enforce CPU/pump protection in the backend. Preserve intentional higher saved minima.
- Added atomic settings writes, normalization, backup recovery and preserved corrupt originals.
- Added local-only defaults for new installations, configurable ports, expiring one-use pairing and revocable hashed credentials. Preserve existing LAN mode; old phone credentials require fresh pairing.
- Prefer RGB serial identities when available, migrate current path identities and persist selected-device keys. Serialless USB moves can still need remapping. Ignore unrelated HID topology changes.
- Keep GPU temperatures/load controller-consistent; filter threshold/resolution metadata. Share VRM mapping through PC settings.
- Extract browser transport, history and Cooling responsibilities; retain existing scenes, mapping, manual colors, effects, controls, graphs and themes.
- Centralize version/toolchain, add manifest/checksums, allowlisted packaging, shared installer helpers, uninstall and Windows CI configuration.
- Reject alternate-admin installs that would configure the wrong account. Add optional verified driver installation and rollback attempts; clean-VM qualification remains pending.

## Bugs caught during refactoring

- Native fetch received an invalid receiver after extraction; corrected binding and verified the rendered dashboard.
- Cooling extraction omitted escapeHtml from dependencies; corrected and verified selectors/RPM confirmation.
- Internal localhost checks could wait on IPv6 past short timeouts; internal readiness uses explicit IPv4 loopback.
- Multi-GPU values could mix devices, and sensor metadata could appear as temperatures; corrected with regression fixtures.

## Evidence

319 C# checks pass, including exact renderer fixtures and fake-actuator lifecycle tests. Browser transport/history and Overview fixtures pass. Isolated HTTP checks cover authentication, Host/Origin, validation, local-only mode, rate limits and caching. Read-only browser preview checked Overview, Cooling and effects studio against transformed live telemetry. No real fan/RGB commands were issued in these checks.

These checks do not certify hardware safety, clean-machine installation or an all-9 grade. See QUALITY-GATES.md.

## Preview.2 testing follow-up

See TEST-RESULTS.md for supervised fan/LED/phone tests, the Windows path-length build fix, null curve-point validation and migrated-map refresh. User feedback led to editable audio sensitivity and frequency-region gains/colors, independent within-band change tracking, short-chain frequency aggregation, and a restrained Music flow preset. Per-band changes and their controls are verified by automated and isolated-browser tests; the latest physical retest awaits Windows administrator approval. Existing effect reference frames remain unchanged; the new preset has separate references.
