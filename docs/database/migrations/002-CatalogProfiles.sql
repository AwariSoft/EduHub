BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127193325_CatalogProfiles'
)
BEGIN
    CREATE TABLE [Category] (
        [CategoryId] int NOT NULL IDENTITY,
        [ParentCategoryId] int NULL,
        [Name] nvarchar(256) NOT NULL,
        [Slug] nvarchar(64) NOT NULL,
        CONSTRAINT [PK_Category] PRIMARY KEY ([CategoryId]),
        CONSTRAINT [FK_Category_Category_ParentCategoryId] FOREIGN KEY ([ParentCategoryId]) REFERENCES [Category] ([CategoryId])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127193325_CatalogProfiles'
)
BEGIN
    CREATE TABLE [Tag] (
        [TagId] int NOT NULL IDENTITY,
        [Name] nvarchar(64) NOT NULL,
        CONSTRAINT [PK_Tag] PRIMARY KEY ([TagId])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127193325_CatalogProfiles'
)
BEGIN
    CREATE TABLE [Course] (
        [CourseId] int NOT NULL IDENTITY,
        [InstructorProfileId] int NOT NULL,
        [CategoryId] int NOT NULL,
        [Code] nvarchar(64) NOT NULL,
        [Slug] nvarchar(64) NOT NULL,
        [Title] nvarchar(256) NOT NULL,
        [Description] nvarchar(max) NOT NULL,
        [Price] decimal(19,4) NOT NULL,
        [Level] tinyint NOT NULL,
        [Status] tinyint NOT NULL,
        [ThumbnailPath] nvarchar(512) NULL,
        [AverageRating] decimal(3,2) NOT NULL DEFAULT 0.0,
        [ReviewCount] int NOT NULL DEFAULT 0,
        [IsDeleted] bit NOT NULL DEFAULT CAST(0 AS bit),
        [CreatedAtUtc] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        [UpdatedAtUtc] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        [PublishedAtUtc] datetime2 NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Course] PRIMARY KEY ([CourseId]),
        CONSTRAINT [CK_Course_AverageRating] CHECK ([AverageRating] BETWEEN 0 AND 5),
        CONSTRAINT [CK_Course_Level] CHECK ([Level] IN (0,1,2)),
        CONSTRAINT [CK_Course_Price_Nonneg] CHECK ([Price] >= 0),
        CONSTRAINT [CK_Course_Status] CHECK ([Status] IN (0,1,2,3,4)),
        CONSTRAINT [FK_Course_Category_CategoryId] FOREIGN KEY ([CategoryId]) REFERENCES [Category] ([CategoryId]),
        CONSTRAINT [FK_Course_InstructorProfiles_InstructorProfileId] FOREIGN KEY ([InstructorProfileId]) REFERENCES [InstructorProfiles] ([InstructorProfileId])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127193325_CatalogProfiles'
)
BEGIN
    CREATE TABLE [CourseTag] (
        [CourseId] int NOT NULL,
        [TagId] int NOT NULL,
        CONSTRAINT [PK_CourseTag] PRIMARY KEY ([CourseId], [TagId]),
        CONSTRAINT [FK_CourseTag_Course_CourseId] FOREIGN KEY ([CourseId]) REFERENCES [Course] ([CourseId]) ON DELETE CASCADE,
        CONSTRAINT [FK_CourseTag_Tag_TagId] FOREIGN KEY ([TagId]) REFERENCES [Tag] ([TagId])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127193325_CatalogProfiles'
)
BEGIN
    CREATE TABLE [Section] (
        [SectionId] int NOT NULL IDENTITY,
        [CourseId] int NOT NULL,
        [Title] nvarchar(256) NOT NULL,
        [OrderIndex] int NOT NULL,
        CONSTRAINT [PK_Section] PRIMARY KEY ([SectionId]),
        CONSTRAINT [FK_Section_Course_CourseId] FOREIGN KEY ([CourseId]) REFERENCES [Course] ([CourseId])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127193325_CatalogProfiles'
)
BEGIN
    CREATE TABLE [Lesson] (
        [LessonId] int NOT NULL IDENTITY,
        [SectionId] int NOT NULL,
        [Title] nvarchar(256) NOT NULL,
        [OrderIndex] int NOT NULL,
        [DurationSeconds] int NOT NULL,
        [IsFreePreview] bit NOT NULL,
        [VideoUrl] nvarchar(2048) NULL,
        CONSTRAINT [PK_Lesson] PRIMARY KEY ([LessonId]),
        CONSTRAINT [CK_Lesson_DurationSeconds] CHECK ([DurationSeconds] >= 1),
        CONSTRAINT [FK_Lesson_Section_SectionId] FOREIGN KEY ([SectionId]) REFERENCES [Section] ([SectionId])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127193325_CatalogProfiles'
)
BEGIN
    CREATE INDEX [IX_Category_ParentCategoryId] ON [Category] ([ParentCategoryId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127193325_CatalogProfiles'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Category_Slug] ON [Category] ([Slug]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127193325_CatalogProfiles'
)
BEGIN
    CREATE INDEX [IX_Course_CategoryId_Status_Level] ON [Course] ([CategoryId], [Status], [Level]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127193325_CatalogProfiles'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Course_Code] ON [Course] ([Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127193325_CatalogProfiles'
)
BEGIN
    CREATE INDEX [IX_Course_InstructorProfileId] ON [Course] ([InstructorProfileId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127193325_CatalogProfiles'
)
BEGIN
    CREATE INDEX [IX_Course_Level_Status] ON [Course] ([Level], [Status]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127193325_CatalogProfiles'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Course_Slug] ON [Course] ([Slug]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127193325_CatalogProfiles'
)
BEGIN
    CREATE INDEX [IX_CourseTag_TagId] ON [CourseTag] ([TagId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127193325_CatalogProfiles'
)
BEGIN
    CREATE INDEX [IX_Lesson_SectionId_OrderIndex] ON [Lesson] ([SectionId], [OrderIndex]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127193325_CatalogProfiles'
)
BEGIN
    CREATE INDEX [IX_Section_CourseId_OrderIndex] ON [Section] ([CourseId], [OrderIndex]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127193325_CatalogProfiles'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Tag_Name] ON [Tag] ([Name]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127193325_CatalogProfiles'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261127193325_CatalogProfiles', N'10.0.0');
END;

COMMIT;
GO

