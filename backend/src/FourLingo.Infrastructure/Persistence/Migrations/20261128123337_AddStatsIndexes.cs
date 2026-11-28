using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FourLingo.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddStatsIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_LessonAttempts_LessonId",
                table: "LessonAttempts");

            migrationBuilder.CreateIndex(
                name: "IX_LessonAttempts_CompletedAtUtc",
                table: "LessonAttempts",
                column: "CompletedAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_LessonAttempts_LessonId_CompletedAtUtc",
                table: "LessonAttempts",
                columns: new[] { "LessonId", "CompletedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_LessonAttempts_StartedAtUtc",
                table: "LessonAttempts",
                column: "StartedAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_ExerciseAttempts_AnsweredAtUtc",
                table: "ExerciseAttempts",
                column: "AnsweredAtUtc");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_LessonAttempts_CompletedAtUtc",
                table: "LessonAttempts");

            migrationBuilder.DropIndex(
                name: "IX_LessonAttempts_LessonId_CompletedAtUtc",
                table: "LessonAttempts");

            migrationBuilder.DropIndex(
                name: "IX_LessonAttempts_StartedAtUtc",
                table: "LessonAttempts");

            migrationBuilder.DropIndex(
                name: "IX_ExerciseAttempts_AnsweredAtUtc",
                table: "ExerciseAttempts");

            migrationBuilder.CreateIndex(
                name: "IX_LessonAttempts_LessonId",
                table: "LessonAttempts",
                column: "LessonId");
        }
    }
}
