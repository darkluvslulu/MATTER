# INC-010: Kaseya VSA - evidence extract

Evidence file for [THREAT-RESEARCH.md](../../THREAT-RESEARCH.md). Collected 2026-12-09. Facts below were extracted by machine from the fetched pages listed here, each tied to the page that states it, then checked for plausibility. They have not been independently re-verified line by line. Status labels describe how the source itself characterises the statement; they are not MATTER's own judgement. Engineering analysis lives in THREAT-RESEARCH.md and is kept separate on purpose.

## Sources fetched

- <https://www.cisa.gov/news-events/alerts/2021/07/04/cisa-fbi-guidance-msps-and-their-customers-affected-kaseya-vsa-supply-chain-ransomware-attack>
- <https://www.huntress.com/blog/rapid-response-kaseya-vsa-mass-msp-ransomware-incident>
- <https://www.cyber.gov.au/alert/kaseya-vsa-supply-chain-ransomware-attack>

## Timeline and scope

- [Stated by source] Huntress reported that many VSA servers were used to deploy ransomware on July 2, 2021, around 11 a.m. ET. ([source](https://www.huntress.com/blog/rapid-response-kaseya-vsa-mass-msp-ransomware-incident))
- [Stated by source] The Australian Cyber Security Centre reported that Kaseya released a patch on July 12, 2021, to mitigate ongoing compromise risk. ([source](https://www.cyber.gov.au/alert/kaseya-vsa-supply-chain-ransomware-attack))

## Initial access

- [Stated by source] Huntress confirmed that attackers exploited Kaseya VSA servers using arbitrary file upload and code injection vulnerabilities. ([source](https://www.huntress.com/blog/rapid-response-kaseya-vsa-mass-msp-ransomware-incident))
- [Suspected / unconfirmed] Huntress had high confidence that an authentication bypass was used to gain access to VSA servers. ([source](https://www.huntress.com/blog/rapid-response-kaseya-vsa-mass-msp-ransomware-incident))

## Exploited weakness or misconfiguration

- [Stated by source] The Australian Cyber Security Centre identified the exploited platform vulnerability as CVE-2021-30116. ([source](https://www.cyber.gov.au/alert/kaseya-vsa-supply-chain-ransomware-attack))
- [Stated by source] Huntress reported that SQL injection was how the attackers began code execution. ([source](https://www.huntress.com/blog/rapid-response-kaseya-vsa-mass-msp-ransomware-incident))

## Execution and persistence

- [Stated by source] Huntress found uploaded files named agent.crt and Screenshot.jpg on compromised VSA servers; agent.crt was used to initiate the ransomware payload. ([source](https://www.huntress.com/blog/rapid-response-kaseya-vsa-mass-msp-ransomware-incident))
- [Stated by source] The observed VSA procedure decoded agent.crt into agent.exe using certutil, then executed agent.exe. ([source](https://www.huntress.com/blog/rapid-response-kaseya-vsa-mass-msp-ransomware-incident))
- [Stated by source] Huntress reported that agent.exe dropped the legitimate Windows Defender executable MsMpEng.exe and malicious mpsvc.dll in C:\Windows, where the DLL was sideloaded. ([source](https://www.huntress.com/blog/rapid-response-kaseya-vsa-mass-msp-ransomware-incident))
- [Stated by source] The observed deployment command disabled several Microsoft Defender protections before running the decoded payload. ([source](https://www.huntress.com/blog/rapid-response-kaseya-vsa-mass-msp-ransomware-incident))

## Credentials and identity

- [Suspected / unconfirmed] Huntress observed indications that VSA administrator accounts were disabled shortly before ransomware deployment; notifications attributed the action to the KElevated SQL user account. ([source](https://www.huntress.com/blog/rapid-response-kaseya-vsa-mass-msp-ransomware-incident))

## Network and data-access indicators

- [Stated by source] Huntress observed sequential GET and POST requests using curl to access /dl.asp, /KUpload.dll, and /userFilterTableRpt.asp on compromised servers. ([source](https://www.huntress.com/blog/rapid-response-kaseya-vsa-mass-msp-ransomware-incident))
- [Stated by source] Huntress listed 18.223.199.234, 161.35.239.148, 35.226.94.113, and 162.253.124.162 as attacker source IPs reported by Huntress, TrueSec, or Kaseya. ([source](https://www.huntress.com/blog/rapid-response-kaseya-vsa-mass-msp-ransomware-incident))

## Impact and recovery

- [Stated by source] Huntress tracked about 30 MSPs across multiple regions where VSA was used to encrypt well over 1,000 businesses. ([source](https://www.huntress.com/blog/rapid-response-kaseya-vsa-mass-msp-ransomware-incident))
- [Stated by source] The Australian Cyber Security Centre reported that the attack affected Australian organisations as well as organisations globally. ([source](https://www.cyber.gov.au/alert/kaseya-vsa-supply-chain-ransomware-attack))

## Controls recommended by the source

- [Stated by source] CISA and FBI recommended enforcing MFA on organizational accounts and, as far as possible, customer-facing services. ([source](https://www.cisa.gov/news-events/alerts/2021/07/04/cisa-fbi-guidance-msps-and-their-customers-affected-kaseya-vsa-supply-chain-ransomware-attack))
- [Stated by source] CISA and FBI recommended limiting RMM communications to known IP address pairs and placing RMM administrative interfaces behind a VPN or firewall on a dedicated administrative network. ([source](https://www.cisa.gov/news-events/alerts/2021/07/04/cisa-fbi-guidance-msps-and-their-customers-affected-kaseya-vsa-supply-chain-ransomware-attack))
- [Stated by source] CISA and FBI advised affected customers to maintain retrievable air-gapped backups, use manual patch management following vendor guidance, enable MFA, and apply least privilege to key network resources and administrator accounts. ([source](https://www.cisa.gov/news-events/alerts/2021/07/04/cisa-fbi-guidance-msps-and-their-customers-affected-kaseya-vsa-supply-chain-ransomware-attack))

## Attribution and claims

- [Attributed] Huntress said forensic patterns, ransom notes, and the TOR URL led it to strongly believe a REvil/Sodinokibi RaaS affiliate was responsible. ([source](https://www.huntress.com/blog/rapid-response-kaseya-vsa-mass-msp-ransomware-incident))

## Not established by the fetched sources

- lateral_movement
- privilege_boundary
- attacker_claim
