using System.Globalization;
using System.Text;
using SkiaSharp;
using VisualReports.Engine;
using VisualReports.Core;

namespace VisualReports.Rendering.Skia;

/// <summary>
/// Provisional output-backend text measurement adapter using the same installed typeface used
/// by <see cref="SkiaPdfWriter"/>. No fonts are bundled and no font license is assumed.
/// </summary>
/// <remarks>
/// This limited experiment accepts uncomplicated left-to-right Latin, Greek and Cyrillic runs;
/// shaping-dependent scripts, combining marks and scripts without installed glyphs fail closed.
/// A proper shaping/fallback engine is necessary before production internationalization.
/// </remarks>
public sealed class SkiaTextMetrics : ITextMetrics, IDisposable, ISkiaFontSource
{
    private readonly SKTypeface[] _faces;
    private bool _disposed;

    /// <summary>Choose an installed system font family. A missing family is a hard failure.</summary>
    public SkiaTextMetrics(string? fontFamily = null)
    {
        var requested = fontFamily ?? SKTypeface.Default.FamilyName;
        var styles = new[] { SKFontStyle.Normal, SKFontStyle.Bold, SKFontStyle.Italic, SKFontStyle.BoldItalic };
        var created = new List<SKTypeface>();
        try
        {
            foreach (var style in styles)
            {
                var face = SKTypeface.FromFamilyName(requested, style)
                    ?? throw new NotSupportedException($"Font family '{requested}' is not available.");
                if (!face.FamilyName.Equals(requested, StringComparison.OrdinalIgnoreCase))
                {
                    face.Dispose();
                    throw new NotSupportedException($"Font family '{requested}' is unavailable (fallback was selected).");
                }
                created.Add(face);
            }
            _faces = created.ToArray();
            FamilyName = requested;
        }
        catch { foreach (var item in created) item.Dispose(); throw; }
    }

    /// <summary>The system font family used for both composition and PDF rendering.</summary>
    public string FamilyName { get; }

    /// <summary>Measure simple LTR text with its true Skia typeface advances.</summary>
    public double Width(string text, double fontSize, bool bold = false, bool italic = false,
        StandardFontFamily family = StandardFontFamily.Helvetica)
    {
        if (family != StandardFontFamily.Helvetica)
            throw new NotSupportedException("Experimental Skia renderer does not support per-field standard font overrides; use native PDF preview.");
        Validate(text, fontSize, bold, italic);
        using var font = GetFont(fontSize, bold, italic);
        return font.MeasureText(text);
    }

    internal SKFont GetFont(double size, bool bold, bool italic)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!double.IsFinite(size) || size <= 0 || size > 1000)
            throw new ArgumentOutOfRangeException(nameof(size));
        return new SKFont(_faces[(bold ? 1 : 0) + (italic ? 2 : 0)], (float)size);
    }

    SKFont ISkiaFontSource.GetFont(DrawText text)
    {
        if (text.FontName is not null || text.FontFamily != StandardFontFamily.Helvetica)
            throw new NotSupportedException("Per-field typeface is unsupported by this single-font experiment.");
        return GetFont(text.FontSize, text.Bold, text.Italic);
    }

    void ISkiaFontSource.Validate(DrawText text)
    {
        if (text.FontName is not null || text.FontFamily != StandardFontFamily.Helvetica)
            throw new NotSupportedException("Per-field typeface is unsupported by this single-font experiment.");
        Validate(text.Text, text.FontSize, text.Bold, text.Italic);
    }

    internal void Validate(string text, double fontSize, bool bold, bool italic)
    {
        ArgumentNullException.ThrowIfNull(text);
        using var font = GetFont(fontSize, bold, italic);
        foreach (var scalar in text.EnumerateRunes())
        {
            var point = scalar.Value;
            var category = Rune.GetUnicodeCategory(scalar);
            if (category is UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.NonSpacingMark
                or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark
                or UnicodeCategory.Surrogate or UnicodeCategory.OtherNotAssigned)
                throw new NotSupportedException($"Text contains a character requiring additional shaping or unsupported control: U+{point:X4}.");
            // Intentionally restricted until HarfBuzz shaping, bidirectional layout, and fallback are validated.
            var simple = point is >= 0x20 and <= 0x024F or >= 0x0370 and <= 0x052F
                or >= 0x2000 and <= 0x206F or 0x20AC;
            if (!simple)
                throw new NotSupportedException($"Text character U+{point:X4} is outside the tested simple LTR script subset.");
        }
        if (text.Length > 0 && font.GetGlyphs(text).Any(glyph => glyph == 0))
            throw new NotSupportedException($"Font '{FamilyName}' has missing glyphs for this text run.");
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        foreach (var face in _faces) face.Dispose();
    }
}

/// <summary>Shared Skia font operations for output-neutral composed pages.</summary>
internal interface ISkiaFontSource
{
    SKFont GetFont(DrawText text);
    void Validate(DrawText text);
}
