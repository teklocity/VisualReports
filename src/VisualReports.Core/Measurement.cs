namespace VisualReports.Core;

/// <summary>Physical measurement unit shown by the designer; never changes saved point geometry.</summary>
public enum MeasurementUnit
{
    /// <summary>Inches, 72 points per inch.</summary>
    Inches,
    /// <summary>Millimeters, 25.4 per inch.</summary>
    Millimeters,
    /// <summary>Centimeters, 2.54 per inch.</summary>
    Centimeters,
    /// <summary>Typographical points, the canonical report geometry.</summary>
    Points,
    /// <summary>Legacy Visual Basic twips, 20 per point.</summary>
    Twips
}

/// <summary>Pure, culture-independent physical measurement conversions.</summary>
public static class Measurements
{
    /// <summary>Convert a finite displayed value into physical points.</summary>
    public static double ToPoints(double value, MeasurementUnit unit)
    {
        if (!double.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value));
        return unit switch
        {
            MeasurementUnit.Inches => value * 72d,
            MeasurementUnit.Millimeters => value * 72d / 25.4d,
            MeasurementUnit.Centimeters => value * 72d / 2.54d,
            MeasurementUnit.Points => value,
            MeasurementUnit.Twips => value / 20d,
            _ => throw new ArgumentOutOfRangeException(nameof(unit))
        };
    }

    /// <summary>Convert a finite length from physical points to a display unit.</summary>
    public static double FromPoints(double points, MeasurementUnit unit)
    {
        if (!double.IsFinite(points)) throw new ArgumentOutOfRangeException(nameof(points));
        return unit switch
        {
            MeasurementUnit.Inches => points / 72d,
            MeasurementUnit.Millimeters => points * 25.4d / 72d,
            MeasurementUnit.Centimeters => points * 2.54d / 72d,
            MeasurementUnit.Points => points,
            MeasurementUnit.Twips => points * 20d,
            _ => throw new ArgumentOutOfRangeException(nameof(unit))
        };
    }

    /// <summary>Human-readable abbreviation for a physical unit.</summary>
    public static string Symbol(MeasurementUnit unit) => unit switch
    {
        MeasurementUnit.Inches => "in", MeasurementUnit.Millimeters => "mm",
        MeasurementUnit.Centimeters => "cm", MeasurementUnit.Points => "pt",
        MeasurementUnit.Twips => "twip", _ => throw new ArgumentOutOfRangeException(nameof(unit))
    };
}
