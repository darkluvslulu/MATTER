# INC-003: SolarWinds (SUNBURST / Solorigate) - evidence extract

Evidence file for [THREAT-RESEARCH.md](../../THREAT-RESEARCH.md). Collected 2026-12-09. Facts below were extracted by machine from the fetched pages listed here, each tied to the page that states it, then checked for plausibility. They have not been independently re-verified line by line. Status labels describe how the source itself characterises the statement; they are not MATTER's own judgement. Engineering analysis lives in THREAT-RESEARCH.md and is kept separate on purpose.

## Sources fetched

- <https://www.cisa.gov/news-events/cybersecurity-advisories/aa20-352a>
- <https://www.microsoft.com/en-us/security/blog/2020/12/18/analyzing-solorigate-the-compromised-dll-file-that-started-a-sophisticated-cyberattack-and-how-microsoft-defender-helps-protect/>
- <https://www.cisa.gov/news-events/analysis-reports/ar21-039a>

## Timeline and scope

- [Stated by source] CISA reported compromises beginning at least as early as March 2020 across U.S. government agencies, critical infrastructure entities, and private-sector organizations. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa20-352a))

## Initial access

- [Stated by source] CISA identified affected Orion versions 2019.4 HF5, 2020.2 RC1, 2020.2 RC2, 2020.2, and 2020.2 HF1 as part of the supply-chain compromise. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa20-352a))
- [Stated by source] CISA identified password guessing, password spraying, and inadequately secured administrative credentials reachable through external remote-access services in some incidents. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa20-352a))
- [Suspected / unconfirmed] CISA investigated incidents with SAML-token abuse indicators consistent with the activity even when SolarWinds exploitation had not been identified. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa20-352a))

## Exploited weakness or misconfiguration

- [Stated by source] The adversary inserted a malicious version of solarwinds.orion.core.businesslayer.dll into the SolarWinds software lifecycle; the binary was signed with SolarWinds’ legitimate code-signing certificate. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa20-352a))
- [Suspected / unconfirmed] Microsoft reported evidence of code-insertion testing as early as October 2019, including adding empty classes to the DLL. ([source](https://www.microsoft.com/en-us/security/blog/2020/12/18/analyzing-solorigate-the-compromised-dll-file-that-started-a-sophisticated-cyberattack-and-how-microsoft-defender-helps-protect/))

## Execution and persistence

- [Stated by source] SUNBURST ran through a malicious method launched from the DLL’s periodically invoked RefreshInternal method, using a parallel thread without changing its normal execution flow. ([source](https://www.microsoft.com/en-us/security/blog/2020/12/18/analyzing-solorigate-the-compromised-dll-file-that-started-a-sophisticated-cyberattack-and-how-microsoft-defender-helps-protect/))
- [Stated by source] CISA observed added authentication tokens and certificates on existing Azure/Microsoft 365 application service principals, providing persistence and programmatic access to cloud resources. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa20-352a))
- [Attributed] Microsoft reported new federation trusts added to existing on-premises infrastructure; CISA believed the technique was used in an incident it investigated. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa20-352a))
- [Stated by source] Microsoft reported persistence through backdoors deployed using PowerShell and Rundll32, and delivery of second-stage Cobalt Strike payloads. ([source](https://www.microsoft.com/en-us/security/blog/2020/12/18/analyzing-solorigate-the-compromised-dll-file-that-started-a-sophisticated-cyberattack-and-how-microsoft-defender-helps-protect/))
- [Stated by source] CISA’s SUNBURST analysis describes a 12-to-14-day execution delay and checks for security or analysis tools that can prevent the malware from proceeding with C2 activity. ([source](https://www.cisa.gov/news-events/analysis-reports/ar21-039a))

## Credentials and identity

- [Suspected / unconfirmed] Volexity reported use of a previously stolen secret key to generate a cookie that bypassed Duo MFA for Outlook Web App; CISA noted it had not independently established this observation. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa20-352a))
- [Stated by source] CISA reported compromise of SAML signing certificates using escalated Active Directory privileges, enabling creation of unauthorized but valid tokens to access services trusting those tokens. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa20-352a))
- [Stated by source] CISA observed targeting of email accounts belonging to key personnel, including IT and incident-response staff. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa20-352a))

## Lateral movement

- [Stated by source] Microsoft described post-backdoor activity involving privilege-escalation exploration, credential theft, and lateral-movement searches for high-value accounts and assets. ([source](https://www.microsoft.com/en-us/security/blog/2020/12/18/analyzing-solorigate-the-compromised-dll-file-that-started-a-sophisticated-cyberattack-and-how-microsoft-defender-helps-protect/))
- [Stated by source] Microsoft observed renamed Windows administrative tools used for domain enumeration and PowerShell-based remote task creation for lateral movement. ([source](https://www.microsoft.com/en-us/security/blog/2020/12/18/analyzing-solorigate-the-compromised-dll-file-that-started-a-sophisticated-cyberattack-and-how-microsoft-defender-helps-protect/))

## Network and data-access indicators

- [Stated by source] The installed backdoor contacted victim-specific avsvmcloud[.]com domains, mimicked SolarWinds protocol traffic, and could receive further C2 domains or IP addresses through DNS responses. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa20-352a))
- [Stated by source] CISA described use of valid tokens and authorized APIs to access hosted resources, including email, for data exfiltration. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa20-352a))
- [Stated by source] CISA’s malware analysis report states that SUNBURST encrypted outbound communications using XOR and modified Base64 encoding and could collect and upload system information, execute tasks, and manipulate files. ([source](https://www.cisa.gov/news-events/analysis-reports/ar21-039a))
- [Suspected / unconfirmed] FireEye reported steganography used to obscure C2 communications, but CISA stated it had not independently confirmed the technique. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa20-352a))

## Impact and recovery

- [Stated by source] CISA assessed removal as highly complex and advised treating the identity trust store as compromised when administrative credentials or SAML abuse were involved; full identity and trust-service reconstitution may be required. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa20-352a))

## Controls recommended by the source

- [Stated by source] CISA recommended changing exposed credentials and shared secrets, enabling MFA where possible, minimizing service-account privileges, and using long randomly generated passwords with rotation when MFA is unavailable. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa20-352a))

## Attribution and claims

- [Attributed] The U.S. Government attributed the activity to the Russian Foreign Intelligence Service (SVR). ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa20-352a))
- [Attributed] Microsoft named the actor behind the SolarWinds attack, SUNBURST, TEARDROP, and related components NOBELIUM. ([source](https://www.microsoft.com/en-us/security/blog/2020/12/18/analyzing-solorigate-the-compromised-dll-file-that-started-a-sophisticated-cyberattack-and-how-microsoft-defender-helps-protect/))

## Techniques named in the sources

Reproduced as the sources name them; identifiers may predate the current ATT&CK version (see THREAT-MODEL.md).

- T1012 — Query Registry
- T1027 — Obfuscated Files or Information
- T1027.003 — Obfuscated Files or Information: Steganography
- T1057 — Process Discovery
- T1070.004 — Indicator Removal on Host: File Deletion
- T1071.001 — Application Layer Protocol: Web Protocols
- T1071.004 — Application Layer Protocol: DNS
- T1083 — File and Directory Discovery
- T1101.001 — Password guessing
- T1101.003 — Password spraying
- T1105 — Ingress Tool Transfer
- T1078 — Valid Accounts
- T1133 — External Remote Services
- T1132.001 — Data Encoding: Standard Encoding
- T1195.001 — Supply Chain Compromise: Compromise Software Dependencies and Development Tools
- T1195.002 — Supply Chain Compromise: Compromise Software Supply Chain
- T1518 — Software Discovery
- T1518.001 — Software Discovery: Security Software
- T1543.003 — Create or Modify System Process: Windows Service
- T1553.002 — Subvert Trust Controls: Code Signing
- T1568.002 — Dynamic Resolution: Domain Generation Algorithms
- T1569.002 — System Services: Service Execution
- T1584 — Compromise Infrastructure

## Not established by the fetched sources

- attacker_claim
