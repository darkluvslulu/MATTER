# ADR-0015: IPC: named pipes with explicit ACLs

- Status: Accepted (implementation pending)
- Date: 2026-12-09

## Context

UI, agent and service need authenticated, authorised communication; IPC abuse is a named threat.

## Decision

Use a local named pipe created by the service with an explicit DACL (SYSTEM and Administrators full control; interactive users limited to a restricted read/command pipe), PIPE_REJECT_REMOTE_CLIENTS, and a separate admin pipe. Client identity is derived from the connection (impersonation token, client PID verified against process start time), never from message content. Messages are length-prefixed, size-limited, schema-validated and individually authorised per command with default-deny. Commands that change configuration or perform remediation require an authorised principal and are audited.

## Alternatives considered

Localhost gRPC/HTTP (any local process can connect; needs extra auth); COM (heavier, registration surface); shared files (race and tamper risk).

## Consequences and risks

Same-user malware can reach the user pipe; therefore the user pipe cannot trigger privileged changes without a service-side policy check and, for sensitive actions, an elevated administrator channel.
