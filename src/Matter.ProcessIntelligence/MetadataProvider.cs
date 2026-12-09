using System;
using System.Threading;
using Matter.Contracts;

namespace Matter.ProcessIntelligence;

/// <summary>What could be learned about a live process through one handle.</summary>
public sealed record ProcessProbe
{
    public required MetadataState State { get; init; }

    public string? ImagePath { get; init; }

    public SecurityContextInfo? Security { get; init; }
}

/// <summary>
/// Looks at a process identity. The implementation must confirm the start time of the process it opened equals the
/// identity's, so a reused process id is reported as <see cref="MetadataState.IdentityMismatch"/> and never described
/// as the original process. Must not throw for inaccessible or exited processes.
/// </summary>
public interface IProcessInspector
{
    ProcessProbe Probe(ProcessIdentity identity);
}

/// <summary>Reads signature information from a file. Implementations must not execute or load the file.</summary>
public interface ISignatureReader
{
    SignatureInfo Read(string imagePath, CancellationToken cancellationToken);
}

/// <summary>Reads a command line. Only consulted when the command-line policy is not None.</summary>
public interface ICommandLineSource
{
    string? TryRead(ProcessIdentity identity);
}

public sealed class UnsupportedSignatureReader : ISignatureReader
{
    public SignatureInfo Read(string imagePath, CancellationToken cancellationToken) =>
        new() { State = MetadataState.Unsupported };
}

public sealed record EnrichmentRequest(ProcessIdentity Identity, string? ReportedImagePath);

public sealed record EnrichmentOptions
{
    public int QueueCapacity { get; init; } = 512;

    public CommandLinePolicy CommandLinePolicy { get; init; }

    /// <summary>At or above this ingest pressure, expensive work (hashing, signature reading) is skipped.</summary>
    public double ShedExpensiveWorkAtPressure { get; init; } = 0.8;
}

/// <summary>
/// Gathers metadata for a process. Collection is cheap-first: identity and security context come from the process
/// handle, and file content is read only when the system is not under pressure. Never throws for process-specific
/// failure; the outcome is recorded as a state.
/// </summary>
public sealed class ProcessMetadataProvider
{
    private readonly IProcessInspector _inspector;
    private readonly FileHasher _hasher;
    private readonly ISignatureReader _signatures;
    private readonly ICommandLineSource? _commandLines;
    private readonly CommandLinePolicy _policy;

    public ProcessMetadataProvider(
        IProcessInspector inspector,
        FileHasher hasher,
        ISignatureReader? signatures = null,
        ICommandLineSource? commandLines = null,
        CommandLinePolicy commandLinePolicy = CommandLinePolicy.None)
    {
        ArgumentNullException.ThrowIfNull(inspector);
        ArgumentNullException.ThrowIfNull(hasher);
        _inspector = inspector;
        _hasher = hasher;
        _signatures = signatures ?? new UnsupportedSignatureReader();
        _commandLines = commandLines;
        _policy = commandLinePolicy;
    }

    public ProcessEnrichedPayload Collect(EnrichmentRequest request, bool includeFileContent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var probe = _inspector.Probe(request.Identity);

        if (probe.State is not MetadataState.Available)
        {
            // The process is gone, inaccessible or no longer the same process. Do not read anything on its behalf.
            return new ProcessEnrichedPayload
            {
                ImagePathState = probe.State,
                Hash = new FileHashInfo { State = probe.State },
                Signature = new SignatureInfo { State = probe.State },
                Security = new SecurityContextInfo { State = probe.State },
                CommandLine = CommandLineSummariser.Summarise(null, CommandLinePolicy.None) with { Policy = _policy, State = _policy == CommandLinePolicy.None ? MetadataState.NotRequested : probe.State },
            };
        }

        var path = probe.ImagePath;
        var pathState = path is null ? MetadataState.AccessDenied : MetadataState.Available;
        FileHashInfo hash;
        SignatureInfo signature;
        if (path is null)
        {
            hash = new FileHashInfo { State = MetadataState.Unsupported };
            signature = new SignatureInfo { State = MetadataState.Unsupported };
        }
        else if (!includeFileContent)
        {
            hash = new FileHashInfo { State = MetadataState.Skipped };
            signature = new SignatureInfo { State = MetadataState.Skipped };
        }
        else
        {
            var h = _hasher.Hash(path, cancellationToken);
            hash = new FileHashInfo { State = h.State, Sha256 = h.Sha256, FileLength = h.State == MetadataState.Available ? h.Length : null };
            signature = h.State == MetadataState.Available
                ? _signatures.Read(path, cancellationToken)
                : new SignatureInfo { State = MetadataState.Skipped };
        }

        var commandLine = _policy == CommandLinePolicy.None
            ? CommandLineSummariser.Summarise(null, CommandLinePolicy.None)
            : CommandLineSummariser.Summarise(_commandLines?.TryRead(request.Identity), _policy);

        return new ProcessEnrichedPayload
        {
            ImagePathState = pathState,
            ImagePath = path,
            Hash = hash,
            Signature = signature,
            Security = probe.Security ?? new SecurityContextInfo { State = MetadataState.Unsupported },
            CommandLine = commandLine,
        };
    }
}
