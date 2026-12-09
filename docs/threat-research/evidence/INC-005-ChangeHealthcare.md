# INC-005: Change Healthcare - evidence extract

Evidence file for [THREAT-RESEARCH.md](../../THREAT-RESEARCH.md). Collected 2026-12-09. Facts below were extracted by machine from the fetched pages listed here, each tied to the page that states it, then checked for plausibility. They have not been independently re-verified line by line. Status labels describe how the source itself characterises the statement; they are not MATTER's own judgement. Engineering analysis lives in THREAT-RESEARCH.md and is kept separate on purpose.

## Sources fetched

- <https://www.healthcaredive.com/news/change-healthcare-compromised-credentials-no-mfa/714824/>
- <https://www.bleepingcomputer.com/news/security/change-healthcare-hacked-using-stolen-citrix-account-with-no-mfa/>
- <https://www.theregister.com/security/2024/11/20/change-healthcares-clearing-house-restored-after-9-months/404140>

## Timeline and scope

- [Stated by source] Witty’s testimony said attackers began encrypting systems on February 21, rendering them inaccessible to employees. ([source](https://www.bleepingcomputer.com/news/security/change-healthcare-hacked-using-stolen-citrix-account-with-no-mfa/))

## Initial access

- [Stated by source] On February 12, criminals used compromised employee credentials to remotely access Change Healthcare’s Citrix portal. ([source](https://www.healthcaredive.com/news/change-healthcare-compromised-credentials-no-mfa/714824/))

## Exploited weakness or misconfiguration

- [Stated by source] The Citrix portal used for remote desktop access did not have multifactor authentication enabled. ([source](https://www.healthcaredive.com/news/change-healthcare-compromised-credentials-no-mfa/714824/))

## Credentials and identity

- [Suspected / unconfirmed] Investigators had not determined whether the credentials used for access were initially stolen through phishing or information-stealing malware. ([source](https://www.bleepingcomputer.com/news/security/change-healthcare-hacked-using-stolen-citrix-account-with-no-mfa/))
- [Suspected / unconfirmed] Hudson Rock said its threat-intelligence platform detected Change Healthcare employee Citrix credentials stolen by information-stealing malware on February 8; whether they enabled this intrusion was unknown. ([source](https://www.bleepingcomputer.com/news/security/change-healthcare-hacked-using-stolen-citrix-account-with-no-mfa/))

## Lateral movement

- [Stated by source] After gaining access, the threat actors moved laterally within Change Healthcare’s systems. ([source](https://www.healthcaredive.com/news/change-healthcare-compromised-credentials-no-mfa/714824/))

## Network and data-access indicators

- [Suspected / unconfirmed] The credentials Hudson Rock reported were associated with remoteapps[.]changehealthcare[.]com/vpn/index.htm, which BleepingComputer confirmed was the Citrix Gateway login page; use in the attack was unconfirmed. ([source](https://www.bleepingcomputer.com/news/security/change-healthcare-hacked-using-stolen-citrix-account-with-no-mfa/))

## Impact and recovery

- [Stated by source] The attackers exfiltrated data before deploying ransomware nine days after the February 12 access. ([source](https://www.healthcaredive.com/news/change-healthcare-compromised-credentials-no-mfa/714824/))
- [Stated by source] Witty said stolen data included protected health information or personally identifiable information; leaked samples reportedly contained both. ([source](https://www.bleepingcomputer.com/news/security/change-healthcare-hacked-using-stolen-citrix-account-with-no-mfa/))
- [Suspected / unconfirmed] Witty said there was, so far, no evidence that doctors’ charts or complete medical histories had been exfiltrated. ([source](https://www.bleepingcomputer.com/news/security/change-healthcare-hacked-using-stolen-citrix-account-with-no-mfa/))
- [Stated by source] Following the attack, Change Healthcare replaced thousands of laptops, rotated credentials, and rebuilt its data-center network and core services. ([source](https://www.bleepingcomputer.com/news/security/change-healthcare-hacked-using-stolen-citrix-account-with-no-mfa/))
- [Stated by source] The attack disrupted claims and payment processing; the clearinghouse was restored about nine months later, while some business functions remained short of full restoration. ([source](https://www.theregister.com/security/2024/11/20/change-healthcares-clearing-house-restored-after-9-months/404140))
- [Stated by source] The Register reported that HHS statistics put the number of people affected at around 100 million. ([source](https://www.theregister.com/security/2024/11/20/change-healthcares-clearing-house-restored-after-9-months/404140))
- [Stated by source] The Register reported UnitedHealth’s estimate that remediation costs exceeded $2 billion by its most recent earnings report. ([source](https://www.theregister.com/security/2024/11/20/change-healthcares-clearing-house-restored-after-9-months/404140))

## Controls recommended by the source

- [Attributed] Witty called for mandatory minimum healthcare security standards, including funding and training for institutions in need. ([source](https://www.healthcaredive.com/news/change-healthcare-compromised-credentials-no-mfa/714824/))

## Attribution and claims

- [Attributed] UnitedHealth officially confirmed that the ALPHV/BlackCat ransomware operation was behind the attack. ([source](https://www.bleepingcomputer.com/news/security/change-healthcare-hacked-using-stolen-citrix-account-with-no-mfa/))
- [Attacker claim] The BlackCat ransomware gang claimed it received a $22 million ransom payment and that the affiliate stole the payment in an exit scam. ([source](https://www.bleepingcomputer.com/news/security/change-healthcare-hacked-using-stolen-citrix-account-with-no-mfa/))
- [Attacker claim] A Change Healthcare affiliate claimed to still possess the data and partnered with RansomHub to seek additional extortion; the article said RansomHub later removed the company’s listing. ([source](https://www.bleepingcomputer.com/news/security/change-healthcare-hacked-using-stolen-citrix-account-with-no-mfa/))

## Not established by the fetched sources

- privilege_boundary
- Persistence mechanisms are not described.
- No IP addresses, file hashes, or other technical indicators beyond the Citrix portal URL are provided.
