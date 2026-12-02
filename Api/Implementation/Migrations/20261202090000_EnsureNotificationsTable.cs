using Implementation.Datas;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Implementation.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261202090000_EnsureNotificationsTable")]
public partial class EnsureNotificationsTable : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            IF OBJECT_ID(N'[dbo].[Notifications]', N'U') IS NULL
            BEGIN
                CREATE TABLE [dbo].[Notifications] (
                    [Id] uniqueidentifier NOT NULL,
                    [UserId] nvarchar(450) NOT NULL,
                    [Title] nvarchar(150) NOT NULL,
                    [Message] nvarchar(1000) NOT NULL,
                    [Type] nvarchar(50) NOT NULL,
                    [IsRead] bit NOT NULL,
                    [RelatedEntityId] nvarchar(max) NULL,
                    [CreatedAt] datetime2 NOT NULL,
                    [ReadAt] datetime2 NULL,
                    CONSTRAINT [PK_Notifications] PRIMARY KEY ([Id])
                );
            END;

            IF NOT EXISTS (
                SELECT 1
                FROM sys.indexes
                WHERE [name] = N'IX_Notifications_CreatedAt'
                  AND [object_id] = OBJECT_ID(N'[dbo].[Notifications]'))
            BEGIN
                CREATE INDEX [IX_Notifications_CreatedAt]
                    ON [dbo].[Notifications] ([CreatedAt]);
            END;

            IF NOT EXISTS (
                SELECT 1
                FROM sys.indexes
                WHERE [name] = N'IX_Notifications_UserId_IsRead'
                  AND [object_id] = OBJECT_ID(N'[dbo].[Notifications]'))
            BEGIN
                CREATE INDEX [IX_Notifications_UserId_IsRead]
                    ON [dbo].[Notifications] ([UserId], [IsRead]);
            END;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // This repair may find a pre-existing table, so rollback must not delete its data.
    }
}
