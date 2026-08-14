namespace CivilSite.Core;

public static class SiteValidation
{
    private static readonly double[] AllowedRadii = [0.25, 0.5, 1, 2, 5];

    public static void Validate(CreateReportRequest request)
    {
        ValidateCoordinates(request.Latitude, request.Longitude);

        if (!AllowedRadii.Any(radius => Math.Abs(radius - request.RadiusMiles) < 0.0001))
        {
            throw new ArgumentOutOfRangeException(nameof(request.RadiusMiles), "Radius must be 0.25, 0.5, 1, 2, or 5 miles.");
        }

        // Authoritative U.S. eligibility is resolved asynchronously with the Census
        // geocoder before a report is queued. Bounding boxes are not sufficient because
        // they accept portions of Canada and Mexico.
    }

    public static void ValidateCoordinates(double latitude, double longitude)
    {
        if (latitude is < -90 or > 90)
        {
            throw new ArgumentOutOfRangeException(nameof(latitude), "Latitude must be between -90 and 90.");
        }

        if (longitude is < -180 or > 180)
        {
            throw new ArgumentOutOfRangeException(nameof(longitude), "Longitude must be between -180 and 180.");
        }
    }

    public static bool IsLikelyUnitedStates(double latitude, double longitude)
    {
        var continental = latitude is >= 24 and <= 50 && longitude is >= -125 and <= -66;
        var alaska = latitude is >= 51 and <= 72 && longitude is >= -180 and <= -129;
        var hawaii = latitude is >= 18 and <= 23 && longitude is >= -161 and <= -154;
        var territories = latitude is >= 13 and <= 22 && longitude is >= -68 and <= -64
            || latitude is >= 13 and <= 21 && longitude is >= 144 and <= 146
            || latitude is >= -15 and <= -10 && longitude is >= -172 and <= -168;
        return continental || alaska || hawaii || territories;
    }
}

public static class GeoMath
{
    private const double EarthRadiusMeters = 6_371_008.8;

    public static double DistanceMeters(double latitude1, double longitude1, double latitude2, double longitude2)
    {
        var lat1 = DegreesToRadians(latitude1);
        var lat2 = DegreesToRadians(latitude2);
        var deltaLat = DegreesToRadians(latitude2 - latitude1);
        var deltaLon = DegreesToRadians(longitude2 - longitude1);
        var a = Math.Sin(deltaLat / 2) * Math.Sin(deltaLat / 2)
            + Math.Cos(lat1) * Math.Cos(lat2) * Math.Sin(deltaLon / 2) * Math.Sin(deltaLon / 2);
        return EarthRadiusMeters * 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
    }

    public static (double Latitude, double Longitude) Offset(double latitude, double longitude, double eastMeters, double northMeters)
    {
        var latitudeOffset = northMeters / 111_320d;
        var longitudeOffset = eastMeters / (111_320d * Math.Cos(DegreesToRadians(latitude)));
        return (latitude + latitudeOffset, longitude + longitudeOffset);
    }

    public static (double West, double South, double East, double North) BoundingBox(SiteSnapshot site)
    {
        var meters = site.RadiusMiles * 1609.344;
        var southWest = Offset(site.Latitude, site.Longitude, -meters, -meters);
        var northEast = Offset(site.Latitude, site.Longitude, meters, meters);
        return (southWest.Longitude, southWest.Latitude, northEast.Longitude, northEast.Latitude);
    }

    private static double DegreesToRadians(double degrees) => degrees * Math.PI / 180d;
}
