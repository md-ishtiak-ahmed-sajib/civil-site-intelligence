using System.Security.Cryptography;
using System.Text;

namespace CivilSite.Core;

public sealed class ReportService(
    IReportRepository repository,
    QuotaService quotaService,
    IClock clock,
    IUnitedStatesLocationResolver locationResolver)
{
    public async Task<ReportDocument> CreateAsync(
        string userId,
        CreateReportRequest request,
        CancellationToken cancellationToken,
        string? idempotencyKey = null,
        string idempotencyScope = "report")
    {
        SiteValidation.Validate(request);
        var geography = await locationResolver.ResolveAsync(request.Latitude, request.Longitude, cancellationToken);
        if (geography is null)
        {
            throw new OutsideUnitedStatesException("Civil Site Intelligence accepts locations within the United States and supported U.S. territories only.");
        }
        var reportId = CreateReportId(userId, idempotencyScope, idempotencyKey);
        if (idempotencyKey is not null)
        {
            var existing = await repository.GetReportForProcessingAsync(reportId, cancellationToken);
            if (existing is not null)
            {
                if (existing.UserId != userId) throw new InvalidOperationException("Idempotency key collision.");
                return existing;
            }
        }
        await quotaService.EnsureReportAllowanceAsync(userId, cancellationToken);

        var projectId = request.ProjectId;
        if (string.IsNullOrWhiteSpace(projectId))
        {
            var projects = await repository.ListProjectsAsync(userId, cancellationToken);
            var quickProject = projects.FirstOrDefault(project => project.Name == "Quick reports");
            if (quickProject is null)
            {
                await quotaService.EnsureProjectAllowanceAsync(userId, cancellationToken);
                quickProject = await repository.CreateProjectAsync(new ProjectDocument
                {
                    Id = Guid.NewGuid().ToString("n"),
                    UserId = userId,
                    Name = "Quick reports",
                    CreatedAt = clock.UtcNow,
                    UpdatedAt = clock.UtcNow
                }, cancellationToken);
            }

            projectId = quickProject.Id;
        }
        else if (await repository.GetProjectAsync(userId, projectId, cancellationToken) is null)
        {
            throw new KeyNotFoundException("Project not found.");
        }

        var now = clock.UtcNow;
        var report = new ReportDocument
        {
            Id = reportId,
            UserId = userId,
            ProjectId = projectId,
            Site = new SiteSnapshot(request.Latitude, request.Longitude, request.RadiusMiles, request.NormalizedAddress, now, geography),
            Status = ReportStatus.Queued,
            CreatedAt = now,
            UpdatedAt = now
        };

        return await repository.CreateReportAsync(report, cancellationToken);
    }

    private static string CreateReportId(string userId, string scope, string? idempotencyKey)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey)) return Guid.NewGuid().ToString("n");
        var normalized = idempotencyKey.Trim();
        if (normalized.Length > 128) throw new ArgumentException("Idempotency-Key cannot exceed 128 characters.");
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{userId}\n{scope}\n{normalized}"))).ToLowerInvariant()[..32];
    }

    public async Task<ProjectDocument> CreateProjectAsync(string userId, string name, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 80)
        {
            throw new ArgumentException("Project name must contain 1 to 80 characters.", nameof(name));
        }

        await quotaService.EnsureProjectAllowanceAsync(userId, cancellationToken);
        var now = clock.UtcNow;
        return await repository.CreateProjectAsync(new ProjectDocument
        {
            Id = Guid.NewGuid().ToString("n"),
            UserId = userId,
            Name = name.Trim(),
            CreatedAt = now,
            UpdatedAt = now
        }, cancellationToken);
    }

    public async Task<ProjectDocument?> UpdateProjectAsync(string userId, string projectId, string name, CancellationToken cancellationToken)
    {
        ValidateProjectName(name);
        return await repository.UpdateProjectAsync(userId, projectId, name.Trim(), clock.UtcNow, cancellationToken);
    }

    private static void ValidateProjectName(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 80)
            throw new ArgumentException("Project name must contain 1 to 80 characters.", nameof(name));
    }
}
