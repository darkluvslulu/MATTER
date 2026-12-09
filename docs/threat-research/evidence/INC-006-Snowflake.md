# INC-006: Snowflake customer compromises (UNC5537) - evidence extract

Evidence file for [THREAT-RESEARCH.md](../../THREAT-RESEARCH.md). Collected 2026-12-09. Facts below were extracted by machine from the fetched pages listed here, each tied to the page that states it, then checked for plausibility. They have not been independently re-verified line by line. Status labels describe how the source itself characterises the statement; they are not MATTER's own judgement. Engineering analysis lives in THREAT-RESEARCH.md and is kept separate on purpose.

## Sources fetched

- <https://cloud.google.com/blog/topics/threat-intelligence/unc5537-snowflake-data-theft-extortion>

## Timeline and scope

- [Stated by source] Mandiant received intelligence on records linked to a victim instance in April 2024 and identified a broader campaign on May 22, 2024. ([source](https://cloud.google.com/blog/topics/threat-intelligence/unc5537-snowflake-data-theft-extortion))
- [Stated by source] By the report date, Mandiant and Snowflake had notified approximately 165 potentially exposed organizations. ([source](https://cloud.google.com/blog/topics/threat-intelligence/unc5537-snowflake-data-theft-extortion))

## Initial access

- [Stated by source] Mandiant traced the investigated compromises to stolen customer credentials used to access Snowflake instances. ([source](https://cloud.google.com/blog/topics/threat-intelligence/unc5537-snowflake-data-theft-extortion))
- [Attributed] Initial access often used SnowSight, SnowSQL, or other tools to connect to customer instances. ([source](https://cloud.google.com/blog/topics/threat-intelligence/unc5537-snowflake-data-theft-extortion))

## Exploited weakness or misconfiguration

- [Stated by source] Impacted accounts lacked MFA, so a valid username and password were sufficient for authentication. ([source](https://cloud.google.com/blog/topics/threat-intelligence/unc5537-snowflake-data-theft-extortion))
- [Stated by source] Some stolen credentials remained valid for years without being rotated, and impacted instances lacked network allow lists. ([source](https://cloud.google.com/blog/topics/threat-intelligence/unc5537-snowflake-data-theft-extortion))

## Execution and persistence

- [Suspected / unconfirmed] Mandiant observed the attacker-named utility “rapeflake,” tracked as FROSTBITE, and assessed it was used for Snowflake reconnaissance. ([source](https://cloud.google.com/blog/topics/threat-intelligence/unc5537-snowflake-data-theft-extortion))
- [Stated by source] FROSTBITE was observed in .NET and Java versions; Mandiant described interactions with Snowflake’s .NET and JDBC drivers. ([source](https://cloud.google.com/blog/topics/threat-intelligence/unc5537-snowflake-data-theft-extortion))
- [Attributed] FROSTBITE reconnaissance included listing users, current roles, IPs, session IDs, and organization names. ([source](https://cloud.google.com/blog/topics/threat-intelligence/unc5537-snowflake-data-theft-extortion))
- [Attributed] UNC5537 used DBeaver Ultimate to connect to Snowflake and run queries. ([source](https://cloud.google.com/blog/topics/threat-intelligence/unc5537-snowflake-data-theft-extortion))
- [Attributed] Observed SQL activity included SHOW TABLES and SELECT queries to enumerate tables and retrieve selected data. ([source](https://cloud.google.com/blog/topics/threat-intelligence/unc5537-snowflake-data-theft-extortion))
- [Attributed] UNC5537 created temporary stages and used COPY INTO to stage data, compressing output as GZIP. ([source](https://cloud.google.com/blog/topics/threat-intelligence/unc5537-snowflake-data-theft-extortion))

## Credentials and identity

- [Stated by source] Mandiant identified credentials exposed by infostealer malware including VIDAR, RISEPRO, REDLINE, RACOON STEALER, LUMMA, and METASTEALER. ([source](https://cloud.google.com/blog/topics/threat-intelligence/unc5537-snowflake-data-theft-extortion))
- [Stated by source] At least 79.7% of accounts used in the campaign had prior credential exposure, according to Mandiant and Snowflake’s analysis. ([source](https://cloud.google.com/blog/topics/threat-intelligence/unc5537-snowflake-data-theft-extortion))
- [Stated by source] The earliest observed infostealer infection tied to a credential used in the campaign dated to November 2020. ([source](https://cloud.google.com/blog/topics/threat-intelligence/unc5537-snowflake-data-theft-extortion))
- [Stated by source] Mandiant observed initial infostealer infections on some contractor systems used for personal activities, gaming, and pirated-software downloads. ([source](https://cloud.google.com/blog/topics/threat-intelligence/unc5537-snowflake-data-theft-extortion))

## Network and data-access indicators

- [Attributed] UNC5537 primarily accessed victim instances from Mullvad or Private Internet Access VPN IP addresses. ([source](https://cloud.google.com/blog/topics/threat-intelligence/unc5537-snowflake-data-theft-extortion))
- [Stated by source] During exfiltration, Mandiant observed VPS systems from Moldovan provider ALEXHOST SRL; stolen data was also stored on international VPS providers and MEGA. ([source](https://cloud.google.com/blog/topics/threat-intelligence/unc5537-snowflake-data-theft-extortion))

## Impact and recovery

- [Attributed] Mandiant reported that the actor exported significant volumes of customer data and attempted to extort victims and sell the data on cybercrime forums. ([source](https://cloud.google.com/blog/topics/threat-intelligence/unc5537-snowflake-data-theft-extortion))

## Controls recommended by the source

- [Stated by source] Mandiant recommends universal MFA enforcement, credential monitoring, limiting access to trusted locations, and alerting on abnormal access attempts. ([source](https://cloud.google.com/blog/topics/threat-intelligence/unc5537-snowflake-data-theft-extortion))

## Attribution and claims

- [Attributed] Mandiant tracks the financially motivated campaign as UNC5537 and assesses with moderate confidence that members are in North America and collaborate with a member in Turkey. ([source](https://cloud.google.com/blog/topics/threat-intelligence/unc5537-snowflake-data-theft-extortion))
- [Stated by source] Mandiant’s investigation found no evidence that unauthorized customer-account access resulted from a breach of Snowflake’s enterprise environment. ([source](https://cloud.google.com/blog/topics/threat-intelligence/unc5537-snowflake-data-theft-extortion))

## Not established by the fetched sources

- privilege_boundary
- lateral_movement
