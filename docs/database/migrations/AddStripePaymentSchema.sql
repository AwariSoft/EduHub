SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET XACT_ABORT ON;
GO
BEGIN TRANSACTION;
GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128072617_AddStripePaymentSchema'
)
BEGIN
    ALTER TABLE [Order] DROP CONSTRAINT [CK_Order_Status];
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128072617_AddStripePaymentSchema'
)
BEGIN
    ALTER TABLE [Enrollment] DROP CONSTRAINT [CK_Enrollment_Status];
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128072617_AddStripePaymentSchema'
)
BEGIN
    ALTER TABLE [OrderItem] ADD [CommissionPercent] decimal(5,2) NOT NULL DEFAULT 0.0;
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128072617_AddStripePaymentSchema'
)
BEGIN
    ALTER TABLE [OrderItem] ADD [InstructorEarning] decimal(19,4) NOT NULL DEFAULT 0.0;
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128072617_AddStripePaymentSchema'
)
BEGIN
    ALTER TABLE [OrderItem] ADD [InstructorProfileId] int NULL;
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128072617_AddStripePaymentSchema'
)
BEGIN
    ALTER TABLE [OrderItem] ADD [PlatformFee] decimal(19,4) NOT NULL DEFAULT 0.0;
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128072617_AddStripePaymentSchema'
)
BEGIN
    ALTER TABLE [Order] ADD [CommissionPercent] decimal(5,2) NOT NULL DEFAULT 0.0;
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128072617_AddStripePaymentSchema'
)
BEGIN
    ALTER TABLE [Order] ADD [Currency] nvarchar(3) NOT NULL DEFAULT N'';
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128072617_AddStripePaymentSchema'
)
BEGIN
    ALTER TABLE [Order] ADD [ExpiresAtUtc] datetime2 NULL;
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128072617_AddStripePaymentSchema'
)
BEGIN
    ALTER TABLE [Order] ADD [RefundedAtUtc] datetime2 NULL;
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128072617_AddStripePaymentSchema'
)
BEGIN
    ALTER TABLE [Order] ADD [RefundedTotal] decimal(19,4) NOT NULL DEFAULT 0.0;
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128072617_AddStripePaymentSchema'
)
BEGIN
    ALTER TABLE [Order] ADD [StripePaymentIntentId] nvarchar(255) NULL;
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128072617_AddStripePaymentSchema'
)
BEGIN
    ALTER TABLE [Order] ADD [StripeSessionId] nvarchar(255) NULL;
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128072617_AddStripePaymentSchema'
)
BEGIN
    ALTER TABLE [Enrollment] ADD [OrderId] int NULL;
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128072617_AddStripePaymentSchema'
)
BEGIN
    ALTER TABLE [Enrollment] ADD [RevokedAtUtc] datetime2 NULL;
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128072617_AddStripePaymentSchema'
)
BEGIN
    ALTER TABLE [Enrollment] ADD [RevokedReason] nvarchar(256) NULL;
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128072617_AddStripePaymentSchema'
)
BEGIN
    ALTER TABLE [Coupon] ADD [ReservedCount] int NOT NULL DEFAULT 0;
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128072617_AddStripePaymentSchema'
)
BEGIN
    CREATE TABLE [CouponReservation] (
        [CouponReservationId] int NOT NULL IDENTITY,
        [CouponId] int NOT NULL,
        [StudentId] int NOT NULL,
        [OrderId] int NOT NULL,
        [Status] tinyint NOT NULL,
        [ExpiresAtUtc] datetime2 NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_CouponReservation] PRIMARY KEY ([CouponReservationId]),
        CONSTRAINT [CK_CouponReservation_Status] CHECK ([Status] IN (0,1,2)),
        CONSTRAINT [FK_CouponReservation_Coupon_CouponId] FOREIGN KEY ([CouponId]) REFERENCES [Coupon] ([CouponId]),
        CONSTRAINT [FK_CouponReservation_Order_OrderId] FOREIGN KEY ([OrderId]) REFERENCES [Order] ([OrderId]),
        CONSTRAINT [FK_CouponReservation_StudentProfiles_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [StudentProfiles] ([StudentId])
    );
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128072617_AddStripePaymentSchema'
)
BEGIN
    CREATE TABLE [OrderRefund] (
        [OrderRefundId] int NOT NULL IDENTITY,
        [OrderId] int NOT NULL,
        [StripeRefundId] nvarchar(255) NOT NULL,
        [Amount] decimal(19,4) NOT NULL,
        [Currency] nvarchar(3) NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_OrderRefund] PRIMARY KEY ([OrderRefundId]),
        CONSTRAINT [CK_OrderRefund_Amount] CHECK ([Amount] > 0),
        CONSTRAINT [FK_OrderRefund_Order_OrderId] FOREIGN KEY ([OrderId]) REFERENCES [Order] ([OrderId])
    );
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128072617_AddStripePaymentSchema'
)
BEGIN
    CREATE TABLE [PaymentDiscrepancy] (
        [PaymentDiscrepancyId] int NOT NULL IDENTITY,
        [OrderId] int NULL,
        [Kind] nvarchar(50) NOT NULL,
        [StripeObjectId] nvarchar(255) NULL,
        [Detail] nvarchar(2000) NOT NULL,
        [DetectedAtUtc] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        [ResolvedAtUtc] datetime2 NULL,
        CONSTRAINT [PK_PaymentDiscrepancy] PRIMARY KEY ([PaymentDiscrepancyId]),
        CONSTRAINT [FK_PaymentDiscrepancy_Order_OrderId] FOREIGN KEY ([OrderId]) REFERENCES [Order] ([OrderId])
    );
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128072617_AddStripePaymentSchema'
)
BEGIN
    CREATE TABLE [StripeEvent] (
        [StripeEventId] int NOT NULL IDENTITY,
        [EventId] nvarchar(255) NOT NULL,
        [EventType] nvarchar(100) NOT NULL,
        [ReceivedAtUtc] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        [ProcessedAtUtc] datetime2 NULL,
        [Attempts] int NOT NULL,
        [LastError] nvarchar(2000) NULL,
        CONSTRAINT [PK_StripeEvent] PRIMARY KEY ([StripeEventId]),
        CONSTRAINT [CK_StripeEvent_Attempts] CHECK ([Attempts] >= 0)
    );
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128072617_AddStripePaymentSchema'
)
BEGIN
    CREATE TABLE [OrderItemRefund] (
        [OrderItemRefundId] int NOT NULL IDENTITY,
        [OrderRefundId] int NOT NULL,
        [OrderItemId] int NOT NULL,
        [Amount] decimal(19,4) NOT NULL,
        CONSTRAINT [PK_OrderItemRefund] PRIMARY KEY ([OrderItemRefundId]),
        CONSTRAINT [CK_OrderItemRefund_Amount] CHECK ([Amount] > 0),
        CONSTRAINT [FK_OrderItemRefund_OrderItem_OrderItemId] FOREIGN KEY ([OrderItemId]) REFERENCES [OrderItem] ([OrderItemId]),
        CONSTRAINT [FK_OrderItemRefund_OrderRefund_OrderRefundId] FOREIGN KEY ([OrderRefundId]) REFERENCES [OrderRefund] ([OrderRefundId])
    );
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128072617_AddStripePaymentSchema'
)
BEGIN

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

END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128072617_AddStripePaymentSchema'
)
BEGIN
    DECLARE @var nvarchar(max);
    SELECT @var = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[OrderItem]') AND [c].[name] = N'InstructorProfileId');
    IF @var IS NOT NULL EXEC(N'ALTER TABLE [OrderItem] DROP CONSTRAINT ' + @var + ';');
    ALTER TABLE [OrderItem] ALTER COLUMN [InstructorProfileId] int NOT NULL;
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128072617_AddStripePaymentSchema'
)
BEGIN
    CREATE INDEX [IX_OrderItem_InstructorProfileId] ON [OrderItem] ([InstructorProfileId]);
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128072617_AddStripePaymentSchema'
)
BEGIN
    EXEC(N'ALTER TABLE [OrderItem] ADD CONSTRAINT [CK_OrderItem_Commission_Percent] CHECK ([CommissionPercent] >= 0 AND [CommissionPercent] <= 100)');
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128072617_AddStripePaymentSchema'
)
BEGIN
    EXEC(N'ALTER TABLE [OrderItem] ADD CONSTRAINT [CK_OrderItem_Split] CHECK ([PlatformFee] >= 0 AND [InstructorEarning] >= 0 AND [PlatformFee] + [InstructorEarning] = [PricePaid])');
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128072617_AddStripePaymentSchema'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_Order_StripePaymentIntentId] ON [Order] ([StripePaymentIntentId]) WHERE [StripePaymentIntentId] IS NOT NULL');
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128072617_AddStripePaymentSchema'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_Order_StripeSessionId] ON [Order] ([StripeSessionId]) WHERE [StripeSessionId] IS NOT NULL');
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128072617_AddStripePaymentSchema'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_Order_Student_Pending] ON [Order] ([StudentId]) WHERE [Status] = 0');
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128072617_AddStripePaymentSchema'
)
BEGIN
    EXEC(N'ALTER TABLE [Order] ADD CONSTRAINT [CK_Order_Commission_Percent] CHECK ([CommissionPercent] >= 0 AND [CommissionPercent] <= 100)');
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128072617_AddStripePaymentSchema'
)
BEGIN
    EXEC(N'ALTER TABLE [Order] ADD CONSTRAINT [CK_Order_Refunded_Range] CHECK ([RefundedTotal] >= 0 AND [RefundedTotal] <= [Total])');
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128072617_AddStripePaymentSchema'
)
BEGIN
    EXEC(N'ALTER TABLE [Order] ADD CONSTRAINT [CK_Order_Status] CHECK ([Status] IN (0,1,2,3,4))');
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128072617_AddStripePaymentSchema'
)
BEGIN
    CREATE INDEX [IX_Enrollment_OrderId] ON [Enrollment] ([OrderId]);
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128072617_AddStripePaymentSchema'
)
BEGIN
    EXEC(N'ALTER TABLE [Enrollment] ADD CONSTRAINT [CK_Enrollment_Revoked_Consistency] CHECK (([Status] = 3 AND [RevokedAtUtc] IS NOT NULL) OR ([Status] <> 3 AND [RevokedAtUtc] IS NULL))');
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128072617_AddStripePaymentSchema'
)
BEGIN
    EXEC(N'ALTER TABLE [Enrollment] ADD CONSTRAINT [CK_Enrollment_Status] CHECK ([Status] IN (0,1,2,3))');
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128072617_AddStripePaymentSchema'
)
BEGIN
    EXEC(N'ALTER TABLE [Coupon] ADD CONSTRAINT [CK_Coupon_ReservedCount] CHECK ([ReservedCount] >= 0)');
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128072617_AddStripePaymentSchema'
)
BEGIN
    EXEC(N'ALTER TABLE [Coupon] ADD CONSTRAINT [CK_Coupon_Usage_Within_Limit] CHECK ([UsageLimit] IS NULL OR [UsedCount] + [ReservedCount] <= [UsageLimit])');
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128072617_AddStripePaymentSchema'
)
BEGIN
    CREATE INDEX [IX_CouponReservation_Coupon_Status] ON [CouponReservation] ([CouponId], [Status]);
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128072617_AddStripePaymentSchema'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_CouponReservation_Held_Expiry] ON [CouponReservation] ([ExpiresAtUtc]) WHERE [Status] = 0');
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128072617_AddStripePaymentSchema'
)
BEGIN
    CREATE INDEX [IX_CouponReservation_StudentId] ON [CouponReservation] ([StudentId]);
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128072617_AddStripePaymentSchema'
)
BEGIN
    CREATE UNIQUE INDEX [UX_CouponReservation_Order] ON [CouponReservation] ([OrderId]);
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128072617_AddStripePaymentSchema'
)
BEGIN
    CREATE INDEX [IX_OrderItemRefund_OrderItemId] ON [OrderItemRefund] ([OrderItemId]);
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128072617_AddStripePaymentSchema'
)
BEGIN
    CREATE UNIQUE INDEX [UX_OrderItemRefund_Refund_Item] ON [OrderItemRefund] ([OrderRefundId], [OrderItemId]);
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128072617_AddStripePaymentSchema'
)
BEGIN
    CREATE INDEX [IX_OrderRefund_OrderId] ON [OrderRefund] ([OrderId]);
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128072617_AddStripePaymentSchema'
)
BEGIN
    CREATE UNIQUE INDEX [UX_OrderRefund_StripeRefundId] ON [OrderRefund] ([StripeRefundId]);
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128072617_AddStripePaymentSchema'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_PaymentDiscrepancy_Open] ON [PaymentDiscrepancy] ([DetectedAtUtc]) WHERE [ResolvedAtUtc] IS NULL');
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128072617_AddStripePaymentSchema'
)
BEGIN
    CREATE INDEX [IX_PaymentDiscrepancy_OrderId] ON [PaymentDiscrepancy] ([OrderId]);
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128072617_AddStripePaymentSchema'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_StripeEvent_Unprocessed] ON [StripeEvent] ([ReceivedAtUtc]) WHERE [ProcessedAtUtc] IS NULL');
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128072617_AddStripePaymentSchema'
)
BEGIN
    CREATE UNIQUE INDEX [UX_StripeEvent_EventId] ON [StripeEvent] ([EventId]);
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128072617_AddStripePaymentSchema'
)
BEGIN
    ALTER TABLE [Enrollment] ADD CONSTRAINT [FK_Enrollment_Order_OrderId] FOREIGN KEY ([OrderId]) REFERENCES [Order] ([OrderId]);
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128072617_AddStripePaymentSchema'
)
BEGIN
    ALTER TABLE [OrderItem] ADD CONSTRAINT [FK_OrderItem_InstructorProfiles_InstructorProfileId] FOREIGN KEY ([InstructorProfileId]) REFERENCES [InstructorProfiles] ([InstructorProfileId]);
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261128072617_AddStripePaymentSchema'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261128072617_AddStripePaymentSchema', N'10.0.0');
END;

COMMIT;
GO

GO
