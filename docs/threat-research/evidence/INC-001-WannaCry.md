# INC-001: WannaCry / WannaCrypt - evidence extract

Evidence file for [THREAT-RESEARCH.md](../../THREAT-RESEARCH.md). Collected 2026-12-09. Facts below were extracted by machine from the fetched pages listed here, each tied to the page that states it, then checked for plausibility. They have not been independently re-verified line by line. Status labels describe how the source itself characterises the statement; they are not MATTER's own judgement. Engineering analysis lives in THREAT-RESEARCH.md and is kept separate on purpose.

## Sources fetched

- <https://www.microsoft.com/en-us/msrc/blog/2017/05/customer-guidance-for-wannacrypt-attacks>
- <https://www.nao.org.uk/reports/investigation-wannacry-cyber-attack-and-the-nhs/>
- <https://www.cisa.gov/news-events/alerts/2017/05/12/indicators-associated-wannacry-ransomware>
- <https://www.cisa.gov/sites/default/files/FactSheets/NCCIC%20ICS_FactSheet_WannaCry_Ransomware_S508C.pdf>

## Timeline and scope

- [Stated by source] WannaCry was released worldwide on May 12, 2017; the NAO described it as the largest cyber attack to affect the NHS in England. ([source](https://www.nao.org.uk/reports/investigation-wannacry-cyber-attack-and-the-nhs/))

## Initial access

- [Suspected / unconfirmed] CISA reported that phishing may have been one possible infection vector. ([source](https://www.cisa.gov/news-events/alerts/2017/05/12/indicators-associated-wannacry-ransomware))
- [Stated by source] Microsoft reported that some observed attacks used phishing tactics, including malicious attachments. ([source](https://www.microsoft.com/en-us/msrc/blog/2017/05/customer-guidance-for-wannacrypt-attacks))

## Exploited weakness or misconfiguration

- [Stated by source] CISA analysis identified the ransomware dropper as propagating through the MS17-010/EternalBlue SMBv1.0 exploit. ([source](https://www.cisa.gov/news-events/alerts/2017/05/12/indicators-associated-wannacry-ransomware))
- [Stated by source] NHS Digital reported that infected organisations shared a vulnerability and had unpatched or unsupported Windows operating systems. ([source](https://www.nao.org.uk/reports/investigation-wannacry-cyber-attack-and-the-nhs/))
- [Stated by source] The CISA fact sheet lists CVE-2017-0143 through CVE-2017-0148 as vulnerabilities associated with WannaCry exploits. ([source](https://www.cisa.gov/sites/default/files/FactSheets/NCCIC%20ICS_FactSheet_WannaCry_Ransomware_S508C.pdf))

## Execution and persistence

- [Stated by source] CISA reported that the dropper installs itself as the automatically starting service mssecsvc2.0 when executed with fewer than two arguments. ([source](https://www.cisa.gov/news-events/alerts/2017/05/12/indicators-associated-wannacry-ransomware))

## Lateral movement

- [Stated by source] The dropper scans local-network IP ranges and attempts connections over UDP ports 137 and 138 and TCP ports 139 and 445; successful port 445 connections trigger SMBv1 exploit propagation. ([source](https://www.cisa.gov/news-events/alerts/2017/05/12/indicators-associated-wannacry-ransomware))

## Network and data-access indicators

- [Stated by source] CISA reported that the dropper checks a hard-coded domain and terminates if it can connect; if the connection fails, it proceeds to infect the system. ([source](https://www.cisa.gov/news-events/alerts/2017/05/12/indicators-associated-wannacry-ransomware))

## Impact and recovery

- [Stated by source] WannaCry encrypted data on infected computers and demanded ransom payment for users to regain access. ([source](https://www.nao.org.uk/reports/investigation-wannacry-cyber-attack-and-the-nhs/))
- [Stated by source] A researcher’s activation of the kill switch stopped WannaCry from locking devices and reduced further disruption, according to the NAO. ([source](https://www.nao.org.uk/reports/investigation-wannacry-cyber-attack-and-the-nhs/))
- [Stated by source] At least 81 of 236 trusts in England were affected, and 603 additional primary-care and other NHS organisations were infected. ([source](https://www.nao.org.uk/reports/investigation-wannacry-cyber-attack-and-the-nhs/))
- [Stated by source] NHS England identified 6,912 cancelled appointments and estimated that more than 19,000 appointments were cancelled in total. ([source](https://www.nao.org.uk/reports/investigation-wannacry-cyber-attack-and-the-nhs/))
- [Stated by source] Five acute trusts diverted patients to other emergency departments; a further two needed outside help to continue treating patients. ([source](https://www.nao.org.uk/reports/investigation-wannacry-cyber-attack-and-the-nhs/))
- [Suspected / unconfirmed] NHS Digital said it believed no patient data were compromised or stolen. ([source](https://www.nao.org.uk/reports/investigation-wannacry-cyber-attack-and-the-nhs/))
- [Stated by source] The Department, NHS England, and the National Crime Agency told the NAO that no NHS organisation paid the ransom. ([source](https://www.nao.org.uk/reports/investigation-wannacry-cyber-attack-and-the-nhs/))

## Controls recommended by the source

- [Stated by source] Microsoft advised installing security update MS17-010, released in March 2017, to address the vulnerability exploited by the attacks. ([source](https://www.microsoft.com/en-us/msrc/blog/2017/05/customer-guidance-for-wannacrypt-attacks))
- [Stated by source] CISA recommended disabling SMBv1 or blocking SMB traffic at network boundaries if the MS17-010 patch cannot be applied. ([source](https://www.cisa.gov/news-events/alerts/2017/05/12/indicators-associated-wannacry-ransomware))
- [Stated by source] NHS Digital said managing internet-facing firewalls could have guarded organisations against infection, whether or not systems were patched. ([source](https://www.nao.org.uk/reports/investigation-wannacry-cyber-attack-and-the-nhs/))

## Attribution and claims

- [Attributed] CISA’s 2018 revision noted the U.S. Government’s public attribution of the WannaCry ransomware variant to the North Korean government. ([source](https://www.cisa.gov/news-events/alerts/2017/05/12/indicators-associated-wannacry-ransomware))

## Not established by the fetched sources

- privilege_boundary
- credentials_identity
