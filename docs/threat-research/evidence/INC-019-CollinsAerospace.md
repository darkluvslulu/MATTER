# INC-019: Collins Aerospace (MUSE) - evidence extract

Evidence file for [THREAT-RESEARCH.md](../../THREAT-RESEARCH.md). Collected 2026-12-09. Facts below were extracted by machine from the fetched pages listed here, each tied to the page that states it, then checked for plausibility. They have not been independently re-verified line by line. Status labels describe how the source itself characterises the statement; they are not MATTER's own judgement. Engineering analysis lives in THREAT-RESEARCH.md and is kept separate on purpose.

## Sources fetched

- <https://techcrunch.com/2025/09/22/eu-cyber-agency-confirms-ransomware-attack-causing-airport-disruptions/>
- <https://www.securityweek.com/rtx-confirms-airport-services-hit-by-ransomware/>
- <https://www.bleepingcomputer.com/news/security/uk-arrests-suspect-for-rtx-ransomware-attack-causing-airport-disruptions/>

## Timeline and scope

- [Stated by source] RTX said it became aware of the cybersecurity incident on September 19, 2025. ([source](https://www.securityweek.com/rtx-confirms-airport-services-hit-by-ransomware/))
- [Stated by source] ENISA said airport operational disruptions were caused by a third-party ransomware incident, but it could not share further information at that time. ([source](https://techcrunch.com/2025/09/22/eu-cyber-agency-confirms-ransomware-attack-causing-airport-disruptions/))
- [Stated by source] Reportedly affected airports included Heathrow, Brussels, Cork, Dublin, and Berlin Brandenburg. ([source](https://www.bleepingcomputer.com/news/security/uk-arrests-suspect-for-rtx-ransomware-attack-causing-airport-disruptions/))

## Initial access

- [Stated by source] The sources do not disclose how attackers initially accessed the affected systems. ([source](https://www.securityweek.com/rtx-confirms-airport-services-hit-by-ransomware/))

## Exploited weakness or misconfiguration

- [Stated by source] The sources do not identify an exploited vulnerability or other technical weakness. ([source](https://www.securityweek.com/rtx-confirms-airport-services-hit-by-ransomware/))

## Privilege boundaries crossed

- [Stated by source] RTX said MUSE airport systems operate outside its enterprise network and reside on customer-specific networks. ([source](https://www.securityweek.com/rtx-confirms-airport-services-hit-by-ransomware/))

## Execution and persistence

- [Stated by source] RTX said ransomware was found on systems supporting its MUSE passenger-processing software. ([source](https://www.securityweek.com/rtx-confirms-airport-services-hit-by-ransomware/))
- [Stated by source] Collins Aerospace reportedly identified the targeted software as MUSE, which lets multiple airlines share airport check-in desks and boarding-gate positions. ([source](https://techcrunch.com/2025/09/22/eu-cyber-agency-confirms-ransomware-attack-causing-airport-disruptions/))
- [Suspected / unconfirmed] SecurityWeek reported that systems had become reinfected after cleanup attempts, citing reports of the vendor’s removal difficulties. ([source](https://www.securityweek.com/rtx-confirms-airport-services-hit-by-ransomware/))
- [Suspected / unconfirmed] SecurityWeek said two cybersecurity experts independently identified HardBit; BleepingComputer said it could not verify HardBit and had received information suggesting Loki ransomware. ([source](https://www.bleepingcomputer.com/news/security/uk-arrests-suspect-for-rtx-ransomware-attack-causing-airport-disruptions/))

## Credentials and identity

- [Stated by source] The UK National Crime Agency arrested a man in his forties in West Sussex on suspicion of Computer Misuse Act offences; he was later released on conditional bail. ([source](https://www.bleepingcomputer.com/news/security/uk-arrests-suspect-for-rtx-ransomware-attack-causing-airport-disruptions/))

## Network and data-access indicators

- [Stated by source] RTX’s filing did not mention personal or other data being stolen in the attack. ([source](https://www.securityweek.com/rtx-confirms-airport-services-hit-by-ransomware/))

## Impact and recovery

- [Stated by source] RTX said customers shifted to backup or manual processes and experienced flight delays and cancellations. ([source](https://www.bleepingcomputer.com/news/security/uk-arrests-suspect-for-rtx-ransomware-attack-causing-airport-disruptions/))
- [Stated by source] The disruptions affected airport check-in processes and caused flight delays and cancellations from Friday night. ([source](https://techcrunch.com/2025/09/22/eu-cyber-agency-confirms-ransomware-attack-causing-airport-disruptions/))
- [Stated by source] RTX said it activated its incident-response plan, assessed and addressed the incident, and provided technical support and guidance to affected airlines and airports. ([source](https://www.bleepingcomputer.com/news/security/uk-arrests-suspect-for-rtx-ransomware-attack-causing-airport-disruptions/))
- [Stated by source] RTX said its investigation was ongoing and that it did not expect a material impact on its financial condition or operations. ([source](https://www.securityweek.com/rtx-confirms-airport-services-hit-by-ransomware/))

## Attribution and claims

- [Stated by source] The suspect’s identity and any affiliation were not disclosed; the NCA said its investigation was in its early stages and ongoing. ([source](https://www.securityweek.com/rtx-confirms-airport-services-hit-by-ransomware/))

## Techniques named in the sources

Reproduced as the sources name them; identifiers may predate the current ATT&CK version (see THREAT-MODEL.md).

- Ransomware
- File encryption (described as a general HardBit behavior, not confirmed for this incident)
- Data theft (described as a general HardBit claim, not established for this incident)

## Not established by the fetched sources

- initial_access
- exploited_weakness
- credentials_identity beyond the arrest and undisclosed suspect identity
- lateral_movement
- network_data_indicators beyond the absence of a reported data-theft disclosure
- recommended_controls
- attribution_or_claim regarding the responsible attacker
