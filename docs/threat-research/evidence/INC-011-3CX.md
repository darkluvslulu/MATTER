# INC-011: 3CX supply-chain compromise - evidence extract

Evidence file for [THREAT-RESEARCH.md](../../THREAT-RESEARCH.md). Collected 2026-12-09. Facts below were extracted by machine from the fetched pages listed here, each tied to the page that states it, then checked for plausibility. They have not been independently re-verified line by line. Status labels describe how the source itself characterises the statement; they are not MATTER's own judgement. Engineering analysis lives in THREAT-RESEARCH.md and is kept separate on purpose.

## Sources fetched

- <https://cloud.google.com/blog/topics/threat-intelligence/3cx-software-supply-chain-compromise>
- <https://techcrunch.com/2023/04/20/3cx-supply-chain-xtrader-mandiant/>

## Timeline and scope

- [Stated by source] Mandiant’s investigation found that a 3CX employee downloaded the tainted X_TRADER software from Trading Technologies’ website in April 2022. ([source](https://techcrunch.com/2023/04/20/3cx-supply-chain-xtrader-mandiant/))
- [Stated by source] X_TRADER had reportedly been discontinued in 2020 but was still available to download from Trading Technologies’ website in 2022. ([source](https://cloud.google.com/blog/topics/threat-intelligence/3cx-software-supply-chain-compromise))
- [Suspected / unconfirmed] Trading Technologies told TechCrunch it had not verified Mandiant’s findings and said it had stopped supporting X_TRADER in 2020; the number of affected users was unknown. ([source](https://techcrunch.com/2023/04/20/3cx-supply-chain-xtrader-mandiant/))

## Initial access

- [Stated by source] Mandiant identified malware downloaded from the Trading Technologies website as the initial compromise vector into 3CX’s network. ([source](https://cloud.google.com/blog/topics/threat-intelligence/3cx-software-supply-chain-compromise))
- [Stated by source] The initial intrusion involved a tampered X_TRADER installer distributed through a prior software supply-chain compromise. ([source](https://cloud.google.com/blog/topics/threat-intelligence/3cx-software-supply-chain-compromise))

## Exploited weakness or misconfiguration

- [Stated by source] Affected 3CX software included DesktopApp version 18.12.416 and earlier; the trojanized software ran code that launched the SUDDENICON downloader. ([source](https://cloud.google.com/blog/topics/threat-intelligence/3cx-software-supply-chain-compromise))
- [Stated by source] The X_TRADER installer was signed with a certificate bearing Trading Technologies’ name; the code-signing certificate was set to expire in October 2022. ([source](https://cloud.google.com/blog/topics/threat-intelligence/3cx-software-supply-chain-compromise))

## Execution and persistence

- [Stated by source] The X_TRADER installer executed Setup.exe, which dropped two trojanized DLLs and a benign executable; the benign executable side-loaded a malicious DLL. ([source](https://cloud.google.com/blog/topics/threat-intelligence/3cx-software-supply-chain-compromise))
- [Stated by source] SIGFLIP and DAVESHELL decrypted and loaded VEILEDSIGNAL and two associated modules into memory. ([source](https://cloud.google.com/blog/topics/threat-intelligence/3cx-software-supply-chain-compromise))
- [Stated by source] On the Windows build environment, TAXHAUL and COLDCAT persisted through DLL search-order hijacking involving the IKEEXT service and ran with LocalSystem privileges. ([source](https://cloud.google.com/blog/topics/threat-intelligence/3cx-software-supply-chain-compromise))
- [Stated by source] The macOS build server was compromised with POOLRAT, which used Launch Daemons for persistence. ([source](https://cloud.google.com/blog/topics/threat-intelligence/3cx-software-supply-chain-compromise))

## Credentials and identity

- [Stated by source] Mandiant reconstructed attacker activity involving credential harvesting and lateral movement through the 3CX environment. ([source](https://cloud.google.com/blog/topics/threat-intelligence/3cx-software-supply-chain-compromise))

## Lateral movement

- [Stated by source] Mandiant said the attacker used a compiled Fast Reverse Proxy project to move laterally within 3CX. ([source](https://cloud.google.com/blog/topics/threat-intelligence/3cx-software-supply-chain-compromise))

## Network and data-access indicators

- [Stated by source] SUDDENICON obtained additional C2 servers from encrypted icon files hosted on GitHub; the resulting C2 downloaded ICONICSTEALER. ([source](https://cloud.google.com/blog/topics/threat-intelligence/3cx-software-supply-chain-compromise))
- [Stated by source] A POOLRAT backdoor found in the 3CX environment was configured to use journalide[.]org as its C2 server. ([source](https://cloud.google.com/blog/topics/threat-intelligence/3cx-software-supply-chain-compromise))
- [Stated by source] The identified VEILEDSIGNAL sample used the hard-coded URL www.tradingtechnologies[.]com/trading/order-management. ([source](https://cloud.google.com/blog/topics/threat-intelligence/3cx-software-supply-chain-compromise))

## Impact and recovery

- [Stated by source] ICONICSTEALER is described as a data miner that steals browser information, including browser history and application configuration data. ([source](https://cloud.google.com/blog/topics/threat-intelligence/3cx-software-supply-chain-compromise))
- [Stated by source] The attacker eventually compromised both the Windows and macOS build environments. ([source](https://cloud.google.com/blog/topics/threat-intelligence/3cx-software-supply-chain-compromise))

## Attribution and claims

- [Suspected / unconfirmed] Mandiant tracks the activity as UNC4736 and assesses it as a suspected North Korean nexus cluster; it assesses a relationship to financially motivated North Korean AppleJeus activity with moderate confidence. ([source](https://cloud.google.com/blog/topics/threat-intelligence/3cx-software-supply-chain-compromise))

## Techniques named in the sources

Reproduced as the sources name them; identifiers may predate the current ATT&CK version (see THREAT-MODEL.md).

- T1588
- T1588.004
- T1608
- T1608.003
- T1190
- T1195
- T1195.002
- T1574
- T1574.002
- T1055
- T1027
- T1036
- T1036.001
- T1070
- T1070.001
- T1070.004
- T1112
- T1140
- T1497
- T1497.001
- T1620
- T1622
- T1012
- T1082
- T1083
- T1614
- T1614.001
- T1071
- T1071.001
- T1071.004
- T1105
- T1573
- T1573.002
- T1565
- T1565.001

## Not established by the fetched sources

- recommended_controls: The supplied pages do not provide incident-specific mitigation or recovery recommendations.
- impact_recovery: The supplied pages do not establish the number of affected 3CX customers or detail customer remediation and recovery outcomes.
- exploited_weakness: The supplied pages do not identify a specific software vulnerability exploited to compromise the X_TRADER installer or 3CX build environment.
