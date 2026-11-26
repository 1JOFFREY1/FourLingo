using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FourLingo.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPendingDailyGoal : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "PendingDailyGoalFromLocalDate",
                table: "AspNetUsers",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PendingDailyGoalXp",
                table: "AspNetUsers",
                type: "INTEGER",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PendingDailyGoalFromLocalDate",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "PendingDailyGoalXp",
                table: "AspNetUsers");
        }
    }
}
