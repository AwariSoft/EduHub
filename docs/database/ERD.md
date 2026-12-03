# EduHub — Entity Relationship Diagram

Mermaid `erDiagram` split across 5 subject-area blocks so the diagram stays readable in markdown.

## 1. Identity & Profiles

```mermaid
erDiagram
    ASPNETUSERS ||--o{ ASPNETROLES : "has"
    ASPNETUSERS ||--o{ ASPNETUSERCLAIMS : "has"
    ASPNETUSERS ||--o{ ASPNETUSERLOGINS : "has"
    ASPNETUSERS ||--o{ ASPNETUSERTOKENS : "has"
    ASPNETUSERS }o--| STUDENTPROFILE : "is"
    ASPNETUSERS }o--| INSTRUCTORPROFILE : "is"
    STUDENTPROFILE ||--o{ ENROLLMENT : "makes"
    INSTRUCTORPROFILE ||--o{ COURSE : "owns"
    COURSE ||--o{ SECTION : "contains"
    SECTION ||--o{ LESSON : "contains"
    LESSON ||--o| VIDEOASSET : "has video"
    COURSE ||--o{ QUIZ : "has"
    QUIZ ||--o{ QUESTION : "contains"
    QUESTION ||--o{ ANSWEROPTION : "offers"
    ENROLLMENT ||--o{ LESSONPROGRESS : "tracks"
    LESSON ||--o{ LESSONPROGRESS : "progress of"
    ENROLLMENT ||--o| CERTIFICATE : "earns"
    COURSE ||--o{ REVIEW : "rated by"
    REVIEW ||--o{ REVIEWHELPFULVOTE : "receives"
    COURSE ||--o{ APPROVALDECISION : "reviewed in"
```

## 2. Catalog

```mermaid
erDiagram
    CATEGORY ||--o{ CATEGORY : "parent of"
    CATEGORY ||--o{ COURSE : "classifies"
    TAG ||--o{ COURSETAG : "attached to"
    COURSE ||--o{ COURSETAG : "has tag"
    COURSE ||--o{ ENROLLMENT : "receives"
    COURSE ||--o{ REVIEW : "rated by"
    COURSE ||--o{ QUIZ : "has"
    PROMOTION ||--o{ PROMOTIONCOURSE : "applies to"
```

## 3. Learning & Progress

```mermaid
erDiagram
    ENROLLMENT }o{ LESSONPROGRESS : "tracks"
    STUDENTPROFILE }o{ ENROLLMENT : "makes"
    COURSE ||--o{ ENROLLMENT : "receives"
    STUDENTPROFILE ||--o{ LESSONPROGRESS : "watches"
    LESSON ||--o{ LESSONPROGRESS : "progress of"
```

## 4. Commerce

```mermaid
erDiagram
    CART ||--o{ CARTITEM : "holds"
    COURSE ||--o{ CARTITEM : "in cart"
    COURSE ||--o{ ORDERITEM : "sold as"
    ORDER ||--o{ ORDERITEM : "lists"
    COURSE ||--o{ COUPON : "uses"
    COUPON ||--o{ ORDERITEM : "discount on"
    PAYMENT }o{ ORDER : "settles"
    ORDER ||--o{ PAYMENT : "reference"
    STRIEEVENT }o{ ORDER : "idempotent key"
```

## 5. Quizzes, Reviews & Admin

```mermaid
erDiagram
    QUIZ ||--o{ QUESTION : "contains"
    QUESTION ||--o{ ANSWEROPTION : "offers"
    QUIZ ||--o{ QUIZATTEMPT : "taken as"
    QUIZATTEMPT ||--o{ ATTEMPTANSWER : "records"
    COURSE ||--o{ REVIEW : "rated by"
    STUDENTPROFILE }o{ REVIEW : "authored by"
    REVIEW ||--o{ REVIEWHELPFULVOTE : "receives"
    COURSE ||--o{ CERTIFICATE : "earns"
    ENROLLMENT }o| CERTIFICATE : "earns"
    COURSE ||--o{ ANNOUNCEMENT : "has"
```

ERD conventions:

- **Bold** primary key column names.
- `FK` suffix denotes foreign keys; `unique` suffix denotes unique constraints.
- All `DateTime` columns are `DATETIME2(3) UTC` unless otherwise noted (see Physical Model).
- `ROWVERSION` on `COURSE`, `ORDER`, `COUPON` for optimistic concurrency.
- Every table has `CreatedAt` and `UpdatedAt` (not shown in diagram) via EF Core shadow properties.
- Delete behaviors: see the FK matrix in Physical Model; only `CartItem→Cart` and `LessonProgress→Enrollment` cascade; all other FKs use `NO ACTION`.

Table inventory (45 total):

- **Identity**: AspNetUsers, AspNetRoles, AspNetUserRoles, AspNetUserClaims, AspNetUserLogins, AspNetUserTokens (standard EF Core Identity)
- **Profiles**: StudentProfile, InstructorProfile
- **Catalog**: Category (self-referencing), Tag, CourseTag, Course, Section, Lesson, VideoAsset, Promotion
- **Learning**: Enrollment, LessonProgress, Note, Bookmark
- **Commerce**: Cart, CartItem, Coupon, Order, OrderItem, Payment, StripeEvent
- **Quizzes**: Quiz, Question, AnswerOption, QuizAttempt, AttemptAnswer
- **Social**: Review, ReviewHelpfulVote, QaQuestion, QaAnswer, Announcement
- **Cert**: Certificate
- **Admin**: ApprovalDecision, PlatformSetting, Notification