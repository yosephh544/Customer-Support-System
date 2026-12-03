using Implementation.DTO.Common;
using Implementation.DTO.Feedbacks;

namespace Implementation.Interfaces.Feedbacks;

public interface IFeedbackService
{
    Task<PagedResult<FeedbackDto>> GetFeedbacksAsync(FeedbackFilterRequest filter);
    Task<FeedbackDto> GetFeedbackByIdAsync(Guid id);
    Task<FeedbackDto?> GetFeedbackByScheduleItemIdAsync(Guid scheduleItemId);
    /// <summary>
    /// Records feedback for a touchpoint. Callers without <paramref name="canManageAny"/> may only record it for
    /// their own touchpoint, and never overwrite existing feedback (that is PUT, which needs Feedbacks.Edit).
    /// </summary>
    Task<FeedbackDto> CreateFeedbackAsync(CreateFeedbackDto dto, string actingUserId, bool canManageAny);
    Task<FeedbackDto> UpdateFeedbackAsync(Guid id, UpdateFeedbackDto dto);
    Task<FeedbackAnalyticsDto> GetFeedbackAnalyticsAsync();
}

