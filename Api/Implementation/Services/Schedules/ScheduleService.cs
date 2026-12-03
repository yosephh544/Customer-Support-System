using System.Globalization;
using Implementation.Datas;
using Implementation.DTO.Common;
using Implementation.DTO.Schedules;
using Implementation.Exceptions;
using Implementation.Helpers;
using Implementation.Interfaces.Configuration;
using Implementation.Interfaces.Notifications;
using Implementation.Interfaces.Schedules;
using Infrustructure.Enums;
using Infrustructure.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Implementation.Services.Schedules;

public class ScheduleService : IScheduleService
{
    private static readonly SemaphoreSlim RescheduleLock = new(1, 1);

    private readonly ApplicationDbContext _dbContext;
    private readonly ILogger<ScheduleService> _logger;
    private readonly INotificationService _notificationService;
    private readonly IConfigurationService _configurationService;

    public ScheduleService(
        ApplicationDbContext dbContext,
        ILogger<ScheduleService> logger,
        INotificationService notificationService,
        IConfigurationService configurationService)
    {
        _dbContext = dbContext;
        _logger = logger;
        _notificationService = notificationService;
        _configurationService = configurationService;
    }

    #region Weekly Schedule

    public async Task<PagedResult<WeeklyScheduleSummaryDto>> GetSchedulesAsync(ScheduleFilterRequest filter)
    {
        var query = _dbContext.WeeklySchedules
            .AsNoTracking()
            .Include(ws => ws.ScheduleItems)
            .AsQueryable();

        if (filter.Year.HasValue)
        {
            query = query.Where(ws => ws.Year == filter.Year.Value);
        }

        if (filter.WeekNumber.HasValue)
        {
            query = query.Where(ws => ws.WeekNumber == filter.WeekNumber.Value);
        }

        if (filter.Status.HasValue)
        {
            query = query.Where(ws => ws.Status == filter.Status.Value);
        }

        // Sorting
        query = filter.SortBy?.ToLower() switch
        {
            "year" => filter.IsDescending ? query.OrderByDescending(ws => ws.Year).ThenByDescending(ws => ws.WeekNumber) : query.OrderBy(ws => ws.Year).ThenBy(ws => ws.WeekNumber),
            "weeknumber" => filter.IsDescending ? query.OrderByDescending(ws => ws.WeekNumber) : query.OrderBy(ws => ws.WeekNumber),
            "status" => filter.IsDescending ? query.OrderByDescending(ws => ws.Status) : query.OrderBy(ws => ws.Status),
            "startdate" => filter.IsDescending ? query.OrderByDescending(ws => ws.WeekStartDate) : query.OrderBy(ws => ws.WeekStartDate),
            _ => query.OrderByDescending(ws => ws.Year).ThenByDescending(ws => ws.WeekNumber)
        };

        var safePageNumber = filter.PageNumber < 1 ? 1 : filter.PageNumber;
        var safePageSize = filter.PageSize < 1 ? 10 : (filter.PageSize > 100 ? 100 : filter.PageSize);

        var totalCount = await query.CountAsync();
        var pagedItems = await query
            .Skip((safePageNumber - 1) * safePageSize)
            .Take(safePageSize)
            .Select(ws => new WeeklyScheduleSummaryDto
            {
                Id = ws.Id,
                WeekStartDate = ws.WeekStartDate,
                WeekEndDate = ws.WeekEndDate,
                WeekNumber = ws.WeekNumber,
                Year = ws.Year,
                Status = ws.Status,
                Notes = ws.Notes,
                TotalItems = ws.ScheduleItems.Count,
                PendingItems = ws.ScheduleItems.Count(i => i.Status == ScheduleItemStatus.Pending),
                CompletedItems = ws.ScheduleItems.Count(i => i.Status == ScheduleItemStatus.Completed),
                SkippedItems = ws.ScheduleItems.Count(i => i.Status == ScheduleItemStatus.Skipped),
                MissedItems = ws.ScheduleItems.Count(i => i.Status == ScheduleItemStatus.Missed),
                CreatedAt = ws.CreatedAt,
                UpdatedAt = ws.UpdatedAt
            })
            .ToListAsync();

        return new PagedResult<WeeklyScheduleSummaryDto>
        {
            Items = pagedItems,
            TotalCount = totalCount,
            PageNumber = safePageNumber,
            PageSize = safePageSize
        };
    }

    public async Task<WeeklyScheduleDetailsDto> GetScheduleByIdAsync(Guid id)
    {
        var ws = await _dbContext.WeeklySchedules
            .AsNoTracking()
            .Include(s => s.ScheduleItems)
                .ThenInclude(i => i.AssignedUser)
            .Include(s => s.ScheduleItems)
                .ThenInclude(i => i.ContactPerson)
                    .ThenInclude(cp => cp.Organization)
            .Include(s => s.ScheduleItems)
                .ThenInclude(i => i.ContactPerson)
                    .ThenInclude(cp => cp.Project)
            .Include(s => s.ScheduleItems)
                .ThenInclude(i => i.ContactPerson)
                    .ThenInclude(cp => cp.ProjectModule)
            .FirstOrDefaultAsync(s => s.Id == id);

        if (ws == null)
        {
            throw new NotFoundException("WeeklySchedule", id);
        }

        return MapToDetailsDto(ws);
    }

    public async Task<WeeklyScheduleDetailsDto> GetCurrentWeekScheduleAsync()
    {
        var today = (await LocalNowAsync()).Date;
        var (weekStart, _, weekNum, year) = ComputeWeekRange(today);

        var ws = await _dbContext.WeeklySchedules
            .AsNoTracking()
            .Include(s => s.ScheduleItems)
                .ThenInclude(i => i.AssignedUser)
            .Include(s => s.ScheduleItems)
                .ThenInclude(i => i.ContactPerson)
                    .ThenInclude(cp => cp.Organization)
            .Include(s => s.ScheduleItems)
                .ThenInclude(i => i.ContactPerson)
                    .ThenInclude(cp => cp.Project)
            .Include(s => s.ScheduleItems)
                .ThenInclude(i => i.ContactPerson)
                    .ThenInclude(cp => cp.ProjectModule)
            .OrderByDescending(s => s.WeekStartDate)
            .FirstOrDefaultAsync(s => (today >= s.WeekStartDate.Date && today <= s.WeekEndDate.Date) || (s.Year == year && s.WeekNumber == weekNum));

        if (ws == null)
        {
            // Fallback to the latest available schedule
            ws = await _dbContext.WeeklySchedules
                .AsNoTracking()
                .Include(s => s.ScheduleItems)
                    .ThenInclude(i => i.AssignedUser)
                .Include(s => s.ScheduleItems)
                    .ThenInclude(i => i.ContactPerson)
                        .ThenInclude(cp => cp.Organization)
                .Include(s => s.ScheduleItems)
                    .ThenInclude(i => i.ContactPerson)
                        .ThenInclude(cp => cp.Project)
                .Include(s => s.ScheduleItems)
                    .ThenInclude(i => i.ContactPerson)
                        .ThenInclude(cp => cp.ProjectModule)
                .OrderByDescending(s => s.WeekStartDate)
                .FirstOrDefaultAsync();
        }

        if (ws == null)
        {
            throw new NotFoundException($"No schedule found for the current week (Year {year}, Week {weekNum}).");
        }

        return MapToDetailsDto(ws);
    }

    public async Task<WeeklyScheduleDetailsDto> CreateScheduleAsync(CreateWeeklyScheduleDto dto)
    {
        DateTime startDate;
        DateTime endDate;
        int weekNumber;
        int year;

        var cal = CultureInfo.InvariantCulture.Calendar;

        if (dto.WeekStartDate.HasValue && dto.WeekEndDate.HasValue)
        {
            // Custom plan duration (some days or custom period)
            startDate = dto.WeekStartDate.Value.Date;
            endDate = dto.WeekEndDate.Value.Date.AddHours(23).AddMinutes(59).AddSeconds(59);

            if (endDate < startDate)
            {
                throw new BadRequestException("Cycle end date cannot be earlier than start date.");
            }

            weekNumber = cal.GetWeekOfYear(startDate, CalendarWeekRule.FirstFourDayWeek, DayOfWeek.Monday);
            year = startDate.Year;
        }
        else if (dto.WeekStartDate.HasValue)
        {
            // Standard weekly plan starting on chosen date
            startDate = dto.WeekStartDate.Value.Date;
            endDate = startDate.AddDays(6).Date.AddHours(23).AddMinutes(59).AddSeconds(59);
            weekNumber = cal.GetWeekOfYear(startDate, CalendarWeekRule.FirstFourDayWeek, DayOfWeek.Monday);
            year = startDate.Year;
        }
        else if (dto.Year.HasValue && dto.WeekNumber.HasValue)
        {
            year = dto.Year.Value;
            weekNumber = dto.WeekNumber.Value;
            startDate = FirstDateOfWeekISO8601(year, weekNumber);
            endDate = startDate.AddDays(6).Date.AddHours(23).AddMinutes(59).AddSeconds(59);
        }
        else
        {
            (startDate, endDate, weekNumber, year) = ComputeWeekRange(await LocalNowAsync());
        }

        // Check for duplicate schedule covering the exact same date range
        var exactDuplicate = await _dbContext.WeeklySchedules
            .AnyAsync(ws => ws.WeekStartDate.Date == startDate.Date && ws.WeekEndDate.Date == endDate.Date);

        if (exactDuplicate)
        {
            throw new BadRequestException($"A schedule cycle from {startDate:MMM dd, yyyy} to {endDate:MMM dd, yyyy} already exists.");
        }

        var schedule = new WeeklySchedule
        {
            Id = Guid.NewGuid(),
            WeekStartDate = startDate,
            WeekEndDate = endDate,
            WeekNumber = weekNumber,
            Year = year,
            Status = dto.Status,
            Notes = dto.Notes?.Trim(),
            CreatedAt = DateTime.UtcNow
        };

        _dbContext.WeeklySchedules.Add(schedule);
        await _dbContext.SaveChangesAsync();

        _logger.LogInformation("Created WeeklySchedule {Id} ({StartDate:yyyy-MM-dd} to {EndDate:yyyy-MM-dd}) for Year {Year}, Week {Week}", schedule.Id, startDate, endDate, year, weekNumber);

        return await GetScheduleByIdAsync(schedule.Id);
    }

    public async Task<WeeklyScheduleDetailsDto> UpdateScheduleAsync(Guid id, UpdateWeeklyScheduleDto dto)
    {
        var schedule = await _dbContext.WeeklySchedules.FirstOrDefaultAsync(ws => ws.Id == id);
        if (schedule == null)
        {
            throw new NotFoundException("WeeklySchedule", id);
        }

        if (dto.WeekStartDate.HasValue)
        {
            DateTime start = dto.WeekStartDate.Value.Date;
            DateTime end = dto.WeekEndDate?.Date.AddHours(23).AddMinutes(59).AddSeconds(59)
                           ?? start.AddDays(6).Date.AddHours(23).AddMinutes(59).AddSeconds(59);

            if (end < start)
            {
                throw new BadRequestException("Cycle end date cannot be earlier than start date.");
            }

            var cal = CultureInfo.InvariantCulture.Calendar;
            schedule.WeekStartDate = start;
            schedule.WeekEndDate = end;
            schedule.WeekNumber = cal.GetWeekOfYear(start, CalendarWeekRule.FirstFourDayWeek, DayOfWeek.Monday);
            schedule.Year = start.Year;
        }

        schedule.Status = dto.Status;
        if (dto.Notes != null)
        {
            schedule.Notes = dto.Notes.Trim();
        }
        schedule.UpdatedAt = DateTime.UtcNow;

        await _dbContext.SaveChangesAsync();

        _logger.LogInformation("Updated WeeklySchedule {Id}", id);

        return await GetScheduleByIdAsync(schedule.Id);
    }

    public async Task DeleteScheduleAsync(Guid id)
    {
        var schedule = await _dbContext.WeeklySchedules
            .Include(ws => ws.ScheduleItems)
            .FirstOrDefaultAsync(ws => ws.Id == id);

        if (schedule == null)
        {
            throw new NotFoundException("WeeklySchedule", id);
        }

        // Soft delete: keep the schedule and its items for audit.
        schedule.IsActive = false;
        schedule.UpdatedAt = DateTime.UtcNow;
        foreach (var item in schedule.ScheduleItems)
        {
            item.IsActive = false;
            item.UpdatedAt = DateTime.UtcNow;
        }

        await _dbContext.SaveChangesAsync();

        _logger.LogInformation("Deactivated WeeklySchedule {Id}", id);
    }

    public async Task<WeeklyScheduleDetailsDto> GenerateScheduleItemsAsync(Guid scheduleId)
    {
        var schedule = await _dbContext.WeeklySchedules
            .Include(ws => ws.ScheduleItems)
            .FirstOrDefaultAsync(ws => ws.Id == scheduleId);

        if (schedule == null)
        {
            throw new NotFoundException("WeeklySchedule", scheduleId);
        }

        // 1. Fetch active support assignments
        var activeAssignments = await _dbContext.SupportAssignments
            .AsNoTracking()
            .Where(sa => sa.IsActive)
            .ToListAsync();

        if (!activeAssignments.Any())
        {
            throw new BadRequestException("No active project/module team member assignments found to generate schedule items from.");
        }

        // 2. Build the cycle days and the (agent, slot time) pairs already scheduled,
        //    so re-running the generator never duplicates a touchpoint on the same day.
        var cycleStart = schedule.WeekStartDate.Date;
        var cycleDays = new List<DateTime>();
        for (var day = cycleStart; day <= schedule.WeekEndDate.Date; day = day.AddDays(1))
        {
            cycleDays.Add(day);
        }

        var existingSlots = schedule.ScheduleItems
            .Where(si => si.ScheduledDate.HasValue)
            .Select(si => (si.AssignedUserId, Slot: si.ScheduledDate!.Value))
            .ToHashSet();

        var createdCount = 0;
        var skippedAssignments = new List<string>();
        var configuration = await _configurationService.GetConfigurationAsync();

        foreach (var assignment in activeAssignments)
        {
            var dailyTarget = Math.Clamp(assignment.DailyTouchpointTarget, 1, configuration.MaxDailyTouchpointTarget);

            var contactsQuery = _dbContext.ContactPersons
                .AsNoTracking()
                .Where(cp => cp.IsActive);

            if (assignment.ProjectModuleId.HasValue)
            {
                contactsQuery = contactsQuery.Where(cp =>
                    (cp.ProjectId == assignment.ProjectId && cp.ProjectModuleId == assignment.ProjectModuleId) ||
                    (cp.ProjectId == assignment.ProjectId && cp.ProjectModuleId == null));
            }
            else
            {
                contactsQuery = contactsQuery.Where(cp => cp.ProjectId == assignment.ProjectId);
            }

            var contacts = await contactsQuery.ToListAsync();

            contacts = assignment.ProjectModuleId.HasValue
                // Module contacts override project contacts; project contacts remain as fallback.
                ? contacts
                    .OrderBy(cp => cp.ProjectModuleId == assignment.ProjectModuleId ? 0 : 1)
                    .ThenByDescending(cp => cp.IsPrimary)
                    .ThenBy(cp => cp.FullName)
                    .ToList()
                : contacts
                    .OrderByDescending(cp => cp.IsPrimary)
                    .ThenBy(cp => cp.FullName)
                    .ToList();

            if (contacts.Count == 0)
            {
                skippedAssignments.Add(assignment.UserId);
                continue; // No stakeholders to visit for this project/module
            }

            // Always honour the assignment's daily target. When the target exceeds the
            // number of contacts, the same contact is visited again later that day.
            foreach (var day in cycleDays)
            {
                var contactIndex = 0;
                for (var slot = 0; slot < dailyTarget; slot++)
                {
                    var contact = contacts[contactIndex % contacts.Count];
                    contactIndex++;

                    var scheduledAt = day.AddHours(configuration.TouchpointStartHour + slot);
                    if (!existingSlots.Add((assignment.UserId, scheduledAt)))
                    {
                        continue; // This agent already has a touchpoint at that time that day
                    }

                    var item = new ScheduleItem
                    {
                        Id = Guid.NewGuid(),
                        WeeklyScheduleId = schedule.Id,
                        AssignedUserId = assignment.UserId,
                        ContactPersonId = contact.Id,
                        ScheduledDate = scheduledAt,
                        Status = ScheduleItemStatus.Pending,
                        Notes = null,
                        CreatedAt = DateTime.UtcNow
                    };

                    _dbContext.ScheduleItems.Add(item);
                    createdCount++;
                }
            }
        }

        if (skippedAssignments.Count > 0)
        {
            _logger.LogWarning(
                "Skipped {Count} assignment(s) with no active contact persons while generating schedule {ScheduleId}",
                skippedAssignments.Distinct().Count(), scheduleId);
        }

        if (createdCount > 0)
        {
            schedule.Status = WeeklyScheduleStatus.Active;
            await _dbContext.SaveChangesAsync();
            _logger.LogInformation("Auto-generated {Count} schedule touchpoints for WeeklySchedule {ScheduleId}", createdCount, scheduleId);

            // Notify each assigned specialist of their new weekly touchpoints
            try
            {
                var distinctAgentIds = activeAssignments.Select(a => a.UserId).Distinct();
                foreach (var agentId in distinctAgentIds)
                {
                    await _notificationService.CreateNotificationAsync(
                        agentId,
                        "Weekly Touchpoint Schedule Assigned",
                        $"Your customer touchpoints for cycle {schedule.WeekStartDate:MMM dd} - {schedule.WeekEndDate:MMM dd, yyyy} have been scheduled.",
                        "ScheduleAssignment",
                        schedule.Id.ToString());
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to send batch schedule notifications for {ScheduleId}", scheduleId);
            }
        }

        return await GetScheduleByIdAsync(scheduleId);
    }

    public async Task<RescheduleOverdueResultDto> RescheduleOverdueTouchpointsAsync()
    {
        var result = new RescheduleOverdueResultDto();

        if (!await RescheduleLock.WaitAsync(0))
        {
            _logger.LogInformation("Skipped reschedule run because another run is already in progress.");
            return result;
        }

        try
        {
            // Slots are local wall-clock times, so "now" must be local too.
            var configuration = await _configurationService.GetConfigurationAsync();
            var timeZone = BusinessClock.Resolve(configuration.ScheduleTimeZone);
            var now = BusinessClock.Now(timeZone);
            var today = now.Date;
            var zoneLabel = configuration.ScheduleTimeZone;

            var activeSchedules = await _dbContext.WeeklySchedules
                .Include(ws => ws.ScheduleItems)
                .Where(ws => ws.Status == WeeklyScheduleStatus.Active)
                .OrderBy(ws => ws.WeekStartDate)
                .ToListAsync();

            if (activeSchedules.Count == 0)
            {
                return result;
            }

            var usedContactDay = new HashSet<(string AgentId, Guid ContactId, DateTime Day)>();
            var usedAgentSlot = new HashSet<(string AgentId, DateTime Slot)>();
            foreach (var schedule in activeSchedules)
            {
                foreach (var existing in schedule.ScheduleItems.Where(i => i.ScheduledDate.HasValue))
                {
                    var date = existing.ScheduledDate!.Value;
                    usedContactDay.Add((existing.AssignedUserId, existing.ContactPersonId, date.Date));
                    usedAgentSlot.Add((existing.AssignedUserId, date.Date.AddHours(date.Hour)));
                }
            }

            // A touchpoint that already has a replacement is never rescheduled twice.
            var alreadyReplaced = (await _dbContext.ScheduleItems
                    .AsNoTracking()
                    .Where(i => i.RescheduledFromItemId != null)
                    .Select(i => i.RescheduledFromItemId!.Value)
                    .ToListAsync())
                .ToHashSet();

            var overdue = activeSchedules
                .SelectMany(schedule => schedule.ScheduleItems
                    .Where(i => i.ScheduledDate.HasValue && !alreadyReplaced.Contains(i.Id))
                    .Where(i =>
                        (i.Status == ScheduleItemStatus.Pending && i.ScheduledDate!.Value.Date < today) ||
                        (i.Status == ScheduleItemStatus.Skipped && i.ScheduledDate!.Value <= now) ||
                        i.Status == ScheduleItemStatus.Missed)
                    .Select(i => new { Schedule = schedule, Item = i }))
                .OrderBy(x => x.Item.ScheduledDate)
                .ToList();

            if (overdue.Count == 0)
            {
                return result;
            }

            var rescheduledByAgent = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var affectedSchedules = new HashSet<Guid>();
            var changed = false;

            foreach (var entry in overdue)
            {
                var item = entry.Item;
                var sourceSchedule = entry.Schedule;

                // A touchpoint skipped today is retried from tomorrow to avoid same-day churn
                var earliestDate = item.Status == ScheduleItemStatus.Skipped &&
                                   item.ScheduledDate!.Value.Date == today
                    ? today.AddDays(1)
                    : today;

                var candidates = activeSchedules
                    .Where(s => s.WeekEndDate.Date >= earliestDate)
                    .OrderBy(s => s.Id == sourceSchedule.Id ? 0 : 1)
                    .ThenBy(s => s.WeekStartDate);

                // A pending touchpoint whose day has passed is recorded as Missed, so the miss stays
                // visible in reports. Skipped ones keep their status; both get a new touchpoint.
                var wasPending = item.Status == ScheduleItemStatus.Pending;
                if (wasPending)
                {
                    item.Status = ScheduleItemStatus.Missed;
                    item.UpdatedAt = DateTime.UtcNow;
                    item.Notes = AppendNote(item.Notes, $"[Missed {item.ScheduledDate:yyyy-MM-dd HH:mm} ({zoneLabel})]");
                    result.MissedCount++;
                    changed = true;
                }

                if (TryFindRescheduleSlot(item, candidates, earliestDate, now, usedContactDay, usedAgentSlot,
                        out var targetSchedule, out var slot))
                {
                    var replacement = new ScheduleItem
                    {
                        Id = Guid.NewGuid(),
                        WeeklyScheduleId = targetSchedule.Id,
                        AssignedUserId = item.AssignedUserId,
                        ContactPersonId = item.ContactPersonId,
                        ScheduledDate = slot,
                        Status = ScheduleItemStatus.Pending,
                        RescheduledFromItemId = item.Id,
                        RescheduleCount = item.RescheduleCount + 1,
                        Notes = $"Rescheduled from {item.Status.ToString().ToLowerInvariant()} touchpoint on {item.ScheduledDate:yyyy-MM-dd HH:mm} ({zoneLabel}).",
                        CreatedAt = DateTime.UtcNow
                    };
                    _dbContext.ScheduleItems.Add(replacement);
                    alreadyReplaced.Add(item.Id);

                    item.Notes = AppendNote(item.Notes, $"[Rescheduled to {slot:yyyy-MM-dd HH:mm} ({zoneLabel})]");
                    item.UpdatedAt = DateTime.UtcNow;
                    changed = true;

                    usedContactDay.Add((item.AssignedUserId, item.ContactPersonId, slot.Date));
                    usedAgentSlot.Add((item.AssignedUserId, slot));
                    affectedSchedules.Add(targetSchedule.Id);

                    rescheduledByAgent[item.AssignedUserId] =
                        rescheduledByAgent.GetValueOrDefault(item.AssignedUserId) + 1;
                    result.RescheduledCount++;
                }
                else
                {
                    // No free slot yet: a Missed touchpoint is retried on later runs, e.g. once next week's schedule exists.
                    result.UnplacedCount++;
                }
            }

            if (!changed)
            {
                return result;
            }

            await _dbContext.SaveChangesAsync();

            result.SchedulesAffected = affectedSchedules.Count;
            _logger.LogInformation(
                "Marked {Missed} touchpoint(s) missed; rescheduled {Count} across {Schedules} schedule(s); {Unplaced} could not be placed yet.",
                result.MissedCount, result.RescheduledCount, result.SchedulesAffected, result.UnplacedCount);

            foreach (var pair in rescheduledByAgent)
            {
                try
                {
                    await _notificationService.CreateNotificationAsync(
                        pair.Key,
                        "Missed Touchpoints Rescheduled",
                        $"{pair.Value} missed customer touchpoint{(pair.Value > 1 ? "s have" : " has")} been rescheduled to upcoming days.",
                        "ScheduleUpdate");
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to notify user {UserId} about rescheduled touchpoints", pair.Key);
                }
            }

            return result;
        }
        finally
        {
            RescheduleLock.Release();
        }
    }

    private static bool TryFindRescheduleSlot(
        ScheduleItem item,
        IEnumerable<WeeklySchedule> candidateSchedules,
        DateTime earliestDate,
        DateTime now,
        HashSet<(string AgentId, Guid ContactId, DateTime Day)> usedContactDay,
        HashSet<(string AgentId, DateTime Slot)> usedAgentSlot,
        out WeeklySchedule targetSchedule,
        out DateTime slot)
    {
        var preferredHour = Math.Clamp(item.ScheduledDate?.Hour ?? 9, 9, 18);

        foreach (var schedule in candidateSchedules)
        {
            var start = schedule.WeekStartDate.Date > earliestDate ? schedule.WeekStartDate.Date : earliestDate;

            for (var day = start; day <= schedule.WeekEndDate.Date; day = day.AddDays(1))
            {
                if (usedContactDay.Contains((item.AssignedUserId, item.ContactPersonId, day)))
                {
                    continue; // The same contact is never visited twice by one agent on a day
                }

                var minHour = day == now.Date ? Math.Max(9, now.Hour + 1) : 9;

                for (var hour = Math.Max(preferredHour, minHour); hour <= 18; hour++)
                {
                    var candidate = day.AddHours(hour);
                    if (usedAgentSlot.Contains((item.AssignedUserId, candidate)))
                    {
                        continue;
                    }

                    targetSchedule = schedule;
                    slot = candidate;
                    return true;
                }
            }
        }

        targetSchedule = null!;
        slot = default;
        return false;
    }

    #endregion

    #region Schedule Items (Touchpoints)

    public async Task<PagedResult<ScheduleItemDto>> GetScheduleItemsAsync(ScheduleItemFilterRequest filter)
    {
        var query = _dbContext.ScheduleItems
            .AsNoTracking()
            .Include(si => si.WeeklySchedule)
            .Include(si => si.AssignedUser)
            .Include(si => si.ContactPerson)
                .ThenInclude(cp => cp.Organization)
            .Include(si => si.ContactPerson)
                .ThenInclude(cp => cp.Project)
            .Include(si => si.ContactPerson)
                .ThenInclude(cp => cp.ProjectModule)
            .AsQueryable();

        if (filter.WeeklyScheduleId.HasValue)
        {
            query = query.Where(si => si.WeeklyScheduleId == filter.WeeklyScheduleId.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter.AssignedUserId))
        {
            query = query.Where(si => si.AssignedUserId == filter.AssignedUserId);
        }

        if (filter.ProjectId.HasValue)
        {
            query = query.Where(si => si.ContactPerson.ProjectId == filter.ProjectId.Value);
        }

        if (filter.Status.HasValue)
        {
            query = query.Where(si => si.Status == filter.Status.Value);
        }

        if (filter.FromDate.HasValue)
        {
            query = query.Where(si => si.ScheduledDate >= filter.FromDate.Value);
        }

        if (filter.ToDate.HasValue)
        {
            query = query.Where(si => si.ScheduledDate <= filter.ToDate.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
        {
            var search = filter.SearchTerm.Trim().ToLower();
            query = query.Where(si => si.ContactPerson.FullName.ToLower().Contains(search) ||
                                     si.ContactPerson.Phone.Contains(search) ||
                                     si.ContactPerson.Organization.Name.ToLower().Contains(search) ||
                                     si.AssignedUser.FullName.ToLower().Contains(search));
        }

        query = filter.SortBy?.ToLower() switch
        {
            "scheduleddate" => filter.IsDescending ? query.OrderByDescending(si => si.ScheduledDate) : query.OrderBy(si => si.ScheduledDate),
            "status" => filter.IsDescending ? query.OrderByDescending(si => si.Status) : query.OrderBy(si => si.Status),
            "contact" => filter.IsDescending ? query.OrderByDescending(si => si.ContactPerson.FullName) : query.OrderBy(si => si.ContactPerson.FullName),
            _ => query.OrderBy(si => si.ScheduledDate)
        };

        var safePageNumber = filter.PageNumber < 1 ? 1 : filter.PageNumber;
        var safePageSize = filter.PageSize < 1 ? 10 : (filter.PageSize > 100 ? 100 : filter.PageSize);

        var totalCount = await query.CountAsync();
        var pagedItems = await query
            .Skip((safePageNumber - 1) * safePageSize)
            .Take(safePageSize)
            .Select(si => MapItemToDto(si))
            .ToListAsync();

        return new PagedResult<ScheduleItemDto>
        {
            Items = pagedItems,
            TotalCount = totalCount,
            PageNumber = safePageNumber,
            PageSize = safePageSize
        };
    }

    public async Task<ScheduleItemDto> GetScheduleItemByIdAsync(Guid itemId)
    {
        var item = await _dbContext.ScheduleItems
            .AsNoTracking()
            .Include(si => si.WeeklySchedule)
            .Include(si => si.AssignedUser)
            .Include(si => si.ContactPerson)
                .ThenInclude(cp => cp.Organization)
            .Include(si => si.ContactPerson)
                .ThenInclude(cp => cp.Project)
            .Include(si => si.ContactPerson)
                .ThenInclude(cp => cp.ProjectModule)
            .FirstOrDefaultAsync(si => si.Id == itemId);

        if (item == null)
        {
            throw new NotFoundException("ScheduleItem", itemId);
        }

        return MapItemToDto(item);
    }

    public async Task<PagedResult<ScheduleItemDto>> GetMyScheduleItemsAsync(string userId, ScheduleItemFilterRequest filter)
    {
        filter.AssignedUserId = userId;
        return await GetScheduleItemsAsync(filter);
    }

    public async Task<ScheduleItemDto> CreateScheduleItemAsync(Guid scheduleId, CreateScheduleItemDto dto)
    {
        var schedule = await _dbContext.WeeklySchedules.FirstOrDefaultAsync(ws => ws.Id == scheduleId);
        if (schedule == null)
        {
            throw new NotFoundException("WeeklySchedule", scheduleId);
        }

        var user = await _dbContext.Users.FirstOrDefaultAsync(u => u.Id == dto.AssignedUserId);
        if (user == null)
        {
            throw new NotFoundException("User", dto.AssignedUserId);
        }

        var contact = await _dbContext.ContactPersons.FirstOrDefaultAsync(cp => cp.Id == dto.ContactPersonId);
        if (contact == null)
        {
            throw new NotFoundException("ContactPerson", dto.ContactPersonId);
        }

        var alreadyScheduled = await _dbContext.ScheduleItems
            .AnyAsync(si => si.WeeklyScheduleId == scheduleId && si.ContactPersonId == dto.ContactPersonId);

        if (alreadyScheduled)
        {
            throw new BadRequestException($"Contact person '{contact.FullName}' is already scheduled in this weekly cycle.");
        }

        var item = new ScheduleItem
        {
            Id = Guid.NewGuid(),
            WeeklyScheduleId = scheduleId,
            AssignedUserId = dto.AssignedUserId,
            ContactPersonId = dto.ContactPersonId,
            ScheduledDate = dto.ScheduledDate ?? schedule.WeekStartDate.Date.AddHours(10),
            Status = ScheduleItemStatus.Pending,
            Notes = dto.Notes?.Trim(),
            CreatedAt = DateTime.UtcNow
        };

        _dbContext.ScheduleItems.Add(item);
        await _dbContext.SaveChangesAsync();

        _logger.LogInformation("Created ScheduleItem {ItemId} for user {UserId} in Schedule {ScheduleId}", item.Id, dto.AssignedUserId, scheduleId);

        // Notify assigned specialist
        try
        {
            await _notificationService.CreateNotificationAsync(
                dto.AssignedUserId,
                "New Schedule Touchpoint Assigned",
                $"You have been scheduled for a customer touchpoint with {contact.FullName} on {item.ScheduledDate:MMM dd, yyyy}.",
                "ScheduleAssignment",
                item.Id.ToString());
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to send notification for ScheduleItem {ItemId}", item.Id);
        }

        return await GetScheduleItemByIdAsync(item.Id);
    }

    public async Task<ScheduleItemDto> UpdateScheduleItemAsync(Guid itemId, UpdateScheduleItemDto dto)
    {
        var item = await _dbContext.ScheduleItems.FirstOrDefaultAsync(si => si.Id == itemId);
        if (item == null)
        {
            throw new NotFoundException("ScheduleItem", itemId);
        }

        var user = await _dbContext.Users.FirstOrDefaultAsync(u => u.Id == dto.AssignedUserId);
        if (user == null)
        {
            throw new NotFoundException("User", dto.AssignedUserId);
        }

        var contact = await _dbContext.ContactPersons.FirstOrDefaultAsync(cp => cp.Id == dto.ContactPersonId);
        if (contact == null)
        {
            throw new NotFoundException("ContactPerson", dto.ContactPersonId);
        }

        if (dto.ContactPersonId != item.ContactPersonId)
        {
            var alreadyScheduled = await _dbContext.ScheduleItems
                .AnyAsync(si => si.WeeklyScheduleId == item.WeeklyScheduleId && si.ContactPersonId == dto.ContactPersonId && si.Id != itemId);

            if (alreadyScheduled)
            {
                throw new BadRequestException($"Contact person '{contact.FullName}' is already scheduled in this weekly cycle.");
            }
        }

        if (dto.Status == ScheduleItemStatus.Missed && item.Status != ScheduleItemStatus.Missed)
        {
            throw new BadRequestException("Touchpoints are marked Missed automatically when their day passes.");
        }

        var previousAssignedUserId = item.AssignedUserId;
        item.AssignedUserId = dto.AssignedUserId;
        item.ContactPersonId = dto.ContactPersonId;
        item.ScheduledDate = dto.ScheduledDate;
        item.Status = dto.Status;
        if (dto.Status == ScheduleItemStatus.Completed && item.CompletedAt == null)
        {
            item.CompletedAt = DateTime.UtcNow;
        }
        item.Notes = dto.Notes?.Trim();
        item.UpdatedAt = DateTime.UtcNow;

        await _dbContext.SaveChangesAsync();

        _logger.LogInformation("Updated ScheduleItem {ItemId}", itemId);

        // Notify specialist of schedule update or reassignment
        try
        {
            await _notificationService.CreateNotificationAsync(
                item.AssignedUserId,
                "Touchpoint Schedule Updated",
                $"Your touchpoint with {contact.FullName} was updated (Scheduled: {item.ScheduledDate:MMM dd, yyyy}).",
                "ScheduleUpdate",
                item.Id.ToString());

            if (previousAssignedUserId != item.AssignedUserId)
            {
                await _notificationService.CreateNotificationAsync(
                    previousAssignedUserId,
                    "Touchpoint Reassigned",
                    $"Your touchpoint with {contact.FullName} was reassigned to another specialist.",
                    "ScheduleUpdate",
                    item.Id.ToString());
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to send update notification for ScheduleItem {ItemId}", itemId);
        }

        return await GetScheduleItemByIdAsync(itemId);
    }

    public async Task<ScheduleItemDto> UpdateScheduleItemStatusAsync(Guid itemId, string currentUserId, UpdateScheduleItemStatusDto dto, bool canManageAny)
    {
        var item = await _dbContext.ScheduleItems.FirstOrDefaultAsync(si => si.Id == itemId);
        if (item == null)
        {
            throw new NotFoundException("ScheduleItem", itemId);
        }

        // H5: agents update only their own touchpoints; team leads (Schedules.Assign) can update any.
        if (!canManageAny && !string.Equals(item.AssignedUserId, currentUserId, StringComparison.Ordinal))
        {
            throw new ForbiddenException("You can only update touchpoints assigned to you.");
        }

        if (dto.Status == ScheduleItemStatus.Missed && item.Status != ScheduleItemStatus.Missed)
        {
            throw new BadRequestException("Touchpoints are marked Missed automatically when their day passes.");
        }

        if (item.Status == ScheduleItemStatus.Missed && dto.Status != ScheduleItemStatus.Missed && !canManageAny)
        {
            throw new BadRequestException("This touchpoint was missed. Update its rescheduled touchpoint instead.");
        }

        item.Status = dto.Status;
        if (dto.Status == ScheduleItemStatus.Completed)
        {
            item.CompletedAt = DateTime.UtcNow;
        }
        else if (dto.Status == ScheduleItemStatus.Pending)
        {
            item.CompletedAt = null;
        }

        if (!string.IsNullOrWhiteSpace(dto.Notes) && !dto.Notes.StartsWith("Auto-generated"))
        {
            item.Notes = dto.Notes.Trim();
        }
        else if (string.IsNullOrWhiteSpace(dto.Notes))
        {
            item.Notes = null;
        }

        item.UpdatedAt = DateTime.UtcNow;

        await _dbContext.SaveChangesAsync();

        _logger.LogInformation("Updated status of ScheduleItem {ItemId} to {Status} by user {UserId}", itemId, dto.Status, currentUserId);

        if (dto.Status == ScheduleItemStatus.Skipped)
        {
            await EnsureProjectFallbackItemAsync(item);
        }

        // Notifications:
        try
        {
            // 1. If task was skipped / not completed, alert Team Leads
            if (dto.Status == ScheduleItemStatus.Skipped)
            {
                var cp = await _dbContext.ContactPersons
                    .Include(c => c.Organization)
                    .Include(c => c.Project)
                    .FirstOrDefaultAsync(c => c.Id == item.ContactPersonId);

                var agent = await _dbContext.Users.FirstOrDefaultAsync(u => u.Id == item.AssignedUserId);
                var orgName = cp?.Organization?.Name ?? "Customer Tenant";
                var projName = cp?.Project?.Name ?? "General";
                var agentName = agent?.FullName ?? "Assigned Specialist";
                var reason = !string.IsNullOrWhiteSpace(dto.Notes) ? dto.Notes.Trim() : "No reason provided";

                await _notificationService.CreateNotificationForRoleAsync(
                    UserRole.SupportHead,
                    "Customer Touchpoint Incomplete / Skipped",
                    $"Specialist {agentName} marked touchpoint for '{orgName}' ({projName}) as Skipped. Notes: {reason}",
                    "TaskIncomplete",
                    item.Id.ToString());
            }

            // 2. If someone other than the assigned agent updated the status, inform the agent
            if (!string.Equals(item.AssignedUserId, currentUserId, StringComparison.OrdinalIgnoreCase))
            {
                await _notificationService.CreateNotificationAsync(
                    item.AssignedUserId,
                    "Schedule Touchpoint Status Updated",
                    $"Your touchpoint status was updated to {dto.Status}.",
                    "ScheduleUpdate",
                    item.Id.ToString());
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to send status notification for ScheduleItem {ItemId}", itemId);
        }

        return await GetScheduleItemByIdAsync(itemId);
    }

    public async Task DeleteScheduleItemAsync(Guid itemId)
    {
        var item = await _dbContext.ScheduleItems.FirstOrDefaultAsync(si => si.Id == itemId);
        if (item == null)
        {
            throw new NotFoundException("ScheduleItem", itemId);
        }

        // Soft delete: keep the schedule item for audit.
        item.IsActive = false;
        item.UpdatedAt = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync();

        _logger.LogInformation("Deactivated ScheduleItem {ItemId}", itemId);
    }

    #endregion

    #region Helper Methods

    private async Task EnsureProjectFallbackItemAsync(ScheduleItem skippedItem)
    {
        var moduleContact = await _dbContext.ContactPersons
            .AsNoTracking()
            .FirstOrDefaultAsync(cp => cp.Id == skippedItem.ContactPersonId);

        // Only module-level contacts fall back to the project contact.
        if (moduleContact?.ProjectModuleId == null || moduleContact.ProjectId == null)
        {
            return;
        }

        var fallbackContact = await _dbContext.ContactPersons
            .AsNoTracking()
            .Where(cp => cp.IsActive
                && cp.OrganizationId == moduleContact.OrganizationId
                && cp.ProjectId == moduleContact.ProjectId
                && cp.ProjectModuleId == null
                && cp.IsPrimary)
            .OrderBy(cp => cp.FullName)
            .FirstOrDefaultAsync(cp => !_dbContext.ScheduleItems.Any(si =>
                si.WeeklyScheduleId == skippedItem.WeeklyScheduleId &&
                si.AssignedUserId == skippedItem.AssignedUserId &&
                si.ContactPersonId == cp.Id));

        if (fallbackContact == null)
        {
            return;
        }

        var skippedDate = skippedItem.ScheduledDate ?? await LocalNowAsync();
        var fallbackDate = skippedDate.Date.AddDays(1).AddHours(skippedDate.Hour);

        var schedule = await _dbContext.WeeklySchedules
            .AsNoTracking()
            .FirstOrDefaultAsync(ws => ws.Id == skippedItem.WeeklyScheduleId);
        if (schedule != null && fallbackDate.Date > schedule.WeekEndDate.Date)
        {
            // Keep the fallback anchored to the cycle; the overdue job relocates it if needed.
            fallbackDate = schedule.WeekEndDate.Date.AddHours(skippedDate.Hour);
        }

        var fallbackItem = new ScheduleItem
        {
            Id = Guid.NewGuid(),
            WeeklyScheduleId = skippedItem.WeeklyScheduleId,
            AssignedUserId = skippedItem.AssignedUserId,
            ContactPersonId = fallbackContact.Id,
            ScheduledDate = fallbackDate,
            Status = ScheduleItemStatus.Pending,
            Notes = $"Fallback contact after module contact '{moduleContact.FullName}' was skipped.",
            CreatedAt = DateTime.UtcNow
        };

        _dbContext.ScheduleItems.Add(fallbackItem);
        await _dbContext.SaveChangesAsync();

        _logger.LogInformation(
            "Scheduled fallback project contact {ContactId} for ScheduleItem {ItemId} after module contact was skipped",
            fallbackContact.Id, skippedItem.Id);

        try
        {
            await _notificationService.CreateNotificationAsync(
                fallbackItem.AssignedUserId,
                "Fallback Touchpoint Scheduled",
                $"Module contact '{moduleContact.FullName}' was skipped. A fallback touchpoint with '{fallbackContact.FullName}' is scheduled for {fallbackItem.ScheduledDate:MMM dd, yyyy}.",
                "ScheduleAssignment",
                fallbackItem.Id.ToString());
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to send fallback notification for ScheduleItem {ItemId}", fallbackItem.Id);
        }
    }

    /// <summary>The current local time in the configured schedule time zone (slots are stored as local times).</summary>
    private async Task<DateTime> LocalNowAsync()
    {
        var configuration = await _configurationService.GetConfigurationAsync();
        return BusinessClock.Now(BusinessClock.Resolve(configuration.ScheduleTimeZone));
    }

    private static string AppendNote(string? notes, string line)
    {
        var combined = string.IsNullOrWhiteSpace(notes) ? line : $"{notes}\n{line}";
        return combined.Length > 500 ? combined[^500..] : combined;
    }

    private static (DateTime start, DateTime end, int weekNum, int year) ComputeWeekRange(DateTime date)
    {
        // Monday as first day of week
        var diff = (7 + (date.DayOfWeek - DayOfWeek.Monday)) % 7;
        var monday = date.Date.AddDays(-1 * diff);
        var sunday = monday.AddDays(6).Date.AddHours(23).AddMinutes(59).AddSeconds(59);

        var cal = CultureInfo.InvariantCulture.Calendar;
        var weekNum = cal.GetWeekOfYear(monday, CalendarWeekRule.FirstFourDayWeek, DayOfWeek.Monday);
        var year = monday.Year;

        return (monday, sunday, weekNum, year);
    }

    private static DateTime FirstDateOfWeekISO8601(int year, int weekOfYear)
    {
        var jan1 = new DateTime(year, 1, 1);
        var daysOffset = DayOfWeek.Thursday - jan1.DayOfWeek;

        var firstThursday = jan1.AddDays(daysOffset);
        var cal = CultureInfo.InvariantCulture.Calendar;
        var firstWeek = cal.GetWeekOfYear(firstThursday, CalendarWeekRule.FirstFourDayWeek, DayOfWeek.Monday);

        var weekNum = weekOfYear;
        if (firstWeek == 1)
        {
            weekNum -= 1;
        }

        var result = firstThursday.AddDays(weekNum * 7);
        return result.AddDays(-3); // Back to Monday
    }

    private static WeeklyScheduleDetailsDto MapToDetailsDto(WeeklySchedule ws)
    {
        return new WeeklyScheduleDetailsDto
        {
            Id = ws.Id,
            WeekStartDate = ws.WeekStartDate,
            WeekEndDate = ws.WeekEndDate,
            WeekNumber = ws.WeekNumber,
            Year = ws.Year,
            Status = ws.Status,
            Notes = ws.Notes,
            TotalItems = ws.ScheduleItems.Count,
            PendingItems = ws.ScheduleItems.Count(i => i.Status == ScheduleItemStatus.Pending),
            CompletedItems = ws.ScheduleItems.Count(i => i.Status == ScheduleItemStatus.Completed),
            SkippedItems = ws.ScheduleItems.Count(i => i.Status == ScheduleItemStatus.Skipped),
            MissedItems = ws.ScheduleItems.Count(i => i.Status == ScheduleItemStatus.Missed),
            CreatedAt = ws.CreatedAt,
            UpdatedAt = ws.UpdatedAt,
            Items = ws.ScheduleItems.Select(MapItemToDto).ToList()
        };
    }

    private static ScheduleItemDto MapItemToDto(ScheduleItem si)
    {
        return new ScheduleItemDto
        {
            Id = si.Id,
            WeeklyScheduleId = si.WeeklyScheduleId,
            WeekNumber = si.WeeklySchedule != null ? si.WeeklySchedule.WeekNumber : 0,
            Year = si.WeeklySchedule != null ? si.WeeklySchedule.Year : 0,
            AssignedUserId = si.AssignedUserId,
            AssignedUserName = si.AssignedUser?.UserName ?? string.Empty,
            AssignedUserFullName = si.AssignedUser?.FullName ?? string.Empty,
            ContactPersonId = si.ContactPersonId,
            ContactPersonName = si.ContactPerson?.FullName ?? string.Empty,
            ContactPersonPhone = si.ContactPerson?.Phone ?? string.Empty,
            ContactPersonEmail = si.ContactPerson?.Email,
            ContactPersonJobTitle = si.ContactPerson?.JobTitle,
            OrganizationId = si.ContactPerson?.OrganizationId ?? Guid.Empty,
            OrganizationName = si.ContactPerson?.Organization?.Name ?? string.Empty,
            ProjectId = si.ContactPerson?.ProjectId,
            ProjectName = si.ContactPerson?.Project?.Name,
            ProjectModuleId = si.ContactPerson?.ProjectModuleId,
            ModuleName = si.ContactPerson?.ProjectModule?.Name,
            ScheduledDate = si.ScheduledDate,
            Status = si.Status,
            CompletedAt = si.CompletedAt,
            RescheduledFromItemId = si.RescheduledFromItemId,
            RescheduleCount = si.RescheduleCount,
            Notes = (si.Notes != null && !si.Notes.StartsWith("Auto-generated")) ? si.Notes : null,
            CreatedAt = si.CreatedAt,
            UpdatedAt = si.UpdatedAt
        };
    }

    #endregion
}

