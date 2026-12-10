# Alert lifecycle state machine (proposed)

Status: proposed design; not implemented. Supersedes the M5 in-memory lifecycle (Open, Acknowledged, Dismissed, Resolved, Expired) when M6 is built. Rationale and options are in ADR-0030.

## 1. States

| State | Meaning | Live | Delivered to notification sinks |
|---|---|---|---|
| New | Created by the engine; nobody has looked at it | yes | yes |
| Acknowledged | A person has seen it; no investigation claimed | yes | no further |
| Investigating | A person is working on it | yes | no further |
| Escalated | Flagged for administrator review | yes | yes, once, on entry |
| Reopened | A closed or suppressed alert returned for review | yes | yes, once, on entry |
| Resolved | A person concluded the matter | no | no |
| Dismissed | A person judged it not actionable, with a reason | no | no |
| Suppressed | Further occurrences are held back for a limited time by a person's decision | yes (still counts toward live caps) | no |

Notes. Resolved does not mean "malware removed"; MATTER performs no remediation. It records that a person closed the matter. Suppressed is a state of an existing alert, not a rule that deletes or hides future detections: occurrences continue to be counted and are visible. There is no Expired state; live alerts are never removed by age.

## 2. Diagram

```mermaid
stateDiagram-v2
    [*] --> New: system creates
    New --> Acknowledged
    New --> Investigating
    New --> Escalated
    New --> Resolved
    New --> Dismissed
    New --> Suppressed
    Acknowledged --> Investigating
    Acknowledged --> Escalated
    Acknowledged --> Resolved
    Acknowledged --> Dismissed
    Acknowledged --> Suppressed
    Investigating --> Escalated
    Investigating --> Resolved
    Investigating --> Dismissed
    Escalated --> Investigating
    Escalated --> Resolved: admin only
    Escalated --> Dismissed: admin only
    Reopened --> Acknowledged
    Reopened --> Investigating
    Reopened --> Escalated
    Reopened --> Resolved
    Reopened --> Dismissed
    Reopened --> Suppressed
    Resolved --> Reopened
    Dismissed --> Reopened
    Suppressed --> Reopened: person or system at expiry
```

## 3. Transition table (the complete list)

Every pair not in this table is invalid. The implementation is a closed table; there is no method that takes a target state and writes it.

| From | To | Allowed actors | Required fields | Notes |
|---|---|---|---|---|
| (none) | New | System only (the alert service on a candidate) | rule id, dedup identity | Not a user operation. No IPC command can create an alert. |
| New, Reopened | Acknowledged | Operator, Administrator | none | |
| New, Acknowledged, Reopened | Investigating | Operator, Administrator | none | |
| New, Acknowledged, Investigating, Reopened | Escalated | Operator, Administrator | reason code, note | Entry is delivered once to notification sinks |
| Escalated | Investigating | Operator, Administrator | none | De-escalation |
| New, Acknowledged, Investigating, Reopened | Resolved | Operator, Administrator | resolution code | Severity High or Critical: note required |
| Escalated | Resolved | Administrator | resolution code, note | The escalation target decides |
| New, Acknowledged, Investigating, Reopened | Dismissed | Operator, Administrator | dismiss reason code | Severity High or Critical: note required. Experimental-rule alerts may use reason `ExperimentalRuleNoise`. |
| Escalated | Dismissed | Administrator | dismiss reason code, note | |
| New, Acknowledged, Reopened | Suppressed | Operator (up to 7 days), Administrator (up to 30 days) | duration, reason code | Duration is bounded and recorded; indefinite suppression is not allowed |
| Resolved, Dismissed | Reopened | Operator, Administrator | reason code | The system never reopens a closed alert by itself (recurrence creates a linked new alert, see the design document 3.2) |
| Suppressed | Reopened | Operator, Administrator, or System at expiry | reason code (`SuppressionExpired` for the system) | The system actor `system.suppression_expiry` has no other permission |

Resolution codes: `ConfirmedBenign`, `TestActivity`, `HandledOutsideMatter`, `NoLongerPresent`, `Other` (note required). Dismiss reasons keep the M5 vocabulary and add `ExperimentalRuleNoise`. Reason codes are enumerations in the contract; free text is only the note.

Roles, taken from the authenticated channel (never from message content, ADR-0015):

| Role | How established | May |
|---|---|---|
| Observer | Any authenticated local user on the read pipe | List and read alerts. No transitions. |
| Operator | The interactive owner of the machine, on the user command pipe | Transitions marked Operator in the table |
| Administrator | An elevated administrator on the admin pipe | All Operator transitions plus the Administrator-only rows |
| System | The service itself | Create (New) and expiry of suppression. Nothing else. |

The role check lives in `Matter.Alerts` (service side). A UI hiding a button is not an authorisation control. A denied attempt is audited with outcome Denied and a reason, and returns `Forbidden` without revealing more than the caller could already read.

## 4. Validation rules applied on every transition

1. The alert exists and the caller may read it (otherwise `NotFound`).
2. `expected_version` equals the stored `row_version` (otherwise `Conflict`).
3. The pair (from, to) is in the table (otherwise `InvalidTransition`, even for administrators).
4. The role is allowed for the pair and the severity (otherwise `Forbidden`).
5. Required reason, note and duration are present, within limits, and sanitised (otherwise `ReasonRequired` or `Invalid`). Note maximum 200 characters so that the audit reason (at most 256) can carry the code plus the note.
6. `request_id` has not been seen (a repeat returns the stored outcome).
7. The actor id comes from the channel and is within the audit actor limit (184 characters, a SID).

Then, in one transaction: update the alert and its seal, insert the transition row, append the audit record (action `alert.transition`, target `alert/{id}#{version}@{seal}`, outcome Succeeded), insert outbox rows. Any failure rolls back everything.

## 5. History

`alert_transition` is the history: from, to, actor id and role, reason code, note, time, boot id and monotonic time, expected and resulting versions, and the audit sequence. It is append-only (trigger), is bounded per alert (default 256 entries; at the limit, new transitions are refused with `HistoryFull` and the alert must be closed or an administrator reopens it with a fresh summary row, so history is never trimmed), and is purged only with its alert by the retention transaction.

## 6. Dedup interaction

A merge is not a transition. A recurrence on a live alert increments counters; on Suppressed it increments `suppressed_occurrences`; on a closed alert inside the dedup window it is counted without changing state; outside the window a new linked alert is created. A rise in severity or confidence on a merge produces a new outbox row (the alert may need renotification) but never changes state.

## 7. Invariants (to be tested)

I-1 State is always one of the eight values (database CHECK plus domain type).
I-2 Every stored transition has an audit record with the same sequence, actor and resulting version.
I-3 At most one live alert per dedup identity.
I-4 `row_version` increases by exactly one per applied transition and never otherwise decreases.
I-5 No sequence of valid transitions leads to a state with no outgoing transition except through retention (every state has an exit).
I-6 System can only produce New and Suppressed-to-Reopened.
I-7 Dismissed and Resolved are always reachable only through the table, with their required reason.
I-8 A transition that fails leaves no change, no audit record of success and no outbox row (a Denied audit record is permitted).

## 8. Test design

An exhaustive table-driven test iterates all 8 by 8 state pairs, 4 roles, three severities and valid and invalid reasons, comparing the result with an independent oracle written separately from the production table. A property test applies random sequences of operations and checks I-1 to I-8 after each step. A concurrency test races transitions on one alert from many threads. Mutation checks remove one table row at a time and one role check at a time and confirm a test fails.

## 9. Open points

- Whether Investigating needs an owner (a claim by one principal). Proposed: not in M6; one analyst per machine is the expected case.
- Whether Escalated does anything beyond marking and delivering once. Proposed: no external action in M6. Escalation to a remote destination is a future delivery feature that requires explicit configuration.
