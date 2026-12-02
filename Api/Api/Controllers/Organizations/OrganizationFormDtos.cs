using Implementation.DTO.Organizations;

namespace Api.Controllers.Organizations;

public class CreateOrganizationWithContractDto : CreateOrganizationDto
{
    public List<ProjectContractInputDto> Contracts { get; set; } = new();
}

public class ProjectContractInputDto
{
    public Guid ProjectId { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public IFormFile? Document { get; set; }
}
