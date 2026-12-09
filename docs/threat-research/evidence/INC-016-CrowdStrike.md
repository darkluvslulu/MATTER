# INC-016: CrowdStrike Channel File 291 (July 2024) - evidence extract

Evidence file for [THREAT-RESEARCH.md](../../THREAT-RESEARCH.md). Collected 2026-12-09. Facts below were extracted by machine from the fetched pages listed here, each tied to the page that states it, then checked for plausibility. They have not been independently re-verified line by line. Status labels describe how the source itself characterises the statement; they are not MATTER's own judgement. Engineering analysis lives in THREAT-RESEARCH.md and is kept separate on purpose.

## Sources fetched

- <https://www.crowdstrike.com/en-us/blog/falcon-content-update-preliminary-post-incident-report/>
- <https://www.crowdstrike.com/wp-content/uploads/2024/08/Channel-File-291-Incident-Root-Cause-Analysis-08.06.2024.pdf>

## Timeline and scope

- [Stated by source] On July 19, 2024, CrowdStrike released a Rapid Response Content configuration update at 04:09 UTC; the defective content was reverted at 05:27 UTC. ([source](https://www.crowdstrike.com/en-us/blog/falcon-content-update-preliminary-post-incident-report/))
- [Stated by source] Affected systems were Windows hosts running sensor version 7.11 or later that were online during the update window and received the content; Mac and Linux hosts were not impacted. ([source](https://www.crowdstrike.com/en-us/blog/falcon-content-update-preliminary-post-incident-report/))

## Exploited weakness or misconfiguration

- [Stated by source] The IPC Template Type definition expected 21 inputs, but sensor integration code supplied only 20 to the Content Interpreter. ([source](https://www.crowdstrike.com/wp-content/uploads/2024/08/Channel-File-291-Incident-Root-Cause-Analysis-08.06.2024.pdf))
- [Stated by source] Earlier test content used wildcard matching for the 21st input, so testing did not expose the mismatch; a July 19 instance introduced a non-wildcard criterion for that input. ([source](https://www.crowdstrike.com/wp-content/uploads/2024/08/Channel-File-291-Incident-Root-Cause-Analysis-08.06.2024.pdf))
- [Stated by source] When the new instance evaluated the 21st input, the Content Interpreter read beyond the 20-element input array, resulting in a system crash. ([source](https://www.crowdstrike.com/wp-content/uploads/2024/08/Channel-File-291-Incident-Root-Cause-Analysis-08.06.2024.pdf))
- [Stated by source] The incident involved an out-of-bounds memory read, not an arbitrary memory write, according to CrowdStrike’s analysis. ([source](https://www.crowdstrike.com/wp-content/uploads/2024/08/Channel-File-291-Incident-Root-Cause-Analysis-08.06.2024.pdf))
- [Stated by source] The Content Validator assessed the instances expecting 21 inputs and did not detect that the sensor provided only 20. ([source](https://www.crowdstrike.com/wp-content/uploads/2024/08/Channel-File-291-Incident-Root-Cause-Analysis-08.06.2024.pdf))
- [Stated by source] The number of IPC Template Type inputs was not validated at sensor compile time, and the Content Interpreter lacked a runtime array bounds check. ([source](https://www.crowdstrike.com/wp-content/uploads/2024/08/Channel-File-291-Incident-Root-Cause-Analysis-08.06.2024.pdf))

## Execution and persistence

- [Stated by source] CrowdStrike described Rapid Response Content as configuration data, not code or a kernel driver; the Content Interpreter processes it on the sensor. ([source](https://www.crowdstrike.com/en-us/blog/falcon-content-update-preliminary-post-incident-report/))

## Network and data-access indicators

- [Stated by source] The affected Rapid Response Content was delivered through Channel File 291 and concerned the IPC Template Type for named pipes and other Windows interprocess communication mechanisms. ([source](https://www.crowdstrike.com/wp-content/uploads/2024/08/Channel-File-291-Incident-Root-Cause-Analysis-08.06.2024.pdf))

## Impact and recovery

- [Stated by source] The update caused Windows system crashes, including blue screens of death (BSODs). ([source](https://www.crowdstrike.com/en-us/blog/falcon-content-update-preliminary-post-incident-report/))
- [Stated by source] CrowdStrike reported that, as of July 29 at 5 p.m. PT, approximately 99% of Windows sensors were online compared with before the update, using a week-over-week comparison. ([source](https://www.crowdstrike.com/wp-content/uploads/2024/08/Channel-File-291-Incident-Root-Cause-Analysis-08.06.2024.pdf))
- [Stated by source] CrowdStrike’s crash-dump analysis identified csagent.sys, its file system filter driver, as performing the out-of-bounds access. ([source](https://www.crowdstrike.com/wp-content/uploads/2024/08/Channel-File-291-Incident-Root-Cause-Analysis-08.06.2024.pdf))

## Controls recommended by the source

- [Stated by source] CrowdStrike added compile-time validation of Template Type input counts to its internal build tooling; the patch entered production on July 27, 2024. ([source](https://www.crowdstrike.com/wp-content/uploads/2024/08/Channel-File-291-Incident-Root-Cause-Analysis-08.06.2024.pdf))
- [Stated by source] CrowdStrike added runtime input-array bounds and size checks to the Content Interpreter on July 25, 2024, with backports planned for Windows sensor versions 7.11 and later. ([source](https://www.crowdstrike.com/wp-content/uploads/2024/08/Channel-File-291-Incident-Root-Cause-Analysis-08.06.2024.pdf))
- [Stated by source] CrowdStrike created automated tests using non-wildcard matching criteria for every Template Type field and required these tests for future Template Types. ([source](https://www.crowdstrike.com/wp-content/uploads/2024/08/Channel-File-291-Incident-Root-Cause-Analysis-08.06.2024.pdf))
- [Stated by source] CrowdStrike updated the Content Validator to restrict the 21st field in Channel 291 to wildcard criteria and planned broader checks against criteria exceeding available inputs. ([source](https://www.crowdstrike.com/wp-content/uploads/2024/08/Channel-File-291-Incident-Root-Cause-Analysis-08.06.2024.pdf))
- [Stated by source] CrowdStrike added staged deployment layers, canary testing, acceptance checks, bake-in periods, and rollback options for new Template Instances. ([source](https://www.crowdstrike.com/wp-content/uploads/2024/08/Channel-File-291-Incident-Root-Cause-Analysis-08.06.2024.pdf))
- [Stated by source] CrowdStrike updated its platform to let customers choose where and when Rapid Response Content updates are deployed. ([source](https://www.crowdstrike.com/wp-content/uploads/2024/08/Channel-File-291-Incident-Root-Cause-Analysis-08.06.2024.pdf))
- [Stated by source] CrowdStrike engaged two independent software security vendors to review sensor code and began an independent review of its development-to-deployment quality process. ([source](https://www.crowdstrike.com/wp-content/uploads/2024/08/Channel-File-291-Incident-Root-Cause-Analysis-08.06.2024.pdf))

## Not established by the fetched sources

- initial_access
- privilege_boundary
- credentials_identity
- lateral_movement
- attribution_or_claim
