# INC-002: NotPetya - evidence extract

Evidence file for [THREAT-RESEARCH.md](../../THREAT-RESEARCH.md). Collected 2026-12-09. Facts below were extracted by machine from the fetched pages listed here, each tied to the page that states it, then checked for plausibility. They have not been independently re-verified line by line. Status labels describe how the source itself characterises the statement; they are not MATTER's own judgement. Engineering analysis lives in THREAT-RESEARCH.md and is kept separate on purpose.

## Sources fetched

- <https://www.cisa.gov/news-events/alerts/2017/07/01/petya-ransomware>
- <https://www.microsoft.com/en-us/security/blog/2017/06/27/new-ransomware-old-techniques-petya-adds-worm-capabilities/>
- <https://www.cisa.gov/news-events/ics-alerts/ics-alert-17-181-01c>

## Timeline and scope

- [Stated by source] NCCIC was notified on June 27, 2017, of NotPetya events in multiple countries and sectors. ([source](https://www.cisa.gov/news-events/alerts/2017/07/01/petya-ransomware))
- [Stated by source] Microsoft reported more than 12,500 machines encountering the threat in Ukraine, followed by infections observed in 64 other countries. ([source](https://www.microsoft.com/en-us/security/blog/2017/06/27/new-ransomware-old-techniques-petya-adds-worm-capabilities/))

## Initial access

- [Stated by source] CISA determined that the June 27 delivery mechanism was Ukrainian tax accounting software M.E.Doc; a backdoor had compromised its development environment as early as April 14, 2017. ([source](https://www.cisa.gov/news-events/alerts/2017/07/01/petya-ransomware))
- [Stated by source] Microsoft observed telemetry showing the M.E.Doc updater EzVit.exe executing a malicious command around 10:30 a.m. GMT on June 27; it reported evidence that a few active infections began from the legitimate updater. ([source](https://www.microsoft.com/en-us/security/blog/2017/06/27/new-ransomware-old-techniques-petya-adds-worm-capabilities/))
- [Stated by source] The M.E.Doc backdoor allowed arbitrary command execution, file exfiltration, and downloading and executing arbitrary exploits on the affected system. ([source](https://www.cisa.gov/news-events/alerts/2017/07/01/petya-ransomware))

## Exploited weakness or misconfiguration

- [Stated by source] NotPetya used EternalBlue against vulnerable SMBv1 systems, exploiting CVE-2017-0144; Microsoft had addressed it in security update MS17-010. ([source](https://www.microsoft.com/en-us/security/blog/2017/06/27/new-ransomware-old-techniques-petya-adds-worm-capabilities/))
- [Stated by source] NotPetya also used EternalRomance against SMB vulnerability CVE-2017-0145, also addressed by MS17-010. ([source](https://www.microsoft.com/en-us/security/blog/2017/06/27/new-ransomware-old-techniques-petya-adds-worm-capabilities/))

## Privilege boundaries crossed

- [Stated by source] NotPetya attempted to overwrite the MBR only when running with highest privilege, including SeDebugPrivilege; CISA also reports MBR encryption when the malware gains administrator rights. ([source](https://www.microsoft.com/en-us/security/blog/2017/06/27/new-ransomware-old-techniques-petya-adds-worm-capabilities/))

## Execution and persistence

- [Stated by source] Microsoft reported that the malware created a scheduled task to reboot the system, with the reboot set for a random time at least 10 minutes later. ([source](https://www.microsoft.com/en-us/security/blog/2017/06/27/new-ransomware-old-techniques-petya-adds-worm-capabilities/))

## Credentials and identity

- [Stated by source] The malware used a modified Mimikatz tool to steal Windows credentials and also attempted to obtain stored credentials through CredEnumerateW. ([source](https://www.cisa.gov/news-events/alerts/2017/07/01/petya-ransomware))
- [Stated by source] Microsoft reported that the malware could reuse existing active sessions or duplicate the current user’s token to access remote systems. ([source](https://www.microsoft.com/en-us/security/blog/2017/06/27/new-ransomware-old-techniques-petya-adds-worm-capabilities/))

## Lateral movement

- [Stated by source] Using stolen credentials, NotPetya copied its binary to remote systems and attempted remote execution with PsExec or WMIC. ([source](https://www.microsoft.com/en-us/security/blog/2017/06/27/new-ransomware-old-techniques-petya-adds-worm-capabilities/))
- [Stated by source] The malware scanned for remote systems on TCP ports 139 and 445 and could transfer itself through network shares. ([source](https://www.microsoft.com/en-us/security/blog/2017/06/27/new-ransomware-old-techniques-petya-adds-worm-capabilities/))

## Network and data-access indicators

- [Stated by source] Microsoft identified workstation scanning of TCP ports 139 and 445 on local /24 networks, and server scanning across multiple /24 scopes, as observable network behavior. ([source](https://www.microsoft.com/en-us/security/blog/2017/06/27/new-ransomware-old-techniques-petya-adds-worm-capabilities/))

## Impact and recovery

- [Stated by source] NotPetya encrypted selected files with AES and modified the MBR or damaged disk sectors, potentially making infected Windows systems unusable. ([source](https://www.cisa.gov/news-events/alerts/2017/07/01/petya-ransomware))
- [Suspected / unconfirmed] CISA said the encryption design made file restoration unlikely even if the victim provided the requested key and Bitcoin wallet ID; it characterized the malware as behaving more like destructive malware than ransomware. ([source](https://www.cisa.gov/news-events/alerts/2017/07/01/petya-ransomware))
- [Stated by source] CISA reported infections across finance, transportation, energy, commercial facilities, and healthcare, with possible operational disruption, data loss, restoration costs, and reputational harm. ([source](https://www.cisa.gov/news-events/alerts/2017/07/01/petya-ransomware))
- [Stated by source] CISA advised against paying ransom; it reported that the payment-validation email address had been shut down, making recovery through payment especially unlikely. ([source](https://www.cisa.gov/news-events/alerts/2017/07/01/petya-ransomware))

## Controls recommended by the source

- [Stated by source] CISA and ICS-CERT recommended applying MS17-010, disabling SMBv1, limiting SMB traffic on ports 139 and 445, and isolating vulnerable embedded or control-system devices. ([source](https://www.cisa.gov/news-events/ics-alerts/ics-alert-17-181-01c))
- [Stated by source] CISA recommended least privilege, limiting remote WMI and file sharing, blocking remote PsExec, segmenting networks, maintaining tested backups, and using host-based firewalls. ([source](https://www.cisa.gov/news-events/alerts/2017/07/01/petya-ransomware))

## Attribution and claims

- [Attributed] The alert states that the U.S. Government publicly attributed the NotPetya malware variant to the Russian military. ([source](https://www.cisa.gov/news-events/alerts/2017/07/01/petya-ransomware))

## Techniques named in the sources

Reproduced as the sources name them; identifiers may predate the current ATT&CK version (see THREAT-MODEL.md).

- M.E.Doc software supply-chain compromise
- Credential theft using a modified Mimikatz tool
- Credential retrieval using CredEnumerateW
- Active-session and token reuse
- PsExec
- Windows Management Instrumentation (WMI/WMIC)
- EternalBlue
- EternalRomance
- SMBv1 exploitation
- Network-share propagation
- MBR modification
- Scheduled reboot task
