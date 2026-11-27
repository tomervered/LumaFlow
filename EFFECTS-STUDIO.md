# LumaFlow 1.2: mapped effects studio

Open **Lighting → Effects studio** on the PC or your paired phone. Choose a preset, arrange the map, then Apply scene. All processing and native USB output run on the PC; your phone is the remote editor.

The engine sizes every frame from detected/configured devices. It has no 32-LED limit. Tests cover 0, 1, 32, 33, 300 and 1,500 LEDs for every preset. The current ASUS driver supports up to 500 addresses per header; other controllers require an appropriate native driver. Parallel mirrored connections remain mirrored.

## Individual LEDs on the same canvas

Switch to **Select LEDs**, tap mapped lights, and use the inline color, Identify, and return-to-effect controls. Device, number, and zone selectors handle dense or overlapping points. Header layout is here too. **Arrange layout** restores dragging pieces without changing the LED selection or saved colors. There is no separate LED-map section.

## Map once

Every detected zone receives an automatic mapping. Select its piece and choose a line, ring, grid, or point. Set position, size, rotation, and wiring direction; grids support serpentine wiring. Drag pieces on the canvas or edit coordinates from the phone. Coordinates are normalized: 0 is left/top, 1 is right/bottom.

**Count 0 means every LED from Start to the end of that zone.** When you add LEDs, pause output and update the physical count under **Lighting → Effects studio → Select LEDs → Header layout**. The same piece expands automatically and every scene uses the new LEDs. A fixed positive count intentionally maps a fixed section. Use non-overlapping pieces to split chains into fans/strips. Uncovered addresses receive fallback positions. Newly detected devices receive automatic mappings. USB topology changes pause output before rediscovery; resume when ready.

For screen ambience, place pieces where the lights sit relative to your display. A ring around a display samples its perimeter; strips above or beside it sample their respective positions. The selected display and crop determine the source. Each LED receives its own interpolated sample, rather than a single display-average color. Screen capture runs locally at up to 10 frames/s, reduced to a 64×36 color field. Captured images are never saved or sent to the phone. The phone receives commanded LED colors and input readiness.

## Compose a scene

Fourteen fields: solid, rainbow, wave, breathe, chase, comet, scanner, sparkles, fire, ripples, thermal, audio pulse, audio spectrum, and screen ambience. Twelve presets provide starting points.

Use up to 12 ordered layers, each targeting the whole setup or a mapped piece. Choose replace/add/screen/multiply/max blending, opacity, colors, speed, scale, direction, trail width, and sparkle density. Coordinates can follow the layout, each piece's LED order, or distance from the center. Smoothing and gamma apply to the scene. Audio uses Windows output loopback and a 1,024-sample FFT with 24 logarithmic bands; no microphone is used.

**Keep individual LED colors** preserves saved manual overrides over the scene. Uncheck it for a scene that covers every LED. Lighting's device selection controls output targets. Preview is software only and never starts capture or hardware output. Applied audio/screen scenes supply live inputs to preview; otherwise those fields are black. Save scene · paused stores the map and scene without starting output. Export/import carries the draft map and scene as JSON. On another PC, reassign device/header targets before applying.

Output runs at up to approximately 20 frames/s; actual rate depends on USB controller throughput and total addresses. Dynamic count support does not remove the electrical, protocol, or power limits of hardware. The engine is extensible through effect fields and native drivers; it does not implement proprietary game integrations or every possible effect.

## Update

Run SETUP.cmd (or UPGRADE-STUDIO.cmd) with Windows administrator approval. Setup obtains current LED counts from the running LumaFlow API and carries them into the upgraded app if no explicit counts were saved. Existing pairing, fan presets, manual LED colors, and settings remain in the installed profile. Output starts paused. Fresh installations use zero for unknown ASUS chain lengths until configured, rather than assuming this PC's layout.

LumaFlow remains on **5278**. Lenovo ThermoLink stays on **5151**, with separate settings, pairing, startup, and firewall rules.


