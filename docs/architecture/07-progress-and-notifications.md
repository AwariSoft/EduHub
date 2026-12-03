# 07 — Progress Tracking and Notification Architecture

Requirements: FR-LRN-02/03/08, FR-NOT-01/02, FR-ANL-04, BR-11, BR-12, BR-28, NFR-ARCH-05. ADR-0006.

## 1. Progress tracking

| Piece | Design |
|---|---|
| Client | Video.js sends a heartbeat every 15 s while playing, and on pause and end: `POST /api/progress { lessonId, positionSeconds }` with the anti-forgery header. Progress.js shows the on-page indicator (FR-LRN-09). |
| Server | `ProgressService.RecordAsync(lessonId, positionSeconds)`: checks enrollment, clamps the position to `0..Lesson.DurationSeconds`, stores `LastPositionSeconds` and the maximum position reached, accumulates `WatchedSeconds`. |
| Completion | A lesson is completed when `maxPosition / duration >= 0.9` (threshold in `PlatformSetting`, proposed, Q-17) or the end is reached. The transition `NotCompleted → Completed` happens **once** (BR-11). |
| Course percent | `completedLessons / totalLessons * 100`, rounded down (BR-12), computed on read from `LessonProgress`; no stored percentage to drift. |
| Known limit | A student can seek forward to fake progress. Heartbeats record position, not verified watch time. Accepted for an academic scope (`shortcut:` upgrade by requiring `WatchedSeconds` close to the position). |

## 2. Observer pattern (domain events)

The PDF requires the Observer pattern for progress tracking and notifications. It is implemented as **explicit subject and observers, in process**, registered through DI. It is not `IObservable<T>` or Rx, because there is no stream processing need (ADR-0006).

```mermaid
classDiagram
    class IEventPublisher {
        +PublishAsync(IDomainEvent)
    }
    class IEventObserver~TEvent~ {
        <<interface>>
        +HandleAsync(TEvent)
    }
    class DomainEventPublisher {
        resolves IEnumerable of IEventObserver of TEvent
        calls each, logs failures, never throws to caller
    }
    class LessonCompleted
    class CourseCompleted
    IEventPublisher <|.. DomainEventPublisher
    IEventObserver <|.. CourseCompletionObserver
    IEventObserver <|.. ProgressNotificationObserver
    IEventObserver <|.. CertificateIssuanceObserver
    DomainEventPublisher ..> IEventObserver : notifies
    ProgressService ..> IEventPublisher : subject publishes
    LessonCompleted ..|> IDomainEvent
    CourseCompleted ..|> IDomainEvent
```

**Subject:** the service that changed state (`ProgressService`, `EnrollmentService`, `CourseWorkflowService`, `QuizService`, `OrderService`, Q&A and announcement services). **Observers:** classes implementing `IEventObserver<TEvent>`, found by the DI container.

### Events and observers

| Event | Raised by | Observers |
|---|---|---|
| `EnrollmentCreated` | `EnrollmentService` | `NotificationObserver` (student) |
| `LessonCompleted` | `ProgressService` | `CourseCompletionObserver` (checks BR-13) |
| `QuizPassed` | `QuizService` | `CourseCompletionObserver` |
| `CourseCompleted` | `CourseCompletionObserver` | `CertificateIssuanceObserver`, `NotificationObserver` |
| `CertificateIssued` | `CertificateService` | `NotificationObserver` |
| `CourseSubmitted`, `CourseApproved`, `CourseRejected` | `CourseWorkflowService` | `NotificationObserver` |
| `QaQuestionPosted`, `QaAnswerPosted` | Q&A service | `NotificationObserver` |
| `AnnouncementPublished` | announcement service | `NotificationObserver` |

### Dispatch rules
1. **After commit.** A service saves with `IUnitOfWork`, then publishes. Observers never see uncommitted data.
2. **Synchronous and sequential**, in the request. Observers must be cheap (database writes, no network calls). Heavy work is queued (the only heavy work, video processing, already has its own worker).
3. **Failure isolation.** The publisher catches and logs an observer's exception; the user's action is not undone because a notification failed.
4. **Durability gap and its repair.** A crash between commit and observer execution could lose a `CourseCompleted` reaction. Certificate issuance is therefore idempotent (`EnsureIssuedAsync`, unique on enrollment) and is also called when the student opens the course page or "My certificates", so the next visit repairs a miss. Notifications lost in the same gap are accepted.
5. Observers are registered as scoped services and run on the request's scope and `DbContext`.

## 3. Notifications

| Item | Decision |
|---|---|
| Channel | **In-app only** for the first delivery. Email is a later add-on behind `INotificationSender` (Q-08, proposed). |
| Storage | `Notification` table: `UserId`, `Type`, `Title`, `Body`, `LinkUrl`, `CreatedAt`, `ReadAt`. |
| Creation | Only `NotificationObserver` writes rows; it maps each event to recipients and text (BR-28). |
| Delivery | Navbar badge polls `GET /api/notifications/unread-count` every 60 s; a dropdown lists recent items; opening one marks it read. Polling replaces SignalR, which would add a second transport for no PDF requirement (`shortcut:` upgrade to SignalR if instant delivery is needed). |
| Recipients | Course owner, enrolled students, or admins, depending on event. Announcements fan out to all enrolled students in one insert. |

## 4. Data for analytics (FR-ANL-04)

`LessonProgress` stores `StartedAt`, `UpdatedAt`, `CompletedAt`, `WatchedSeconds`. Proposed engagement metrics: weekly active learners (distinct students with progress activity), lessons completed per week, average watched minutes per active learner. Definitions need approval (see AD-12).
