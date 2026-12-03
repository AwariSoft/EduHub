SET XACT_ABORT ON;
GO
BEGIN TRANSACTION;
GO
-- Guard: refuse to run unless OrderItemRefund is empty (approved precondition for AddRefundReversalColumns, option a).
IF EXISTS (SELECT 1 FROM [OrderItemRefund])
    THROW 50000, 'OrderItemRefund is not empty; AddRefundReversalColumns requires an empty table. Nothing applied.', 1;
GO
ALTER TABLE [OrderItemRefund] ADD [InstructorEarningReversed] decimal(19,4) NOT NULL CONSTRAINT [DF_OrderItemRefund_InstructorEarningReversed] DEFAULT 0.0;
GO
ALTER TABLE [OrderItemRefund] ADD [PlatformFeeReversed] decimal(19,4) NOT NULL CONSTRAINT [DF_OrderItemRefund_PlatformFeeReversed] DEFAULT 0.0;
GO
ALTER TABLE [OrderItemRefund] ADD CONSTRAINT [CK_OrderItemRefund_Reversal] CHECK ([PlatformFeeReversed] >= 0 AND [InstructorEarningReversed] >= 0 AND [PlatformFeeReversed] + [InstructorEarningReversed] = [Amount]);
GO
INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261128103819_AddRefundReversalColumns', N'10.0.0');
GO
COMMIT;
GO
