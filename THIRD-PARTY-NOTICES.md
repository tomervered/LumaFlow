# Third-party software

This application links the following packages. Their copyrights and licenses remain with their respective authors. Their unmodified source is available at the links below; the exact transitive versions and integrity hashes are recorded in `src/packages.lock.json`.

| Component | Version | License / source |
|---|---|---|
| LibreHardwareMonitorLib | 0.9.6 | MPL-2.0; [source at package commit 3d331e3370efb858411f19511373eff65a218701](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/tree/3d331e3370efb858411f19511373eff65a218701), including its third-party notices |
| NAudio | 2.2.1 | MIT; [source](https://github.com/naudio/NAudio/tree/v2.2.1) |
| QRCoder | 1.8.1 | MIT; [source](https://github.com/codebude/QRCoder) |
| Makaretu.Dns.Multicast | 0.27.0 | MIT; [source](https://github.com/richardschneider/net-mdns) |
| .NET / ASP.NET Core / Windows Desktop runtime | included self-contained runtime | Microsoft and contributors; MIT and accompanying runtime notices in `app/` |

LibreHardwareMonitor also includes components under additional licenses, including PawnIO modules. See the included upstream license/notices files in `licenses/` and the pinned source above. PawnIO's separately installed driver is not bundled; if absent, setup fetches the signed official 2.2.0 installer, validates its SHA-256 and Authenticode signature, and leaves the interactive installation to the user. [PawnIO source and license](https://github.com/namazso/PawnIO).

LumaFlow 1.1 incorporates modified C# ports of selected OpenRGB GPL-2.0-or-later USB device drivers. Original authors include Martin Hartl (inlart), rytypete, Chris M (Dr_No), TheRogueZeta, and other OpenRGB contributors. The exact upstream commit and original driver sources are included in `vendor/OpenRGB`; full application source and the native ports are included in `src`. This build no longer communicates with an OpenRGB SDK server or requires an external OpenRGB process. No OpenRGB executable, FanControl executable, SignalRGB code, or ASUS proprietary assets are included. Their names identify source and compatibility; no affiliation is implied. HidSharp 2.6.4 provides the in-process HID transport; its package license metadata is included with the dependency notices.

The combined LumaFlow 1.1 distribution uses GPL-3.0-or-later, selecting the GPLv3 option permitted by the upstream GPL-2.0-or-later drivers. This accommodates the Apache-2.0 HIDSharp component. The original OpenRGB license remains in vendor/OpenRGB/LICENSE; the combined distribution license is at the package root.

