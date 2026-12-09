# INC-017: Salesloft / Drift OAuth-token compromises - evidence extract

Evidence file for [THREAT-RESEARCH.md](../../THREAT-RESEARCH.md). Collected 2026-12-09. Facts below were extracted by machine from the fetched pages listed here, each tied to the page that states it, then checked for plausibility. They have not been independently re-verified line by line. Status labels describe how the source itself characterises the statement; they are not MATTER's own judgement. Engineering analysis lives in THREAT-RESEARCH.md and is kept separate on purpose.

## Sources fetched

- <https://cloud.google.com/blog/topics/threat-intelligence/data-theft-salesforce-instances-via-salesloft-drift>
- <https://www.bleepingcomputer.com/news/security/salesloft-breached-to-steal-oauth-tokens-for-salesforce-data-theft-attacks/>

## Timeline and scope

- [Stated by source] GTIG reported the Salesforce data-theft campaign began as early as August 8, 2025, and continued through at least August 18, 2025. ([source](https://cloud.google.com/blog/topics/threat-intelligence/data-theft-salesforce-instances-via-salesloft-drift))
- [Suspected / unconfirmed] On August 28, GTIG reported that the compromise was not limited to the Salesforce integration and advised all Drift customers to treat tokens stored in or connected to Drift as potentially compromised. ([source](https://cloud.google.com/blog/topics/threat-intelligence/data-theft-salesforce-instances-via-salesloft-drift))
- [Stated by source] GTIG reported that on August 9, 2025, the actor used Drift Email tokens to access email from a very small number of Google Workspace accounts configured for the integration. ([source](https://cloud.google.com/blog/topics/threat-intelligence/data-theft-salesforce-instances-via-salesloft-drift))

## Initial access

- [Stated by source] Salesloft said threat actors obtained Drift OAuth and refresh tokens used for the Salesforce integration and used them to access customer Salesforce instances. ([source](https://www.bleepingcomputer.com/news/security/salesloft-breached-to-steal-oauth-tokens-for-salesforce-data-theft-attacks/))

## Exploited weakness or misconfiguration

- [Stated by source] GTIG stated that the incident did not stem from a vulnerability in the core Salesforce platform. ([source](https://cloud.google.com/blog/topics/threat-intelligence/data-theft-salesforce-instances-via-salesloft-drift))

## Credentials and identity

- [Stated by source] GTIG confirmed that the actor also compromised OAuth tokens for the Drift Email integration. ([source](https://cloud.google.com/blog/topics/threat-intelligence/data-theft-salesforce-instances-via-salesloft-drift))
- [Stated by source] GTIG assessed that credential harvesting was the campaign’s primary intent and observed searches for AWS access keys, passwords, and Snowflake-related access tokens. ([source](https://cloud.google.com/blog/topics/threat-intelligence/data-theft-salesforce-instances-via-salesloft-drift))

## Network and data-access indicators

- [Stated by source] GTIG reported systematic export of large volumes of data from numerous corporate Salesforce instances. ([source](https://cloud.google.com/blog/topics/threat-intelligence/data-theft-salesforce-instances-via-salesloft-drift))
- [Stated by source] The actor queried Salesforce Cases, Accounts, Users, and Opportunities, including queries to count records and retrieve user and case data. ([source](https://cloud.google.com/blog/topics/threat-intelligence/data-theft-salesforce-instances-via-salesloft-drift))
- [Stated by source] GTIG reported that the actor searched exfiltrated data for secrets that could potentially be used to compromise victim environments. ([source](https://cloud.google.com/blog/topics/threat-intelligence/data-theft-salesforce-instances-via-salesloft-drift))
- [Stated by source] GTIG observed the actor deleting query jobs, but reported that logs were not impacted and recommended reviewing them for evidence of data exposure. ([source](https://cloud.google.com/blog/topics/threat-intelligence/data-theft-salesforce-instances-via-salesloft-drift))
- [Stated by source] Reported indicators include the User-Agents Salesforce-Multi-Org-Fetcher/1.0, Salesforce-CLI/1.0, python-requests/2.32.4, and Python/3.11 aiohttp/3.12.15, plus listed DigitalOcean, AWS, and Tor IP addresses. ([source](https://cloud.google.com/blog/topics/threat-intelligence/data-theft-salesforce-instances-via-salesloft-drift))

## Impact and recovery

- [Stated by source] Google said it revoked the specific Drift Email OAuth tokens and disabled the Google Workspace–Drift integration pending further investigation; it said Google Workspace and Alphabet were not compromised. ([source](https://cloud.google.com/blog/topics/threat-intelligence/data-theft-salesforce-instances-via-salesloft-drift))
- [Stated by source] On August 20, Salesloft and Salesforce revoked all active Drift application access and refresh tokens; Salesforce removed the Drift application from AppExchange pending investigation. ([source](https://cloud.google.com/blog/topics/threat-intelligence/data-theft-salesforce-instances-via-salesloft-drift))

## Controls recommended by the source

- [Stated by source] GTIG recommends reviewing Drift-connected integrations, revoking and rotating associated tokens, credentials, and API keys, and investigating connected systems for unauthorized access. ([source](https://cloud.google.com/blog/topics/threat-intelligence/data-theft-salesforce-instances-via-salesloft-drift))
- [Stated by source] GTIG recommends reviewing Salesforce Event Monitoring, Drift Connected App authentication, and UniqueQuery events, and searching for the listed IP addresses and User-Agent strings. ([source](https://cloud.google.com/blog/topics/threat-intelligence/data-theft-salesforce-instances-via-salesloft-drift))
- [Stated by source] GTIG recommends limiting Connected App scopes, enforcing IP restrictions, defining trusted login IP ranges, and granting API Enabled permission only to authorized users. ([source](https://cloud.google.com/blog/topics/threat-intelligence/data-theft-salesforce-instances-via-salesloft-drift))

## Attribution and claims

- [Attributed] GTIG tracks the actor responsible for the campaign as UNC6395. ([source](https://cloud.google.com/blog/topics/threat-intelligence/data-theft-salesforce-instances-via-salesloft-drift))
- [Attacker claim] ShinyHunters initially told BleepingComputer it was behind the activity, then said the incident was not linked to the group; Google said it had no compelling evidence connecting ShinyHunters to the attack. ([source](https://www.bleepingcomputer.com/news/security/salesloft-breached-to-steal-oauth-tokens-for-salesforce-data-theft-attacks/))

## Techniques named in the sources

Reproduced as the sources name them; identifiers may predate the current ATT&CK version (see THREAT-MODEL.md).

- Abuse of compromised OAuth and refresh tokens
- Salesforce SOQL queries to enumerate and retrieve records
- Bulk data export and exfiltration
- Searching exfiltrated data for credentials and secrets
- Deletion of query jobs
- Use of Tor exit nodes and cloud-hosted infrastructure

## Not established by the fetched sources

- The sources do not identify the initial method used to compromise Salesloft or obtain its tokens.
- The sources do not describe an exploited software vulnerability or its technical details.
- The sources do not report execution or persistence mechanisms.
- The sources do not establish whether harvested credentials were successfully used to access other systems.
- The sources do not provide a complete list of impacted organizations or a definitive total of affected records.
