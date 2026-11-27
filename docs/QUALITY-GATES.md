# Quality gates and the 9/10 target

Assessment: 13 November 2026. Scores are engineering judgments, not certified benchmarks. A code refactor cannot establish broad compatibility or thermal safety without physical qualification. The target remains 9/10 per metric; this preview does not meet that target everywhere.

| Metric | Estimate | Requirement still needed for 9 |
|---|---:|---|
| Features | 8.5 | Validate live inputs and recovery/onboarding |
| Effects engine | 8.5 | Larger-scale/live-input profiling |
| Interface | 8 | Wider accessibility/device matrix |
| Performance | 7.5 | Cross-machine CPU, allocation, capture and USB benchmarks |
| Application size | 8 | Evaluate delivery options; self-contained runtime dominates |
| Hardware compatibility | 3 | Expand beyond two RGB IDs through verified adapters |
| Monitoring accuracy | 8 | Physical multi-GPU/vendor qualification |
| Fan safety | 8 | Physical stall, stop, restart, suspend and failure matrix |
| Security | 7 | HTTP transport, local-account isolation and privilege separation |
| Reliability/recovery | 8 | Interrupted-operation and clean-VM qualification |
| Testing | 8 | Remote CI execution plus hardware matrix |
| Maintainability | 8.5 | Further cohesive browser/live-input extraction |
| Installation/updates | 7 | Clean-VM/account/rollback qualification |
| Portability | 7 | Serialless rebind flow and broader Windows hardware tests |
| Documentation/packaging | 8.5 | Published provenance/signing and reporting setup |

Implemented evidence: 370 C# checks, browser fixtures, isolated HTTP tests, 27 extracted-release checks, real LAN authorization/revocation checks and supervised testing of three physical fan channels, phone pairing and per-LED output. See TEST-RESULTS.md for scope and limits. CI is authored but has not run on GitHub. No cross-machine performance improvement or independent security certification is claimed.
