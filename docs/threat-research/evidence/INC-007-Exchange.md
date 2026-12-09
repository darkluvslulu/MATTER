# INC-007: Microsoft Exchange exploitation (HAFNIUM / ProxyLogon) - evidence extract

Evidence file for [THREAT-RESEARCH.md](../../THREAT-RESEARCH.md). Collected 2026-12-09. Facts below were extracted by machine from the fetched pages listed here, each tied to the page that states it, then checked for plausibility. They have not been independently re-verified line by line. Status labels describe how the source itself characterises the statement; they are not MATTER's own judgement. Engineering analysis lives in THREAT-RESEARCH.md and is kept separate on purpose.

## Sources fetched

- <https://www.microsoft.com/en-us/security/blog/2021/03/02/hafnium-targeting-exchange-servers/>
- <https://www.cisa.gov/news-events/cybersecurity-advisories/aa21-062a>

## Timeline and scope

- [Stated by source] Microsoft reported multiple zero-day exploits in limited, targeted attacks against on-premises Exchange Server; Exchange Online was not affected. ([source](https://www.microsoft.com/en-us/security/blog/2021/03/02/hafnium-targeting-exchange-servers/))
- [Stated by source] CISA recommended investigating for signs of compromise from at least January 1, 2021, through the time of its advisory. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa21-062a))

## Exploited weakness or misconfiguration

- [Stated by source] CVE-2021-26855 was an Exchange SSRF vulnerability that let an unauthenticated attacker send arbitrary HTTP requests and authenticate as the Exchange Server. ([source](https://www.microsoft.com/en-us/security/blog/2021/03/02/hafnium-targeting-exchange-servers/))
- [Stated by source] CVE-2021-26857 was an insecure deserialization vulnerability in the Unified Messaging service that could enable code execution as SYSTEM. ([source](https://www.microsoft.com/en-us/security/blog/2021/03/02/hafnium-targeting-exchange-servers/))
- [Stated by source] CVE-2021-26858 and CVE-2021-27065 were post-authentication arbitrary file-write vulnerabilities; authentication could come through CVE-2021-26855 or compromised administrator credentials. ([source](https://www.microsoft.com/en-us/security/blog/2021/03/02/hafnium-targeting-exchange-servers/))

## Privilege boundaries crossed

- [Stated by source] Microsoft stated that exploiting CVE-2021-26857 required administrator permission or another vulnerability. ([source](https://www.microsoft.com/en-us/security/blog/2021/03/02/hafnium-targeting-exchange-servers/))

## Execution and persistence

- [Stated by source] After gaining initial access, HAFNIUM operators deployed web shells on compromised Exchange servers to facilitate further malicious activity and potentially long-term access. ([source](https://www.microsoft.com/en-us/security/blog/2021/03/02/hafnium-targeting-exchange-servers/))
- [Stated by source] Microsoft observed use of the Nishang Invoke-PowerShellTcpOneLine reverse shell and PowerCat to open a connection to a remote server. ([source](https://www.microsoft.com/en-us/security/blog/2021/03/02/hafnium-targeting-exchange-servers/))

## Credentials and identity

- [Stated by source] Microsoft observed operators using ProcDump to dump LSASS process memory. ([source](https://www.microsoft.com/en-us/security/blog/2021/03/02/hafnium-targeting-exchange-servers/))
- [Stated by source] CISA warned that successful exploitation could provide access to credentials stored on the server and could compromise trust and identity in a vulnerable network. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa21-062a))

## Lateral movement

- [Suspected / unconfirmed] CISA stated that an attacker authenticated to Exchange could potentially access the Active Directory environment and download its database. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa21-062a))

## Network and data-access indicators

- [Stated by source] Microsoft observed operators using 7-Zip to compress stolen data into ZIP files for exfiltration. ([source](https://www.microsoft.com/en-us/security/blog/2021/03/02/hafnium-targeting-exchange-servers/))
- [Stated by source] Microsoft observed operators adding Exchange PowerShell snap-ins to export mailbox data. ([source](https://www.microsoft.com/en-us/security/blog/2021/03/02/hafnium-targeting-exchange-servers/))
- [Stated by source] Microsoft reported that operators downloaded the Exchange offline address book, which contains information about an organization and its users. ([source](https://www.microsoft.com/en-us/security/blog/2021/03/02/hafnium-targeting-exchange-servers/))

## Impact and recovery

- [Stated by source] CISA reported that DearCry ransomware was being used to exploit compromised on-premises Exchange servers and advised victims to report ransomware incidents. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa21-062a))

## Controls recommended by the source

- [Stated by source] Microsoft urged customers to install the security updates for the four vulnerabilities immediately; CISA also recommended patching and, if needed, temporarily restricting external access to Exchange. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa21-062a))

## Attribution and claims

- [Attributed] Microsoft Threat Intelligence attributed the observed campaign with high confidence to HAFNIUM, assessed as state-sponsored and operating from China. ([source](https://www.microsoft.com/en-us/security/blog/2021/03/02/hafnium-targeting-exchange-servers/))
- [Attributed] The U.S. Government attributed the activity to malicious cyber actors affiliated with the PRC Ministry of State Security. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa21-062a))

## Techniques named in the sources

Reproduced as the sources name them; identifiers may predate the current ATT&CK version (see THREAT-MODEL.md).

- Server-side request forgery (SSRF)
- Insecure deserialization
- Post-authentication arbitrary file write
- Web shell deployment
- LSASS process memory dumping with ProcDump
- Data compression with 7-Zip
- Mailbox export using Exchange PowerShell snap-ins
- Nishang Invoke-PowerShellTcpOneLine reverse shell
- PowerCat

## Not established by the fetched sources

- No specific, confirmed lateral movement within victim networks is described.
- The sources do not identify specific victim organizations, total victim count, or a complete incident-by-incident impact assessment.
- The sources do not provide detailed recovery outcomes for affected organizations.
