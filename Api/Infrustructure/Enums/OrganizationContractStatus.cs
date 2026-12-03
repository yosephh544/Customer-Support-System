namespace Infrustructure.Enums;

public enum OrganizationContractStatus
{
    Current = 1,
    Renewed = 2,
    Expired = 3,

    /// <summary>Signed renewal whose start date is still in the future. The lifecycle worker makes it Current on its start date (M6).</summary>
    Scheduled = 4
}
