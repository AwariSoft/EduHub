using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EduHub.Data.Migrations;

public partial class AddInstructorNotificationPreferences : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(name: "ApprovalEmails", table: "InstructorProfiles", type: "bit", nullable: false, defaultValue: true);
        migrationBuilder.AddColumn<bool>(name: "EnrollmentEmails", table: "InstructorProfiles", type: "bit", nullable: false, defaultValue: true);
        migrationBuilder.AddColumn<bool>(name: "PlatformEmails", table: "InstructorProfiles", type: "bit", nullable: false, defaultValue: false);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "ApprovalEmails", table: "InstructorProfiles");
        migrationBuilder.DropColumn(name: "EnrollmentEmails", table: "InstructorProfiles");
        migrationBuilder.DropColumn(name: "PlatformEmails", table: "InstructorProfiles");
    }
}
