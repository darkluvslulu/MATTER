using System;

namespace Matter.Contracts;

/// <summary>
/// Why a piece of process metadata is or is not present. Absence is always explained: "unknown because access was
/// denied" and "unknown because the process had already exited" are different facts and must not look alike.
/// </summary>
public enum MetadataState
{
    NotRequested = 0,
    Available = 1,
    AccessDenied = 2,
    ProcessExited = 3,
    /// <summary>A process with this id exists but has a different start time: the id was reused.</summary>
    IdentityMismatch = 4,
    /// <summary>No supported mechanism exists on this system or in this build.</summary>
    Unsupported = 5,
    /// <summary>Deliberately not collected because of a policy or limit (size cap, network path, privacy policy).</summary>
    Skipped = 6,
    Failed = 7,
    NotFound = 8,
}

public enum IntegrityLevel
{
    Unknown = 0,
    Untrusted = 1,
    Low = 2,
    Medium = 3,
    MediumPlus = 4,
    High = 5,
    System = 6,
    Protected = 7,
}

public enum SignatureKind
{
    NotChecked = 0,

    /// <summary>
    /// The file has no embedded Authenticode signature. This does not mean unsigned: most Windows system files are
    /// catalog-signed and carry no embedded signature.
    /// </summary>
    NoEmbeddedSignature = 1,

    /// <summary>
    /// An embedded signature certificate was read. The signature, the certificate chain and revocation were NOT
    /// verified, so the publisher is a claim by the file, not a fact.
    /// </summary>
    EmbeddedUnverified = 2,
}

public enum CommandLinePolicy
{
    /// <summary>Default. Command lines are not recorded at all.</summary>
    None = 0,

    /// <summary>Only the length and a SHA-256 of the command line are recorded; never the text.</summary>
    LengthAndHash = 1,
}

public sealed record FileHashInfo
{
    public required MetadataState State { get; init; }

    /// <summary>SHA-256 of the file at the image path at the time it was read. Not a hash of the mapped image.</summary>
    public string? Sha256 { get; init; }

    public long? FileLength { get; init; }
}

public sealed record SignatureInfo
{
    public required MetadataState State { get; init; }

    public SignatureKind Kind { get; init; }

    /// <summary>Subject of the embedded signing certificate. Unverified; see <see cref="SignatureKind.EmbeddedUnverified"/>.</summary>
    public string? PublisherSubject { get; init; }

    /// <summary>Upper-case hex thumbprint of the embedded signing certificate.</summary>
    public string? CertificateThumbprint { get; init; }
}

public sealed record SecurityContextInfo
{
    public required MetadataState State { get; init; }

    public string? UserSid { get; init; }

    public IntegrityLevel Integrity { get; init; }

    public bool? IsElevated { get; init; }

    public int? SessionId { get; init; }
}

public sealed record CommandLineInfo
{
    public required MetadataState State { get; init; }

    public CommandLinePolicy Policy { get; init; }

    public int? Length { get; init; }

    public string? Sha256 { get; init; }
}

/// <summary>
/// Metadata gathered about a process after it was seen starting. Collected asynchronously and best effort: every
/// group reports its own state, so a partial result is explicit rather than silently empty.
/// </summary>
public sealed record ProcessEnrichedPayload : TelemetryPayload
{
    public required MetadataState ImagePathState { get; init; }

    public string? ImagePath { get; init; }

    public required FileHashInfo Hash { get; init; }

    public required SignatureInfo Signature { get; init; }

    public required SecurityContextInfo Security { get; init; }

    public required CommandLineInfo CommandLine { get; init; }
}
