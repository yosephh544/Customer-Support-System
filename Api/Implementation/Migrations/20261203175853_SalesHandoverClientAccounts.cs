using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Implementation.Migrations
{
    /// <inheritdoc />
    public partial class SalesHandoverClientAccounts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ExistingOrganizationId",
                table: "Leads",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ProjectId",
                table: "Leads",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ClientAccounts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RelationshipManagerUserId = table.Column<string>(type: "nvarchar(450)", nullable: true),
                    SourceLeadId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Health = table.Column<int>(type: "int", nullable: false),
                    LastFollowUpAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    NextFollowUpDate = table.Column<DateOnly>(type: "date", nullable: true),
                    PromotionStatus = table.Column<int>(type: "int", nullable: false),
                    PromotionNotes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    PromotionUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    PromotionUpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ClientAccounts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ClientAccounts_Organizations_OrganizationId",
                        column: x => x.OrganizationId,
                        principalTable: "Organizations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ClientAccounts_Projects_ProjectId",
                        column: x => x.ProjectId,
                        principalTable: "Projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ClientAccounts_Users_RelationshipManagerUserId",
                        column: x => x.RelationshipManagerUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ClientFollowUps",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClientAccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecordedByUserId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Channel = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Health = table.Column<int>(type: "int", nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    NextFollowUpDate = table.Column<DateOnly>(type: "date", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ClientFollowUps", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ClientFollowUps_ClientAccounts_ClientAccountId",
                        column: x => x.ClientAccountId,
                        principalTable: "ClientAccounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ClientFollowUps_Users_RecordedByUserId",
                        column: x => x.RecordedByUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Leads_ExistingOrganizationId",
                table: "Leads",
                column: "ExistingOrganizationId");

            migrationBuilder.CreateIndex(
                name: "IX_Leads_ProjectId",
                table: "Leads",
                column: "ProjectId");

            migrationBuilder.CreateIndex(
                name: "IX_ClientAccounts_OrganizationId_ProjectId",
                table: "ClientAccounts",
                columns: new[] { "OrganizationId", "ProjectId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ClientAccounts_ProjectId",
                table: "ClientAccounts",
                column: "ProjectId");

            migrationBuilder.CreateIndex(
                name: "IX_ClientAccounts_PromotionStatus",
                table: "ClientAccounts",
                column: "PromotionStatus");

            migrationBuilder.CreateIndex(
                name: "IX_ClientAccounts_RelationshipManagerUserId",
                table: "ClientAccounts",
                column: "RelationshipManagerUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ClientFollowUps_ClientAccountId",
                table: "ClientFollowUps",
                column: "ClientAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_ClientFollowUps_RecordedByUserId",
                table: "ClientFollowUps",
                column: "RecordedByUserId");

            migrationBuilder.AddForeignKey(
                name: "FK_Leads_Organizations_ExistingOrganizationId",
                table: "Leads",
                column: "ExistingOrganizationId",
                principalTable: "Organizations",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // Customer Relations no longer works sales leads: open leads assigned to them go back to the
            // marketing head's unassigned queue so a Sales rep can pick them up. (Role 9 = CustomerRelations.)
            migrationBuilder.Sql(@"
UPDATE Leads SET AssignedSalesUserId = NULL
WHERE ConvertedOrganizationId IS NULL
  AND AssignedSalesUserId IN (SELECT Id FROM Users WHERE Role = 9);");

            migrationBuilder.AddForeignKey(
                name: "FK_Leads_Projects_ProjectId",
                table: "Leads",
                column: "ProjectId",
                principalTable: "Projects",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Leads_Organizations_ExistingOrganizationId",
                table: "Leads");

            migrationBuilder.DropForeignKey(
                name: "FK_Leads_Projects_ProjectId",
                table: "Leads");

            migrationBuilder.DropTable(
                name: "ClientFollowUps");

            migrationBuilder.DropTable(
                name: "ClientAccounts");

            migrationBuilder.DropIndex(
                name: "IX_Leads_ExistingOrganizationId",
                table: "Leads");

            migrationBuilder.DropIndex(
                name: "IX_Leads_ProjectId",
                table: "Leads");

            migrationBuilder.DropColumn(
                name: "ExistingOrganizationId",
                table: "Leads");

            migrationBuilder.DropColumn(
                name: "ProjectId",
                table: "Leads");
        }
    }
}
