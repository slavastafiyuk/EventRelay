using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EventRelay.ControlPlaneService.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class RequireProjectOrganization : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
        DO $$
        BEGIN
            IF EXISTS (
                SELECT 1
                FROM projects
                WHERE "OrganizationId" IS NULL
            ) THEN
                RAISE EXCEPTION
                    'Cannot require project organization: projects without organizations exist.'
                    USING ERRCODE = '23502';
            END IF;
        END $$;
        """);

        migrationBuilder.AlterColumn<Guid>(
            name: "OrganizationId",
            table: "projects",
            type: "uuid",
            nullable: false,
            oldClrType: typeof(Guid),
            oldType: "uuid",
            oldNullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<Guid>(
            name: "OrganizationId",
            table: "projects",
            type: "uuid",
            nullable: true,
            oldClrType: typeof(Guid),
            oldType: "uuid");
    }
}
