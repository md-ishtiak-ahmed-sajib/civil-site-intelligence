using CivilSite.Api;
using CivilSite.Core;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace CivilSite.Tests;

public sealed class DispatchAndBrandingTests
{
    [Fact]
    public async Task ReportCreation_WritesDispatchAndClaimsOnlyOnce()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<CivilSiteDbContext>().UseSqlite(connection).Options;
        await using var database = new CivilSiteDbContext(options);
        await DatabaseBootstrapper.InitializeAsync(database);
        var repository = new EfReportRepository(database);
        var report = new ReportDocument
        {
            Id = "report-outbox",
            UserId = "user",
            ProjectId = "project",
            Site = new SiteSnapshot(29.7604, -95.3698, 1, "Houston, Texas", DateTimeOffset.UtcNow),
            Status = ReportStatus.Queued,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        };

        await repository.CreateReportAsync(report, default);
        string? dispatchedId = null;
        Assert.True(await repository.DispatchNextReportAsync((id, _) => { dispatchedId = id; return Task.CompletedTask; }, default));
        Assert.Equal(report.Id, dispatchedId);
        Assert.False(await repository.DispatchNextReportAsync((_, _) => Task.CompletedTask, default));
        Assert.True(await repository.ClaimReportAsync(report.Id, false, default));
        Assert.False(await repository.ClaimReportAsync(report.Id, false, default));
        Assert.True(await repository.ClaimReportAsync(report.Id, true, default));

        await repository.SaveOfflineCopyAsync("user", report.Id, "device-a", DateTimeOffset.UtcNow, default);
        var copies = await repository.ListOfflineCopiesAsync("user", default);
        Assert.Single(copies);
        Assert.Equal("device-a", copies[0].DeviceId);
        await repository.DeleteOfflineCopyAsync("user", report.Id, "device-a", default);
        Assert.Empty(await repository.ListOfflineCopiesAsync("user", default));
    }

    [Fact]
    public void LogoValidation_AcceptsPngAndJpegMagicBytes()
    {
        Assert.Equal("image/png", LogoValidation.GetContentType(new byte[] { 0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a }));
        Assert.Equal("image/jpeg", LogoValidation.GetContentType(new byte[] { 0xff, 0xd8, 0xff, 0xdb }));
        Assert.Throws<ArgumentException>(() => LogoValidation.GetContentType("<svg>"u8));
        var png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAusB9Wl2nS8AAAAASUVORK5CYII=");
        Assert.Equal("image/png", LogoValidation.Validate(png));
        var oversized = png.ToArray();
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(oversized.AsSpan(16, 4), 5000);
        Assert.Throws<ArgumentException>(() => LogoValidation.Validate(oversized));
    }
}
