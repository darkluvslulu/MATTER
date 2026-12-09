# INC-015: Salt Typhoon - evidence extract

Evidence file for [THREAT-RESEARCH.md](../../THREAT-RESEARCH.md). Collected 2026-12-09. Facts below were extracted by machine from the fetched pages listed here, each tied to the page that states it, then checked for plausibility. They have not been independently re-verified line by line. Status labels describe how the source itself characterises the statement; they are not MATTER's own judgement. Engineering analysis lives in THREAT-RESEARCH.md and is kept separate on purpose.

## Sources fetched

- <https://www.cisa.gov/news-events/alerts/2025/08/27/cisa-and-partners-release-joint-advisory-countering-chinese-state-sponsored-actors-compromise>
- <https://www.cisa.gov/sites/default/files/2025-09/CSA_COUNTERING_CHINA_STATE_ACTORS_COMPROMISE_OF_NETWORKS.pdf>

## Timeline and scope

- [Stated by source] The agencies report malicious operations dating to at least 2021, observed in the United States, Australia, Canada, New Zealand, the United Kingdom, and elsewhere. ([source](https://www.cisa.gov/sites/default/files/2025-09/CSA_COUNTERING_CHINA_STATE_ACTORS_COMPROMISE_OF_NETWORKS.pdf))
- [Stated by source] The August 2025 CISA alert says the joint advisory draws on real-world investigations conducted across multiple countries through July 2025. ([source](https://www.cisa.gov/news-events/alerts/2025/08/27/cisa-and-partners-release-joint-advisory-countering-chinese-state-sponsored-actors-compromise))

## Initial access

- [Stated by source] Investigations indicate the actors exploit publicly known vulnerabilities and other avoidable weaknesses in compromised infrastructure; the agencies had not observed zero-day exploitation to that point. ([source](https://www.cisa.gov/sites/default/files/2025-09/CSA_COUNTERING_CHINA_STATE_ACTORS_COMPROMISE_OF_NETWORKS.pdf))
- [Stated by source] The advisory says actors target major telecommunications backbone routers, provider-edge routers, and customer-edge routers, as well as other exposed network devices. ([source](https://www.cisa.gov/sites/default/files/2025-09/CSA_COUNTERING_CHINA_STATE_ACTORS_COMPROMISE_OF_NETWORKS.pdf))

## Exploited weakness or misconfiguration

- [Stated by source] The advisory lists CVE-2024-21887, CVE-2024-3400, CVE-2023-20273, CVE-2023-20198, and CVE-2018-0171 as examples of historically exploited vulnerabilities on exposed network-edge devices. ([source](https://www.cisa.gov/sites/default/files/2025-09/CSA_COUNTERING_CHINA_STATE_ACTORS_COMPROMISE_OF_NETWORKS.pdf))
- [Stated by source] For CVE-2023-20198, the advisory reports use of Cisco IOS XE WSMA endpoints to bypass authentication and create unauthorized administrative accounts; some requests used double-encoded paths. ([source](https://www.cisa.gov/sites/default/files/2025-09/CSA_COUNTERING_CHINA_STATE_ACTORS_COMPROMISE_OF_NETWORKS.pdf))

## Execution and persistence

- [Stated by source] Actors reportedly modify router firmware and configurations to maintain persistent, long-term access and evade detection. ([source](https://www.cisa.gov/news-events/alerts/2025/08/27/cisa-and-partners-release-joint-advisory-countering-chinese-state-sponsored-actors-compromise))
- [Stated by source] Reported configuration changes include adding IP addresses to access-control lists, opening standard or nonstandard services, enabling SSH access, and adding SSH keys. ([source](https://www.cisa.gov/sites/default/files/2025-09/CSA_COUNTERING_CHINA_STATE_ACTORS_COMPROMISE_OF_NETWORKS.pdf))
- [Stated by source] Actors have run commands and Linux tooling in network-device containers, including Cisco Guest Shell, to stage tools, process collected data, and move laterally. ([source](https://www.cisa.gov/sites/default/files/2025-09/CSA_COUNTERING_CHINA_STATE_ACTORS_COMPROMISE_OF_NETWORKS.pdf))

## Credentials and identity

- [Stated by source] The actors target authentication systems such as TACACS+ and RADIUS, and collect router traffic that may contain administrator or device credentials. ([source](https://www.cisa.gov/sites/default/files/2025-09/CSA_COUNTERING_CHINA_STATE_ACTORS_COMPROMISE_OF_NETWORKS.pdf))
- [Stated by source] The advisory reports modification of TACACS+ server settings to point to actor-controlled infrastructure, and possible AAA changes that reduce authentication security or send accounting data to that infrastructure. ([source](https://www.cisa.gov/sites/default/files/2025-09/CSA_COUNTERING_CHINA_STATE_ACTORS_COMPROMISE_OF_NETWORKS.pdf))

## Lateral movement

- [Stated by source] The actors use compromised devices and trusted or private interconnections, including provider-to-provider and provider-to-customer links, to pivot into other networks. ([source](https://www.cisa.gov/sites/default/files/2025-09/CSA_COUNTERING_CHINA_STATE_ACTORS_COMPROMISE_OF_NETWORKS.pdf))
- [Stated by source] Reported lateral-movement activity includes SNMP enumeration and configuration changes, SSH access, and use of service or automation credentials to access other network devices. ([source](https://www.cisa.gov/sites/default/files/2025-09/CSA_COUNTERING_CHINA_STATE_ACTORS_COMPROMISE_OF_NETWORKS.pdf))

## Network and data-access indicators

- [Stated by source] The advisory reports routing changes, traffic mirroring through SPAN/RSPAN/ERSPAN, and GRE or IPsec tunnels and static routes on compromised network devices. ([source](https://www.cisa.gov/sites/default/files/2025-09/CSA_COUNTERING_CHINA_STATE_ACTORS_COMPROMISE_OF_NETWORKS.pdf))
- [Stated by source] The advisory says actors passively collect packet captures from specific ISP customer networks and may capture in-transit traffic using router-native capabilities or traffic mirroring. ([source](https://www.cisa.gov/sites/default/files/2025-09/CSA_COUNTERING_CHINA_STATE_ACTORS_COMPROMISE_OF_NETWORKS.pdf))
- [Stated by source] Reported collection targets include subscriber information, user content, customer records and metadata, network diagrams, inventories, device configurations, vendor lists, and passwords. ([source](https://www.cisa.gov/sites/default/files/2025-09/CSA_COUNTERING_CHINA_STATE_ACTORS_COMPROMISE_OF_NETWORKS.pdf))

## Impact and recovery

- [Suspected / unconfirmed] The agencies assess that stolen data could give Chinese intelligence services the capability to identify and track targets’ communications and movements; the excerpt does not quantify realized harm. ([source](https://www.cisa.gov/sites/default/files/2025-09/CSA_COUNTERING_CHINA_STATE_ACTORS_COMPROMISE_OF_NETWORKS.pdf))

## Controls recommended by the source

- [Stated by source] CISA and partner agencies urge defenders, particularly in high-risk sectors, to hunt for malicious activity and implement the advisory’s mitigations. ([source](https://www.cisa.gov/news-events/alerts/2025/08/27/cisa-and-partners-release-joint-advisory-countering-chinese-state-sponsored-actors-compromise))

## Attribution and claims

- [Attributed] The advisory says the activity partially overlaps industry reporting on Salt Typhoon and other names; it does not adopt a particular commercial naming convention or assert a one-to-one equivalence. ([source](https://www.cisa.gov/sites/default/files/2025-09/CSA_COUNTERING_CHINA_STATE_ACTORS_COMPROMISE_OF_NETWORKS.pdf))
- [Attributed] The agencies describe the actors as PRC state-sponsored. They report links to several China-based companies said to provide cyber-related products and services to Chinese intelligence services. ([source](https://www.cisa.gov/sites/default/files/2025-09/CSA_COUNTERING_CHINA_STATE_ACTORS_COMPROMISE_OF_NETWORKS.pdf))

## Techniques named in the sources

Reproduced as the sources name them; identifiers may predate the current ATT&CK version (see THREAT-MODEL.md).

- T1190
- T1068
- T1027.010
- T1583.003
- T1584.008
- T1090
- T1199
- T1095
- T1027
- T1562.004
- T1071
- T1571
- T1021.004
- T1098.004
- T1059.008
- T1569
- T1021
- T1016
- T1572
- T1610
- T1588.002
- T1588.005
- T1059.006
- T1560
- T1609
- T1543.005
- T1070.009
- T1090.003
- T1040
- T1005
- T1602.001
- T1590.004
- T1602.002
- T1556

## Not established by the fetched sources

- attacker_claim: the supplied pages contain no claims from the attackers
- impact_recovery: no victim-specific impact quantification or recovery outcomes are provided
- timeline_scope: no named victim list or total number of compromised organizations is provided
