using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EduHub.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddVideoAsset : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "VideoAsset",
                columns: table => new
                {
                    VideoAssetId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    LessonId = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<byte>(type: "tinyint", nullable: false),
                    UploadBlobName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    VideoBlobName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    PosterBlobName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    SourceContentType = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    ExpectedSizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    SourceSizeBytes = table.Column<long>(type: "bigint", nullable: true),
                    DurationSeconds = table.Column<int>(type: "int", nullable: true),
                    Attempts = table.Column<int>(type: "int", nullable: false),
                    LastError = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    UploadExpiresAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VideoAsset", x => x.VideoAssetId);
                    table.CheckConstraint("CK_VideoAsset_Attempts", "[Attempts] >= 0");
                    table.CheckConstraint("CK_VideoAsset_Duration", "[DurationSeconds] IS NULL OR [DurationSeconds] >= 1");
                    table.CheckConstraint("CK_VideoAsset_ExpectedSize", "[ExpectedSizeBytes] > 0");
                    table.CheckConstraint("CK_VideoAsset_SourceSize", "[SourceSizeBytes] IS NULL OR [SourceSizeBytes] > 0");
                    table.CheckConstraint("CK_VideoAsset_Status", "[Status] BETWEEN 0 AND 5");
                    table.ForeignKey(
                        name: "FK_VideoAsset_Lesson_LessonId",
                        column: x => x.LessonId,
                        principalTable: "Lesson",
                        principalColumn: "LessonId");
                });

            migrationBuilder.CreateIndex(
                name: "IX_VideoAsset_Status_UpdatedAtUtc",
                table: "VideoAsset",
                columns: new[] { "Status", "UpdatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "UX_VideoAsset_LessonId",
                table: "VideoAsset",
                column: "LessonId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "VideoAsset");
        }
    }
}
