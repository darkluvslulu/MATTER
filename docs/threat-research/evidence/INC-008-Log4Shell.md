# INC-008: Log4Shell exploitation campaigns - evidence extract

Evidence file for [THREAT-RESEARCH.md](../../THREAT-RESEARCH.md). Collected 2026-12-09. Facts below were extracted by machine from the fetched pages listed here, each tied to the page that states it, then checked for plausibility. They have not been independently re-verified line by line. Status labels describe how the source itself characterises the statement; they are not MATTER's own judgement. Engineering analysis lives in THREAT-RESEARCH.md and is kept separate on purpose.

## Sources fetched

- <https://www.cisa.gov/news-events/cybersecurity-advisories/aa21-356a>
- <https://www.cisa.gov/news-events/cybersecurity-advisories/aa22-174a>

## Initial access

- [Stated by source] Since December 2021, multiple threat actor groups exploited Log4Shell on unpatched, public-facing VMware Horizon and UAG servers to gain initial network access. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa22-174a))
- [Suspected / unconfirmed] In Victim 2’s incident, actors likely gained initial access by exploiting Log4Shell on an unpatched VMware Horizon server, in late January 2022 or earlier. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa22-174a))

## Exploited weakness or misconfiguration

- [Stated by source] CVE-2021-44228 affects Apache Log4j versions 2.0-beta9 through 2.14.1; vulnerable JNDI lookup features do not protect against attacker-controlled LDAP, DNS, and other JNDI-related endpoints. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa21-356a))
- [Stated by source] A specially crafted request to a vulnerable system can cause arbitrary code execution and give the attacker full control of that system. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa21-356a))

## Execution and persistence

- [Stated by source] At Victim 1, actors uploaded hmsvc.exe, a Windows loader containing an embedded remote access executable; connections to 104.223.34[.]198 were observed during installation. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa22-174a))
- [Stated by source] The hmsvc.exe sample masqueraded as SysInternals LogonSessions software and was running as NT AUTHORITY\SYSTEM; investigators did not determine how privileges were elevated. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa22-174a))
- [Stated by source] When first executed, hmsvc.exe created a scheduled task named Local Session Updater to execute the malware hourly. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa22-174a))
- [Stated by source] The embedded executable in hmsvc.exe could log keystrokes, upload and execute payloads, provide desktop access, and act as a proxy for pivoting to other systems. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa22-174a))
- [Stated by source] At Victim 2, compromised servers hosted loader malware appearing to be modified SysInternals LogonSessions, Du, or PsPing software; compromised administrator accounts were used to run it. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa22-174a))
- [Stated by source] CISA identified error_401.jsp as a webshell that parses HTTP requests and can retrieve, upload, and execute files or commands on compromised Linux and Windows systems; its commands and data use RC4 encryption. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa22-174a))

## Credentials and identity

- [Stated by source] At Victim 2, actors gained credentials for multiple accounts, including administrator accounts; investigators did not determine how the credentials were acquired. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa22-174a))

## Lateral movement

- [Stated by source] At Victim 2, actors moved via RDP from the VMware Horizon server to production hosts including security management, certificate, database, and mail relay servers, and to the disaster recovery network. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa22-174a))

## Network and data-access indicators

- [Stated by source] The hmsvc.exe embedded executable attempted to connect to hard-coded C2 server 192.95.20[.]8 over port 4443; its inbound and outbound communications were encrypted with a 128-bit key. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa22-174a))
- [Stated by source] Victim 2’s security management and certificate servers communicated with 92.222.241[.]76 for three weeks; the security management server sent that address more than 130 GB of data. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa22-174a))
- [Suspected / unconfirmed] CISA assessed that the data sent from Victim 2’s security management server to 92.222.241[.]76 likely represented exfiltration from the production environment. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa22-174a))

## Impact and recovery

- [Stated by source] CISA found .rar files containing sensitive law enforcement investigation data under a known-compromised administrator account at Victim 2. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa22-174a))

## Controls recommended by the source

- [Stated by source] CISA and CGCYBER recommend installing fixed VMware Horizon and UAG builds; if updates or workarounds were not promptly applied after December 2021, treat affected systems as compromised and hunt for activity. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa22-174a))
- [Stated by source] Recommended controls include reducing internet exposure, using restrictive perimeter controls and regularly updated WAFs, and applying MFA, strong passwords, and least privilege. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa22-174a))
- [Stated by source] For suspected compromise, CISA and CGCYBER recommend isolating affected systems and collecting and reviewing relevant logs, data, and artifacts. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa22-174a))

## Techniques named in the sources

Reproduced as the sources name them; identifiers may predate the current ATT&CK version (see THREAT-MODEL.md).

- T1190
- T1036.004
- T1056.001
- T1105
- T1090
- T1053.005
- T1573.001
- T1059.001
- T1071.001
- T1021.001
- T1505.003
- T1560.001
- T1571
- T505.003

## Not established by the fetched sources

- attribution_or_claim: The sources do not identify a named threat actor as responsible for the Log4Shell compromises or report attacker claims.
- impact_recovery: The sources do not describe completed eradication, restoration, or recovery outcomes for the investigated victims.
