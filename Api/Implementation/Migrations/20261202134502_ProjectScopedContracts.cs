using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Implementation.Migrations
{
    /// <inheritdoc />
    public partial class ProjectScopedContracts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_OrganizationContracts_OrganizationId_Status_EndDate",
                table: "OrganizationContracts");

            migrationBuilder.AddColumn<Guid>(
                name: "ProjectId",
                table: "OrganizationContracts",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.Sql(
                "UPDATE c SET c.[ProjectId] = p.[ProjectId] " +
                "FROM [OrganizationContracts] c " +
                "CROSS APPLY (SELECT TOP 1 op.[ProjectId] FROM [OrganizationProjects] op " +
                "WHERE op.[OrganizationId] = c.[OrganizationId] " +
                "ORDER BY op.[AddedAt] ASC, op.[ProjectId] ASC) p;");

            migrationBuilder.Sql(
                "CREATE TABLE #LegacyContractProjects ([OrganizationId] uniqueidentifier, [ProjectId] uniqueidentifier); " +
                "INSERT INTO #LegacyContractProjects ([OrganizationId], [ProjectId]) " +
                "SELECT c.[OrganizationId], NEWID() FROM [OrganizationContracts] c " +
                "WHERE c.[ProjectId] = '00000000-0000-0000-0000-000000000000' " +
                "GROUP BY c.[OrganizationId]; " +
                "INSERT INTO [Projects] ([Id], [Name], [Description], [Status], [StartDate], [EndDate], [SupportWindowMonths], [CreatedAt]) " +
                "SELECT lp.[ProjectId], LEFT(o.[Name] + N' – Legacy Support Coverage', 150), " +
                "N'Auto-created during the per-project contract migration to hold legacy contracts.', 1, NULL, NULL, 12, SYSUTCDATETIME() " +
                "FROM #LegacyContractProjects lp JOIN [Organizations] o ON o.[Id] = lp.[OrganizationId]; " +
                "INSERT INTO [OrganizationProjects] ([OrganizationId], [ProjectId], [AddedAt]) " +
                "SELECT lp.[OrganizationId], lp.[ProjectId], SYSUTCDATETIME() FROM #LegacyContractProjects lp; " +
                "UPDATE c SET c.[ProjectId] = lp.[ProjectId] " +
                "FROM [OrganizationContracts] c JOIN #LegacyContractProjects lp ON lp.[OrganizationId] = c.[OrganizationId] " +
                "WHERE c.[ProjectId] = '00000000-0000-0000-0000-000000000000'; " +
                "DROP TABLE #LegacyContractProjects;");

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationContracts_OrganizationId_ProjectId_Status_EndDate",
                table: "OrganizationContracts",
                columns: new[] { "OrganizationId", "ProjectId", "Status", "EndDate" });

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationContracts_ProjectId",
                table: "OrganizationContracts",
                column: "ProjectId");

            migrationBuilder.AddForeignKey(
                name: "FK_OrganizationContracts_Projects_ProjectId",
                table: "OrganizationContracts",
                column: "ProjectId",
                principalTable: "Projects",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_OrganizationContracts_Projects_ProjectId",
                table: "OrganizationContracts");

            migrationBuilder.DropIndex(
                name: "IX_OrganizationContracts_OrganizationId_ProjectId_Status_EndDate",
                table: "OrganizationContracts");

            migrationBuilder.DropIndex(
                name: "IX_OrganizationContracts_ProjectId",
                table: "OrganizationContracts");

            migrationBuilder.DropColumn(
                name: "ProjectId",
                table: "OrganizationContracts");

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationContracts_OrganizationId_Status_EndDate",
                table: "OrganizationContracts",
                columns: new[] { "OrganizationId", "Status", "EndDate" });

            migrationBuilder.Sql(
                "DELETE FROM [Projects] WHERE [Description] = " +
                "N'Auto-created during the per-project contract migration to hold legacy contracts.';");
        }
    }
}
