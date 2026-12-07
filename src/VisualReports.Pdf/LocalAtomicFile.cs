using System.Security.Cryptography;

namespace VisualReports.Pdf;

/// <summary>Transactional write for an ordinary local file. Serialization runs before
/// the destination is touched; a temporary sibling is flushed and renamed over it.</summary>
/// <remarks>This is a local filesystem guarantee, not a cloud-storage-provider transaction.
/// The destination is unchanged when serialization or temporary-file writing fails.</remarks>
public static class LocalAtomicFile
{
    /// <summary>Write full content to a temporary sibling and atomically commit to the destination.</summary>
    public static Task WriteAsync(string path, Func<Stream, Task> write, CancellationToken cancellationToken = default)
        => WriteCoreAsync(path, write, null, cancellationToken);

    private static async Task WriteCoreAsync(string path, Func<Stream, Task> write,
        Func<CancellationToken, Task>? beforeCommit, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(write);
        cancellationToken.ThrowIfCancellationRequested();
        var absolute = Path.GetFullPath(path);
        var folder = Path.GetDirectoryName(absolute)!;
        if (!Directory.Exists(folder)) throw new DirectoryNotFoundException(folder);
        var temporary = Path.Combine(folder, "." + Path.GetFileName(absolute) + "." + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            await using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write,
                FileShare.None, 81920, FileOptions.Asynchronous | FileOptions.WriteThrough))
            {
                await write(stream);
                await stream.FlushAsync(cancellationToken);
                stream.Flush(flushToDisk: true);
            }
            cancellationToken.ThrowIfCancellationRequested();
            if (beforeCommit is not null) await beforeCommit(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            File.Move(temporary, absolute, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }

    /// <summary>Transactional replacement of a fully serialized file.</summary>
    public static Task WriteBytesAsync(string path, ReadOnlyMemory<byte> content,
        CancellationToken cancellationToken = default)
        => WriteAsync(path, stream => stream.WriteAsync(content, cancellationToken).AsTask(), cancellationToken);

    /// <summary>Read a local file's SHA-256 content fingerprint for optimistic external-change detection.</summary>
    /// <remarks>This is not a filesystem lock. It cannot prevent edits between the final check and rename.</remarks>
    public static async Task<byte[]> ReadSha256Async(string path, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        await using var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete,
            81920, FileOptions.Asynchronous | FileOptions.SequentialScan);
        return await SHA256.HashDataAsync(input, cancellationToken);
    }

    /// <summary>Save only if the destination's bytes still match the last version opened or saved.
    /// A changed or deleted destination is preserved and an IOException is raised.</summary>
    /// <remarks>The comparison occurs immediately before commit, but no cross-process lock is held.
    /// This detects normal external edits; it does not provide a race-free compare-and-swap.</remarks>
    public static Task WriteBytesIfUnchangedAsync(string path, ReadOnlyMemory<byte> content,
        ReadOnlyMemory<byte> expectedSha256, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (expectedSha256.Length != SHA256.HashSizeInBytes)
            throw new ArgumentException("Expected a 32-byte SHA-256 fingerprint.", nameof(expectedSha256));
        return WriteCoreAsync(path, stream => stream.WriteAsync(content, cancellationToken).AsTask(),
            async token =>
            {
                byte[] actual;
                try { actual = await ReadSha256Async(path, token); }
                catch (FileNotFoundException ex)
                {
                    throw new IOException("The report file was removed outside Visual Reports. Use Save As to choose a destination.", ex);
                }
                if (!CryptographicOperations.FixedTimeEquals(actual, expectedSha256.Span))
                    throw new IOException("The report file has changed outside Visual Reports. Use Save As to avoid overwriting those changes.");
            }, cancellationToken);
    }
}
