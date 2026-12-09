# Security Policy

## Supported versions

MATTER has no released versions yet and provides no endpoint protection. Once releases exist, this table will list the supported lines.

## Reporting a vulnerability

Do not open a public issue for a vulnerability. Use GitHub private vulnerability reporting ("Report a vulnerability" under the repository Security tab) once the repository is published. Include affected component, version or commit, reproduction steps, and impact. Do not include real malware or personal data; describe samples by hash.

Target response times (best effort for a volunteer project): acknowledgement within 5 business days, initial assessment within 14 days, and a coordinated disclosure date agreed with the reporter, normally within 90 days.

## Scope

In scope: privilege escalation through MATTER components, IPC authorisation bypass, update or rule-bundle verification bypass, parser memory-safety or denial-of-service issues, tampering with the event store or audit chain, and unintended data exfiltration.

Out of scope: attacks that require an already-compromised kernel, detection evasion by itself (report through the public rule-improvement process unless the evasion exposes a design flaw), and findings against unmodified third-party dependencies (report upstream).

## Safe harbour

Good-faith research that follows this policy, avoids privacy violations and service disruption, and uses only your own systems will not be pursued by the project.

## Handling malware samples

Never attach live malware to reports. Use hashes or harmless test artefacts such as EICAR. See docs/TESTING_STRATEGY.md for lab rules.
