using EventRelay.ControlPlaneService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Testcontainers.PostgreSql;

namespace EventRelay.ControlPlaneService.Tests.Integration.ProjectTests;

public sealed class ProjectOrganizationMigrationTests
{
    private const string PreviousMigration =
        "20261123155520_AddProjectOrganizationLink";

    private static readonly CancellationToken Ct =
        CancellationToken.None;

    #region Helpers

    private static PostgreSqlContainer CreateContainer()
    {
        return new PostgreSqlBuilder("postgres:17-alpine")
            .Build();
    }

    private static ControlPlaneDbContext CreateDbContext(
        string connectionString)
    {
        var options =
            new DbContextOptionsBuilder<ControlPlaneDbContext>()
                .UseNpgsql(connectionString)
                .Options;

        return new ControlPlaneDbContext(options);
    }

    private static string GetTargetMigration(
        ControlPlaneDbContext db)
    {
        return db.Database.GetMigrations()
            .Single(migration => migration.EndsWith(
                "_RequireProjectOrganization",
                StringComparison.Ordinal));
    }

    private sealed record SeedData(
        Guid UserId,
        Guid OrganizationId,
        Guid ProjectId);

    private static async Task<SeedData> SeedProjectAsync(
        ControlPlaneDbContext db)
    {
        var userId = Guid.CreateVersion7();
        var organizationId = Guid.CreateVersion7();
        var projectId = Guid.CreateVersion7();

        var subject = userId.ToString();
        var createdAt = DateTime.UtcNow;

        var organizationName =
            $"Organization-{Guid.NewGuid():N}";

        var projectName =
            $"Project-{Guid.NewGuid():N}";

        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO users
                ("Id", "Name", "Issuer", "Subject")
            VALUES
                ({userId}, 'Owner', 'migration-test', {subject})
            """,
            Ct);

        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO organizations
                ("Id", "Name", "OwnerId", "CreatedAt")
            VALUES
                ({organizationId}, {organizationName},
                 {userId}, {createdAt})
            """,
            Ct);

        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO organization_members
                ("OrganizationId", "UserId", "Role", "JoinedAt")
            VALUES
                ({organizationId}, {userId}, 'Admin', {createdAt})
            """,
            Ct);

        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO projects
                ("Id", "Name", "OwnerId",
                 "OrganizationId", "CreatedAt")
            VALUES
                ({projectId}, {projectName}, {userId},
                 {organizationId}, {createdAt})
            """,
            Ct);

        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO project_access
                ("ProjectId", "Visibility")
            VALUES
                ({projectId}, 'Private')
            """,
            Ct);

        return new SeedData(
            userId,
            organizationId,
            projectId);
    }

    private static Task<string> GetOrganizationColumnNullabilityAsync(
        ControlPlaneDbContext db)
    {
        return db.Database.SqlQueryRaw<string>(
            """
            SELECT is_nullable AS "Value"
            FROM information_schema.columns
            WHERE table_schema = 'public'
              AND table_name = 'projects'
              AND column_name = 'OrganizationId'
            """)
            .SingleAsync(Ct);
    }

    #endregion Helpers

    #region Migration Tests

    [Fact]
    public async Task RequireProjectOrganization_WithValidData_PreservesExistingProject()
    {
        // Arrange
        await using var postgres = CreateContainer();
        await postgres.StartAsync(Ct);

        await using var db = CreateDbContext(
            postgres.GetConnectionString());

        var migrator = db.GetService<IMigrator>();

        // Apply only migrations up to the previous schema.
        await migrator.MigrateAsync(
            PreviousMigration,
            Ct);

        var targetMigration = GetTargetMigration(db);

        Assert.DoesNotContain(
            targetMigration,
            await db.Database.GetAppliedMigrationsAsync(Ct));

        Assert.Equal(
            "YES",
            await GetOrganizationColumnNullabilityAsync(db));

        var seed = await SeedProjectAsync(db);

        // Act: upgrade the existing database.
        await migrator.MigrateAsync(
            targetMigration,
            Ct);

        // Assert: use a fresh DbContext.
        await using var verificationDb = CreateDbContext(
            postgres.GetConnectionString());

        Assert.Contains(
            targetMigration,
            await verificationDb.Database
                .GetAppliedMigrationsAsync(Ct));

        Assert.Equal(
            "NO",
            await GetOrganizationColumnNullabilityAsync(
                verificationDb));

        var project = await verificationDb.Projects
            .AsNoTracking()
            .Include(x => x.Organization)
            .Include(x => x.Owner)
            .Include(x => x.Access)
            .SingleAsync(
                x => x.Id == seed.ProjectId,
                Ct);

        Assert.Equal(
            seed.OrganizationId,
            project.OrganizationId);

        Assert.Equal(
            seed.OrganizationId,
            project.Organization.Id);

        Assert.Equal(
            seed.UserId,
            project.OwnerId);

        Assert.Equal(
            seed.UserId,
            project.Owner.Id);

        Assert.NotNull(project.Access);
    }

    [Fact]
    public async Task RequireProjectOrganization_WithNullOrganization_FailsWithoutDataLoss()
    {
        // Arrange
        await using var postgres = CreateContainer();
        await postgres.StartAsync(Ct);

        await using var db = CreateDbContext(
            postgres.GetConnectionString());

        var migrator = db.GetService<IMigrator>();

        await migrator.MigrateAsync(
            PreviousMigration,
            Ct);

        var targetMigration = GetTargetMigration(db);

        var seed = await SeedProjectAsync(db);

        // The previous schema allows a null organization.
        // Bypass the new domain model deliberately.
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            UPDATE projects
            SET "OrganizationId" = NULL
            WHERE "Id" = {seed.ProjectId}
            """,
            Ct);

        Assert.Equal(
            "YES",
            await GetOrganizationColumnNullabilityAsync(db));

        // Act
        var exception = await Assert.ThrowsAsync<PostgresException>(
            () => migrator.MigrateAsync(
                targetMigration,
                Ct));

        Assert.Equal(
            PostgresErrorCodes.NotNullViolation,
            exception.SqlState);

        // Assert: failed migration must not modify
        // the committed schema or delete the project.
        await using var verificationDb = CreateDbContext(
            postgres.GetConnectionString());

        var appliedMigrations = await verificationDb.Database
            .GetAppliedMigrationsAsync(Ct);

        Assert.Contains(
            PreviousMigration,
            appliedMigrations);

        Assert.DoesNotContain(
            targetMigration,
            appliedMigrations);

        Assert.Equal(
            "YES",
            await GetOrganizationColumnNullabilityAsync(
                verificationDb));

        // Raw SQL is necessary because the current EF Core
        // model no longer supports null organization IDs.
        var remainingProjects = await verificationDb.Database
            .SqlQuery<int>(
                $"""
                SELECT COUNT(*)::integer AS "Value"
                FROM projects
                WHERE "Id" = {seed.ProjectId}
                  AND "OrganizationId" IS NULL
                """)
            .SingleAsync(Ct);

        Assert.Equal(1, remainingProjects);
    }

    #endregion Migration Tests
}
