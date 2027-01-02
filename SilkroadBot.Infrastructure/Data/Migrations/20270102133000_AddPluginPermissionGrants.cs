using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SilkroadBot.Infrastructure.Data;

#nullable disable

namespace SilkroadBot.Infrastructure.Data.Migrations;

[DbContext(typeof(SilkroadBotDbContext))]
[Migration("20270102133000_AddPluginPermissionGrants")]
public sealed class AddPluginPermissionGrants : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "PluginPermissionGrants",
            columns: table => new
            {
                PluginId = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                Permission = table.Column<int>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PluginPermissionGrants", x => new { x.PluginId, x.Permission });
            });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "PluginPermissionGrants");
    }
}
