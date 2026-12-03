# 08 — Quiz and Certificate Architecture

Requirements: FR-QUIZ-01..10, FR-CERT-01..08, BR-13..15, BR-18/19, NFR-SEC-09, NFR-LIC-01. ADR-0005, ADR-0010.

## 1. Quiz model

```mermaid
erDiagram
    Course ||--o{ Quiz : has
    Section ||--o| Quiz : "may end with"
    Quiz ||--o{ Question : contains
    Question ||--o{ AnswerOption : "choices (MC, TF)"
    Quiz ||--o{ QuizAttempt : "taken as"
    QuizAttempt ||--o{ AttemptAnswer : records
    Question ||--o{ AttemptAnswer : answered
```

- `Quiz`: `CourseId`, nullable `SectionId` (null = end-of-course quiz), `PassingScorePercent`, `IsRequired` (counts toward completion).
- `Question`: `Type` (`MultipleChoice`, `TrueFalse`, `FillInBlank`), `Text`, `Explanation`, `Points`, `OrderIndex`. Multiple choice and true/false use `AnswerOption` rows with `IsCorrect`. Fill-in-the-blank stores accepted answers as `AnswerOption` rows (all correct), so one table serves all three.
- `QuizAttempt` stores score, passed flag and time; `AttemptAnswer` stores what was chosen or typed. History is never overwritten (FR-QUIZ-07).

## 2. Scoring (Strategy again)

`IQuestionGrader` has one implementation per question type, selected by `Question.Type`: `ChoiceGrader` (multiple choice, true/false) and `FillBlankGrader` (trim, case-insensitive, compare to accepted list; Q-20 proposed). Adding a question type means adding one class. This is a second, small use of the Strategy pattern in the same style as pricing, not a new framework.

```mermaid
sequenceDiagram
    participant S as Student
    participant Q as QuizController
    participant Z as QuizService
    participant G as IQuestionGrader (by type)
    participant U as IUnitOfWork
    participant E as IEventPublisher
    S->>Q: GET quiz (questions without IsCorrect flags)
    S->>Q: POST answers
    Q->>Z: SubmitAsync(quizId, answers)
    Z->>Z: enrolled? (ownership)
    Z->>G: grade each question
    Z->>Z: score % vs PassingScorePercent (BR-14)
    Z->>U: QuizAttempt + AttemptAnswers, SaveChanges
    alt passed
        Z->>E: QuizPassed
    end
    Z-->>S: score, pass/fail, per-question correctness and explanation
```

- **Correct answers are never sent to the browser before submission**; grading is server-side only.
- The result page shows each question with the student's answer, the correct answer and the explanation (FR-QUIZ-05).
- Retake policy: unlimited, best score counts, no lesson gating (proposed, Q-02). It is a single check in `QuizService`, easy to change.

## 3. Completion and certificate issuance

```mermaid
sequenceDiagram
    participant P as ProgressService / QuizService
    participant E as IEventPublisher
    participant C as CourseCompletionObserver
    participant R as CertificateIssuanceObserver
    participant S as CertificateService
    participant U as IUnitOfWork
    P->>E: LessonCompleted / QuizPassed
    E->>C: HandleAsync
    C->>C: all lessons completed AND all required quizzes passed? (BR-13, Q-01)
    alt complete and not yet completed
        C->>U: Enrollment.CompletedAt = now, SaveChanges
        C->>E: CourseCompleted
        E->>R: HandleAsync
        R->>S: EnsureIssuedAsync(enrollmentId)
        S->>U: Certificate (code, snapshot fields) if none exists, SaveChanges
        S->>E: CertificateIssued
    end
```

**Certificate row = the certificate.** `Certificate` stores a snapshot taken at issue time: `Code`, `StudentName`, `CourseTitle`, `InstructorName`, `CompletedAt`, `IssuedAt`, `RevokedAt?`, with a unique index on `EnrollmentId` and on `Code` (BR-18). Later renames of the course or the user do not change an issued certificate.

**PDF is rendered on demand, not stored.** `ICertificatePdfRenderer` (iText 7+, in `Services/Integrations`) turns the snapshot row into a PDF in memory when the student clicks download (FR-CERT-01, FR-CERT-07). This removes a blob container, a background job and a stale-file problem; rendering takes milliseconds. Because the PDF is a pure function of the row, repeated downloads are identical. (ADR-0010.)

**Verification code:** 12 characters from an alphabet without look-alikes (no 0/O, 1/I/L), drawn with `RandomNumberGenerator`, shown as `XXXX-XXXX-XXXX` (FR-CERT-03, NFR-SEC-09). Collision on the unique index causes a retry.

## 4. Public verification and sharing

- `GET /verify/{code}` is anonymous and shows name, course title, completion date and status (valid or revoked), nothing else (BR-19). Unknown codes return a generic "not found". The built-in rate limiter protects against code guessing.
- The page embeds the certificate PDF's QR code pointing to its own URL, so printed certificates verify by scanning (`[PROP]`, one iText barcode call; drop if time is short).
- **LinkedIn:** a link to LinkedIn's "add to profile" form prefilled with certificate name, issuing organization (EduHub), issue date, certificate id (the code) and the verification URL (Q-18, proposed). No LinkedIn API key or OAuth is needed.

## 5. Licence
iText 7+ is AGPL or commercial. For the academic delivery the project accepts AGPL and states it in the documentation, pending Q-24. The licence boundary is one interface and one class, so replacing the library later touches one file.
