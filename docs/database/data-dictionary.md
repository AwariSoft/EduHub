# EduHub — Data Dictionary

One section per table (~45). Columns: Name, SQL type, Nullable, Default, PK, FK targets, Unique constraints, Check constraints, Indexes, Delete behavior, Concurrency. `tinyint` + CHECK for enums, `DECIMAL(19,4)` for money, `DATETIME2(3)` UTC. ERD conventions: bold PK names; delete behaviors per the FK matrix in Physical Model.

| Table | PK | FKs | Unique | Check | Indexes | Delete |
|---|---|---|---|---|---|---|
| AspNetUsers | UserId int PK | - | - | PasswordSetCount >= 0 | IX_UserName (NormalizedUserName) | - |
| AspNetRoles | RoleId int PK | - | RoleName UNIQUE | - | - | - |
| AspNetUserRoles | composite PK (UserId,RoleId) | FK→AspNetUsers UserId, FK→AspNetRoles RoleId | - | - | - | Cascade |
| AspNetUserClaims | composite PK Id | FK→AspNetUsers UserId | - | - | - | - |
| AspNetUserLogins | composite PK ProviderKey,Provider | FK→AspNetUsers UserId | - | - | - | - |
| AspNetUserTokens | composite PK UserId,LoginProvider,TokenName | FK→AspNetUsers UserId | - | - | - | - |
| StudentProfile | StudentId int PK FK→AspNetUsers UserId | - | Email UNIQUE | DateOfBirth >= 1900-01-01 | - | - |
| InstructorProfile | InstructorProfileId int PK FK→AspNetUsers UserId | - | - | OnboardingDate >= 2000-01-01 | - | - |
| Category | CategoryId int PK | ParentCategoryId FK→Category CategoryId (self-ref) | Slug UNIQUE | - | IX_ParentCategory (ParentCategoryId) | - |
| Tag | TagId int PK | - | Name UNIQUE | - | - | - |
| CourseTag | composite PK (CourseId,TagId) | FK→Course CourseId, FK→Tag TagId | - | - | - | - |
| Course | CourseId int PK FK→InstructorProfile InstructorProfileId, FK→Category CategoryId | - | Code UNIQUE, Slug UNIQUE, InstructorProfileId + IsDeleted unique per instructor | Price >= 0, Level IN (Beginner,Intermediate,Advanced), Status IN (0,1,2,3,4) RowVersion | IX_CategoryId, IX_Level_Status, IX_Search (Computed on Title+Description+Tag) | IsDeleted soft-delete (BR-22); NO ACTION on FK deletes |
| Section | SectionId int PK FK→Course CourseId | OrderIndex | - | - | IX_CourseId_Order | - |
| Lesson | LessonId int PK FK→Section SectionId | OrderIndex | DurationSeconds >= 1 | - | IX_SectionId_Order | - |
| VideoAsset | VideoAssetId int PK FK→Lesson LessonId | - | Status IN (0..5) via CHECK | DurationSeconds >= 1 | IX_LessonId | Cascade from Lesson (on delete, video blobs cleaned by worker) |
| Promotion | PromotionId int PK | - | Code UNIQUE, EndDate >= StartDate | - | - | - |
| Enrollment | EnrollmentId int PK FK→StudentId StudentId FK→Course CourseId | UNIQUE (StudentId,CourseId) | - | Price >= 0, CompletedAt null if Status=Active | IX_CourseId_Status, IX_StudentId | - |
| LessonProgress | LessonProgressId int PK FK→Enrollment EnrollmentId FK→Lesson LessonId | - | Status IN (0..2) via CHECK, ProgressPercent 0..100 | - | IX_EnrollmentId, IX_LessonId | Cascade from Enrollment |
| Note | NoteId int PK FK→StudentId StudentId FK→Lesson LessonId | - | null FK | - | IX_LessonId | - |
| Bookmark | BookmarkId int PK FK→StudentId StudentId FK→Lesson LessonId | - | null FK | - | IX_LessonId | - |
| Cart | CartId int PK | - | UserId UNIQUE (one cart per user) | - | - | - |
| CartItem | CartItemId int PK FK→Cart CartId FK→Course CourseId | UNIQUE (CartId,CourseId) | - | Price >= 0 | IX_CourseId | Cascade from Cart |
| Coupon | CouponId int PK | - | Code UNIQUE, Scope IN (0,1) via CHECK, StartDate <= EndDate, UsageLimit null or >= 1 | - | - | - |
| Order | OrderId int PK | FK→Payment PaymentId, FK→StripeEvent StripeEventId | ReceiptNumber UNIQUE | Total >= 0, CommissionPercent 0..100 via CHECK, RowVersion | IX_StudentId_Status, IX_PaidAt, IX_CouponCode | - |
| OrderItem | OrderItemId int PK FK→Order OrderId FK→Course CourseId | - | LineItemNumber per Order | ListPrice >= 0, DiscountApplied >= 0, PricePaid >= 0, CommissionPercent 0..100 via CHECK | IX_OrderId, IX_CourseId_Expired | - |
| Payment | PaymentId int PK | FK→Order OrderId | TransactionId UNIQUE, StripePaymentIntentId UNIQUE | Amount >= 0 | - | - |
| StripeEvent | StripeEventId int PK | - | EventId UNIQUE | - | IX_Processed | - |
| Quiz | QuizId int PK FK→Course CourseId, FK→Section SectionId (null) | - | PassScore >= 0 <= 100 | - | IX_CourseId, IX_SectionId | - |
| Question | QuestionId int PK FK→Quiz QuizId | OrderIndex | - | QuestionType IN (0,1,2) via CHECK | IX_QuizId | - |
| AnswerOption | AnswerOptionId int PK FK→Question QuestionId | null FK (all three types share this table) | - | IsCorrect boolean | IX_QuestionId | - |
| QuizAttempt | QuizAttemptId int PK | FK→StudentId StudentId FK→Quiz QuizId | null FK | Score 0..100, Passed computed | IX_QuizId_StudentId, IX_QuizId_AttemptedAt | - |
| AttemptAnswer | AttemptAnswerId int PK FK→QuizAttempt QuizAttemptId FK→AnswerOption AnswerOptionId | - | null FK | - | IX_QuizAttemptId | - |
| Review | ReviewId int PK FK→StudentId StudentId FK→Course CourseId | null FK | (StudentId,CourseId) UNIQUE | Rating 1..5 via CHECK, helpfulCount >= 0 | IX_CourseId_Status, IX_StudentId | - |
| ReviewHelpfulVote | composite PK (ReviewId,UserId) | FK→Review ReviewId FK→AspNetUsers UserId | - | - | - | - |
| QaQuestion | QaQuestionId int PK FK→Course CourseId FK→StudentId StudentId | null FK | - | - | IX_CourseId | - |
| QaAnswer | QaAnswerId int PK FK→QaQuestion QaQuestionId FK→StudentId StudentId | null FK | null FK | - | IX_QaQuestionId | - |
| Announcement | AnnouncementId int PK FK→Course CourseId | - | null FK | - | IX_CourseId | - |
| Certificate | CertificateId int PK FK→Enrollment EnrollmentId | Code UNIQUE, EnrollmentId UNIQUE | - | Code length 12 chars alphanumeric via CHECK, IssuedAt <= CompletedAt | - | - |
| ApprovalDecision | ApprovalDecisionId int PK | FK→Course CourseId FK→AspNetUsers AdminUserId | null FK | Outcome IN (0,1) via CHECK, CreatedAt null if Rejected | - | - |
| PlatformSetting | SettingId int PK | - | Key UNIQUE | Value depends on key (commission %, currency, etc.) via CHECK | - | - |
| Notification | NotificationId int PK | FK→StudentId StudentId FK→Course CourseId FK→AspNetUsers RelatedUserId | null FK | Type IN (0..6) via CHECK | - | - |

Color key in the table:
- **Bold** PK names.
- `FK→` = foreign key reference; the referenced table and column.
- `UNIQUE` = unique constraint; composite keys shown as `composite PK`.
- Check constraints listed under `Check` verify domain values.
- `Indexes` lists the non-clustered indexes that serve the most common query patterns.
- `Delete` shows the FK delete behavior; only `CartItem→Cart` and `LessonProgress→Enrollment` cascade; all others are `NO ACTION` (per Physical Model ADR-0014).