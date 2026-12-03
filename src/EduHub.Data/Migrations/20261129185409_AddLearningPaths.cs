using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EduHub.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddLearningPaths : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "LearningPath",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Title = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    Track = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    TargetRole = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    Skills = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    Level = table.Column<byte>(type: "tinyint", nullable: false),
                    IsPublished = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LearningPath", x => x.Id);
                    table.CheckConstraint("CK_LearningPath_Level", "[Level] IN (0,1,2)");
                });

            migrationBuilder.CreateTable(
                name: "LearningPathCourse",
                columns: table => new
                {
                    LearningPathId = table.Column<int>(type: "int", nullable: false),
                    CourseId = table.Column<int>(type: "int", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LearningPathCourse", x => new { x.LearningPathId, x.CourseId });
                    table.CheckConstraint("CK_LearningPathCourse_Order", "[SortOrder] > 0");
                    table.ForeignKey(
                        name: "FK_LearningPathCourse_Course_CourseId",
                        column: x => x.CourseId,
                        principalTable: "Course",
                        principalColumn: "CourseId");
                    table.ForeignKey(
                        name: "FK_LearningPathCourse_LearningPath_LearningPathId",
                        column: x => x.LearningPathId,
                        principalTable: "LearningPath",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "StudentLearningPath",
                columns: table => new
                {
                    StudentId = table.Column<int>(type: "int", nullable: false),
                    LearningPathId = table.Column<int>(type: "int", nullable: false),
                    JoinedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsSaved = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudentLearningPath", x => new { x.StudentId, x.LearningPathId });
                    table.ForeignKey(
                        name: "FK_StudentLearningPath_LearningPath_LearningPathId",
                        column: x => x.LearningPathId,
                        principalTable: "LearningPath",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_StudentLearningPath_StudentProfiles_StudentId",
                        column: x => x.StudentId,
                        principalTable: "StudentProfiles",
                        principalColumn: "StudentId");
                });

            migrationBuilder.CreateIndex(
                name: "IX_LearningPath_IsPublished_Track",
                table: "LearningPath",
                columns: new[] { "IsPublished", "Track" });

            migrationBuilder.CreateIndex(
                name: "IX_LearningPathCourse_CourseId",
                table: "LearningPathCourse",
                column: "CourseId");

            migrationBuilder.CreateIndex(
                name: "IX_LearningPathCourse_LearningPathId_SortOrder",
                table: "LearningPathCourse",
                columns: new[] { "LearningPathId", "SortOrder" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StudentLearningPath_LearningPathId",
                table: "StudentLearningPath",
                column: "LearningPathId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LearningPathCourse");

            migrationBuilder.DropTable(
                name: "StudentLearningPath");

            migrationBuilder.DropTable(
                name: "LearningPath");
        }
    }
}
