using System.Collections;
using System.Text;
using VisualReports.Core;

namespace VisualReports.Engine;

/// <summary>Consumes completed immutable pages synchronously. A slow sink applies backpressure to the producer.</summary>
/// <remarks>Called on the report execution thread; implementations must not retain an unbounded queue.</remarks>
public interface IComposedPageSink
{
    /// <summary>Persist or deliver a completed page. Failure aborts the current execution.</summary>
    void WritePage(ComposedPage page);
}

/// <summary>Read-only, indexed access to completed pages for Preview, PDF export and reprinting.</summary>
public interface IComposedPageSource
{
    /// <summary>Number of successfully stored pages.</summary>
    int PageCount { get; }
    /// <summary>Read a single page using zero-based indexing.</summary>
    ComposedPage GetPage(int index);
}

/// <summary>
/// Hybrid output-neutral page storage. Small reports stay in memory; exceeding the
/// configurable memory budget atomically spills existing and subsequent pages to
/// an indexed temporary file. The decoded-page LRU remains bounded by that budget.
/// </summary>
/// <remarks>
/// Own and dispose the store when the Preview closes. Do not share a disposed store
/// with asynchronous printer jobs. Temporary files are marked DeleteOnClose and
/// also deleted explicitly; they are not a durable recovery format.
/// </remarks>
public sealed class HybridPageStore : IComposedPageSink, IComposedPageSource, IDisposable
{
    /// <summary>Default encoded-operation memory budget, excluding the current page being rendered.</summary>
    public const long DefaultMemoryBudgetBytes = 64L * 1024 * 1024;
    /// <summary>Default maximum temporary storage per report; caller may use a smaller limit.</summary>
    public const long DefaultTemporaryStorageLimitBytes = 8L * 1024 * 1024 * 1024;
    private readonly long _maxTemporaryBytes;
    private readonly int _maxInMemoryPages;
    private readonly int _maxCachedPages;
    private readonly object _gate = new();
    private readonly long _budget;
    private readonly List<ComposedPage> _memoryPages = [];
    private readonly List<long> _offsets = [];
    private readonly Dictionary<int, (ComposedPage Page, long Bytes, LinkedListNode<int> Node)> _cache = [];
    private readonly LinkedList<int> _lru = [];
    private FileStream? _file;
    private string? _tempPath;
    private long _retainedBytes;
    private bool _disposed;
    private bool _faulted;
    private bool _usesInstalledFonts;

    /// <summary>Create storage with a strict cache/retained-pages budget.</summary>
    public HybridPageStore(long memoryBudgetBytes = DefaultMemoryBudgetBytes,
        long maxTemporaryStorageBytes = DefaultTemporaryStorageLimitBytes,
        int maxInMemoryPages = 128, int maxCachedPages = 32)
    {
        if (memoryBudgetBytes < 1 || memoryBudgetBytes > 4L * 1024 * 1024 * 1024)
            throw new ArgumentOutOfRangeException(nameof(memoryBudgetBytes));
        if (maxTemporaryStorageBytes < 1 || maxTemporaryStorageBytes > 512L * 1024 * 1024 * 1024)
            throw new ArgumentOutOfRangeException(nameof(maxTemporaryStorageBytes));
        if (maxInMemoryPages < 1 || maxInMemoryPages > 100_000)
            throw new ArgumentOutOfRangeException(nameof(maxInMemoryPages));
        if (maxCachedPages < 1 || maxCachedPages > 10_000)
            throw new ArgumentOutOfRangeException(nameof(maxCachedPages));
        _budget = memoryBudgetBytes;
        _maxTemporaryBytes = maxTemporaryStorageBytes;
        _maxInMemoryPages = maxInMemoryPages;
        _maxCachedPages = maxCachedPages;
    }

    /// <summary>Total successfully persisted pages, regardless of current cache residency.</summary>
    public int PageCount { get { lock (_gate) { EnsureUsable(); return _file is null ? _memoryPages.Count : _offsets.Count; } } }
    /// <summary>Whether this report has spilled to the temporary disk-backed store.</summary>
    public bool IsDiskBacked { get { lock (_gate) { EnsureUsable(); return _file is not null; } } }
    /// <summary>Number of currently retained decoded pages.</summary>
    public int CachedPageCount { get { lock (_gate) { EnsureUsable(); return _file is null ? _memoryPages.Count : _cache.Count; } } }
    /// <summary>Approximate encoded page data retained by the store in managed memory.</summary>
    public long RetainedPageBytes { get { lock (_gate) { EnsureUsable(); return _retainedBytes; } } }
    /// <summary>Whether the report requires installed-font aware output.</summary>
    public bool UsesInstalledFonts { get { lock (_gate) { EnsureUsable(); return _usesInstalledFonts; } } }
    /// <summary>Temporary file path for diagnostic checks; null while in-memory.</summary>
    public string? TemporaryFilePath { get { lock (_gate) { EnsureUsable(); return _tempPath; } } }
    /// <summary>Current temporary file footprint, excluding filesystem metadata.</summary>
    public long TemporaryFileBytes { get { lock (_gate) { EnsureUsable(); return _file?.Length ?? 0; } } }

    /// <inheritdoc/>
    public void WritePage(ComposedPage page)
    {
        ArgumentNullException.ThrowIfNull(page);
        lock (_gate)
        {
            EnsureUsable();
            var estimate = EstimateBytes(page);
            if (_file is null && _memoryPages.Count < _maxInMemoryPages
                && estimate <= _budget - _retainedBytes)
            {
                _memoryPages.Add(page);
                _retainedBytes += estimate;
            }
            else
            {
                try
                {
                    if (_file is null) SpillToDisk();
                    AppendPage(_file!, page, _offsets, _maxTemporaryBytes);
                }
                catch { _faulted = true; throw; }
            }
            _usesInstalledFonts |= page.Operations.OfType<DrawText>().Any(text => text.FontName is not null);
        }
    }

    /// <inheritdoc/>
    public ComposedPage GetPage(int index)
    {
        lock (_gate)
        {
            EnsureUsable();
            var count = _file is null ? _memoryPages.Count : _offsets.Count;
            if (index < 0 || index >= count) throw new ArgumentOutOfRangeException(nameof(index));
            if (_file is null) return _memoryPages[index];
            if (_cache.TryGetValue(index, out var hit))
            {
                _lru.Remove(hit.Node);
                _lru.AddLast(hit.Node);
                return hit.Page;
            }
            var page = PageBinaryCodec.Read(_file, _offsets[index]);
            var size = EstimateBytes(page);
            if (size <= _budget)
            {
                while ((_retainedBytes > _budget - size || _cache.Count >= _maxCachedPages)
                    && _lru.First is { } oldest)
                {
                    _lru.RemoveFirst();
                    _retainedBytes -= _cache[oldest.Value].Bytes;
                    _cache.Remove(oldest.Value);
                }
                var node = _lru.AddLast(index);
                _cache.Add(index, (page, size, node));
                _retainedBytes += size;
            }
            return page;
        }
    }

    /// <summary>Expose a lazy page list compatible with the existing ComposedReport renderers.</summary>
    /// <remarks>Do not dispose this store while a consumer is enumerating its pages.</remarks>
    public ComposedReport AsComposedReport()
    {
        lock (_gate) { EnsureUsable(); return new ComposedReport(new PageList(this)); }
    }

    private void SpillToDisk()
    {
        var path = Path.Combine(Path.GetTempPath(), "VisualReports-" + Guid.NewGuid().ToString("N") + ".pages");
        FileStream? stream = null;
        try
        {
            var options = new FileStreamOptions
            {
                Mode = FileMode.CreateNew,
                Access = FileAccess.ReadWrite,
                Share = FileShare.None,
                BufferSize = 64 * 1024,
                Options = FileOptions.DeleteOnClose | FileOptions.RandomAccess
            };
            // Sensitive report contents must not inherit world-readable /tmp
            // permissions on Unix. Windows uses the current user's temp ACL.
            if (!OperatingSystem.IsWindows())
                options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            stream = new FileStream(path, options);
            var offsets = new List<long>(_memoryPages.Count);
            foreach (var page in _memoryPages) AppendPage(stream, page, offsets, _maxTemporaryBytes);
            _offsets.AddRange(offsets);
            _file = stream;
            _tempPath = path;
            _memoryPages.Clear();
            _retainedBytes = 0;
        }
        catch
        {
            stream?.Dispose();
            try { File.Delete(path); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            throw;
        }
    }

    private static void AppendPage(FileStream stream, ComposedPage page, List<long> offsets,
        long maxTemporaryBytes)
    {
        stream.Position = stream.Length;
        var offset = stream.Position;
        try
        {
            PageBinaryCodec.Write(stream, page);
            if (stream.Length > maxTemporaryBytes)
                throw new IOException("Report exceeds configured temporary page-storage quota.");
            stream.Flush();
            offsets.Add(offset); // commit index only after entire record reaches file
        }
        catch
        {
            stream.SetLength(offset);
            stream.Position = offset;
            throw;
        }
    }

    internal static long EstimateBytes(ComposedPage page)
    {
        long size = 64;
        foreach (var op in page.Operations)
            size = checked(size + (op switch
            {
                DrawText t => 96L + 2L * (t.Text.Length + (t.FontName?.Length ?? 0)),
                DrawPicture p => 96L + p.Data.Content.Length,
                DrawFilledPolygon p => 64L + p.Vertices.Count * 16L,
                _ => 96L
            }));
        return size;
    }

    private void EnsureUsable()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_faulted) throw new InvalidOperationException("The page store failed during a previous write and cannot be reused.");
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            _memoryPages.Clear(); _offsets.Clear(); _cache.Clear(); _lru.Clear();
            _retainedBytes = 0;
            _file?.Dispose(); _file = null;
            if (_tempPath is not null)
            {
                try { File.Delete(_tempPath); } catch (FileNotFoundException) { }
                _tempPath = null;
            }
        }
    }

    private sealed class PageList(HybridPageStore store) : IReadOnlyList<ComposedPage>
    {
        public int Count => store.PageCount;
        public ComposedPage this[int index] => store.GetPage(index);
        public IEnumerator<ComposedPage> GetEnumerator()
        {
            for (var index = 0; index < Count; index++) yield return store.GetPage(index);
        }
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}

/// <summary>Private, bounded, versioned on-disk encoding of output-neutral drawing commands.</summary>
internal static class PageBinaryCodec
{
    private const int Magic = 0x56525031; // VRP1
    private const int MaxRecordBytes = 128 * 1024 * 1024;
    private const int MaxOperations = 2_000_000;
    public static void Write(FileStream stream, ComposedPage page)
    {
        using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
        var start = stream.Position;
        writer.Write(0); // record length updated after successful write
        writer.Write(Magic);
        writer.Write(page.Width); writer.Write(page.Height);
        if (page.Operations.Count > MaxOperations) throw new InvalidDataException("Too many operations on one page.");
        writer.Write(page.Operations.Count);
        foreach (var op in page.Operations)
        {
            switch (op)
            {
                case DrawText t:
                    writer.Write((byte)1); writer.Write(t.Text); writer.Write(t.X); writer.Write(t.BaselineY);
                    writer.Write(t.FontSize); writer.Write(t.Bold); writer.Write(t.Italic);
                    writer.Write((int)t.FontFamily); Color(writer, t.ForeColor);
                    writer.Write(t.FontName is not null); if (t.FontName is not null) writer.Write(t.FontName);
                    writer.Write(t.RotationDegrees);
                    break;
                case DrawLine l:
                    writer.Write((byte)2); writer.Write(l.X1); writer.Write(l.Y1); writer.Write(l.X2);
                    writer.Write(l.Y2); Color(writer, l.Color); writer.Write(l.StrokeWidth); writer.Write((int)l.Style);
                    break;
                case DrawRectangle r:
                    writer.Write((byte)3); writer.Write(r.X); writer.Write(r.Y); writer.Write(r.Width);
                    writer.Write(r.Height); Color(writer, r.BorderColor); writer.Write(r.StrokeWidth); writer.Write((int)r.Style);
                    break;
                case DrawFilledRectangle r:
                    writer.Write((byte)4); writer.Write(r.X); writer.Write(r.Y); writer.Write(r.Width);
                    writer.Write(r.Height); Color(writer, r.Color);
                    break;
                case DrawFilledPolygon p:
                    writer.Write((byte)5); writer.Write(p.Vertices.Count);
                    foreach (var v in p.Vertices) { writer.Write(v.X); writer.Write(v.Y); }
                    Color(writer, p.Color);
                    break;
                case DrawPicture p:
                    writer.Write((byte)6); writer.Write(p.Data.MediaType);
                    writer.Write(p.Data.Content.Length); writer.Write(p.Data.Content.Span);
                    writer.Write(p.X); writer.Write(p.Y); writer.Write(p.Width); writer.Write(p.Height);
                    writer.Write(p.ClipY.HasValue); if (p.ClipY.HasValue) writer.Write(p.ClipY.Value);
                    writer.Write(p.ClipHeight.HasValue); if (p.ClipHeight.HasValue) writer.Write(p.ClipHeight.Value);
                    break;
                default: throw new NotSupportedException("Cannot store draw operation " + op.GetType().Name);
            }
            if (stream.Position - start > MaxRecordBytes) throw new InvalidDataException("Page exceeds temporary storage record limit.");
        }
        writer.Flush();
        var end = stream.Position;
        var length = checked((int)(end - start - sizeof(int)));
        if (length > MaxRecordBytes) throw new InvalidDataException("Page exceeds temporary storage record limit.");
        stream.Position = start;
        writer.Write(length);
        writer.Flush();
        stream.Position = end;
    }

    public static ComposedPage Read(FileStream stream, long offset)
    {
        stream.Position = offset;
        using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
        var length = reader.ReadInt32();
        if (length < 24 || length > MaxRecordBytes || length > stream.Length - stream.Position)
            throw new InvalidDataException("Invalid temporary page record length.");
        var end = checked(stream.Position + length);
        if (reader.ReadInt32() != Magic) throw new InvalidDataException("Unknown temporary page record version.");
        var width = reader.ReadDouble(); var height = reader.ReadDouble();
        var count = reader.ReadInt32();
        if (count < 0 || count > MaxOperations) throw new InvalidDataException("Invalid page operation count.");
        var operations = new DrawOperation[count];
        for (int i = 0; i < count; i++)
        {
            operations[i] = reader.ReadByte() switch
            {
                1 => Text(reader),
                2 => Line(reader),
                3 => Rectangle(reader),
                4 => FilledRectangle(reader),
                5 => Polygon(reader),
                6 => Picture(reader),
                _ => throw new InvalidDataException("Unknown page drawing operation.")
            };
            if (stream.Position > end) throw new InvalidDataException("Page record exceeds encoded length.");
        }
        if (stream.Position != end) throw new InvalidDataException("Trailing or missing page record data.");
        return new ComposedPage(width, height, operations);
    }

    private static DrawText Text(BinaryReader r)
    {
        var text = r.ReadString(); var x = r.ReadDouble(); var y = r.ReadDouble();
        var size = r.ReadDouble(); var bold = r.ReadBoolean(); var italic = r.ReadBoolean();
        var family = (StandardFontFamily)r.ReadInt32(); var color = Color(r);
        var fontName = r.ReadBoolean() ? r.ReadString() : null;
        return new DrawText(text, x, y, size, bold, italic, family, color, fontName, r.ReadDouble());
    }
    private static DrawLine Line(BinaryReader r) => new(r.ReadDouble(), r.ReadDouble(), r.ReadDouble(),
        r.ReadDouble(), Color(r), r.ReadDouble(), (StrokeStyle)r.ReadInt32());
    private static DrawRectangle Rectangle(BinaryReader r) => new(r.ReadDouble(), r.ReadDouble(), r.ReadDouble(),
        r.ReadDouble(), Color(r), r.ReadDouble(), (StrokeStyle)r.ReadInt32());
    private static DrawFilledRectangle FilledRectangle(BinaryReader r) => new(r.ReadDouble(), r.ReadDouble(),
        r.ReadDouble(), r.ReadDouble(), Color(r));
    private static DrawFilledPolygon Polygon(BinaryReader r)
    {
        var count = r.ReadInt32();
        if (count < 3 || count > MaxOperations) throw new InvalidDataException("Invalid polygon vertex count.");
        var vertices = new VectorPoint[count];
        for (var i = 0; i < count; i++) vertices[i] = new VectorPoint(r.ReadDouble(), r.ReadDouble());
        return new DrawFilledPolygon(vertices, Color(r));
    }
    private static DrawPicture Picture(BinaryReader r)
    {
        var media = r.ReadString(); var length = r.ReadInt32();
        if (length < 1 || length > 16 * 1024 * 1024) throw new InvalidDataException("Invalid encoded picture length.");
        var data = new PictureData(r.ReadBytes(length), media);
        var x = r.ReadDouble(); var y = r.ReadDouble(); var width = r.ReadDouble(); var height = r.ReadDouble();
        var clipY = r.ReadBoolean() ? r.ReadDouble() : (double?)null;
        var clipHeight = r.ReadBoolean() ? r.ReadDouble() : (double?)null;
        return new DrawPicture(data, x, y, width, height, clipY, clipHeight);
    }
    private static void Color(BinaryWriter w, RgbColor c) { w.Write(c.R); w.Write(c.G); w.Write(c.B); }
    private static RgbColor Color(BinaryReader r) => new(r.ReadByte(), r.ReadByte(), r.ReadByte());
}
