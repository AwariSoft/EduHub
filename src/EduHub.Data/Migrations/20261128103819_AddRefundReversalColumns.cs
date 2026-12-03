using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EduHub.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddRefundReversalColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "InstructorEarningReversed",
                table: "OrderItemRefund",
                type: "decimal(19,4)",
                precision: 19,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "PlatformFeeReversed",
                table: "OrderItemRefund",
                type: "decimal(19,4)",
                precision: 19,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddCheckConstraint(
                name: "CK_OrderItemRefund_Reversal",
                table: "OrderItemRefund",
                sql: "[PlatformFeeReversed] >= 0 AND [InstructorEarningReversed] >= 0 AND [PlatformFeeReversed] + [InstructorEarningReversed] = [Amount]");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_OrderItemRefund_Reversal",
                table: "OrderItemRefund");

            migrationBuilder.DropColumn(
                name: "InstructorEarningReversed",
                table: "OrderItemRefund");

            migrationBuilder.DropColumn(
                name: "PlatformFeeReversed",
                table: "OrderItemRefund");
        }
    }
}
