namespace VisualReports.Core;

/// <summary>How an image is positioned inside its field rectangle without changing pagination.</summary>
public enum PictureFit
{
    /// <summary>Preserve the aspect ratio and display the full image, centered.</summary>
    Contain,
    /// <summary>Fill the field, stretching without preserving aspect ratio.</summary>
    Stretch
}

/// <summary>Value supplied by application code for a picture field during report execution.</summary>
/// <remarks>The engine does not access files, networks, or image libraries. Bytes are copied
/// on creation so the caller cannot mutate a previously supplied picture accidentally.
/// Initial PDF support: JPEG (8-bit RGB) and PNG (8-bit RGB, non-interlaced).</remarks>
public sealed class PictureData
{
    private readonly byte[] _content;
    /// <summary>Create an image value from supported encoded image bytes and an explicit media type.</summary>
    public PictureData(ReadOnlySpan<byte> bytes, string mediaType)
    {
        if (bytes.IsEmpty || bytes.Length > 16 * 1024 * 1024)
            throw new ArgumentException("Picture data must contain 1 byte to 16 MiB.", nameof(bytes));
        if (mediaType is not ("image/png" or "image/jpeg"))
            throw new NotSupportedException("Pictures currently require image/png or image/jpeg.");
        _content = bytes.ToArray();
        MediaType = mediaType;
    }
    /// <summary>Media type describing the encoded contents.</summary>
    public string MediaType { get; }
    /// <summary>Immutable encoded bytes for rendering.</summary>
    public ReadOnlyMemory<byte> Content => _content;
}
