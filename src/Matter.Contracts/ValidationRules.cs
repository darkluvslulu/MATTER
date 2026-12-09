using System.Text.RegularExpressions;

namespace Matter.Contracts;

/// <summary>Shared, internal validation primitives so every contract applies identical rules.</summary>
internal static partial class ValidationRules
{
    /// <summary>Dotted lowercase name, e.g. <c>process.start</c>. Uses <c>\z</c> because <c>$</c> accepts a trailing newline.</summary>
    [GeneratedRegex(@"^[a-z][a-z0-9_]*(\.[a-z][a-z0-9_]*)+\z", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    internal static partial Regex DottedName();

    [GeneratedRegex(@"^[a-z][a-z0-9_]*\z", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    internal static partial Regex SimpleName();

    internal static bool HasControlCharacters(string value)
    {
        foreach (var ch in value)
        {
            if (char.IsControl(ch))
            {
                return true;
            }
        }

        return false;
    }
}
