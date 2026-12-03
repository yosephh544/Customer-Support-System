using Implementation.Datas;
using Implementation.DTO.Common;
using Implementation.DTO.Feedbacks;
using Implementation.Exceptions;
using Implementation.Interfaces.Feedbacks;
using Infrustructure.Enums;
using Infrustructure.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Implementation.Services.Feedbacks;

public class FeedbackService : IFeedbackService
{
    private readonly ApplicationDbContext _dbContext;
    private readonly ILogger<FeedbackService> _logger;

    public FeedbackService(ApplicationDbContext dbContext, ILogger<FeedbackService> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task<PagedResult<FeedbackDto>> GetFeedbacksAsync(FeedbackFilterRequest filter)
    {
        var query = _dbContext.Feedbacks
            .AsNoTracking()
            .Where(f => !f.Remarks.StartsWith("Auto-generated") && !f.Remarks.Contains("positive reception") && !f.Remarks.Contains("positive stakeholder reception"))
            .Include(f => f.ScheduleItem)
                .ThenInclude(si => si.ContactPerson)
            .Include(f => f.ScheduleItem)
                .ThenInclude(si => si.ContactPerson.Organization)
            .Include(f => f.ScheduleItem)
                .ThenInclude(si => si.ContactPerson.Project)
            .Include(f => f.ScheduleItem)
                .ThenInclude(si => si.ContactPerson.ProjectModule)
            .Include(f => f.ScheduleItem)
                .ThenInclude(si => si.AssignedUser)
            .AsQueryable();

        if (filter.ScheduleItemId.HasValue)
        {
            query = query.Where(f => f.ScheduleItemId == filter.ScheduleItemId.Value);
        }

        if (filter.OrganizationId.HasValue)
        {
            query = query.Where(f => f.ScheduleItem.ContactPerson.OrganizationId == filter.OrganizationId.Value);
        }

        if (filter.ProjectId.HasValue)
        {
            query = query.Where(f => f.ScheduleItem.ContactPerson.ProjectId == filter.ProjectId.Value);
        }

        if (filter.ProjectModuleId.HasValue)
        {
            query = query.Where(f => f.ScheduleItem.ContactPerson.ProjectModuleId == filter.ProjectModuleId.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter.AssignedUserId))
        {
            query = query.Where(f => f.ScheduleItem.AssignedUserId == filter.AssignedUserId);
        }

        if (filter.Rating.HasValue)
        {
            query = query.Where(f => f.Rating == filter.Rating.Value);
        }

        if (filter.Priority.HasValue)
        {
            query = query.Where(f => f.Priority == filter.Priority.Value);
        }

        if (filter.Status.HasValue)
        {
            query = query.Where(f => f.Status == filter.Status.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
        {
            var search = filter.SearchTerm.Trim().ToLower();
            query = query.Where(f =>
                f.Remarks.ToLower().Contains(search) ||
                (f.ResolutionNotes != null && f.ResolutionNotes.ToLower().Contains(search)) ||
                (f.ScheduleItem.ContactPerson.FullName != null && f.ScheduleItem.ContactPerson.FullName.ToLower().Contains(search)) ||
                (f.ScheduleItem.ContactPerson.Organization.Name.ToLower().Contains(search)));
        }

        var totalCount = await query.CountAsync();
        var safePageNumber = filter.PageNumber < 1 ? 1 : filter.PageNumber;
        var safePageSize = filter.PageSize < 1 ? 10 : (filter.PageSize > 100 ? 100 : filter.PageSize);

        var items = await query
            .OrderByDescending(f => f.CreatedAt)
            .Skip((safePageNumber - 1) * safePageSize)
            .Take(safePageSize)
            .Select(f => MapToDto(f))
            .ToListAsync();

        return new PagedResult<FeedbackDto>
        {
            Items = items,
            TotalCount = totalCount,
            PageNumber = safePageNumber,
            PageSize = safePageSize
        };
    }

    public async Task<FeedbackDto> GetFeedbackByIdAsync(Guid id)
    {
        var feedback = await _dbContext.Feedbacks
            .AsNoTracking()
            .Include(f => f.ScheduleItem)
                .ThenInclude(si => si.ContactPerson)
                    .ThenInclude(cp => cp.Organization)
            .Include(f => f.ScheduleItem)
                .ThenInclude(si => si.ContactPerson.Project)
            .Include(f => f.ScheduleItem)
                .ThenInclude(si => si.ContactPerson.ProjectModule)
            .Include(f => f.ScheduleItem)
                .ThenInclude(si => si.AssignedUser)
            .FirstOrDefaultAsync(f => f.Id == id);

        if (feedback == null)
        {
            throw new NotFoundException("Feedback", id);
        }

        return MapToDto(feedback);
    }

    public async Task<FeedbackDto?> GetFeedbackByScheduleItemIdAsync(Guid scheduleItemId)
    {
        var feedback = await _dbContext.Feedbacks
            .AsNoTracking()
            .Include(f => f.ScheduleItem)
                .ThenInclude(si => si.ContactPerson)
                    .ThenInclude(cp => cp.Organization)
            .Include(f => f.ScheduleItem)
                .ThenInclude(si => si.ContactPerson.Project)
            .Include(f => f.ScheduleItem)
                .ThenInclude(si => si.ContactPerson.ProjectModule)
            .Include(f => f.ScheduleItem)
                .ThenInclude(si => si.AssignedUser)
            .FirstOrDefaultAsync(f => f.ScheduleItemId == scheduleItemId);

        return feedback == null ? null : MapToDto(feedback);
    }

    public async Task<FeedbackDto> CreateFeedbackAsync(CreateFeedbackDto dto, string actingUserId, bool canManageAny)
    {
        var scheduleItem = await _dbContext.ScheduleItems
            .AsNoTracking()
            .Where(si => si.Id == dto.ScheduleItemId)
            .Select(si => new { si.AssignedUserId, si.Status })
            .FirstOrDefaultAsync();
        if (scheduleItem == null)
        {
            throw new NotFoundException("ScheduleItem", dto.ScheduleItemId);
        }

        // H4: agents record feedback only for touchpoints assigned to them.
        if (!canManageAny && !string.Equals(scheduleItem.AssignedUserId, actingUserId, StringComparison.Ordinal))
        {
            throw new ForbiddenException("You can only record feedback for touchpoints assigned to you.");
        }

        if (scheduleItem.Status == ScheduleItemStatus.Missed && !canManageAny)
        {
            throw new BadRequestException("This touchpoint was missed. Record feedback on its rescheduled touchpoint instead.");
        }

        var existing = await _dbContext.Feedbacks.FirstOrDefaultAsync(f => f.ScheduleItemId == dto.ScheduleItemId);
        if (existing != null && !canManageAny)
        {
            // H4: overwriting a recorded rating is an edit, which needs Feedbacks.Edit (PUT /api/feedbacks/{id}).
            throw new ConflictException("Feedback has already been recorded for this touchpoint.");
        }

        if (existing != null)
        {
            existing.Rating = Math.Clamp(dto.Rating, 1, 5);
            existing.Priority = dto.Priority;
            existing.Status = dto.Status;
            existing.Remarks = dto.Remarks.Trim();
            existing.ResolutionNotes = dto.ResolutionNotes?.Trim();
            if (dto.Status == FeedbackStatus.Resolved || dto.Status == FeedbackStatus.Closed)
            {
                existing.ResolvedAt ??= DateTime.UtcNow;
            }
            else
            {
                existing.ResolvedAt = null;
            }
            existing.UpdatedAt = DateTime.UtcNow;

            await _dbContext.SaveChangesAsync();
            return await GetFeedbackByIdAsync(existing.Id);
        }

        var feedback = new Feedback
        {
            Id = Guid.NewGuid(),
            ScheduleItemId = dto.ScheduleItemId,
            Rating = Math.Clamp(dto.Rating, 1, 5),
            Priority = dto.Priority,
            Status = dto.Status,
            Remarks = dto.Remarks.Trim(),
            ResolutionNotes = dto.ResolutionNotes?.Trim(),
            ResolvedAt = dto.Status == FeedbackStatus.Resolved || dto.Status == FeedbackStatus.Closed ? DateTime.UtcNow : null,
            CreatedAt = DateTime.UtcNow
        };

        _dbContext.Feedbacks.Add(feedback);
        await _dbContext.SaveChangesAsync();

        return await GetFeedbackByIdAsync(feedback.Id);
    }

    public async Task<FeedbackDto> UpdateFeedbackAsync(Guid id, UpdateFeedbackDto dto)
    {
        var feedback = await _dbContext.Feedbacks.FirstOrDefaultAsync(f => f.Id == id);
        if (feedback == null)
        {
            throw new NotFoundException("Feedback", id);
        }

        feedback.Rating = Math.Clamp(dto.Rating, 1, 5);
        feedback.Priority = dto.Priority;
        feedback.Status = dto.Status;
        feedback.Remarks = dto.Remarks.Trim();
        feedback.ResolutionNotes = dto.ResolutionNotes?.Trim();
        if (dto.Status == FeedbackStatus.Resolved || dto.Status == FeedbackStatus.Closed)
        {
            feedback.ResolvedAt ??= DateTime.UtcNow;
        }
        else
        {
            feedback.ResolvedAt = null;
        }
        feedback.UpdatedAt = DateTime.UtcNow;

        await _dbContext.SaveChangesAsync();
        return await GetFeedbackByIdAsync(feedback.Id);
    }

    public async Task<FeedbackAnalyticsDto> GetFeedbackAnalyticsAsync()
    {
        var feedbacks = await _dbContext.Feedbacks
            .AsNoTracking()
            .Where(f => !f.Remarks.StartsWith("Auto-generated") && !f.Remarks.Contains("positive reception") && !f.Remarks.Contains("positive stakeholder reception"))
            .Include(f => f.ScheduleItem)
                .ThenInclude(si => si.ContactPerson)
                    .ThenInclude(cp => cp.Organization)
            .Include(f => f.ScheduleItem)
                .ThenInclude(si => si.ContactPerson.Project)
            .Include(f => f.ScheduleItem)
                .ThenInclude(si => si.ContactPerson.ProjectModule)
            .Include(f => f.ScheduleItem)
                .ThenInclude(si => si.AssignedUser)
            .ToListAsync();

        var ratingDist = new Dictionary<int, int>
        {
            { 5, 0 }, { 4, 0 }, { 3, 0 }, { 2, 0 }, { 1, 0 }
        };

        var priorityDist = new Dictionary<string, int>
        {
            { "Low", 0 }, { "Medium", 0 }, { "High", 0 }, { "Critical", 0 }
        };

        var statusDist = new Dictionary<string, int>
        {
            { "Open", 0 }, { "InProgress", 0 }, { "Resolved", 0 }, { "Closed", 0 }
        };

        if (feedbacks.Count == 0)
        {
            return new FeedbackAnalyticsDto
            {
                AverageRating = 0.0,
                TotalReviews = 0,
                PositivePercentage = 0.0,
                RatingDistribution = ratingDist,
                PriorityDistribution = priorityDist,
                StatusDistribution = statusDist,
                RecentFeedbacks = new List<FeedbackDto>()
            };
        }

        foreach (var f in feedbacks)
        {
            if (ratingDist.ContainsKey(f.Rating))
                ratingDist[f.Rating]++;

            var prioKey = f.Priority.ToString();
            if (priorityDist.ContainsKey(prioKey))
                priorityDist[prioKey]++;

            var statKey = f.Status.ToString();
            if (statusDist.ContainsKey(statKey))
                statusDist[statKey]++;
        }

        var avgRating = Math.Round(feedbacks.Average(f => f.Rating), 1);
        var positiveCount = feedbacks.Count(f => f.Rating >= 4);
        var positivePct = Math.Round((double)positiveCount / feedbacks.Count * 100, 1);

        var recentList = feedbacks
            .OrderByDescending(f => f.CreatedAt)
            .Take(8)
            .Select(MapToDto)
            .ToList();

        return new FeedbackAnalyticsDto
        {
            AverageRating = avgRating,
            TotalReviews = feedbacks.Count,
            PositivePercentage = positivePct,
            RatingDistribution = ratingDist,
            PriorityDistribution = priorityDist,
            StatusDistribution = statusDist,
            RecentFeedbacks = recentList
        };
    }

    private static FeedbackDto MapToDto(Feedback f)
    {
        return new FeedbackDto
        {
            Id = f.Id,
            ScheduleItemId = f.ScheduleItemId,
            Rating = f.Rating,
            Priority = f.Priority,
            Status = f.Status,
            Remarks = f.Remarks,
            ResolutionNotes = f.ResolutionNotes,
            ResolvedAt = f.ResolvedAt,
            CreatedAt = f.CreatedAt,
            UpdatedAt = f.UpdatedAt,
            OrganizationId = f.ScheduleItem?.ContactPerson?.OrganizationId,
            OrganizationName = f.ScheduleItem?.ContactPerson?.Organization?.Name,
            ProjectId = f.ScheduleItem?.ContactPerson?.ProjectId,
            ProjectName = f.ScheduleItem?.ContactPerson?.Project?.Name,
            ProjectModuleId = f.ScheduleItem?.ContactPerson?.ProjectModuleId,
            ModuleName = f.ScheduleItem?.ContactPerson?.ProjectModule?.Name,
            ContactPersonName = f.ScheduleItem?.ContactPerson?.FullName,
            ContactPersonPhone = f.ScheduleItem?.ContactPerson?.Phone,
            ContactPersonEmail = f.ScheduleItem?.ContactPerson?.Email,
            ContactPersonJobTitle = f.ScheduleItem?.ContactPerson?.JobTitle,
            AssignedUserId = f.ScheduleItem?.AssignedUserId,
            AssignedUserFullName = f.ScheduleItem?.AssignedUser?.FullName,
            AssignedUserEmail = f.ScheduleItem?.AssignedUser?.Email,
            ScheduledDate = f.ScheduleItem?.ScheduledDate
        };
    }
}
