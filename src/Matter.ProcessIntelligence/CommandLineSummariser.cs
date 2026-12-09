using System;
using System.Security.Cryptography;
using System.Text;
using Matter.Contracts;

namespace Matter.ProcessIntelligence;

/// <summary>
/// Applies the command-line privacy policy. Under every policy the command-line text itself is never recorded: the
/// most that leaves this class is a length and a hash. The default policy records nothing.
/// </summary>
public static class CommandLineSummariser
{
    /// <summary>The Windows limit for a command line is 32,767 characters; anything longer is refused rather than truncated.</summary>
    public const int MaxCommandLineLength = 32768;

    public static CommandLineInfo Summarise(string? commandLine, CommandLinePolicy policy)
    {
        if (policy == CommandLinePolicy.None)
        {
            return new CommandLineInfo { State = MetadataState.NotRequested, Policy = CommandLinePolicy.None };
        }

        if (commandLine is null)
        {
            return new CommandLineInfo { State = MetadataState.Unsupported, Policy = policy };
        }

        if (commandLine.Length > MaxCommandLineLength)
        {
            return new CommandLineInfo { State = MetadataState.Skipped, Policy = policy };
        }

        return new CommandLineInfo
        {
            State = MetadataState.Available,
            Policy = policy,
            Length = commandLine.Length,
            Sha256 = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(commandLine))),
        };
    }
}
