# INC-014: Volt Typhoon - evidence extract

Evidence file for [THREAT-RESEARCH.md](../../THREAT-RESEARCH.md). Collected 2026-12-09. Facts below were extracted by machine from the fetched pages listed here, each tied to the page that states it, then checked for plausibility. They have not been independently re-verified line by line. Status labels describe how the source itself characterises the statement; they are not MATTER's own judgement. Engineering analysis lives in THREAT-RESEARCH.md and is kept separate on purpose.

## Sources fetched

- <https://www.cisa.gov/news-events/cybersecurity-advisories/aa23-144a>
- <https://www.cisa.gov/news-events/cybersecurity-advisories/aa24-038a>

## Timeline and scope

- [Stated by source] U.S. agencies confirmed compromises at multiple critical infrastructure organizations, primarily in communications, energy, transportation, and water and wastewater sectors, across the United States and its territories, including Guam. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa24-038a))
- [Stated by source] Agencies observed indications of Volt Typhoon maintaining access or footholds in some victim IT environments for at least five years. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa24-038a))

## Initial access

- [Attributed] The actors typically gain initial access by exploiting known or zero-day vulnerabilities in public-facing network appliances, including routers, VPNs, and firewalls. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa24-038a))

## Exploited weakness or misconfiguration

- [Suspected / unconfirmed] In one confirmed compromise, agencies assessed that initial access was likely obtained through CVE-2022-42475 on an unpatched FortiGate 300D firewall; SSL-VPN crash logs showed evidence of a buffer overflow attack. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa24-038a))

## Privilege boundaries crossed

- [Attributed] The actors seek administrator credentials, sometimes by exploiting privilege-escalation vulnerabilities or accessing credentials stored insecurely on public-facing appliances. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa24-038a))

## Execution and persistence

- [Attributed] The actors primarily rely on valid credentials for persistence and use living-off-the-land tools to blend malicious activity with normal system behavior. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa24-038a))
- [Attributed] The actors have used Windows netsh portproxy commands; the resulting configuration is recorded under the PortProxy v4tov4 TCP registry path. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa23-144a))
- [Attributed] The actors selectively clear Windows Event Logs, system logs, and other technical artifacts to conceal intrusion activity. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa24-038a))

## Credentials and identity

- [Attributed] Agencies observed the actors using Volume Shadow Copy and Windows utilities, including WMIC and ntdsutil, to copy NTDS.dit and the SYSTEM registry hive from domain controllers. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa24-038a))
- [Attributed] The actors exfiltrate NTDS.dit and the SYSTEM hive for offline password cracking; agencies state that successful extraction can enable full domain compromise. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa24-038a))
- [Attributed] Agencies observed use of Mimikatz to harvest credentials; industry partners reported Impacket use, and agencies also describe LSASS memory dumping to obtain credentials. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa24-038a))

## Lateral movement

- [Attributed] The actors use valid administrator credentials to move laterally to domain controllers and other devices, including through Remote Desktop Protocol. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa24-038a))

## Network and data-access indicators

- [Attributed] The actors have used compromised SOHO devices as intermediate infrastructure to obscure activity and make command-and-control traffic appear to originate from local ISPs near victims. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa23-144a))
- [Attributed] The 2023 advisory identifies Earthworm and a custom FRP client, with hardcoded callbacks to ports 8080, 8443, 8043, 8000, and 10443. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa23-144a))
- [Stated by source] Agencies observed PowerShell queries of security logs for successful logons, with results saved to files such as user.dat; a related systeminfo.dat file was later deleted. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa24-038a))

## Impact and recovery

- [Suspected / unconfirmed] U.S. agencies assess with high confidence that the actors are pre-positioning on IT networks to enable lateral movement to OT assets and potential disruption. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa24-038a))

## Controls recommended by the source

- [Stated by source] CISA recommends patching internet-facing systems, prioritizing critical vulnerabilities in appliances frequently exploited by Volt Typhoon, implementing phishing-resistant MFA, enabling centralized logging, and planning end-of-life technology replacement. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa24-038a))
- [Stated by source] CISA recommends hardening domain controllers, auditing administrator privileges, limiting port-proxy use, reviewing firewall changes, and forwarding logs to a hardened centralized server. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa23-144a))
- [Stated by source] CISA recommends enabling process-creation auditing and command-line logging, and logging WMI and PowerShell activity; it also recommends monitoring Event ID 1102 for audit-log clearing. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa23-144a))

## Attribution and claims

- [Attributed] The 2023 advisory associates the activity with a PRC state-sponsored actor known as Volt Typhoon. ([source](https://www.cisa.gov/news-events/cybersecurity-advisories/aa23-144a))

## Techniques named in the sources

Reproduced as the sources name them; identifiers may predate the current ATT&CK version (see THREAT-MODEL.md).

- T1003
- T1003.001
- T1003.003
- T1006
- T1007
- T1010
- T1012
- T1016
- T1016.001
- T1021.001
- T1027.002
- T1033
- T1036.005
- T1046
- T1047
- T1057
- T1059
- T1059.001
- T1059.003
- T1068
- T1069
- T1069.001
- T1069.002
- T1070
- T1070.001
- T1070.004
- T1070.009
- T1078
- T1082
- T1087.001
- T1090
- T1090.002
- T1090.003
- T1105
- T1110
- T1110.002
- T1110.003
- T1133
- T1190
- T1218
- T1505.003
- T1552
- T1555
- T1555.003
- T1583.003
- T1584.005
- T1587.004
- T1588.005
- T1590
- T1591
- T1592
- T1593
- T1594
- T1654

## Not established by the fetched sources

- attacker_claim: The supplied pages contain no direct claims or statements from the attackers.
- impact_recovery: The supplied pages describe potential disruption and defensive recommendations, but not completed recovery or restoration outcomes.
