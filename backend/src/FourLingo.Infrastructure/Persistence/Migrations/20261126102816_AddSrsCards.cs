using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FourLingo.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSrsCards : Migration
    {
        /// <summary>
        /// Composite column lists are stored once, so the analyzer does not treat
        /// the repeated constant arrays as per-call allocations (CA1861). The
        /// generated code is otherwise unchanged.
        /// </summary>
        private static readonly string[] NextReviewAtUtcColumns = ["UserId", "NextReviewAtUtc"];

        private static readonly string[] SourceExerciseIdColumns = ["UserId", "SourceExerciseId"];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SrsCards",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    UserId = table.Column<Guid>(type: "TEXT", nullable: false),
                    SourceExerciseId = table.Column<Guid>(type: "TEXT", nullable: false),
                    TagCode = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    TagName = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                    Prompt = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: false),
                    Answer = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: false),
                    Ease = table.Column<decimal>(type: "TEXT", nullable: false),
                    IntervalDays = table.Column<int>(type: "INTEGER", nullable: false),
                    Repetitions = table.Column<int>(type: "INTEGER", nullable: false),
                    NextReviewAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    LastReviewedAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SrsCards", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SrsCards_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SrsCards_UserId_NextReviewAtUtc",
                table: "SrsCards",
                columns: NextReviewAtUtcColumns);

            migrationBuilder.CreateIndex(
                name: "IX_SrsCards_UserId_SourceExerciseId",
                table: "SrsCards",
                columns: SourceExerciseIdColumns,
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SrsCards");
        }
    }
}
