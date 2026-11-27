# Before public stable release

- [ ] Run clean-checkout Windows CI on the intended repository; inspect uploaded artifacts.
- [ ] Test fresh install, upgrade, repair, occupied ports, failed copy, rollback, uninstall, offline operation and driver reboot in clean VMs.
- [ ] Qualify the Windows/account model; retain rejection of alternate-admin installs until supported.
- [ ] Physically verify supported RGB/fan controllers and publish IDs, firmware/driver versions and limitations.
- [ ] Exercise CPU/case/pump assignments, minimums, stop, stall, lost temperature/feedback, unplug, suspend and restart. Never treat 15% as a universal spinning guarantee.
- [ ] Test fresh pairing, old-token migration, replay/expiry, revocation, changing subnets, guest isolation and LAN-off behavior.
- [ ] Resolve elevated-web threat model: privilege separation, local user authentication and encrypted LAN access.
- [ ] Arrange signing, independently accessible checksums/provenance, private vulnerability reporting and maintenance commitments.
- [ ] Audit corresponding-source/license obligations and scan actual artifacts for secrets/private machine data.
- [ ] Benchmark CPU, allocations, memory, capture and USB at small/large LED counts across machines.
- [ ] Qualify multi-GPU, missing core sensors, DIMM/SSD/VRM mapping, display/audio endpoint changes.
- [ ] Test keyboard/accessibility, narrow phones and both themes.
- [ ] Complete serialless reassignment and assess explicit network/display/audio selection.
- [ ] Extract further browser/live-input controllers where they reduce coupling and add meaningful tests.

Do not mark a stable release or all-9 grade solely because unit tests pass.
