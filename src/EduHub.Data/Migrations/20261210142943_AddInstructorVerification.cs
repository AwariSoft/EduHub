using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EduHub.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddInstructorVerification : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "InstructorApplication",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ApplicantUserId = table.Column<int>(type: "int", nullable: false),
                    Revision = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    ProfessionalTitle = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    Bio = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    Expertise = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    YearsOfExperience = table.Column<int>(type: "int", nullable: false),
                    Education = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    ProfessionalExperience = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    TeachingExperience = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    TeachingLanguages = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    EvidenceUrl = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: false),
                    TeachingDemoUrl = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: false),
                    TermsVersion = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    TermsAcceptedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    SubmittedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ReviewStartedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DecidedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InstructorApplication", x => x.Id);
                    table.CheckConstraint("CK_InstructorApplication_Experience", "[YearsOfExperience] BETWEEN 0 AND 80");
                    table.CheckConstraint("CK_InstructorApplication_Lifecycle", "([Status] = 0 AND [SubmittedAtUtc] IS NULL AND [ReviewStartedAtUtc] IS NULL AND [DecidedAtUtc] IS NULL) OR ([Status] = 1 AND [SubmittedAtUtc] IS NOT NULL AND [ReviewStartedAtUtc] IS NULL AND [DecidedAtUtc] IS NULL) OR ([Status] = 2 AND [SubmittedAtUtc] IS NOT NULL AND [ReviewStartedAtUtc] IS NOT NULL AND [DecidedAtUtc] IS NULL) OR ([Status] IN (3,4,5,6) AND [SubmittedAtUtc] IS NOT NULL AND [ReviewStartedAtUtc] IS NOT NULL AND [DecidedAtUtc] IS NOT NULL)");
                    table.CheckConstraint("CK_InstructorApplication_Revision", "[Revision] > 0");
                    table.CheckConstraint("CK_InstructorApplication_Status", "[Status] BETWEEN 0 AND 6");
                    table.CheckConstraint("CK_InstructorApplication_Terms", "([TermsVersion] IS NULL AND [TermsAcceptedAtUtc] IS NULL) OR ([TermsVersion] IS NOT NULL AND [TermsAcceptedAtUtc] IS NOT NULL)");
                    table.CheckConstraint("CK_InstructorApplication_Timestamps", "[UpdatedAtUtc] >= [CreatedAtUtc] AND ([TermsAcceptedAtUtc] IS NULL OR ([TermsAcceptedAtUtc] >= [CreatedAtUtc] AND [TermsAcceptedAtUtc] <= [UpdatedAtUtc])) AND ([SubmittedAtUtc] IS NULL OR ([SubmittedAtUtc] >= [CreatedAtUtc] AND [SubmittedAtUtc] <= [UpdatedAtUtc])) AND ([ReviewStartedAtUtc] IS NULL OR ([ReviewStartedAtUtc] >= [SubmittedAtUtc] AND [ReviewStartedAtUtc] <= [UpdatedAtUtc])) AND ([DecidedAtUtc] IS NULL OR ([DecidedAtUtc] >= [ReviewStartedAtUtc] AND [DecidedAtUtc] <= [UpdatedAtUtc]))");
                    table.ForeignKey(
                        name: "FK_InstructorApplication_AspNetUsers_ApplicantUserId",
                        column: x => x.ApplicantUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "InstructorDocument",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ApplicationId = table.Column<int>(type: "int", nullable: false),
                    DocumentType = table.Column<int>(type: "int", nullable: false),
                    BlobName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    OriginalFileName = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    ScanStatus = table.Column<int>(type: "int", nullable: false),
                    UploadedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ScannedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InstructorDocument", x => x.Id);
                    table.CheckConstraint("CK_InstructorDocument_ContentType", "([DocumentType] = 0 AND [ContentType] = 'application/pdf') OR ([DocumentType] = 1 AND [ContentType] IN ('application/pdf','image/jpeg','image/png'))");
                    table.CheckConstraint("CK_InstructorDocument_Scan", "([ScanStatus] = 0 AND [ScannedAtUtc] IS NULL) OR ([ScanStatus] IN (1,2) AND [ScannedAtUtc] IS NOT NULL AND [ScannedAtUtc] >= [UploadedAtUtc])");
                    table.CheckConstraint("CK_InstructorDocument_Size", "[SizeBytes] BETWEEN 1 AND 5242880");
                    table.CheckConstraint("CK_InstructorDocument_Type", "[DocumentType] IN (0,1)");
                    table.ForeignKey(
                        name: "FK_InstructorDocument_InstructorApplication_ApplicationId",
                        column: x => x.ApplicationId,
                        principalTable: "InstructorApplication",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "InstructorReview",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ApplicationId = table.Column<int>(type: "int", nullable: false),
                    ReviewerUserId = table.Column<int>(type: "int", nullable: false),
                    Decision = table.Column<int>(type: "int", nullable: false),
                    ExperienceScore = table.Column<int>(type: "int", nullable: false),
                    QualificationsScore = table.Column<int>(type: "int", nullable: false),
                    PortfolioScore = table.Column<int>(type: "int", nullable: false),
                    TeachingScore = table.Column<int>(type: "int", nullable: false),
                    CompletenessScore = table.Column<int>(type: "int", nullable: false),
                    EvidenceVerified = table.Column<bool>(type: "bit", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    ReviewedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InstructorReview", x => x.Id);
                    table.CheckConstraint("CK_InstructorReview_Approval", "[Decision] <> 0 OR ([EvidenceVerified] = 1 AND [TeachingScore] >= 20 AND ([ExperienceScore]+[QualificationsScore]+[PortfolioScore]+[TeachingScore]+[CompletenessScore]) >= 75)");
                    table.CheckConstraint("CK_InstructorReview_Decision", "[Decision] BETWEEN 0 AND 2");
                    table.CheckConstraint("CK_InstructorReview_Reason", "LEN(LTRIM(RTRIM([Reason]))) > 0");
                    table.CheckConstraint("CK_InstructorReview_Scores", "[ExperienceScore] BETWEEN 0 AND 20 AND [QualificationsScore] BETWEEN 0 AND 15 AND [PortfolioScore] BETWEEN 0 AND 25 AND [TeachingScore] BETWEEN 0 AND 30 AND [CompletenessScore] BETWEEN 0 AND 10");
                    table.ForeignKey(
                        name: "FK_InstructorReview_AspNetUsers_ReviewerUserId",
                        column: x => x.ReviewerUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_InstructorReview_InstructorApplication_ApplicationId",
                        column: x => x.ApplicationId,
                        principalTable: "InstructorApplication",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_InstructorApplication_ApplicantUserId_Revision",
                table: "InstructorApplication",
                columns: new[] { "ApplicantUserId", "Revision" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InstructorApplication_Status_SubmittedAtUtc",
                table: "InstructorApplication",
                columns: new[] { "Status", "SubmittedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "UX_InstructorApplication_ActiveApplicant",
                table: "InstructorApplication",
                column: "ApplicantUserId",
                unique: true,
                filter: "[Status] IN (0, 1, 2, 3)");

            migrationBuilder.CreateIndex(
                name: "IX_InstructorDocument_ApplicationId_DocumentType",
                table: "InstructorDocument",
                columns: new[] { "ApplicationId", "DocumentType" });

            migrationBuilder.CreateIndex(
                name: "IX_InstructorDocument_BlobName",
                table: "InstructorDocument",
                column: "BlobName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_InstructorDocument_Resume",
                table: "InstructorDocument",
                column: "ApplicationId",
                unique: true,
                filter: "[DocumentType] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_InstructorReview_ApplicationId",
                table: "InstructorReview",
                column: "ApplicationId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InstructorReview_ReviewerUserId",
                table: "InstructorReview",
                column: "ReviewerUserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "InstructorDocument");

            migrationBuilder.DropTable(
                name: "InstructorReview");

            migrationBuilder.DropTable(
                name: "InstructorApplication");
        }
    }
}
