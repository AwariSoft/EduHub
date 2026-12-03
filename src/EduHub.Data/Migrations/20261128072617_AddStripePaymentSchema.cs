using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EduHub.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddStripePaymentSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Order_Status",
                table: "Order");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Enrollment_Status",
                table: "Enrollment");

            migrationBuilder.AddColumn<decimal>(
                name: "CommissionPercent",
                table: "OrderItem",
                type: "decimal(5,2)",
                precision: 5,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "InstructorEarning",
                table: "OrderItem",
                type: "decimal(19,4)",
                precision: 19,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            // Hand-edited for populated databases: added nullable, backfilled below, then made NOT NULL.
            migrationBuilder.AddColumn<int>(
                name: "InstructorProfileId",
                table: "OrderItem",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "PlatformFee",
                table: "OrderItem",
                type: "decimal(19,4)",
                precision: 19,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "CommissionPercent",
                table: "Order",
                type: "decimal(5,2)",
                precision: 5,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "Currency",
                table: "Order",
                type: "nvarchar(3)",
                maxLength: 3,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTime>(
                name: "ExpiresAtUtc",
                table: "Order",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "RefundedAtUtc",
                table: "Order",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "RefundedTotal",
                table: "Order",
                type: "decimal(19,4)",
                precision: 19,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "StripePaymentIntentId",
                table: "Order",
                type: "nvarchar(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "StripeSessionId",
                table: "Order",
                type: "nvarchar(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "OrderId",
                table: "Enrollment",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "RevokedAtUtc",
                table: "Enrollment",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RevokedReason",
                table: "Enrollment",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ReservedCount",
                table: "Coupon",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "CouponReservation",
                columns: table => new
                {
                    CouponReservationId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CouponId = table.Column<int>(type: "int", nullable: false),
                    StudentId = table.Column<int>(type: "int", nullable: false),
                    OrderId = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<byte>(type: "tinyint", nullable: false),
                    ExpiresAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CouponReservation", x => x.CouponReservationId);
                    table.CheckConstraint("CK_CouponReservation_Status", "[Status] IN (0,1,2)");
                    table.ForeignKey(
                        name: "FK_CouponReservation_Coupon_CouponId",
                        column: x => x.CouponId,
                        principalTable: "Coupon",
                        principalColumn: "CouponId");
                    table.ForeignKey(
                        name: "FK_CouponReservation_Order_OrderId",
                        column: x => x.OrderId,
                        principalTable: "Order",
                        principalColumn: "OrderId");
                    table.ForeignKey(
                        name: "FK_CouponReservation_StudentProfiles_StudentId",
                        column: x => x.StudentId,
                        principalTable: "StudentProfiles",
                        principalColumn: "StudentId");
                });

            migrationBuilder.CreateTable(
                name: "OrderRefund",
                columns: table => new
                {
                    OrderRefundId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OrderId = table.Column<int>(type: "int", nullable: false),
                    StripeRefundId = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    Currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrderRefund", x => x.OrderRefundId);
                    table.CheckConstraint("CK_OrderRefund_Amount", "[Amount] > 0");
                    table.ForeignKey(
                        name: "FK_OrderRefund_Order_OrderId",
                        column: x => x.OrderId,
                        principalTable: "Order",
                        principalColumn: "OrderId");
                });

            migrationBuilder.CreateTable(
                name: "PaymentDiscrepancy",
                columns: table => new
                {
                    PaymentDiscrepancyId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OrderId = table.Column<int>(type: "int", nullable: true),
                    Kind = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    StripeObjectId = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    Detail = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    DetectedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    ResolvedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaymentDiscrepancy", x => x.PaymentDiscrepancyId);
                    table.ForeignKey(
                        name: "FK_PaymentDiscrepancy_Order_OrderId",
                        column: x => x.OrderId,
                        principalTable: "Order",
                        principalColumn: "OrderId");
                });

            migrationBuilder.CreateTable(
                name: "StripeEvent",
                columns: table => new
                {
                    StripeEventId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EventId = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    EventType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ReceivedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    ProcessedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Attempts = table.Column<int>(type: "int", nullable: false),
                    LastError = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StripeEvent", x => x.StripeEventId);
                    table.CheckConstraint("CK_StripeEvent_Attempts", "[Attempts] >= 0");
                });

            migrationBuilder.CreateTable(
                name: "OrderItemRefund",
                columns: table => new
                {
                    OrderItemRefundId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OrderRefundId = table.Column<int>(type: "int", nullable: false),
                    OrderItemId = table.Column<int>(type: "int", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrderItemRefund", x => x.OrderItemRefundId);
                    table.CheckConstraint("CK_OrderItemRefund_Amount", "[Amount] > 0");
                    table.ForeignKey(
                        name: "FK_OrderItemRefund_OrderItem_OrderItemId",
                        column: x => x.OrderItemId,
                        principalTable: "OrderItem",
                        principalColumn: "OrderItemId");
                    table.ForeignKey(
                        name: "FK_OrderItemRefund_OrderRefund_OrderRefundId",
                        column: x => x.OrderRefundId,
                        principalTable: "OrderRefund",
                        principalColumn: "OrderRefundId");
                });

            // Legacy backfill (hand-written). Legacy orders predate commission, so commission is 0,
            // the whole amount goes to the instructor, and currency is the documented default USD.
            migrationBuilder.Sql(@"
SET XACT_ABORT ON;
UPDATE oi SET oi.InstructorProfileId = c.InstructorProfileId
FROM [OrderItem] oi INNER JOIN [Course] c ON c.CourseId = oi.CourseId
WHERE oi.InstructorProfileId IS NULL;

IF EXISTS (SELECT 1 FROM [OrderItem] WHERE [InstructorProfileId] IS NULL)
    THROW 50000, 'Backfill failed: OrderItem rows without an instructor profile.', 1;

UPDATE [OrderItem] SET [PlatformFee] = 0, [InstructorEarning] = [PricePaid], [CommissionPercent] = 0
WHERE [PlatformFee] = 0 AND [InstructorEarning] = 0;

UPDATE [Order] SET [Currency] = 'USD' WHERE [Currency] = '';

-- Legacy students may have several Pending orders; keep only the newest open checkout (plan §8).
UPDATE o SET o.[Status] = 2
FROM [Order] o
WHERE o.[Status] = 0
  AND o.[OrderId] < (SELECT MAX(p.[OrderId]) FROM [Order] p WHERE p.[StudentId] = o.[StudentId] AND p.[Status] = 0);
");

            migrationBuilder.AlterColumn<int>(
                name: "InstructorProfileId",
                table: "OrderItem",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_OrderItem_InstructorProfileId",
                table: "OrderItem",
                column: "InstructorProfileId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_OrderItem_Commission_Percent",
                table: "OrderItem",
                sql: "[CommissionPercent] >= 0 AND [CommissionPercent] <= 100");

            migrationBuilder.AddCheckConstraint(
                name: "CK_OrderItem_Split",
                table: "OrderItem",
                sql: "[PlatformFee] >= 0 AND [InstructorEarning] >= 0 AND [PlatformFee] + [InstructorEarning] = [PricePaid]");

            migrationBuilder.CreateIndex(
                name: "UX_Order_StripePaymentIntentId",
                table: "Order",
                column: "StripePaymentIntentId",
                unique: true,
                filter: "[StripePaymentIntentId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_Order_StripeSessionId",
                table: "Order",
                column: "StripeSessionId",
                unique: true,
                filter: "[StripeSessionId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_Order_Student_Pending",
                table: "Order",
                column: "StudentId",
                unique: true,
                filter: "[Status] = 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Order_Commission_Percent",
                table: "Order",
                sql: "[CommissionPercent] >= 0 AND [CommissionPercent] <= 100");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Order_Refunded_Range",
                table: "Order",
                sql: "[RefundedTotal] >= 0 AND [RefundedTotal] <= [Total]");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Order_Status",
                table: "Order",
                sql: "[Status] IN (0,1,2,3,4)");

            migrationBuilder.CreateIndex(
                name: "IX_Enrollment_OrderId",
                table: "Enrollment",
                column: "OrderId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Enrollment_Revoked_Consistency",
                table: "Enrollment",
                sql: "([Status] = 3 AND [RevokedAtUtc] IS NOT NULL) OR ([Status] <> 3 AND [RevokedAtUtc] IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Enrollment_Status",
                table: "Enrollment",
                sql: "[Status] IN (0,1,2,3)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Coupon_ReservedCount",
                table: "Coupon",
                sql: "[ReservedCount] >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Coupon_Usage_Within_Limit",
                table: "Coupon",
                sql: "[UsageLimit] IS NULL OR [UsedCount] + [ReservedCount] <= [UsageLimit]");

            migrationBuilder.CreateIndex(
                name: "IX_CouponReservation_Coupon_Status",
                table: "CouponReservation",
                columns: new[] { "CouponId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_CouponReservation_Held_Expiry",
                table: "CouponReservation",
                column: "ExpiresAtUtc",
                filter: "[Status] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_CouponReservation_StudentId",
                table: "CouponReservation",
                column: "StudentId");

            migrationBuilder.CreateIndex(
                name: "UX_CouponReservation_Order",
                table: "CouponReservation",
                column: "OrderId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OrderItemRefund_OrderItemId",
                table: "OrderItemRefund",
                column: "OrderItemId");

            migrationBuilder.CreateIndex(
                name: "UX_OrderItemRefund_Refund_Item",
                table: "OrderItemRefund",
                columns: new[] { "OrderRefundId", "OrderItemId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OrderRefund_OrderId",
                table: "OrderRefund",
                column: "OrderId");

            migrationBuilder.CreateIndex(
                name: "UX_OrderRefund_StripeRefundId",
                table: "OrderRefund",
                column: "StripeRefundId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PaymentDiscrepancy_Open",
                table: "PaymentDiscrepancy",
                column: "DetectedAtUtc",
                filter: "[ResolvedAtUtc] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentDiscrepancy_OrderId",
                table: "PaymentDiscrepancy",
                column: "OrderId");

            migrationBuilder.CreateIndex(
                name: "IX_StripeEvent_Unprocessed",
                table: "StripeEvent",
                column: "ReceivedAtUtc",
                filter: "[ProcessedAtUtc] IS NULL");

            migrationBuilder.CreateIndex(
                name: "UX_StripeEvent_EventId",
                table: "StripeEvent",
                column: "EventId",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Enrollment_Order_OrderId",
                table: "Enrollment",
                column: "OrderId",
                principalTable: "Order",
                principalColumn: "OrderId");

            migrationBuilder.AddForeignKey(
                name: "FK_OrderItem_InstructorProfiles_InstructorProfileId",
                table: "OrderItem",
                column: "InstructorProfileId",
                principalTable: "InstructorProfiles",
                principalColumn: "InstructorProfileId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Enrollment_Order_OrderId",
                table: "Enrollment");

            migrationBuilder.DropForeignKey(
                name: "FK_OrderItem_InstructorProfiles_InstructorProfileId",
                table: "OrderItem");

            migrationBuilder.DropTable(
                name: "CouponReservation");

            migrationBuilder.DropTable(
                name: "OrderItemRefund");

            migrationBuilder.DropTable(
                name: "PaymentDiscrepancy");

            migrationBuilder.DropTable(
                name: "StripeEvent");

            migrationBuilder.DropTable(
                name: "OrderRefund");

            migrationBuilder.DropIndex(
                name: "IX_OrderItem_InstructorProfileId",
                table: "OrderItem");

            migrationBuilder.DropCheckConstraint(
                name: "CK_OrderItem_Commission_Percent",
                table: "OrderItem");

            migrationBuilder.DropCheckConstraint(
                name: "CK_OrderItem_Split",
                table: "OrderItem");

            migrationBuilder.DropIndex(
                name: "UX_Order_StripePaymentIntentId",
                table: "Order");

            migrationBuilder.DropIndex(
                name: "UX_Order_StripeSessionId",
                table: "Order");

            migrationBuilder.DropIndex(
                name: "UX_Order_Student_Pending",
                table: "Order");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Order_Commission_Percent",
                table: "Order");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Order_Refunded_Range",
                table: "Order");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Order_Status",
                table: "Order");

            migrationBuilder.DropIndex(
                name: "IX_Enrollment_OrderId",
                table: "Enrollment");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Enrollment_Revoked_Consistency",
                table: "Enrollment");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Enrollment_Status",
                table: "Enrollment");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Coupon_ReservedCount",
                table: "Coupon");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Coupon_Usage_Within_Limit",
                table: "Coupon");

            migrationBuilder.DropColumn(
                name: "CommissionPercent",
                table: "OrderItem");

            migrationBuilder.DropColumn(
                name: "InstructorEarning",
                table: "OrderItem");

            migrationBuilder.DropColumn(
                name: "InstructorProfileId",
                table: "OrderItem");

            migrationBuilder.DropColumn(
                name: "PlatformFee",
                table: "OrderItem");

            migrationBuilder.DropColumn(
                name: "CommissionPercent",
                table: "Order");

            migrationBuilder.DropColumn(
                name: "Currency",
                table: "Order");

            migrationBuilder.DropColumn(
                name: "ExpiresAtUtc",
                table: "Order");

            migrationBuilder.DropColumn(
                name: "RefundedAtUtc",
                table: "Order");

            migrationBuilder.DropColumn(
                name: "RefundedTotal",
                table: "Order");

            migrationBuilder.DropColumn(
                name: "StripePaymentIntentId",
                table: "Order");

            migrationBuilder.DropColumn(
                name: "StripeSessionId",
                table: "Order");

            migrationBuilder.DropColumn(
                name: "OrderId",
                table: "Enrollment");

            migrationBuilder.DropColumn(
                name: "RevokedAtUtc",
                table: "Enrollment");

            migrationBuilder.DropColumn(
                name: "RevokedReason",
                table: "Enrollment");

            migrationBuilder.DropColumn(
                name: "ReservedCount",
                table: "Coupon");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Order_Status",
                table: "Order",
                sql: "[Status] IN (0,1,2,3)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Enrollment_Status",
                table: "Enrollment",
                sql: "[Status] IN (0,1,2)");
        }
    }
}
