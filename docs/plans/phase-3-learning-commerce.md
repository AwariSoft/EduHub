# Phase 3 — Week 3: Learning, Commerce, Quizzes, Reviews

Index: [MASTER_PLAN.md](MASTER_PLAN.md). Global DoD applies. Fields: Reqs · Deps · Risk · Skills · Migration · Files · Steps · Acceptance · Tests · DoD.

**Week goal:** student watches with resumable progress, buys via checkout (fake then Stripe test), takes quizzes, reviews; instructor sees earnings.

### W3-01 — Progress service and events
- **Reqs:** FR-LRN-02/03/08, BR-11/12, Q-01/17. **Deps:** W2-11, W2-02. **Risk:** M. **Skills:** eduhub-backend, eduhub-security. **Migration:** none (M03).
- **Files:** `IProgressService` (SavePosition, MarkLessonComplete by watched ≥90 % or ended, GetCourseProgress); server computes completion — never trusts client "completed"; events `LessonCompleted`, `CourseProgressChanged`.
- **Acceptance:** progress only for enrolled; position monotonic rules; percentage = completed lessons / total lessons.
- **Tests:** unit threshold cases (89 %, 90 %, 100 %); tamper test; idempotency.
- **DoD:** rule documented.

### W3-02 — Learning player UI
- **Reqs:** FR-LRN-01/03/07/09/10. **Deps:** W3-01. **Risk:** M. **Skills:** eduhub-frontend. **Migration:** none.
- **Files:** `player.js` (Video.js, speed, resume from saved position, throttled progress POST every ~10 s and on pause/end, refresh SAS before expiry), Progress.js bar, next/previous lesson, curriculum checkmarks.
- **Acceptance:** resume works; loading/error states; keyboard controls; 3 breakpoints.
- **Tests:** Playwright flow (fake short video); unit for controller JSON contract.
- **DoD:** a11y check of player controls.

### W3-03 — Notes and bookmarks (Tier 3)
- **Reqs:** FR-LRN-04/05. **Deps:** W3-02. **Risk:** L. **Skills:** eduhub-backend. **Migration:** **M10 NotesBookmarks**.
- **Files:** `Note`, `Bookmark` (student, lesson, timestamp); `INoteService`; player side panel.
- **Acceptance:** private to owner; timestamp jump works.
- **Tests:** IDOR test; unit.
- **DoD:** cut if behind.

### W3-04 — Notifications (observers + in-app bell)
- **Reqs:** FR-NOT-01/02, FR-ADM-09, AD-09. **Deps:** W3-01, W2-13, W2-15, W2-16. **Risk:** M. **Skills:** eduhub-backend, eduhub-frontend. **Migration:** **M11 Notifications**.
- **Files:** `Notification`; handlers for CourseApproved/Rejected, QuestionAnswered, AnnouncementPosted, StudentEnrolled (to instructor); `INotificationService`; bell with 60 s polling endpoint; mark read.
- **Acceptance:** each event creates exactly one notification for the right user; only own notifications readable.
- **Tests:** handler unit tests; IDOR test.
- **DoD:** email delivery explicitly out of scope.

### W3-05 — Pricing strategies, Promotion/Coupon entities
- **Reqs:** FR-PAY-02/03/04, Q-06, ADR-0005. **Deps:** W2-05. **Risk:** H. **Skills:** eduhub-backend, eduhub-database. **Migration:** **M12 PromotionsCoupons** (Promotion, Coupon with RowVersion, unique Code, usage limits, validity window).
- **Files:** `IPricingStrategy` implementations (Free, Paid, InstructorDiscount, Promotion, Coupon); `PricingService` applying order instructor discount → promotion → one coupon, floor 0, decimal rounding to 2 places; returns price breakdown.
- **Acceptance:** documented order; never negative; expired/exhausted coupon rejected.
- **Tests:** table-driven unit tests (≥15 cases incl. rounding, stacking, floor, expiry); concurrency on coupon usage.
- **DoD:** breakdown DTO reused by cart/checkout.

### W3-06 — Coupon and promotion admin CRUD
- **Reqs:** FR-PAY-02/03. **Deps:** W3-05. **Risk:** L. **Skills:** eduhub-frontend, eduhub-backend. **Migration:** none.
- **Files:** Admin area pages for coupons/promotions with validation; instructor sets course discount in course form.
- **Acceptance:** admin only; invalid ranges rejected; unique code message.
- **Tests:** integration role + validation.
- **DoD:** none extra.

### W3-07 — Shopping cart
- **Reqs:** FR-CART-01..03. **Deps:** W3-05, W2-10. **Risk:** M. **Skills:** eduhub-backend, eduhub-frontend. **Migration:** **M13 Cart** (Cart unique per user; CartItem unique per course).
- **Files:** `ICartService`; cart page showing server-computed totals and coupon entry; add/remove; already-enrolled and own-course blocked.
- **Acceptance:** no client prices accepted; totals equal PricingService result; guest cart prompts login.
- **Tests:** unit; integration tamper test; duplicate add idempotent.
- **DoD:** none extra.

### W3-08 — Orders and checkout orchestration (fake gateway)
- **Reqs:** FR-PAY-05/08/09, BR-09/10. **Deps:** W3-07. **Risk:** H. **Skills:** eduhub-backend, eduhub-security, eduhub-database. **Migration:** **M14 OrdersPayments** (Order, OrderItem with price, commission % and instructor share snapshot, StripeEvent unique EventId, CouponRedemption).
- **Files:** `ICheckoutService` (create Pending order from server cart → `IPaymentGateway.CreateSession` → on paid confirmation, one transaction: mark Paid, create enrollments, redeem coupon, clear cart); `FakePaymentGateway` with success/fail pages; event `OrderPaid`.
- **Acceptance:** confirm is idempotent (second call changes nothing); failure leaves no enrollment; zero-total order handled; amounts all server-side.
- **Tests:** unit orchestration; integration double-confirm; failure path; concurrency test on enrollment unique index.
- **DoD:** RowVersion on Order.

### W3-09 — Stripe gateway and idempotent webhook
- **Reqs:** FR-PAY-01/08/09/11, Q-09. **Deps:** W3-08. **Risk:** H. **Skills:** eduhub-security, eduhub-backend. **Migration:** none.
- **Files:** `StripePaymentGateway` (Checkout Session with server amounts, metadata order id); `StripeWebhookController` (raw body, `EventUtility.ConstructEvent` signature check, no antiforgery but signature required, store StripeEvent first then process); keys from user-secrets.
- **Acceptance:** bad signature → 400 and no change; replayed event → 200 no duplicate effects; test-mode end-to-end via Stripe CLI works.
- **Tests:** signed-fixture integration (valid, invalid, replay, out-of-order); unit mapping.
- **DoD:** no live keys anywhere; manual CLI run recorded.

### W3-10 — Purchase history and receipts
- **Reqs:** FR-PAY-06/07. **Deps:** W3-09. **Risk:** L. **Skills:** eduhub-frontend. **Migration:** none.
- **Files:** orders list and printable receipt page (own orders only).
- **Acceptance:** other user’s order → 404.
- **Tests:** IDOR; unit totals.
- **DoD:** none extra.

### W3-11 — Quiz domain, grading strategies, attempts
- **Reqs:** FR-QUIZ-02..10, Q-02/20. **Deps:** W2-07, W3-01. **Risk:** H. **Skills:** eduhub-backend, eduhub-database. **Migration:** **M15 Quizzes** (Quiz, Question, Option, Attempt, AttemptAnswer).
- **Files:** `IQuizService`; `IGradingStrategy` (SingleChoice, MultipleChoice, TrueFalse, FillBlank: case-insensitive, trimmed, accepted list); score = best attempt, unlimited retakes; correct answers never sent to student before submit.
- **Acceptance:** grading is server-side; attempt belongs to enrolled student; best score kept.
- **Tests:** per-strategy unit tests incl. edge cases (empty answer, partial multi-choice); data-leak test on question DTO.
- **DoD:** none extra.

### W3-12 — Instructor quiz builder UI
- **Reqs:** FR-QUIZ-01/06. **Deps:** W3-11. **Risk:** M. **Skills:** eduhub-frontend. **Migration:** none.
- **Files:** quiz create/edit with dynamic question forms, validation (≥1 correct option etc.), owner checks.
- **Acceptance:** invalid quiz cannot be saved; only owner.
- **Tests:** integration validation/ownership.
- **DoD:** a11y of dynamic forms.

### W3-13 — Student quiz-taking and results UI
- **Reqs:** FR-QUIZ-05/07/10. **Deps:** W3-11, W3-02. **Risk:** M. **Skills:** eduhub-frontend. **Migration:** none.
- **Files:** quiz page in learn flow, result page with per-question feedback after submit, attempt history.
- **Acceptance:** results only after submit; non-enrolled blocked.
- **Tests:** Playwright flow; access matrix.
- **DoD:** 3 breakpoints.

### W3-14 — Reviews and ratings
- **Reqs:** FR-REV-01..06/08, FR-CAT-07, Q-03. **Deps:** W3-01. **Risk:** M. **Skills:** eduhub-backend, eduhub-frontend. **Migration:** **M16 ReviewVotes** (ReviewHelpfulVote composite key).
- **Files:** `IReviewService` (create/edit own review when progress ≥20 %, helpful vote, list with sort); recalculates denormalized AverageRating/ReviewCount in the same transaction; rating UI.
- **Acceptance:** one review per student per course; ineligible blocked; aggregates correct after edit/delete.
- **Tests:** unit eligibility and aggregate math; integration duplicate vote/review; XSS.
- **DoD:** none extra.

### W3-15 — Instructor revenue and earnings
- **Reqs:** FR-COURSE-06, FR-AUTH-06, BR-20, PD-07. **Deps:** W3-09, W3-14. **Risk:** M. **Skills:** eduhub-backend, eduhub-frontend. **Migration:** none.
- **Files:** extend `IInstructorStatsService` with earnings from OrderItem snapshots; dashboard revenue panel and earnings table.
- **Acceptance:** sums use snapshot share, not current commission; only own data.
- **Tests:** unit with commission change after sale; ownership test.
- **DoD:** none extra.

### W3-16 — Design proposal: admin workspace and analytics (docs only)
- **Reqs:** CLAUDE.md frontend rule, PD-04. **Deps:** W3-15. **Risk:** L. **Skills:** eduhub-frontend, figma (admin dashboard node only). **Migration:** none.
- **Files:** `docs/design/proposals/admin-workspace.md` (user management, categories/tags, settings, analytics, dashboard).
- **Acceptance:** owner approves. **Tests:** none. **DoD:** approved proposal linked.

## Phase gate
- [ ] W3-01…W3-16 done (W3-03 optional) · [ ] M10–M16 applied · [ ] demo: purchase (fake and Stripe test) → watch → quiz → review · [ ] webhook idempotency tests green · [ ] PROJECT_STATUS updated.
