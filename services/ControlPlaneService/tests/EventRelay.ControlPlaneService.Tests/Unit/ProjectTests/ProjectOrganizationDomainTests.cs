using EventRelay.ControlPlaneService.Domain.Entities.Organization;
using EventRelay.ControlPlaneService.Domain.Entities.Project;
using EventRelay.ControlPlaneService.Domain.Entities.Project.Access;
using EventRelay.ControlPlaneService.Domain.Entities.User;

namespace EventRelay.ControlPlaneService.Tests.Unit.ProjectTests;

public sealed class ProjectOrganizationDomainTests
{
    [Fact]
    public void Constructor_WithOrganization_PreservesOrganization()
    {
        var organization = new OrganizationKey("Acme");

        var project = new Project(
            new ProjectKey("MyProject"),
            new UserKey("Owner"),
            organization);

        Assert.Same(organization, project.Organization);
    }

    [Fact]
    public void Constructor_WithoutOrganization_Throws()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new Project(
                new ProjectKey("MyProject"),
                new UserKey("Owner"),
                null!));
    }

    [Fact]
    public void Restore_WithoutOrganization_Throws()
    {
        Assert.Throws<ArgumentNullException>(() =>
            Project.Restore(
                new ProjectKey("MyProject"),
                new UserKey("Owner"),
                DateTime.UtcNow,
                null,
                new ProjectAccess(),
                null!));
    }

    [Fact]
    public void RefreshOrganizationKey_WithSameId_UpdatesName()
    {
        var organization = new OrganizationKey("Old name");

        var project = new Project(
            new ProjectKey("MyProject"),
            new UserKey("Owner"),
            organization);

        var validatedOrganization = new OrganizationKey(
            organization.Id,
            "Canonical name");

        project.RefreshOrganizationKey(validatedOrganization);

        Assert.Equal(
            organization.Id,
            project.Organization.Id);

        Assert.Equal(
            "Canonical name",
            project.Organization.Name);
    }

    [Fact]
    public void RefreshOrganizationKey_WithDifferentId_Throws()
    {
        var organization = new OrganizationKey("Original");

        var project = new Project(
            new ProjectKey("MyProject"),
            new UserKey("Owner"),
            organization);

        var anotherOrganization = new OrganizationKey("Another");

        Assert.Throws<InvalidOperationException>(() =>
            project.RefreshOrganizationKey(anotherOrganization));

        Assert.Same(organization, project.Organization);
    }
}
