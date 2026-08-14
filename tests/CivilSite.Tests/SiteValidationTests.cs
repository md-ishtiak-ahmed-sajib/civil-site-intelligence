using CivilSite.Core;

namespace CivilSite.Tests;

public sealed class SiteValidationTests
{
    [Theory]
    [InlineData(0.25)]
    [InlineData(0.5)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(5)]
    public void Validate_AcceptsDocumentedRadii(double radius)
    {
        SiteValidation.Validate(new CreateReportRequest(null, 29.7604, -95.3698, radius));
    }

    [Fact]
    public void Validate_RejectsUndocumentedRadius()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SiteValidation.Validate(new CreateReportRequest(null, 29.7604, -95.3698, 3)));
    }

    [Fact]
    public void Validate_DefersCountryEligibilityToAuthoritativeResolver()
    {
        SiteValidation.Validate(new CreateReportRequest(null, 51.5072, -0.1276, 1));
    }

    [Fact]
    public void GeoMath_ProducesReasonableDistance()
    {
        var distance = GeoMath.DistanceMeters(29.7604, -95.3698, 29.7704, -95.3698);
        Assert.InRange(distance, 1_100, 1_125);
    }
}
