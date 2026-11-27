# LumaFlow — Claude migration handoff

Snapshot: 2026-11-16, version 1.7.0-preview.4, source commit 21ecf75 (performance-native-desktop). The handoff documentation was prepared after that commit. Start here, then read CLAUDE.md and docs/handoff/REQUIREMENTS.md.

This ZIP contains the current Windows x64 runnable build in app/, all current source in src/, tests, build/install scripts, dependency lockfiles, CI configuration, architecture notes, licensing and selected historical source references. It is a continuation package, not a stable public release.

## Give Claude this task

> Continue LumaFlow from this repository. First read START-HERE.md, CLAUDE.md and docs/handoff/*.md, then inspect the actual source. Preserve native USB RGB control, fan safety, performance work, the Windows Forms desktop and phone website. Explain the current gaps before changing architecture. Do not assume the native GUI has feature parity with the web dashboard. Keep ThermoLink on port 5151 untouched; LumaFlow defaults to 5278. Do not replace the native app with a browser wrapper or add an external OpenRGB dependency. Run the existing hardware-disabled checks before proposing hardware tests.

## Read in order

1. CLAUDE.md — working constraints and repository entry points.
2. docs/handoff/REQUIREMENTS.md — what the app is supposed to do and the user's preferences.
3. docs/handoff/LOGIC-AND-ARCHITECTURE.md — data flow, state ownership and behavior.
4. docs/handoff/STATE-AND-NEXT-STEPS.md — verified results, bugs, limitations and priorities.
5. docs/handoff/BUILD-AND-TEST.md — exact Windows development workflow.
6. docs/BEFORE-PUBLIC-RELEASE.md, SECURITY.md and THIRD-PARTY-NOTICES.md.

## What is intentionally absent

No real settings.json, pairing/master credentials, phone tokens, live machine logs, local test profiles, dependency caches, bin/obj, .git database, or old recovery executables are included. Pair new phones and configure the target machine afresh. Architecture and hardware examples are documented without exporting credentials. Old tracked source/assets are retained as references; they are not the active app. See docs/handoff/ARCHIVE-CONTENTS.md and FILES.sha256.

The existing README and older grading/test documents reflect several historical versions. The handoff notes explain newer facts and remaining gaps; source code and current test output take precedence over broad feature claims. The last confirmed hardware operation was on 2026-11-13, not a fresh hardware certification on the handoff date.
