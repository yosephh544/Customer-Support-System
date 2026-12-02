using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Implementation.Migrations
{
    /// <inheritdoc />
    public partial class RenameUserRolesForModuleStructure : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE [Users] SET [Role] = 'SupportHead' WHERE [Role] = 'TeamLead';");
            migrationBuilder.Sql("UPDATE [Users] SET [Role] = 'MarketingHead' WHERE [Role] = 'MarketingLead';");
            migrationBuilder.Sql("UPDATE [Users] SET [Role] = 'Customer' WHERE [Role] = 'ClientPortalUser';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE [Users] SET [Role] = 'TeamLead' WHERE [Role] = 'SupportHead';");
            migrationBuilder.Sql("UPDATE [Users] SET [Role] = 'MarketingLead' WHERE [Role] = 'MarketingHead';");
            migrationBuilder.Sql("UPDATE [Users] SET [Role] = 'ClientPortalUser' WHERE [Role] = 'Customer';");
        }
    }
}
