using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using Matter.Contracts;

namespace Matter.ProcessIntelligence;

public sealed record HashOutcome(MetadataState State, string? Sha256, long? Length);

/// <summary>
/// Hashes an executable file with bounds. It reads only the file the operating system reported as the process image,
/// never follows a network path (which could trigger an outbound authentication attempt), refuses files above a size
/// limit, shares the file with writers so a running program is not disturbed, and honours cancellation. The hash
/// describes the file at that path at read time; it is not a hash of the mapped image.
/// </summary>
public sealed class FileHasher
{
    private readonly long _maxBytes;
    private readonly int _cacheCapacity;
    private readonly object _gate = new();
    private readonly Dictionary<(string Path, long Length, long WriteTicks), string> _cache = [];
    private readonly Queue<(string Path, long Length, long WriteTicks)> _cacheOrder = new();

    public FileHasher(long maxBytes = 256L * 1024 * 1024, int cacheCapacity = 2048)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxBytes, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(cacheCapacity, 0);
        _maxBytes = maxBytes;
        _cacheCapacity = cacheCapacity;
    }

    public long CacheHits { get; private set; }

    public long BytesHashed { get; private set; }

    public HashOutcome Hash(string? path, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(path) || path.Length > 2048 || !Path.IsPathFullyQualified(path))
        {
            return new HashOutcome(MetadataState.Skipped, null, null);
        }

        if (path.StartsWith(@"\\", StringComparison.Ordinal) || path.StartsWith("//", StringComparison.Ordinal))
        {
            return new HashOutcome(MetadataState.Skipped, null, null);
        }

        try
        {
            var info = new FileInfo(path);
            if (!info.Exists)
            {
                return new HashOutcome(MetadataState.NotFound, null, null);
            }

            if (info.Length > _maxBytes)
            {
                return new HashOutcome(MetadataState.Skipped, null, info.Length);
            }

            var key = (path.ToUpperInvariant(), info.Length, info.LastWriteTimeUtc.Ticks);
            lock (_gate)
            {
                if (_cache.TryGetValue(key, out var cached))
                {
                    CacheHits++;
                    return new HashOutcome(MetadataState.Available, cached, info.Length);
                }
            }

            using var stream = new FileStream(path, new FileStreamOptions
            {
                Mode = FileMode.Open,
                Access = FileAccess.Read,
                Share = FileShare.ReadWrite | FileShare.Delete,
                Options = FileOptions.SequentialScan,
                BufferSize = 64 * 1024,
            });
            using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var buffer = new byte[64 * 1024];
            long total = 0;
            int read;
            while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
                total += read;
                if (total > _maxBytes)
                {
                    // The file grew while it was being read.
                    return new HashOutcome(MetadataState.Skipped, null, total);
                }

                sha.AppendData(buffer, 0, read);
            }

            var hex = Convert.ToHexString(sha.GetHashAndReset());
            lock (_gate)
            {
                BytesHashed += total;
                Remember(key, hex);
            }

            return new HashOutcome(MetadataState.Available, hex, total);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return new HashOutcome(MetadataState.NotFound, null, null);
        }
        catch (UnauthorizedAccessException)
        {
            return new HashOutcome(MetadataState.AccessDenied, null, null);
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException or System.Security.SecurityException or ArgumentException)
        {
            return new HashOutcome(MetadataState.Failed, null, null);
        }
    }

    private void Remember((string, long, long) key, string hex)
    {
        if (_cacheCapacity == 0)
        {
            return;
        }

        if (_cache.TryAdd(key, hex))
        {
            _cacheOrder.Enqueue(key);
        }

        while (_cache.Count > _cacheCapacity && _cacheOrder.TryDequeue(out var old))
        {
            _cache.Remove(old);
        }
    }
}
