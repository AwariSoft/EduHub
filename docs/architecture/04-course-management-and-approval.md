# 04 — Course Management and Approval Workflow

Requirements: FR-COURSE-*, FR-BLD-*, FR-ADM-02/08/09, BR-01..04, BR-22/23. Decision D-01 (approval required). ADR-0005 does not apply here; the workflow is plain code in `CourseWorkflowService`.

## 1. Lifecycle state machine

```mermaid
stateDiagram-v2
    [*] --> Draft: instructor creates
    Draft --> PendingApproval: Submit (BR-04 checks pass)
    PendingApproval --> Published: Admin approves
    PendingApproval --> Rejected: Admin rejects (reason required)
    PendingApproval --> Draft: Instructor withdraws
    Rejected --> Draft: Instructor revises
    Published --> Unpublished: Admin or owner unpublishes
    Unpublished --> PendingApproval: Instructor resubmits
    Published --> PendingApproval: lesson added or removed (Q-15, proposed)
    Draft --> [*]: delete (no enrollments)
```

`Course.Status` is an enum column. The allowed transitions live in **one** table inside `CourseWorkflowService`, which every state change goes through. Controllers and other services never assign `Status` directly. Soft delete is a separate flag (`IsDeleted`), not a state (BR-22).

| Transition | Actor | Guard | Side effects |
|---|---|---|---|
| Draft → PendingApproval | Owner | BR-04: title, description, thumbnail, level, price ≥ 0, ≥1 section, ≥1 lesson with `VideoAsset.Status = Ready` | Event `CourseSubmitted` (notifies admins) |
| PendingApproval → Published | Admin | none | `ApprovalDecision` row; `PublishedAt`; event `CourseApproved` (notifies owner) |
| PendingApproval → Rejected | Admin | reason not empty | `ApprovalDecision` row with reason; event `CourseRejected` |
| Published → Unpublished | Admin or owner | none | hidden from catalog; enrolled students keep access (BR-22) |

All transitions run inside one `IUnitOfWork` transaction with the `ApprovalDecision` insert. `RowVersion` on `Course` prevents two admins deciding the same course at once (the second sees a concurrency error and a message).

## 2. Approval sequence

```mermaid
sequenceDiagram
    participant I as Instructor
    participant W as InstructorController
    participant S as CourseWorkflowService
    participant U as IUnitOfWork
    participant E as IEventPublisher
    participant A as Admin
    I->>W: POST submit
    W->>S: SubmitAsync(courseId)
    S->>S: owner check, BR-04 check
    S->>U: Courses.Update, SaveChanges
    S->>E: Publish(CourseSubmitted)
    E-->>A: in-app notification
    A->>W: POST approve or reject(reason)
    W->>S: DecideAsync(courseId, decision)
    S->>U: status + ApprovalDecision, SaveChanges (one transaction)
    S->>E: Publish(CourseApproved or Rejected)
    E-->>I: in-app notification
```

## 3. Visibility

The rule "only Published and not deleted courses are public" (BR-02) exists in exactly one place: `ICourseRepository.QueryPublished()` used by catalog and search, and the same predicate in `GetPublicCourseAsync`. Owner and Admin use separate methods (`GetOwnedCourseAsync`, `GetForReviewAsync`). A new catalog query cannot forget the filter because it starts from `QueryPublished()`.

## 4. Course builder

| Feature | Design |
|---|---|
| Create and edit | Standard MVC forms in `Areas/Instructor`. Thumbnail goes through the server (small image, size cap) to the `public-media` container (see [06](06-video-architecture.md)). |
| Sections and lessons | CRUD actions in `ICourseContentService`; each has an integer `OrderIndex`. |
| Drag and drop | **SortableJS** in the browser. On drop it posts the ordered id list to `POST …/curriculum/reorder` with the anti-forgery header. The service validates that every id belongs to the course and rewrites `OrderIndex` in one transaction. |
| Bulk upload | Multi-file picker; each file starts its own direct-to-Blob upload and creates one `Lesson` + `VideoAsset` (see 06). |
| Preview | The learning view in preview mode: the owner (or Admin) may open any lesson without an `Enrollment`; no progress, notes or enrollment rows are written. Media URLs still come from `IMediaAccessService`. |
| Draft | Status `Draft`, visible only to the owner and Admin. |
| Edit after publishing | Metadata edits apply at once; adding or removing lessons returns the course to PendingApproval. **Proposed, pending Q-15.** |
| Delete | Soft delete if enrollments exist, hard delete otherwise; blob cleanup is done by the scheduled cleanup worker (Q-16, BR-22). |

## 5. Statistics for the instructor dashboard

Enrollment counts, revenue and per-student rows are read through `IInstructorStatsRepository` projections (no entity loading). Revenue comes from `OrderItem.InstructorEarning`, a snapshot taken at purchase (see [05](05-enrollment-and-payment.md)).
