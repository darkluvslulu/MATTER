using System;

namespace Matter.Storage;

/// <summary>One forward-only schema step. Versions start at 1 and must be contiguous.</summary>
public sealed record Migration(int Version, string Description, string Sql)
{
    /// <summary>SHA-256 of the SQL text, recorded when applied so later edits to an applied migration are detected.</summary>
    public string Checksum => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(Sql)));
}
