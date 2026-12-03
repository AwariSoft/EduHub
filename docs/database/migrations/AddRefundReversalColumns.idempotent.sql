BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128103819_AddRefundReversalColumns'
)
BEGIN
    ALTER TABLE [OrderItemRefund] ADD [InstructorEarningReversed] decimal(19,4) NOT NULL DEFAULT 0.0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128103819_AddRefundReversalColumns'
)
BEGIN
    ALTER TABLE [OrderItemRefund] ADD [PlatformFeeReversed] decimal(19,4) NOT NULL DEFAULT 0.0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128103819_AddRefundReversalColumns'
)
BEGIN
    EXEC(N'ALTER TABLE [OrderItemRefund] ADD CONSTRAINT [CK_OrderItemRefund_Reversal] CHECK ([PlatformFeeReversed] >= 0 AND [InstructorEarningReversed] >= 0 AND [PlatformFeeReversed] + [InstructorEarningReversed] = [Amount])');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128103819_AddRefundReversalColumns'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261128103819_AddRefundReversalColumns', N'10.0.0');
END;

COMMIT;
GO

