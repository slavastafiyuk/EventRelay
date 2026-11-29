using EventRelay.ControlPlaneService.Presentation.Contracts.Organization;
using EventRelay.ControlPlaneService.Presentation.Contracts.Project.Access;
using EventRelay.ControlPlaneService.Presentation.Contracts.User;

namespace EventRelay.ControlPlaneService.Presentation.Contracts.Project;

public sealed record ProjectDTO
{
    public required ProjectKeyDTO Key { get; init; }
    public DateTime CreatedAt { get; internal init; }
    public required UserKeyDTO Owner { get; init; }
    public required OrganizationKeyDTO Organization { get; init; }
    public ProjectAccessDTO Access { get; init; } = new();
    public string? Description { get; init; }
}
