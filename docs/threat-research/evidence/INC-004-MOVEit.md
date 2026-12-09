# INC-004: MOVEit Transfer (CVE-2023-34362) - evidence extract

Evidence file for [THREAT-RESEARCH.md](../../THREAT-RESEARCH.md). Collected 2026-12-09. Facts below were extracted by machine from the fetched pages listed here, each tied to the page that states it, then checked for plausibility. They have not been independently re-verified line by line. Status labels describe how the source itself characterises the statement; they are not MATTER's own judgement. Engineering analysis lives in THREAT-RESEARCH.md and is kept separate on purpose.

## Sources fetched

- <https://www.cisa.gov/news-events/cybersecurity-advisories/aa23-158a>

## Timeline and scope

- [Attributed] According to open-source information, CL0P began exploiting CVE-2023-34362 on May 27, 2023. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa23-158a))
- [Stated by source] CISA added CVE-2023-34362 to its Known Exploited Vulnerabilities Catalog on June 2, 2023, based on evidence of active exploitation. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa23-158a))
- [Suspected / unconfirmed] CISA and FBI expected widespread exploitation of unpatched software services, citing the speed and ease of exploitation and the group’s prior campaigns. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa23-158a))

## Initial access

- [Attributed] The advisory says CL0P used the SQL injection vulnerability to infiltrate MOVEit Transfer web applications, including internet-facing applications. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa23-158a))

## Exploited weakness or misconfiguration

- [Stated by source] CVE-2023-34362 was a previously unknown SQL injection vulnerability in Progress MOVEit Transfer. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa23-158a))
- [Stated by source] The advisory lists affected MOVEit Transfer releases: 2023.0.0; 2022.1.x, 2022.0.x; 2021.1.x, 2021.0.x; and 2020.1.x, 2020.0.x. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa23-158a))

## Privilege boundaries crossed

- [Attributed] The advisory states that CL0P actors gained access to MOVEit Transfer databases before escalating privileges within compromised networks. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa23-158a))

## Execution and persistence

- [Attributed] The exploitation installed the LEMURLOOT web shell on MOVEit Transfer web applications. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa23-158a))
- [Attributed] The web shell enabled operators to execute operating system commands on the infected server. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa23-158a))
- [Stated by source] LEMURLOOT was initially observed as human2.aspx, named to resemble MOVEit Transfer’s legitimate human.aspx file. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa23-158a))
- [Stated by source] Rebuilding a web server without addressing the database can leave CL0P user accounts available for persistent access. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa23-158a))

## Credentials and identity

- [Stated by source] Upon installation, LEMURLOOT creates a random 36-character password and authenticates HTTP requests using the X-siLock-Comment header with that password as its value. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa23-158a))
- [Stated by source] LEMURLOOT can create an administrator-privileged account with LoginName and RealName set to “Health Check Service,” and can delete an account with those values. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa23-158a))

## Network and data-access indicators

- [Attributed] LEMURLOOT was used to steal data from underlying MOVEit Transfer databases. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa23-158a))
- [Stated by source] LEMURLOOT can enumerate the underlying SQL database and retrieve MOVEit file and record information. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa23-158a))
- [Stated by source] The web shell can retrieve Microsoft Azure system settings and Azure Blob Storage configuration information. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa23-158a))

## Controls recommended by the source

- [Stated by source] Progress Software announced the vulnerability and issued guidance on affected versions, software upgrades, and patching. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa23-158a))
- [Stated by source] CISA and FBI recommend regular software patching and updates, vulnerability assessments, asset and data inventories, least-necessary administrative access, and monitoring network ports, protocols, and services. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa23-158a))

## Techniques named in the sources

Reproduced as the sources name them; identifiers may predate the current ATT&CK version (see THREAT-MODEL.md).

- T1190
- T1505.003
- T1068

## Not established by the fetched sources

- lateral_movement
- impact_recovery
- timeline_scope: confirmed victim count and campaign end date
- credentials_identity: evidence of credential theft or use beyond LEMURLOOT account manipulation
