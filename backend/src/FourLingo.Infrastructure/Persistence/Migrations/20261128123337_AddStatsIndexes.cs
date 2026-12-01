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
#pragma warning disable CA1861 // EF-generated: the array is consumed once, when the migration runs.
                columns: new[] { "LessonId", "CompletedAtUtc" });
#pragma warning restore CA1861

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
