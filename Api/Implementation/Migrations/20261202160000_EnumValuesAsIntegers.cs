using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Implementation.Migrations
{
    /// <inheritdoc />
    public partial class EnumValuesAsIntegers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE [OrganizationContracts]
                SET [Status] = CASE UPPER(LTRIM(RTRIM([Status])))
                    WHEN N'CURRENT' THEN N'1'
                    WHEN N'RENEWED' THEN N'2'
                    WHEN N'EXPIRED' THEN N'3'
                    ELSE [Status]
                END;
                """);

            migrationBuilder.AlterColumn<int>(
                name: "Status",
                table: "OrganizationContracts",
                type: "int",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(30)",
                oldMaxLength: 30);

            migrationBuilder.Sql("""
                UPDATE [Users]
                SET [Role] = CASE UPPER(LTRIM(RTRIM([Role])))
                    WHEN N'ADMIN' THEN N'1'
                    WHEN N'DIRECTOR' THEN N'2'
                    WHEN N'SUPPORTHEAD' THEN N'3'
                    WHEN N'SUPPORTAGENT' THEN N'4'
                    WHEN N'CUSTOMER' THEN N'5'
                    WHEN N'MARKETINGHEAD' THEN N'6'
                    WHEN N'SOCIALMEDIA' THEN N'7'
                    WHEN N'SALES' THEN N'8'
                    WHEN N'CUSTOMERRELATIONS' THEN N'9'
                    ELSE [Role]
                END;
                """);

            migrationBuilder.AlterColumn<int>(
                name: "Role",
                table: "Users",
                type: "int",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(50)",
                oldMaxLength: 50);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "Role",
                table: "Users",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.Sql("""
                UPDATE [Users]
                SET [Role] = CASE [Role]
                    WHEN N'1' THEN N'Admin'
                    WHEN N'2' THEN N'Director'
                    WHEN N'3' THEN N'SupportHead'
                    WHEN N'4' THEN N'SupportAgent'
                    WHEN N'5' THEN N'Customer'
                    WHEN N'6' THEN N'MarketingHead'
                    WHEN N'7' THEN N'SocialMedia'
                    WHEN N'8' THEN N'Sales'
                    WHEN N'9' THEN N'CustomerRelations'
                    ELSE [Role]
                END;
                """);

            migrationBuilder.AlterColumn<string>(
                name: "Status",
                table: "OrganizationContracts",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.Sql("""
                UPDATE [OrganizationContracts]
                SET [Status] = CASE [Status]
                    WHEN N'1' THEN N'Current'
                    WHEN N'2' THEN N'Renewed'
                    WHEN N'3' THEN N'Expired'
                    ELSE [Status]
                END;
                """);
        }
    }
}
