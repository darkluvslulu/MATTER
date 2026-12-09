# INC-009: Colonial Pipeline - evidence extract

Evidence file for [THREAT-RESEARCH.md](../../THREAT-RESEARCH.md). Collected 2026-12-09. Facts below were extracted by machine from the fetched pages listed here, each tied to the page that states it, then checked for plausibility. They have not been independently re-verified line by line. Status labels describe how the source itself characterises the statement; they are not MATTER's own judgement. Engineering analysis lives in THREAT-RESEARCH.md and is kept separate on purpose.

## Sources fetched

- <https://www.cisa.gov/news-events/cybersecurity-advisories/aa21-131a>
- <https://security.noblerworks.com/resources/case-study-colonial-pipeline-2021/>

## Timeline and scope

- [Stated by source] CISA and the FBI reported a ransomware attack on a U.S. pipeline company, a critical infrastructure entity; DarkSide ransomware was deployed against its IT network. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa21-131a))
- [Attributed] The case study reports that an employee found a ransom note on an IT system just before 5:00 a.m. Eastern on May 7, 2021. ([source](https://security.noblerworks.com/resources/case-study-colonial-pipeline-2021/))

## Initial access

- [Suspected / unconfirmed] CEO Joseph Blount said the attacker was believed to have used a legacy VPN profile that was not intended to be in use. ([source](https://security.noblerworks.com/resources/case-study-colonial-pipeline-2021/))
- [Attributed] CISA says DarkSide actors had previously been observed gaining access through phishing, remotely accessible accounts and systems, and VDI; the advisory does not establish these as Colonial’s entry method. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa21-131a))

## Privilege boundaries crossed

- [Stated by source] CISA and the FBI reported no indication that the company’s OT networks were directly affected by the ransomware. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa21-131a))
- [Stated by source] The company proactively disconnected certain OT systems for safety; CISA and the FBI reported no indication the actor moved laterally to OT. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa21-131a))

## Execution and persistence

- [Attributed] CISA says DarkSide actors had previously been observed using RDP for persistence; the advisory does not establish this as occurring in the Colonial incident. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa21-131a))

## Credentials and identity

- [Attributed] Blount said the legacy VPN profile used single-factor authentication; he said the company’s normal remote access used RSA tokens. ([source](https://security.noblerworks.com/resources/case-study-colonial-pipeline-2021/))
- [Suspected / unconfirmed] At the time of Blount’s testimony, the company was still working to determine how the attackers obtained the VPN credentials; Mandiant’s investigation was ongoing. ([source](https://security.noblerworks.com/resources/case-study-colonial-pipeline-2021/))

## Network and data-access indicators

- [Attributed] CISA describes DarkSide ransomware activity as encrypting and stealing sensitive data and threatening public release if the ransom is not paid. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa21-131a))
- [Attributed] CISA reports that DarkSide ransomware uses Salsa20 and RSA encryption. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa21-131a))
- [Attributed] CISA says DarkSide actors primarily used TOR for command and control and had also been observed using Cobalt Strike; these are group-level observations, not confirmed Colonial-specific indicators. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa21-131a))

## Impact and recovery

- [Attributed] The case study reports that Colonial began shutting down operations at about 5:55 a.m. and confirmed the whole pipeline was shut down by 6:10 a.m. ([source](https://security.noblerworks.com/resources/case-study-colonial-pipeline-2021/))
- [Attributed] Blount said the shutdown was intended to contain the attack and protect OT because the attack’s origin and scope were unknown. ([source](https://security.noblerworks.com/resources/case-study-colonial-pipeline-2021/))
- [Attributed] The case study reports that Colonial paid 75 bitcoin, valued at about $4.4 million in the Senate hearing; the Department of Justice recovered 63.7 bitcoin. ([source](https://security.noblerworks.com/resources/case-study-colonial-pipeline-2021/))
- [Attributed] The case study reports that Colonial began returning all pipelines to service on the evening of May 12, 2021. ([source](https://security.noblerworks.com/resources/case-study-colonial-pipeline-2021/))

## Controls recommended by the source

- [Stated by source] CISA and the FBI recommend MFA for remote access to IT and OT networks, and restricting RDP if it is operationally necessary. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa21-131a))
- [Stated by source] CISA and the FBI recommend robust IT/OT segmentation, a DMZ to prevent unregulated communication, and monitoring and filtering communications between OT zones. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa21-131a))
- [Stated by source] CISA and the FBI recommend regularly tested manual controls and frequent backups that are tested and isolated from network connections. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa21-131a))

## Techniques named in the sources

Reproduced as the sources name them; identifiers may predate the current ATT&CK version (see THREAT-MODEL.md).

- T1566
- T1190
- T1133
- TA0003
- T1486
- TA0011
- 1090.003

## Not established by the fetched sources

- The sources do not establish how the VPN credentials were compromised or provide a verified technical account of the initial access.
- The sources do not provide detailed Colonial network architecture, logs, or evidence showing specific traffic paths between IT and OT.
- The sources report no indication of lateral movement to OT, but do not provide a complete technical account of the actor’s movement within IT.
- CISA’s appended DarkSide sample analysis explicitly is not known to be related to the pipeline incident.
