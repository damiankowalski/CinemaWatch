using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CinemaWatch.Server.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddAccountUsage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "account_usage",
                columns: table => new
                {
                    user_id = table.Column<string>(type: "text", nullable: false),
                    hour = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    wizard_loadings = table.Column<int>(type: "integer", nullable: false),
                    wizard_requests = table.Column<int>(type: "integer", nullable: false),
                    check_now = table.Column<int>(type: "integer", nullable: false),
                    notifications = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_account_usage", x => new { x.user_id, x.hour });
                    table.ForeignKey(
                        name: "fk_account_usage_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_account_usage_hour",
                table: "account_usage",
                column: "hour");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "account_usage");
        }
    }
}
