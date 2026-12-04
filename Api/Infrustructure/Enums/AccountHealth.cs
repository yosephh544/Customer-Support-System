namespace Infrustructure.Enums;

/// <summary>How a customer is getting on with a project, as judged at the last Customer Relations follow-up.</summary>
public enum AccountHealth
{
    NotAssessed = 0,
    Healthy = 1,
    NeedsAttention = 2,
    AtRisk = 3
}
