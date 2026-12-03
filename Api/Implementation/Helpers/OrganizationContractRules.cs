using Implementation.Datas;
using Implementation.DTO.Organizations;
using Implementation.Exceptions;
using Infrustructure.Enums;
using Infrustructure.Models;
using Microsoft.EntityFrameworkCore;

namespace Implementation.Helpers;

public static class OrganizationContractRules
{
    /// <summary>
    /// The single coverage rule used by staff tickets, portal tickets, replies and service requests (M7):
    /// the organization is active and has a Current contract for this project whose dates include today.
    /// </summary>
    public static async Task EnsureProjectCoverageAsync(ApplicationDbContext context, Guid organizationId, Guid projectId)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        var organization = await context.Organizations
            .AsNoTracking()
            .Where(candidate => candidate.Id == organizationId)
            .Select(candidate => new
            {
                candidate.IsActive,
                HasCoverage = candidate.Contracts.Any(contract =>
                    contract.ProjectId == projectId &&
                    contract.Status == OrganizationContractStatus.Current &&
                    contract.StartDate <= today &&
                    contract.EndDate >= today)
            })
            .FirstOrDefaultAsync();

        if (organization == null || !organization.IsActive)
        {
            throw new ForbiddenException("Support is unavailable because this organization is inactive.");
        }

        if (!organization.HasCoverage)
        {
            throw new ForbiddenException("This project has no active support contract today.");
        }
    }

    public static void ValidateDates(DateOnly startDate, DateOnly endDate)
    {
        if (startDate == default || endDate == default)
        {
            throw new BadRequestException("Contract start and end dates are required.");
        }
        if (startDate > endDate)
        {
            throw new BadRequestException("Contract start date must be on or before the end date.");
        }
        if (endDate < DateOnly.FromDateTime(DateTime.UtcNow))
        {
            throw new BadRequestException("A new or renewed contract must end today or later.");
        }
    }

    public static void ValidateDocument(ContractDocumentData document)
    {
        const int maxFileSizeBytes = 10 * 1024 * 1024;
        if (string.IsNullOrWhiteSpace(document.FileName) || Path.GetFileName(document.FileName).Length > 255)
        {
            throw new BadRequestException("Contract file name is invalid or too long.");
        }
        if (document.Content.Length == 0 || document.Content.Length > maxFileSizeBytes)
        {
            throw new BadRequestException("Contract document must be non-empty and no larger than 10 MB.");
        }

        var extension = Path.GetExtension(document.FileName).ToLowerInvariant();
        var isPdf = extension == ".pdf" &&
                    document.ContentType.Equals("application/pdf", StringComparison.OrdinalIgnoreCase) &&
                    document.Content.AsSpan().StartsWith("%PDF-"u8);
        var isPng = extension == ".png" &&
                    document.ContentType.Equals("image/png", StringComparison.OrdinalIgnoreCase) &&
                    document.Content.AsSpan().StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        var isJpeg = (extension == ".jpg" || extension == ".jpeg") &&
                     document.ContentType.Equals("image/jpeg", StringComparison.OrdinalIgnoreCase) &&
                     document.Content.Length >= 3 &&
                     document.Content[0] == 0xFF &&
                     document.Content[1] == 0xD8 &&
                     document.Content[2] == 0xFF;

        if (!isPdf && !isPng && !isJpeg)
        {
            throw new BadRequestException("Upload a valid PDF, PNG, or JPEG contract document.");
        }
    }

    public static OrganizationContract Create(
        Guid organizationId,
        Guid projectId,
        DateOnly startDate,
        DateOnly endDate,
        ContractDocumentData document) =>
        new()
        {
            Id = Guid.NewGuid(),
            OrganizationId = organizationId,
            ProjectId = projectId,
            StartDate = startDate,
            EndDate = endDate,
            DocumentFileName = Path.GetFileName(document.FileName),
            DocumentContentType = document.ContentType,
            DocumentData = document.Content,
            Status = OrganizationContractStatus.Current,
            CreatedAt = DateTime.UtcNow
        };
}
