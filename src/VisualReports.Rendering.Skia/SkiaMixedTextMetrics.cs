using System.Globalization;
using System.Text;
using SkiaSharp;
using VisualReports.Core;
using VisualReports.Engine;

namespace VisualReports.Rendering.Skia;

/// <summary>
/// Experimental per-field installed-font metrics and PDF paint source. Both operations
/// resolve exact locally installed families; no font file travels with a report definition.
/// </summary>
/// <remarks>
/// Simple LTR text only; complex shaping, missing glyphs and missing font families fail
/// explicitly. Font embedding eligibility and output fidelity need platform acceptance.
/// </remarks>
public sealed class SkiaMixedTextMetrics : ITextMetrics, IInstalledFontMetrics, IDisposable, ISkiaFontSource
{
    private readonly Dictionary<(string Name, bool Bold, bool Italic), SKTypeface> _faces = new();
    private bool _disposed;

    /// <summary>Measure with a substitute installed family for the chosen standard PDF face.</summary>
    public double Width(string text, double fontSize, bool bold = false, bool italic = false,
        StandardFontFamily family = StandardFontFamily.Helvetica) =>
        Measure(text, fontSize, bold, italic, StandardName(family));

    /// <summary>Measure text with the specified installed family, never silently substituting.</summary>
    public double InstalledWidth(string text, double fontSize, bool bold, bool italic, string fontName) =>
        Measure(text, fontSize, bold, italic, fontName);

    private double Measure(string text, double fontSize, bool bold, bool italic, string name)
    {
        using var font = NewFont(name, fontSize, bold, italic);
        ValidateText(text, font, name);
        return font.MeasureText(text);
    }

    SKFont ISkiaFontSource.GetFont(DrawText text) =>
        NewFont(text.FontName ?? StandardName(text.FontFamily), text.FontSize, text.Bold, text.Italic);

    void ISkiaFontSource.Validate(DrawText text)
    {
        var name = text.FontName ?? StandardName(text.FontFamily);
        using var font = NewFont(name, text.FontSize, text.Bold, text.Italic);
        ValidateText(text.Text, font, name);
    }

    private SKFont NewFont(string name, double fontSize, bool bold, bool italic)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!double.IsFinite(fontSize) || fontSize <= 0 || fontSize > 200)
            throw new ArgumentOutOfRangeException(nameof(fontSize));
        if (string.IsNullOrWhiteSpace(name) || name.Length > 128)
            throw new ArgumentException("Invalid installed font family.", nameof(name));
        var key = (name, bold, italic);
        if (!_faces.TryGetValue(key, out var face))
        {
            var style = bold ? (italic ? SKFontStyle.BoldItalic : SKFontStyle.Bold) :
                italic ? SKFontStyle.Italic : SKFontStyle.Normal;
            face = SKTypeface.FromFamilyName(name, style)
                ?? throw new NotSupportedException($"Font family '{name}' is not installed.");
            if (!face.FamilyName.Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                face.Dispose();
                throw new NotSupportedException($"Font family '{name}' is unavailable; substitution is prohibited.");
            }
            _faces.Add(key, face);
        }
        return new SKFont(face, (float)fontSize);
    }

    private static void ValidateText(string text, SKFont font, string family)
    {
        ArgumentNullException.ThrowIfNull(text);
        foreach (var scalar in text.EnumerateRunes())
        {
            var category = Rune.GetUnicodeCategory(scalar);
            if (category is UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.NonSpacingMark
                or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark
                or UnicodeCategory.Surrogate or UnicodeCategory.OtherNotAssigned)
                throw new NotSupportedException($"Unsupported glyph shaping/control character U+{scalar.Value:X4}.");
            if (scalar.Value is not (>= 0x20 and <= 0x024F or >= 0x0370 and <= 0x052F
                or >= 0x2000 and <= 0x206F or 0x20AC))
                throw new NotSupportedException($"Glyph U+{scalar.Value:X4} requires a Unicode shaping backend.");
        }
        if (text.Length > 0 && font.GetGlyphs(text).Any(g => g == 0))
            throw new NotSupportedException($"Font '{family}' lacks a required glyph.");
    }

    private static string StandardName(StandardFontFamily family) => family switch
    {
        StandardFontFamily.Helvetica => OperatingSystem.IsWindows() ? "Arial" : "Liberation Sans",
        StandardFontFamily.Times => OperatingSystem.IsWindows() ? "Times New Roman" : "Liberation Serif",
        StandardFontFamily.Courier => OperatingSystem.IsWindows() ? "Courier New" : "Liberation Mono",
        _ => throw new ArgumentOutOfRangeException(nameof(family))
    };

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        foreach (var face in _faces.Values) face.Dispose();
        _faces.Clear();
    }
}
