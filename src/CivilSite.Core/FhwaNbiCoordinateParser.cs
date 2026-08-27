using System.Globalization;

namespace CivilSite.Core;

public static class FhwaNbiCoordinateParser
{
    public static double? Parse(string? text, bool longitude)
    {
        if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
        {
            return null;
        }

        var limit = longitude ? 180d : 90d;
        if (Math.Abs(value) <= limit)
        {
            return longitude && value > 0 ? -value : value;
        }

        // FHWA LAT_016 and LONG_017 both use packed DDDMMSSss values. Longitude
        // may have three degree digits, but the decimal place remains 1,000,000.
        const double degreeFactor = 1_000_000d;
        var absolute = Math.Abs(value);
        var degrees = Math.Floor(absolute / degreeFactor);
        var remainder = absolute - degrees * degreeFactor;
        var minutes = Math.Floor(remainder / 10_000d);
        var seconds = (remainder - minutes * 10_000d) / 100d;
        if (degrees > limit || minutes >= 60 || seconds >= 60)
        {
            return null;
        }

        var decimalDegrees = degrees + minutes / 60d + seconds / 3600d;
        return longitude ? -decimalDegrees : decimalDegrees * Math.Sign(value);
    }
}
