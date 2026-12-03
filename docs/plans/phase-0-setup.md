# Phase 0 — Approvals and Environment

Index: [MASTER_PLAN.md](MASTER_PLAN.md) · Decisions: [DECISIONS_REGISTER.md](DECISIONS_REGISTER.md)
Template per task: Reqs · Deps · Risk · Skills · Migration · Files · Steps · Acceptance · Tests · DoD (plus the global DoD in MASTER_PLAN §4).

### P0-01 — Approve decisions, verify environment
- **Reqs:** none (enabler). **Deps:** none. **Risk:** L. **Skills:** eduhub-deployment (tool checks), superpowers:verification-before-completion. **Migration:** none.
- **Files:** `docs/PROJECT_STATUS.md` (record outcome); no source code.
- **Steps:**
  1. Owner approves or amends MASTER_PLAN, DECISIONS_REGISTER sections B, C and D. Unanswered items use the proposed default, recorded in PROJECT_STATUS "Decisions".
  2. Verify tools and record versions (read-only commands): `dotnet --list-sdks` (10.x), `dotnet ef --version`, LocalDB (`sqllocaldb info`), `azurite --version` (npm), `ffmpeg -version`, `stripe --version`, `node --version`, `git --version`.
  3. For any missing tool record the install command in PROJECT_STATUS; install only with owner approval.
  4. Confirm `docs/source/EduHub_ProjectDetails.pdf` week schedule matches MASTER_PLAN §1.
  5. Create the first git commit of `docs/`, `CLAUDE.md`, `.claude/` (owner approval; no push).
- **Acceptance:** every gate decision for W1-01 (AD-07, AD-11) is approved; tool table is in PROJECT_STATUS with versions or "missing: plan"; ffmpeg/Stripe CLI absence does not block W1.
- **Tests:** none (checklist).
- **DoD:** PROJECT_STATUS shows "Plan approved" with date; next task is W1-01.

## Phase gate
- [ ] Plan approved by owner · [ ] Decisions B/C/D recorded · [ ] Tool table recorded.
