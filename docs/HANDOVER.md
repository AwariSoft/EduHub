# EduHub graduation handover

EduHub connects learners, course authors and platform operators. Learners buy or enroll, work through private lessons, submit assessments and receive verifiable certificates. Instructors build and submit courses and track learner progress. Admins apply publication decisions and manage content, accounts and transactions.

## Operating guides

| Role | Workflow |
| --- | --- |
| Student | Register, confirm email and discover published courses through the catalog. Enroll for free or use the Stripe-enabled cart. Open **My Learning** to resume, navigate lessons, bookmark and take notes. Finish required quizzes. Open **My Certificates** to download or verify an award. Course details accept a review after 20% lesson completion. |
| Instructor | Apply through your profile and wait for approval. Open **Create Course** to enter metadata, price and thumbnail. Add sections, lessons, local media and assessments. Preview, then submit from the course editor. Use the review history to revise a rejected draft. Published courses appear in the public catalog. Use Analytics to see your own courses and recorded earnings. |
| Admin | Open **Course Approvals** to review curriculum and approve, reject with a reason, or unpublish. Use **User Management** to change access with a reason. Use **Payments** for receipts, historical lines and confirmed refunds. Initiate approved refunds in Stripe Dashboard and confirm reconciliation in EduHub. Create categories, subcategories and tags, and manage commission for new orders in **Platform Settings**. Apply a date range in **Sales reports** or **Revenue analytics**, then download daily settlement CSV. |

## Implemented architecture

ASP.NET Core MVC/Razor forms sit in EduHub.Web. Business workflows are in EduHub.Services. EduHub.Data manages EF Core, Identity tables, SQL Server and the Blob adapter. Several Admin controllers currently query Data directly. Layer tests enforce that Data does not depend on Services or Web, and that Services does not depend on Web.

```mermaid
flowchart LR
    Browser --> MVC["EduHub.Web / MVC and Razor"]
    MVC --> Services["EduHub.Services"]
    MVC --> Identity["ASP.NET Core Identity"]
    Services --> Data["EduHub.Data / EF Core"]
    MVC --> Data
    Identity --> Data
    Data --> SQL[("SQL Server")]
    Data --> Blob[("Private Azure Blob / Azurite")]
    Services <--> Stripe["Stripe Checkout and webhooks"]
```

```mermaid
classDiagram
    class CourseApprovalService {
        SubmitAsync()
        DecideAsync()
    }
    class StudentLearningService {
        RecordAsync()
        BookmarkAsync()
        SaveNoteAsync()
    }
    class StudentQuizService {
        StartAsync()
        SubmitAsync()
    }
    class IQuestionGrader {
        Grade()
    }
    class CourseCompletionObserver
    class CertificateService {
        IssueAsync()
        VerifyAsync()
    }
    class ICertificatePdfRenderer
    class CertificatesController
    StudentQuizService --> IQuestionGrader
    StudentLearningService ..> CourseCompletionObserver : publishes lesson completion
    StudentQuizService ..> CourseCompletionObserver : publishes quiz pass
    CourseCompletionObserver ..> CertificateService : publishes course completion
    CertificatesController --> CertificateService
    CertificatesController --> ICertificatePdfRenderer
```

```mermaid
sequenceDiagram
    actor Instructor
    participant EduHub
    actor Admin
    actor Student
    Instructor->>EduHub: Save curriculum and submit draft
    Admin->>EduHub: Review current course version
    alt Reject
        Admin->>EduHub: Record reason
        Instructor->>EduHub: Reopen, revise and resubmit
    else Approve
        Admin->>EduHub: Publish and record decision
        Student->>EduHub: Discover and enroll in course
    end
```

```mermaid
flowchart TD
    Access{Active enrollment?}
    Access -->|Yes| Play[Watch private lessons]
    Access -->|No| Enroll[Enroll or complete checkout]
    Enroll --> Access
    Play --> Gate{All lessons and required quizzes passed?}
    Gate -->|No| Play
    Gate -->|Yes| Issue[Issue completion certificate once]
    Issue --> Verify[Download or verify certificate]
```

```mermaid
erDiagram
    COURSE ||--o{ SECTION : contains
    SECTION ||--o{ LESSON : contains
    STUDENT_PROFILE ||--o{ ENROLLMENT : holds
    COURSE ||--o{ ENROLLMENT : has
    ENROLLMENT ||--o{ LESSON_PROGRESS : tracks
    ENROLLMENT ||--o{ STUDENT_LESSON_STATE : resumes
    ENROLLMENT ||--o{ STUDENT_LESSON_NOTE : owns
    COURSE ||--o{ QUIZ : defines
    QUIZ ||--o{ QUIZ_ATTEMPT : receives
    ENROLLMENT ||--o{ QUIZ_ATTEMPT : makes
    ENROLLMENT ||--o| COURSE_CERTIFICATE : earns
    COURSE ||--o{ COURSE_REVIEW : receives
    COURSE_REVIEW ||--o{ REVIEW_VOTE : receives
    ORDER ||--o{ ORDER_ITEM : snapshots
    ORDER ||--o{ ORDER_REFUND : records
    ORDER_REFUND ||--o{ ORDER_ITEM_REFUND : allocates
```

The EF model and migration history are authoritative for column details and FK behavior. See the [database documentation](database/README.md), [use cases](requirements/use-cases.md) and [nonfunctional requirements](requirements/non-functional-requirements.md).

## Design patterns in the code

- Repository and unit of work are defined in `EduHub.Data/Repositories`. Services also use scoped EF queries for reporting and specialized transaction boundaries.
- Pricing uses the `IPricingStrategy` implementations in Services Commerce. Student quiz grading dispatches to `ChoiceGrader` and `FillBlankGrader`.
- `IEventPublisher` dispatches lesson, quiz and course completion events. `CourseCompletionObserver` enforces aggregate eligibility. `CertificateService` and notification observers act on completion.
- Dependency injection composes the same services in the running web app and integration tests. The test factory substitutes Blob and Stripe adapters where appropriate.

## Interface and validation

The public catalog, Student learning interface, Instructor workspace and Admin workspace use Razor, Bootstrap and shared navigation. The design source is the [EduHub Figma file](https://www.figma.com/design/CTtIqTcIqCn11h7d4XDOGC/EduHub). Keep layout adaptable at desktop, tablet and mobile widths. Use explicit labels, confirmation states, semantic tables and keyboard-reachable controls. See the [responsive guidelines](design/responsive-guidelines.md) and [system test report](testing/test-report.md).

| Student course player, mobile | Certificate preview, tablet |
| --- | --- |
| ![Student player and curriculum on mobile](testing/evidence/student-390.png) | ![Certificate preview on tablet](testing/evidence/certificate-834.png) |

## Acceptance and remaining work

The latest Release suite passed 402 tests and the published application passed local Production-mode health and SQL readiness checks. The current recovery database has 20 applied migrations. Browser evidence covers local workflows with disposable data and includes the approval and refund-reporting paths described in the test report. Stripe provider evidence is test-mode. Hosted media authoring and managed-identity validation, public-origin hardening, multilingual PDF output, fuller accessibility verification and hosted acceptance are still open. See the [security backlog](testing/security-audit.md), [deployment guide](deployment/DEPLOYMENT_GUIDE.md), [traceability matrix](requirements/traceability-matrix.md) and [project status](PROJECT_STATUS.md).
