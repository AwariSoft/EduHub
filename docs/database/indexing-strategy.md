# EduHub — Indexing Strategy

Per-table non-clustered indexes with the query pattern each serves, covering vs included columns, and write-cost trade-offs. Clustered indexes = primary keys (all tables). All `INCLUDE` columns avoid key lookups.

## 1. Catalog

| Table | Index | Query served |
|---|---|---|
| `Course` | `IX_Course_Category_Status_Level` (`CategoryId`, `Status`, `Level`) `INCLUDE (Title, Price, AverageRating, ReviewCount)` | Week 1 browse: filter by category + Published status + level |
| `Course` | `IX_Course_Level_Status` (`Level`, `Status`) `INCLUDE (Price)` | Filter by level (discounting use case) |
| `Course` | `IX_Course_Search` computed column on `Title + Description` + tags, filter `Status = Published` | Text search (LIKE/full-text if later upgraded) |
| `Category` | `IX_Category_Parent` (`ParentCategoryId`) `INCLUDE (Name, Slug)` | Subcategory navigation tree |
| `Tag` | `IX_Tag_Name` unique | Tag lookup by name |
| `CourseTag` | `IX_CourseTag_Tag` (`TagId`, `CourseId`) | Tag-based course listing |
| `Promotion` | `IX_Promotion_Active` (`StartDate`, `EndDate`, `IsActive`) `INCLUDE (Code)` | Active promotion scan at pricing time |

## 2. Commerce

| Table | Index | Query served |
|---|---|---|
| `Order` | `IX_Order_Student_Status` (`StudentId`, `Status`) `INCLUDE (PaidAt, Total)` | Student purchase history (FR-PAY-06) |
| `Order` | `IX_Order_PaidAt` (`PaidAt`) `INCLUDE (Total)` | Revenue trend analytics (FR-ANL-05) |
| `Order` | `IX_Order_CouponCode` (`CouponCode`) `INCLUDE (OrderId, Total)` | Coupon usage report |
| `OrderItem` | `IX_OrderItem_Order` (`OrderId`) `INCLUDE (CourseId, PricePaid)` | Order details / receipt lines |
| `OrderItem` | `IX_OrderItem_Course` (`CourseId`, `IsExpired`) `INCLUDE (PricePaid)` | Best-selling courses analytics (FR-ANL-01) |
| `CartItem` | `IX_CartItem_Cart` (`CartId`, `CourseId`) unique | Cart membership check |
| `Coupon` | `IX_Coupon_Code` unique | Coupon lookup at checkout |
| `StripeEvent` | `IX_StripeEvent_Processed` (`Processed`) `INCLUDE (EventId, CreatedAt)` | Idempotent webhook processing |
| `Payment` | `IX_Payment_Transaction` unique on `TransactionId` | Payment lookup |

## 3. Learning

| Table | Index | Query served |
|---|---|---|
| `Enrollment` | `IX_Enrollment_Student_Course` unique (`StudentId`, `CourseId`) | Duplicate-enrollment guard |
| `Enrollment` | `IX_Enrollment_Course_Status` (`CourseId`, `Status`) `INCLUDE (StudentId, CompletedAt)` | Completion rate analytics (FR-ANL-02) |
| `LessonProgress` | `IX_LessonProgress_Enrollment_Lesson` unique (`EnrollmentId`, `LessonId`) | Progress lookup per lesson |
| `LessonProgress` | `IX_LessonProgress_Lesson_Status` (`LessonId`, `Status`) | Engagement metrics (FR-ANL-04) |
| `Review` | `IX_Review_Course_Status` (`CourseId`, `Status`) `INCLUDE (Rating)` | Average rating + count per course (FR-REV-03, denormalized columns still needed on Course per ADR-0012) |
| `Review` | `IX_Review_Student` (`StudentId`) `INCLUDE (CourseId)` | Student's own reviews |
| `VideoAsset` | `IX_VideoAsset_Lesson` unique (`LessonId`) | Lesson → video lookup |
| `QaQuestion` | `IX_QaQuestion_Course` (`CourseId`, `CreatedAt`) `INCLUDE (Title)` | Q&A listing per course |

## 4. Admin & Certificates

| Table | Index | Query served |
|---|---|---|
| `Certificate` | `IX_Certificate_Code` unique | Public verification page (FR-CERT-04) |
| `Certificate` | `IX_Certificate_Enrollment` unique | Student's own certificate lookup |
| `Notification` | `IX_Notification_User_Read` (`StudentId`, `IsRead`, `CreatedAt DESC`) | Unread count poll (every 60 s per architecture) |
| `ApprovalDecision` | `IX_ApprovalDecision_Course_Status` (`CourseId`, `Outcome`) `INCLUDE (CreatedAt)` | Approval queue (FR-ADM-02) |

## 5. Identity

Standard EF Core Identity indexes: `IX_AspNetUsers_NormalizedUserName`, `IX_AspNetUsers_NormalizedEmail` (both unique, filtered), `IX_AspNetRoleClaims_RoleId`, etc.

## 6. Write-Cost Trade-Offs

- `Enrollment (StudentId, CourseId)` unique: protects duplicate enrollment (hard business rule); small write cost, acceptable.
- `CartItem (CartId, CourseId)` unique: protects duplicate cart lines; acceptable.
- `Order (StudentId, Status)` + `OrderItem (CourseId)`: drive analytics; write cost on every checkout, but checkout is not hot-path volume for an academic delivery.
- `Notification (StudentId, IsRead, CreatedAt DESC)`: supporting 60-second poll; write cost per notification is low.

## 7. Fill Factor

- `PRIMARY` filegroup default fill factor 100 (read-heavy academic load).
- Tables with heavy inserts (Order, Enrollment, LessonProgress, StripeEvent): fill factor 90.
- No filtered indexes except Identity columns; keep the schema simple (shortcut: revisit if index count grows beyond ~30).

## 8. What Is Out of Scope

- Filtered / partial indexes beyond Identity (kept simple).
- Full-text search (FR-CAT-03 text search uses computed-column LIKE or application-side filtering until volume justifies SQL Server Full-Text Search).
- Columnstore / partitioning for analytics (projected volume too low; ADR-0014 single-instance).