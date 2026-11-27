# Test session — 13 November 2026

The installed 1.5.1 runtime was temporarily stopped for supervised hardware testing of 1.6.0-preview.1 on port 5278. The preview used a separate copied settings profile and an automatic restoration watchdog. No ThermoLink configuration was changed. Changes found during this session are included in preview.2.

## Automated release verification

- Fresh ZIP extraction rebuilt successfully after fixing Windows executable-path length failure. pnpm now uses a flat dependency layout; migration from the existing nested layout also builds.
- 27 extracted-release checks: archive checksum, exclusions, runtime manifest, corresponding source/license, deliberately damaged asset rejection, isolated HTTP checks, corrupt-settings recovery/preservation, malformed bodies, request-size limit, port collision and normal shutdown.
- 370 C# checks pass, including null curve points, migrated runtime mappings, fan lifecycle, renderer comparisons and independent frequency-response fixtures.
- Browser fixtures cover transport/history and Overview fan controls. Windows CI now includes release extraction/recovery tests, with browser suites in separate steps to preserve failures.
- Real LAN HTTP checks: remote bootstrap rejected (403), master credential rejected remotely (401), new independent credential accepted (200), PC-only pairing/list routes rejected remotely (403), replay rejected (400), revoked disposable credential rejected (401). The user's actual phone pairing was retained during this check.

## Physical hardware results

| Check | Observed result |
|---|---|
| Fan #1 full duty | About 524 → 1,707 RPM; other channels unchanged |
| Fan #2 CPU full duty | About 641 → 1,934 RPM; other channels unchanged |
| Fan #3 full duty | About 639 → 2,103 RPM; other channels unchanged |
| Fan #1 1,000 RPM regulation | Settled to about 1,006 RPM after 60 seconds; earlier samples still converging |
| Case fan intentional stop | Fan #1 reported 0%/0 RPM while CPU remained around 632 RPM |
| CPU zero-duty request | Clamped to nominal 15%; physical PWM readback about 14.9% due quantization; fan still reporting about 321 RPM at end of eight-second observation |
| Firmware restoration | Each tested control restored after its individual test |
| Header 1 size | 8 LEDs retained; all 30 configured LED addresses mapped across devices |
| Individual color | User confirmed exactly one orange LED on header 1 with other lighting blue |
| Phone pairing | User confirmed dashboard loads and updates over Wi-Fi |
| Chase | User corrected an apparent stuck-effect report: effect works, but global speed was only 1%; raised to 40% |
| GPU core selection | Tile matched GPU Core 48°C while hotspot was separately 49°C |

These are results for one Nuvoton controller, ASUS RGB controller and G502. Brief CPU minimum testing does not establish cold-start reliability or guarantee every fan will rotate at 15%. Fan role classification still requires physical knowledge. No simulated sensor failures, forced crashes, thermal stress, driver installation or suspend/resume were performed on the user's daily PC.

## Browser and local measurements

At a 390×844 viewport, tested Lighting/Studio views had no horizontal overflow. A paused scene saved and survived reload. Both themes rendered without console warnings/errors in the tested views; no-device fan/lighting states were also checked.

Thirty local overview requests during static lighting/live telemetry had median 0.94 ms, maximum 21.18 ms and about 13.6 KB uncompressed response size. Process snapshot: about 266.5 MiB working set / 150.1 MiB private memory. This is a local spot measurement, not a comparative benchmark or a guarantee. Screen ambience reported screen readiness and roughly 9 rendered frames/s on the active 4K display; broader capture/performance qualification remains necessary.

## Fixes found

- Windows long-folder clean build could not spawn nested esbuild executable; shortened dependency layout.
- Null curve points could bypass structured validation; reject before hardware access.
- Native identity migration updated saved mapping but left LightingService's cached mapping stale; refresh runtime bindings after discovery.
- Studio preview ignored global motion speed and studio did not expose it; added explicit motion speed and matching preview scaling.

## Audio feedback and follow-up

The user confirmed screen ambience responds and audio lighting reacts, but found the original spectrum too subtle. A layered version was still too subtle; a brighter rainbow/orange/violet version was rejected as too bright and busy. The user dislikes orange/purple and requested user-editable colors and stronger changes within individual frequency bands instead.

Preview.2 therefore adds audio sensitivity, editable bass/treble colors, bass/mid/treble gains (zero can mute a region), and level/changes/hybrid frequency response. Each band's changes use its own recent baseline, so loud steady bass does not hide quieter changing treble. Short chains combine nearby bins; one LED responds to all bins and follows the dominant frequency's color. Original scenes default to level response and unity gains. The original 72 render fixture values remain unchanged; only the new Music flow preset has new reference frames.

The final Music flow default uses blue/cyan, per-band hybrid response and a low-opacity beat accent. It removes the rejected independent rainbow/comet/sparkle activity. All colors and response controls are editable in the selected audio layer rather than requiring code changes.

The supervised preview.1 session and first preview.2 session both shut down and automatically restored the installed 1.5.1 app and its lighting. Windows canceled the next elevation request; the user then authorized retrying it. The newest preview.2 ran temporarily with a separate profile, retained phone pairing and fans under firmware control. Live capture reported 24 levels and 24 independently varying change values, with no RGB driver errors. The user then confirmed that bass and treble changes are clearer with changes-within-each-band response on the physical LEDs. This completes the supervised functional audio-response check on this machine; it is not a cross-machine compatibility or latency certification. A watchdog restores the original installed app when the test session ends.

The isolated browser saved bass gain 2.3, treble gain 0.6 and changes-only response; these values survived reload and were verified through the API. The new controls fit the tested 390×844 viewport without horizontal overflow. Final preview.2 was rebuilt from extracted ZIP source and passed all 27 release smoke checks again.
