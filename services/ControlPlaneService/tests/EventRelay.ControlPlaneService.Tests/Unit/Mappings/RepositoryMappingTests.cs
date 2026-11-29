using EventRelay.ControlPlaneService.Domain.Entities.Api;
using EventRelay.ControlPlaneService.Domain.Entities.Organization;
using EventRelay.ControlPlaneService.Domain.Entities.Project;
using EventRelay.ControlPlaneService.Domain.Entities.Project.Access;
using EventRelay.ControlPlaneService.Domain.Entities.User;
using EventRelay.ControlPlaneService.Infrastructure.Persistence.Models.Api;
using EventRelay.ControlPlaneService.Infrastructure.Persistence.Models.Organization;
using EventRelay.ControlPlaneService.Infrastructure.Persistence.Models.Project;
using EventRelay.ControlPlaneService.Infrastructure.Persistence.Models.Project.Access;
using EventRelay.ControlPlaneService.Infrastructure.Persistence.Models.User;
using Mapster;

namespace EventRelay.ControlPlaneService.Tests.Unit.Mappings;

[Collection("Mapster mappings")]
public sealed class RepositoryMappingTests
{
    [Fact]
    public void Project_MapsToRecord_WithForeignKeysAndAccess()
    {
        var original = CreateInternalProject();

        var record = original.Adapt<ProjectRecord>();

        Assert.Equal(original.Key.Id, record.Id);
        Assert.Equal(original.Key.Name, record.Name);
        Assert.Equal(original.Description, record.Description);
        Assert.Equal(original.CreatedAt, record.CreatedAt);
        Assert.Equal(original.Owner.Id, record.OwnerId);
        Assert.Null(record.Owner);
        Assert.Equal(ProjectVisibility.Internal, record.Access.Visibility);

        var originalMember = Assert.Single(original.Access.Members);
        var recordMember = Assert.Single(record.Access.Members);

        Assert.Equal(originalMember.User.Id, recordMember.UserId);
        Assert.Equal(originalMember.Role, recordMember.Role);
        Assert.Null(recordMember.User);
        Assert.Equal(original.Organization.Id, record.OrganizationId);
        Assert.Null(record.Organization);
    }

    [Fact]
    public void ProjectRecord_WithLoadedNavigations_RestoresDomainValues()
    {
        var original = CreateInternalProject();
        var record = original.Adapt<ProjectRecord>();
        record.Owner = original.Owner.Adapt<UserKeyRecord>();
        var originalMember = Assert.Single(original.Access.Members);
        var recordMember = Assert.Single(record.Access.Members);
        recordMember.User = originalMember.User.Adapt<UserKeyRecord>();
        record.Organization = original.Organization.Adapt<OrganizationKeyRecord>();
        var restored = record.Adapt<Project>();

        Assert.NotSame(original, restored);
        Assert.Equal(original.Key.Id, restored.Key.Id);
        Assert.Equal(original.Key.Name, restored.Key.Name);
        Assert.Equal(original.Owner.Id, restored.Owner.Id);
        Assert.Equal(original.Owner.Name, restored.Owner.Name);
        Assert.Equal(original.Description, restored.Description);
        Assert.Equal(original.CreatedAt, restored.CreatedAt);
        Assert.Equal(original.Access.Visibility, restored.Access.Visibility);
        Assert.Equal(original.Organization.Id, restored.Organization.Id);
        Assert.Equal(original.Organization.Name, restored.Organization.Name);

        var restoredMember = Assert.Single(restored.Access.Members);

        Assert.Equal(originalMember.User.Id, restoredMember.User.Id);
        Assert.Equal(originalMember.User.Name, restoredMember.User.Name);
        Assert.Equal(originalMember.Role, restoredMember.Role);
    }

    [Fact]
    public void User_RoundTrip_PreservesIdentityAndAuthenticationDetails()
    {
        var original = new User(
            new UserKey(Guid.CreateVersion7(), "owner"),
            "https://identity.example.test/realms/eventrelay",
            "user-123");

        var record = original.Adapt<UserRecord>();
        var restored = record.Adapt<User>();

        Assert.Equal(original.Key.Id, record.Id);
        Assert.Equal(original.Key.Name, record.Name);
        Assert.Equal(original.Issuer, record.Issuer);
        Assert.Equal(original.Subject, record.Subject);

        Assert.Equal(original.Key.Id, restored.Key.Id);
        Assert.Equal(original.Key.Name, restored.Key.Name);
        Assert.Equal(original.Issuer, restored.Issuer);
        Assert.Equal(original.Subject, restored.Subject);
    }

    [Fact]
    public void ProjectRecord_WithOwnerDuplicatedInMembers_CannotRestore()
    {
        var ownerId = Guid.CreateVersion7();

        var record = new ProjectRecord
        {
            Id = Guid.CreateVersion7(),
            Name = "Invalid project",
            Description = "Invalid membership",
            CreatedAt = DateTime.UtcNow,
            Organization = new OrganizationKeyRecord
            {
                Id = Guid.CreateVersion7(),
                Name = "Acme"
            },
            Owner = new UserKeyRecord
            {
                Id = ownerId,
                Name = "owner"
            },
            Access = new ProjectAccessRecord
            {
                Visibility = ProjectVisibility.Internal,
                Members =
                [
                    new ProjectMemberRecord
                    {
                        User = new UserKeyRecord
                        {
                            Id = ownerId,
                            Name = "owner"
                        },
                        Role = ProjectRole.Editor
                    }
                ]
            }
        };

        Assert.Throws<InvalidOperationException>(
            () => record.Adapt<Project>());
    }

    private static Project CreateInternalProject()
    {
        var project = new Project(
            new ProjectKey(Guid.CreateVersion7(), "MyStore"),
            new UserKey(Guid.CreateVersion7(), "owner"),
            new OrganizationKey("Acme"),
            new DateTime(2026, 10, 20, 12, 30, 0, DateTimeKind.Utc))
        {
            Description = "Online store"
        };

        project.ChangeVisibility(ProjectVisibility.Internal);

        project.AddMember(
            new UserKey(Guid.CreateVersion7(), "editor"),
            ProjectRole.Editor);

        return project;
    }


    [Fact]
    public void ProjectApi_MapsToRecord_WithForeignKeys()
    {
        var project = new ProjectKey("MyStore");
        var creator = new UserKey("Alice");

        var (api, _) = ProjectApi.Issue(
            project, creator, "Production");

        var record = api.Adapt<ProjectApiRecord>();

        Assert.Equal(api.Key.Id, record.Id);
        Assert.Equal(api.Key.Name, record.Name);
        Assert.Equal(api.Key.KeyHash, record.KeyHash);
        Assert.Equal(project.Id, record.ProjectId);
        Assert.Equal(creator.Id, record.CreatedByUserId);
        Assert.Equal(api.CreatedAt, record.CreatedAt);
        Assert.Null(record.RevokedAt);
        Assert.Null(record.RevokedByUserId);
        Assert.Null(record.Project);
        Assert.Null(record.CreatedBy);
        Assert.Null(record.RevokedBy);
    }


    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ProjectApiRecord_RestoresDomain_WithCorrectLifecycle(bool revoked)
    {
        var project = new ProjectKey("MyStore");
        var creator = new UserKey("Alice");
        var revoker = new UserKey("Bob");

        var (original, _) = ProjectApi.Issue(
            project, creator, "Production");

        if (revoked)
            original.Revoke(revoker);

        var record = original.Adapt<ProjectApiRecord>();

        record.Project = project.Adapt<ProjectKeyRecord>();
        record.CreatedBy = creator.Adapt<UserKeyRecord>();

        if (revoked)
            record.RevokedBy = revoker.Adapt<UserKeyRecord>();

        var restored = record.Adapt<ProjectApi>();

        Assert.NotSame(original, restored);
        Assert.Equal(original.Key.Id, restored.Key.Id);
        Assert.Equal(original.Key.Name, restored.Key.Name);
        Assert.Equal(original.Key.KeyHash, restored.Key.KeyHash);
        Assert.Equal(project.Id, restored.Project.Id);
        Assert.Equal(project.Name, restored.Project.Name);
        Assert.Equal(creator.Id, restored.CreatedBy.Id);
        Assert.Equal(creator.Name, restored.CreatedBy.Name);
        Assert.Equal(original.CreatedAt, restored.CreatedAt);
        Assert.Equal(original.RevokedAt, restored.RevokedAt);
        Assert.Equal(original.IsActive, restored.IsActive);

        if (revoked)
        {
            Assert.NotNull(restored.RevokedBy);
            Assert.Equal(revoker.Id, restored.RevokedBy.Id);
            Assert.Equal(revoker.Name, restored.RevokedBy.Name);
        }
        else
        {
            Assert.Null(restored.RevokedBy);
        }
    }


    [Fact]
    public void ProjectKey_RoundTrip_PreservesIdentity()
    {
        var original = new ProjectKey("MyStore");

        var record = original.Adapt<ProjectKeyRecord>();
        var restored = record.Adapt<ProjectKey>();

        Assert.Equal(original.Id, record.Id);
        Assert.Equal(original.Name, record.Name);
        Assert.Equal(original.Id, restored.Id);
        Assert.Equal(original.Name, restored.Name);
    }
}
