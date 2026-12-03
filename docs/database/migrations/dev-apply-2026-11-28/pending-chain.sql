SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET XACT_ABORT ON;
GO
BEGIN TRANSACTION;
GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127195905_AddLessonDescription'
)
BEGIN
    ALTER TABLE [Lesson] ADD [Description] nvarchar(max) NULL;
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127195905_AddLessonDescription'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261127195905_AddLessonDescription', N'10.0.0');
END;

COMMIT;
GO

BEGIN TRANSACTION;
GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127203051_AddVideoAsset'
)
BEGIN
    CREATE TABLE [VideoAsset] (
        [VideoAssetId] int NOT NULL IDENTITY,
        [LessonId] int NOT NULL,
        [Status] tinyint NOT NULL,
        [UploadBlobName] nvarchar(100) NOT NULL,
        [VideoBlobName] nvarchar(100) NULL,
        [PosterBlobName] nvarchar(100) NULL,
        [SourceContentType] nvarchar(64) NOT NULL,
        [ExpectedSizeBytes] bigint NOT NULL,
        [SourceSizeBytes] bigint NULL,
        [DurationSeconds] int NULL,
        [Attempts] int NOT NULL,
        [LastError] nvarchar(1000) NULL,
        [UploadExpiresAtUtc] datetime2(3) NOT NULL,
        [CreatedAtUtc] datetime2(3) NOT NULL,
        [UpdatedAtUtc] datetime2(3) NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_VideoAsset] PRIMARY KEY ([VideoAssetId]),
        CONSTRAINT [CK_VideoAsset_Attempts] CHECK ([Attempts] >= 0),
        CONSTRAINT [CK_VideoAsset_Duration] CHECK ([DurationSeconds] IS NULL OR [DurationSeconds] >= 1),
        CONSTRAINT [CK_VideoAsset_ExpectedSize] CHECK ([ExpectedSizeBytes] > 0),
        CONSTRAINT [CK_VideoAsset_SourceSize] CHECK ([SourceSizeBytes] IS NULL OR [SourceSizeBytes] > 0),
        CONSTRAINT [CK_VideoAsset_Status] CHECK ([Status] BETWEEN 0 AND 5),
        CONSTRAINT [FK_VideoAsset_Lesson_LessonId] FOREIGN KEY ([LessonId]) REFERENCES [Lesson] ([LessonId])
    );
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127203051_AddVideoAsset'
)
BEGIN
    CREATE INDEX [IX_VideoAsset_Status_UpdatedAtUtc] ON [VideoAsset] ([Status], [UpdatedAtUtc]);
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127203051_AddVideoAsset'
)
BEGIN
    CREATE UNIQUE INDEX [UX_VideoAsset_LessonId] ON [VideoAsset] ([LessonId]);
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127203051_AddVideoAsset'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261127203051_AddVideoAsset', N'10.0.0');
END;

COMMIT;
GO

BEGIN TRANSACTION;
GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127213744_AddEnrolmentQaAnnouncements'
)
BEGIN
    CREATE TABLE [Announcement] (
        [AnnouncementId] int NOT NULL IDENTITY,
        [CourseId] int NOT NULL,
        [Title] nvarchar(256) NOT NULL,
        [Body] nvarchar(max) NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        [UpdatedAtUtc] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_Announcement] PRIMARY KEY ([AnnouncementId]),
        CONSTRAINT [FK_Announcement_Course_CourseId] FOREIGN KEY ([CourseId]) REFERENCES [Course] ([CourseId])
    );
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127213744_AddEnrolmentQaAnnouncements'
)
BEGIN
    CREATE TABLE [Enrollment] (
        [EnrollmentId] int NOT NULL IDENTITY,
        [StudentId] int NOT NULL,
        [CourseId] int NOT NULL,
        [Status] tinyint NOT NULL,
        [PricePaid] decimal(19,4) NOT NULL,
        [EnrolledAtUtc] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        [CompletedAtUtc] datetime2 NULL,
        CONSTRAINT [PK_Enrollment] PRIMARY KEY ([EnrollmentId]),
        CONSTRAINT [CK_Enrollment_PricePaid_Nonneg] CHECK ([PricePaid] >= 0),
        CONSTRAINT [CK_Enrollment_Status] CHECK ([Status] IN (0,1,2)),
        CONSTRAINT [FK_Enrollment_Course_CourseId] FOREIGN KEY ([CourseId]) REFERENCES [Course] ([CourseId]),
        CONSTRAINT [FK_Enrollment_StudentProfiles_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [StudentProfiles] ([StudentId])
    );
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127213744_AddEnrolmentQaAnnouncements'
)
BEGIN
    CREATE TABLE [Notification] (
        [NotificationId] int NOT NULL IDENTITY,
        [UserId] int NOT NULL,
        [Type] tinyint NOT NULL,
        [Title] nvarchar(256) NOT NULL,
        [Body] nvarchar(1000) NOT NULL,
        [LinkUrl] nvarchar(512) NULL,
        [CreatedAtUtc] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        [ReadAtUtc] datetime2 NULL,
        CONSTRAINT [PK_Notification] PRIMARY KEY ([NotificationId]),
        CONSTRAINT [CK_Notification_Type] CHECK ([Type] IN (0,1,2,3,4,5,6)),
        CONSTRAINT [FK_Notification_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id])
    );
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127213744_AddEnrolmentQaAnnouncements'
)
BEGIN
    CREATE TABLE [QaQuestion] (
        [QaQuestionId] int NOT NULL IDENTITY,
        [CourseId] int NOT NULL,
        [StudentId] int NOT NULL,
        [Title] nvarchar(256) NOT NULL,
        [Body] nvarchar(max) NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_QaQuestion] PRIMARY KEY ([QaQuestionId]),
        CONSTRAINT [FK_QaQuestion_Course_CourseId] FOREIGN KEY ([CourseId]) REFERENCES [Course] ([CourseId]),
        CONSTRAINT [FK_QaQuestion_StudentProfiles_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [StudentProfiles] ([StudentId])
    );
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127213744_AddEnrolmentQaAnnouncements'
)
BEGIN
    CREATE TABLE [QaAnswer] (
        [QaAnswerId] int NOT NULL IDENTITY,
        [QaQuestionId] int NOT NULL,
        [AuthorUserId] int NOT NULL,
        [Body] nvarchar(max) NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_QaAnswer] PRIMARY KEY ([QaAnswerId]),
        CONSTRAINT [FK_QaAnswer_AspNetUsers_AuthorUserId] FOREIGN KEY ([AuthorUserId]) REFERENCES [AspNetUsers] ([Id]),
        CONSTRAINT [FK_QaAnswer_QaQuestion_QaQuestionId] FOREIGN KEY ([QaQuestionId]) REFERENCES [QaQuestion] ([QaQuestionId]) ON DELETE CASCADE
    );
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127213744_AddEnrolmentQaAnnouncements'
)
BEGIN
    CREATE INDEX [IX_Announcement_Course] ON [Announcement] ([CourseId], [CreatedAtUtc]);
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127213744_AddEnrolmentQaAnnouncements'
)
BEGIN
    CREATE INDEX [IX_Enrollment_Course_Status] ON [Enrollment] ([CourseId], [Status]);
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127213744_AddEnrolmentQaAnnouncements'
)
BEGIN
    CREATE INDEX [IX_Enrollment_StudentId] ON [Enrollment] ([StudentId]);
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127213744_AddEnrolmentQaAnnouncements'
)
BEGIN
    CREATE UNIQUE INDEX [UX_Enrollment_StudentId_CourseId] ON [Enrollment] ([StudentId], [CourseId]);
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127213744_AddEnrolmentQaAnnouncements'
)
BEGIN
    CREATE INDEX [IX_Notification_User] ON [Notification] ([UserId], [ReadAtUtc], [CreatedAtUtc]);
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127213744_AddEnrolmentQaAnnouncements'
)
BEGIN
    CREATE INDEX [IX_QaAnswer_AuthorUserId] ON [QaAnswer] ([AuthorUserId]);
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127213744_AddEnrolmentQaAnnouncements'
)
BEGIN
    CREATE INDEX [IX_QaAnswer_Question_CreatedAt] ON [QaAnswer] ([QaQuestionId], [CreatedAtUtc]);
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127213744_AddEnrolmentQaAnnouncements'
)
BEGIN
    CREATE INDEX [IX_QaQuestion_Course_CreatedAt] ON [QaQuestion] ([CourseId], [CreatedAtUtc]);
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127213744_AddEnrolmentQaAnnouncements'
)
BEGIN
    CREATE INDEX [IX_QaQuestion_StudentId] ON [QaQuestion] ([StudentId]);
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127213744_AddEnrolmentQaAnnouncements'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261127213744_AddEnrolmentQaAnnouncements', N'10.0.0');
END;

COMMIT;
GO

BEGIN TRANSACTION;
GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127223406_AddLessonProgress'
)
BEGIN
    CREATE TABLE [LessonProgress] (
        [LessonProgressId] int NOT NULL IDENTITY,
        [EnrollmentId] int NOT NULL,
        [LessonId] int NOT NULL,
        [CompletedAtUtc] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_LessonProgress] PRIMARY KEY ([LessonProgressId]),
        CONSTRAINT [FK_LessonProgress_Enrollment_EnrollmentId] FOREIGN KEY ([EnrollmentId]) REFERENCES [Enrollment] ([EnrollmentId]),
        CONSTRAINT [FK_LessonProgress_Lesson_LessonId] FOREIGN KEY ([LessonId]) REFERENCES [Lesson] ([LessonId])
    );
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127223406_AddLessonProgress'
)
BEGIN
    CREATE INDEX [IX_LessonProgress_LessonId] ON [LessonProgress] ([LessonId]);
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127223406_AddLessonProgress'
)
BEGIN
    CREATE UNIQUE INDEX [UX_LessonProgress_Enrollment_Lesson] ON [LessonProgress] ([EnrollmentId], [LessonId]);
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127223406_AddLessonProgress'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261127223406_AddLessonProgress', N'10.0.0');
END;

COMMIT;
GO

BEGIN TRANSACTION;
GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127224558_AddCommerce'
)
BEGIN
    CREATE TABLE [Cart] (
        [CartId] int NOT NULL IDENTITY,
        [StudentId] int NOT NULL,
        [CouponCode] nvarchar(32) NULL,
        [UpdatedAtUtc] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_Cart] PRIMARY KEY ([CartId]),
        CONSTRAINT [FK_Cart_StudentProfiles_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [StudentProfiles] ([StudentId])
    );
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127224558_AddCommerce'
)
BEGIN
    CREATE TABLE [Coupon] (
        [CouponId] int NOT NULL IDENTITY,
        [Code] nvarchar(32) NOT NULL,
        [DiscountPercent] decimal(5,2) NOT NULL,
        [Scope] tinyint NOT NULL,
        [CourseId] int NULL,
        [StartDateUtc] datetime2 NOT NULL,
        [EndDateUtc] datetime2 NOT NULL,
        [UsageLimit] int NULL,
        [UsedCount] int NOT NULL,
        [IsActive] bit NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Coupon] PRIMARY KEY ([CouponId]),
        CONSTRAINT [CK_Coupon_Dates] CHECK ([EndDateUtc] >= [StartDateUtc]),
        CONSTRAINT [CK_Coupon_DiscountPercent] CHECK ([DiscountPercent] > 0 AND [DiscountPercent] <= 100),
        CONSTRAINT [CK_Coupon_Scope] CHECK ([Scope] IN (0,1)),
        CONSTRAINT [CK_Coupon_Scope_Course] CHECK (([Scope] = 0 AND [CourseId] IS NULL) OR ([Scope] = 1 AND [CourseId] IS NOT NULL)),
        CONSTRAINT [CK_Coupon_UsageLimit] CHECK ([UsageLimit] IS NULL OR [UsageLimit] >= 1),
        CONSTRAINT [CK_Coupon_UsedCount] CHECK ([UsedCount] >= 0),
        CONSTRAINT [FK_Coupon_Course_CourseId] FOREIGN KEY ([CourseId]) REFERENCES [Course] ([CourseId])
    );
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127224558_AddCommerce'
)
BEGIN
    CREATE TABLE [Order] (
        [OrderId] int NOT NULL IDENTITY,
        [ReceiptNumber] nvarchar(32) NOT NULL,
        [StudentId] int NOT NULL,
        [Status] tinyint NOT NULL,
        [ListTotal] decimal(19,4) NOT NULL,
        [DiscountTotal] decimal(19,4) NOT NULL,
        [Total] decimal(19,4) NOT NULL,
        [CouponCode] nvarchar(32) NULL,
        [CreatedAtUtc] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        [PaidAtUtc] datetime2 NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Order] PRIMARY KEY ([OrderId]),
        CONSTRAINT [CK_Order_Status] CHECK ([Status] IN (0,1,2,3)),
        CONSTRAINT [CK_Order_Totals_Nonneg] CHECK ([ListTotal] >= 0 AND [DiscountTotal] >= 0 AND [Total] >= 0),
        CONSTRAINT [FK_Order_StudentProfiles_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [StudentProfiles] ([StudentId])
    );
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127224558_AddCommerce'
)
BEGIN
    CREATE TABLE [Promotion] (
        [PromotionId] int NOT NULL IDENTITY,
        [Code] nvarchar(32) NOT NULL,
        [Name] nvarchar(256) NOT NULL,
        [DiscountPercent] decimal(5,2) NOT NULL,
        [CourseId] int NULL,
        [StartDateUtc] datetime2 NOT NULL,
        [EndDateUtc] datetime2 NOT NULL,
        [IsActive] bit NOT NULL,
        CONSTRAINT [PK_Promotion] PRIMARY KEY ([PromotionId]),
        CONSTRAINT [CK_Promotion_Dates] CHECK ([EndDateUtc] >= [StartDateUtc]),
        CONSTRAINT [CK_Promotion_DiscountPercent] CHECK ([DiscountPercent] > 0 AND [DiscountPercent] <= 100),
        CONSTRAINT [FK_Promotion_Course_CourseId] FOREIGN KEY ([CourseId]) REFERENCES [Course] ([CourseId])
    );
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127224558_AddCommerce'
)
BEGIN
    CREATE TABLE [CartItem] (
        [CartItemId] int NOT NULL IDENTITY,
        [CartId] int NOT NULL,
        [CourseId] int NOT NULL,
        [AddedAtUtc] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_CartItem] PRIMARY KEY ([CartItemId]),
        CONSTRAINT [FK_CartItem_Cart_CartId] FOREIGN KEY ([CartId]) REFERENCES [Cart] ([CartId]) ON DELETE CASCADE,
        CONSTRAINT [FK_CartItem_Course_CourseId] FOREIGN KEY ([CourseId]) REFERENCES [Course] ([CourseId])
    );
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127224558_AddCommerce'
)
BEGIN
    CREATE TABLE [OrderItem] (
        [OrderItemId] int NOT NULL IDENTITY,
        [OrderId] int NOT NULL,
        [LineNumber] int NOT NULL,
        [CourseId] int NOT NULL,
        [CourseTitle] nvarchar(256) NOT NULL,
        [ListPrice] decimal(19,4) NOT NULL,
        [DiscountApplied] decimal(19,4) NOT NULL,
        [PricePaid] decimal(19,4) NOT NULL,
        CONSTRAINT [PK_OrderItem] PRIMARY KEY ([OrderItemId]),
        CONSTRAINT [CK_OrderItem_Amounts_Nonneg] CHECK ([ListPrice] >= 0 AND [DiscountApplied] >= 0 AND [PricePaid] >= 0),
        CONSTRAINT [FK_OrderItem_Course_CourseId] FOREIGN KEY ([CourseId]) REFERENCES [Course] ([CourseId]),
        CONSTRAINT [FK_OrderItem_Order_OrderId] FOREIGN KEY ([OrderId]) REFERENCES [Order] ([OrderId])
    );
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127224558_AddCommerce'
)
BEGIN
    CREATE UNIQUE INDEX [UX_Cart_StudentId] ON [Cart] ([StudentId]);
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127224558_AddCommerce'
)
BEGIN
    CREATE INDEX [IX_CartItem_CourseId] ON [CartItem] ([CourseId]);
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127224558_AddCommerce'
)
BEGIN
    CREATE UNIQUE INDEX [UX_CartItem_Cart_Course] ON [CartItem] ([CartId], [CourseId]);
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127224558_AddCommerce'
)
BEGIN
    CREATE INDEX [IX_Coupon_CourseId] ON [Coupon] ([CourseId]);
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127224558_AddCommerce'
)
BEGIN
    CREATE UNIQUE INDEX [UX_Coupon_Code] ON [Coupon] ([Code]);
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127224558_AddCommerce'
)
BEGIN
    CREATE INDEX [IX_Order_CouponCode] ON [Order] ([CouponCode]);
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127224558_AddCommerce'
)
BEGIN
    CREATE INDEX [IX_Order_PaidAt] ON [Order] ([PaidAtUtc]);
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127224558_AddCommerce'
)
BEGIN
    CREATE INDEX [IX_Order_Student_Status] ON [Order] ([StudentId], [Status]);
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127224558_AddCommerce'
)
BEGIN
    CREATE UNIQUE INDEX [UX_Order_ReceiptNumber] ON [Order] ([ReceiptNumber]);
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127224558_AddCommerce'
)
BEGIN
    CREATE INDEX [IX_OrderItem_CourseId] ON [OrderItem] ([CourseId]);
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127224558_AddCommerce'
)
BEGIN
    CREATE UNIQUE INDEX [UX_OrderItem_Order_Line] ON [OrderItem] ([OrderId], [LineNumber]);
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127224558_AddCommerce'
)
BEGIN
    CREATE INDEX [IX_Promotion_Active] ON [Promotion] ([StartDateUtc], [EndDateUtc], [IsActive]) INCLUDE ([Code]);
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127224558_AddCommerce'
)
BEGIN
    CREATE INDEX [IX_Promotion_CourseId] ON [Promotion] ([CourseId]);
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127224558_AddCommerce'
)
BEGIN
    CREATE UNIQUE INDEX [UX_Promotion_Code] ON [Promotion] ([Code]);
END;

GO
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127224558_AddCommerce'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261127224558_AddCommerce', N'10.0.0');
END;

COMMIT;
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
