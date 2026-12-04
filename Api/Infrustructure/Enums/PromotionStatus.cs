namespace Infrustructure.Enums;

/// <summary>Whether Social Media may feature a customer and its project. Nothing is posted without consent.</summary>
public enum PromotionStatus
{
    NotRequested = 0,
    Requested = 1,
    InProgress = 2,
    Published = 3,
    Declined = 4
}
