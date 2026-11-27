# LumaFlow 1.3 — efficiency report

Prepared on 20 October 2026 and **installed and verified on 21 October 2026** after your return. The installed app reports version 1.3.0.

All lighting effects, presets, layer controls, per-LED controls, mapping shapes and header counts, screen/audio modes, temperature monitoring, fan controls, phone pairing, and the three-tab layout remain available.

| Measurement | Before | Prepared build |
|---|---:|---:|
| Standalone application files | 156.64 MB | about 66.49 MB |
| Windows download including source | 66.76 MB | about 60.96 MB |
| Dashboard files, uncompressed | 88.16 KB | about 78.61 KB |
| Core renderer: 200 frames, 1,500 LEDs, 4 layers | 215.3 ms | 97.6 ms |
| Core rendering allocations for those 200 frames | 231.65 MB | 0 frame allocations |
| Representative normal dashboard JSON | 39.67 KB | 8.12 KB |
| Repeated chart history, representative two-second update | 44.93 KB | 150 bytes |
| Software preview for 33 LEDs, steady JSON | 3.90 KB | 410 bytes |

Decimal units. The application-file measurement excludes .NET's native extraction cache; bundling retains every runtime/language resource and extracts native components into the normal per-user cache on first launch. It trades some first-launch decompression work for fewer and smaller application files. The download includes readable source, tests, licenses, and upstream attribution.

The renderer benchmark is Release mode on this PC, after 50 warm-up frames. Scene compilation is outside the measured steady loop; the 40-byte stopwatch is excluded from the zero-allocation figure. This is a software benchmark, not measured USB throughput or an end-to-end screen-capture FPS promise.

Network figures use one captured sensor/history snapshot processed through the new production sensor selection and JSON/preview code. Brotli Fastest reduces the representative summary to 1.91 KB, the two-sample delta to 115 bytes, and the compact preview to 193 bytes. These are payload measurements; the installed HTTP compression and versioned-asset cache policy subsequently passed verification. Full history is still fetched on first opening the chart; all sensor readings are still fetched when expanded or requested through the original full API.

## What changed

- Effect colors, coordinate projections, masks, LED destinations, and sparkle seeds compile when the scene/layout changes. The live core reuses frame buffers. The unavoidable worst case remains linear in the number of active LED/layer pairs; fixed setup work is no longer repeated each frame.
- Manual override colors are parsed once when edited, and unchanged frames no longer resend identical USB reports. Initial output, direct-mode changes, LED-count changes, and Identify color changes still force the necessary writes.
- The engine formats RGB strings when a client requests them, instead of allocating them at every hardware frame. Screen sampling copies bitmap rows in bulk instead of making one native GetPixel call per sample.
- Preview geometry is cached and only transmitted after layout/topology changes. Repeated previews send colors only. The default full preview API stays available.
- Overview fetches chart deltas; other pages stop fetching history. The browser stops live polling while hidden. Closing the studio stops its preview requests. PC-side sensor sampling and fan safety continue independently.
- Hidden overview panels stop rebuilding. Fan readings update existing buttons, temperature-source choices retain their selections, dragging edits two coordinate fields rather than rebuilding the entire form, and canvas backing stores are reused until resized.
- Network-address discovery and settings serialization options are shared/cached. Obsolete LED-grid styles, inactive navigation branches, duplicate studio loads, and a dead rendering wrapper were removed.
- The distributable contains one executable and five web assets. Four scripts and four style sheets become one minified script and one style sheet. HTTP compression and immutable versioned-asset caching are configured. Original editable source remains included.
- SETUP verifies the new executable/assets before shutting down the old app. An explicit legacy-file manifest lets it remove redundant DLL/resource/web files and old interface backups only inside the dedicated LumaFlow installation. Settings remain in their original profile. ThermoLink stays separate on 5151; LumaFlow stays on 5278.

## Verification and remaining step

218 non-hardware checks pass, including 72 exact pre-refactor pixel hashes and the original fan-safety and native-HID fixtures. The standalone --verify-package check exits successfully and confirms .NET 10.0.5, display APIs, HidSharp, all 14 effects, and all bundled assets without starting hardware services or a listener.

A temporary, loopback-only, read-only browser preview verified eight fan controls, all 212 expanded sensor readings, 28 temperature-source choices, 34 mapped LEDs, 14 effect options, layered presets, number/zone/canvas selection, and sensor search. Saving and hardware writes were blocked in that preview. Its test tab and server were closed afterward; the user's existing dashboard was preserved.

For installation on another PC, run **SETUP.cmd** from the extracted LumaFlow folder and approve Windows' administrator prompt. PowerShell 7 **tests/Verify-Upgrade.ps1** checks the new full/summary sensor endpoints, temperature sources, history deltas, compact preview, compression, and cache policy without changing hardware settings. Native fan curves start in firmware control and lighting starts paused, as before.

Automatic approval review blocked deletion of generated local build caches, reporting only "blocked by policy." Those local caches were left untouched and are excluded from the release archive. This does not add runtime files to the standalone app.


## Installed confirmation — 21 October 2026

The administrator installation completed successfully. Live Verify-Upgrade checks passed: full/summary sensor views, complete cooling temperature sources, history deltas, compact LED preview, gzip compression, and immutable versioned asset caching. Elevated discovery reports 212 sensors, eight fan controls, the ASUS controller with 12/12/8 LEDs, and the G502 with two zones; native RGB driver errors are empty. Browser checks confirmed all 212 expandable sensor rows, the 34-point shared LED canvas, and all 14 effect choices. Installed files total about 66.56 MB. No test fan-speed override or RGB-color change was applied. The app remains on port 5278 and ThermoLink's separate configuration was not modified.

