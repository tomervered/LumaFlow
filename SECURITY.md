# Security policy and trust model

This preview controls hardware through an elevated local process. It trusts the installing Windows account and local machine. Loopback bootstrap is not Windows user authentication: other local users/processes are not isolated by a privilege broker.

New installations bind to loopback. LAN access is opt-in with scoped firewall rules. Pairing tickets expire after ten minutes, work once and are rate-limited. Device credentials are hashed and individually revocable; the master credential is loopback-only. Host/Origin checks and authentication do not encrypt traffic.

HTTP LAN traffic can be observed or modified by a positioned network attacker. Use only trusted private networks; never port-forward or expose publicly. Do not share pairing links, settings or credentials. TLS and privilege separation remain hardening work.

Private vulnerability reporting must be configured on the intended repository before public release; no reporting channel or response-time commitment is established for this local preview. Do not publish secrets, full HID paths or personal network details in issues.
