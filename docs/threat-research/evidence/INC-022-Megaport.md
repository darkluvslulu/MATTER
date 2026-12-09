# INC-022: Megaport / Latitude.sh (December 2026, ongoing) - evidence extract

Evidence file for [THREAT-RESEARCH.md](../../THREAT-RESEARCH.md). Collected 2026-12-09. Facts below were extracted by machine from the fetched pages listed here, each tied to the page that states it, then checked for plausibility. They have not been independently re-verified line by line. Status labels describe how the source itself characterises the statement; they are not MATTER's own judgement. Engineering analysis lives in THREAT-RESEARCH.md and is kept separate on purpose.

## Sources fetched

- <https://www.reuters.com/world/asia-pacific/australias-megaport-says-20-servers-accessed-cybersecurity-incident-2026-12-09/>
- <https://www.businessnewsaustralia.com/articles/megaport-probes-latitudesh-cyber-breach-as-five-servers-found-compromised.html>
- <https://cointelegraph.com/news/megaport-confirms-5-latitudesh-servers-compromised-amid-crypto-theft-reports>

## Timeline and scope

- [Stated by source] Megaport said its investigation identified 20 physical servers that had been accessed, of which five were compromised. ([source](https://www.reuters.com/world/asia-pacific/australias-megaport-says-20-servers-accessed-cybersecurity-incident-2026-12-09/))
- [Stated by source] Megaport had analyzed logs for about 13,000 of more than 16,000 active customer servers; analysis of the remaining servers was ongoing. ([source](https://www.businessnewsaustralia.com/articles/megaport-probes-latitudesh-cyber-breach-as-five-servers-found-compromised.html))

## Execution and persistence

- [Stated by source] After detecting unusual activity, Megaport activated its cybersecurity response protocols, engaged external specialists, and began an investigation. ([source](https://www.businessnewsaustralia.com/articles/megaport-probes-latitudesh-cyber-breach-as-five-servers-found-compromised.html))

## Credentials and identity

- [Stated by source] Megaport said it precautionarily reset authentication keys and credentials and enhanced system monitoring. ([source](https://www.businessnewsaustralia.com/articles/megaport-probes-latitudesh-cyber-breach-as-five-servers-found-compromised.html))

## Network and data-access indicators

- [Suspected / unconfirmed] A back-office database containing limited customer information appears to have been accessed. ([source](https://www.reuters.com/world/asia-pacific/australias-megaport-says-20-servers-accessed-cybersecurity-incident-2026-12-09/))
- [Stated by source] Megaport said its core network infrastructure and services run separately from Latitude.sh compute systems and remained unaffected. ([source](https://www.reuters.com/world/asia-pacific/australias-megaport-says-20-servers-accessed-cybersecurity-incident-2026-12-09/))

## Impact and recovery

- [Stated by source] Megaport isolated elements of Latitude.sh, temporarily restricting customer access to its API and control plane and suspending access to virtual machines. ([source](https://www.businessnewsaustralia.com/articles/megaport-probes-latitudesh-cyber-breach-as-five-servers-found-compromised.html))
- [Stated by source] The suspended virtual machines represented approximately 0.3% of Megaport's total compute revenue; active bare-metal servers remained operational. ([source](https://www.businessnewsaustralia.com/articles/megaport-probes-latitudesh-cyber-breach-as-five-servers-found-compromised.html))
- [Stated by source] Megaport said its preliminary investigation did not indicate a material impact on operations or financial performance; it was working to restore full Latitude.sh functionality. ([source](https://www.businessnewsaustralia.com/articles/megaport-probes-latitudesh-cyber-breach-as-five-servers-found-compromised.html))
- [Stated by source] Megaport notified customers known to be impacted and provided them precautionary security recommendations. ([source](https://www.businessnewsaustralia.com/articles/megaport-probes-latitudesh-cyber-breach-as-five-servers-found-compromised.html))
- [Stated by source] Megaport notified the Australian Cyber Security Centre and said it would continue engaging with relevant regulators and government bodies. ([source](https://www.businessnewsaustralia.com/articles/megaport-probes-latitudesh-cyber-breach-as-five-servers-found-compromised.html))

## Controls recommended by the source

- [Stated by source] Latitude.sh urged customers to change root passwords, review SSH keys, and rotate sensitive credentials following the incident. ([source](https://cointelegraph.com/news/megaport-confirms-5-latitudesh-servers-compromised-amid-crypto-theft-reports))

## Attribution and claims

- [Suspected / unconfirmed] Latitude.sh customers reportedly said cryptocurrency had been drained from their wallets; Megaport had not confirmed whether funds were stolen. ([source](https://cointelegraph.com/news/megaport-confirms-5-latitudesh-servers-compromised-amid-crypto-theft-reports))
- [Attributed] Researcher Chaofan Shou said his team's losses were nearly $1 million and claimed a hacker was using agents to search for private keys and compromise additional services. ([source](https://cointelegraph.com/news/megaport-confirms-5-latitudesh-servers-compromised-amid-crypto-theft-reports))

## Not established by the fetched sources

- initial_access: No entry vector or initial-access method is identified.
- exploited_weakness: No vulnerability, misconfiguration, or exploited weakness is identified.
- privilege_boundary: No privilege escalation or boundary-crossing details are provided.
- execution_persistence: No attacker execution or persistence methods are described.
- credentials_identity: No evidence explains whether credentials or keys were stolen or abused.
- lateral_movement: No movement between systems is described.
- network_data_indicators: No IP addresses, domains, malware hashes, or other technical indicators are provided.
- attribution_or_claim: No attacker identity is established.
- timeline_scope: The exact start time, duration, and complete scope of access are not established.
