# Security validation plan

Status: proposed, awaiting review. First edition 2026-12-09. **No lab exists and nothing in this plan has been executed.**

## 1. Rules

1. Uncontrolled malware is never executed on a developer workstation or a production system.
2. Tests use synthetic telemetry, generated harmless files and reviewed tools only (see [ATTACK-SCENARIOS.md](ATTACK-SCENARIOS.md)). EICAR may be used for basic file-scan tests.
3. No destructive response occurs without explicit, signed policy and the safety controls in [THREAT-MODEL.md](THREAT-MODEL.md) section 6.
4. Results are recorded as they are. Failing tests are not hidden, disabled or relabelled.
5. A detection is described as working only for scenarios that were actually executed and passed.

## 2. Lab design (to be built and reviewed)

- Windows 11 x64 virtual machines on an isolated hypervisor network with no route to production or the internet; an internal virtual switch only.
- Disabled: shared folders, clipboard, drag and drop, integration services that bridge host and guest where practical.
- Snapshots before every run; restore after every run; lab VMs rebuilt from a clean image on a schedule.
- Separate lab sink host for simulated exfiltration, and a second machine for SMB fan-out tests.
- Egress denied by default and verified by a test before each campaign.
- Lab accounts are generated and disposable. No real credentials.
- The lab host holds no production data and is not a developer's daily machine.
- Rules of engagement: named owner, written scope, stop condition, log of runs.

## 3. Test tiers and gates

| Tier | Runs where | Gate before running |
|---|---|---|
| 1 Unit on synthetic events | Any machine, CI | Normal code review |
| 2 Replay of generated telemetry | Any machine, CI | Data contains no real secrets |
| 3 Benign simulators | Lab VMs only | Lab egress test passes, snapshot taken |
| 4 Reviewed emulation frameworks | Lab VMs only | Licence and safety review, user approval |

## 4. Pass criteria for any detection

- Positive scenarios detected with expected fields and correct ATT&CK label.
- Negative controls produce no alert, or an alert at an agreed lower severity.
- Renamed or modified variants of the simulator still detected (no reliance on static indicators).
- Performance measured (CPU, memory, event latency, disk) at agreed workloads, with thresholds set in a reviewed budget; results stored with the detection entry.
- Regression tests added in the repository.

## 5. Additional validation areas

- Content and update fault injection (SC-16), including crash safety.
- Self-protection tests (SC-17), including audit verification after tamper.
- Resource and flood tests (SC-18).
- Response safety: dry-run, undo, critical-process refusal, rate limit, failure leaves host usable.
- Offline operation: all above with no network.
- Independent review: any public statement about effectiveness requires independent evidence. No parity claim with commercial products is made.

## 6. Current status

| Item | Status |
|---|---|
| Lab | Not built |
| Tier 1 tests for detections | None (no detections exist) |
| Scenario simulators | Not written |
| Performance budget | Not defined |
| Independent review | None |

Existing tests on other branches cover core primitives and storage only, not detections.
