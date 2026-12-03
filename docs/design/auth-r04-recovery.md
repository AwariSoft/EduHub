# R04 — Authentication recovery candidate

Visual references inspected: Sign In (1:988, 6:512, 6:665), Create Account (6:2, 6:171, 6:340), Email Verification (1:610, 7:2, 7:67), Verified/Onboarding (1:546, 8:2, 8:67), Password Recovery (1:767, 8:132, 8:186), Reset Password (1:674, 9:2, 9:96). Desktop 1440, tablet 768 and mobile 390. Existing account security and routes are authoritative.

## Intentional design differences

- Existing Identity uses email-only login and confirmation/reset links. No six-digit OTP, countdown or automatic sign-in. Confirmation and recovery notices remain generic because sending may fail or account may not exist. No real credential is pre-filled.
- Registration continues to require ConfirmPassword, as the existing model requires. Existing server password policy is 8 characters and a digit (uppercase, lowercase and symbols are optional). The client strength estimate is guidance only.
- Google and GitHub are not configured and remain visibly disabled; do not add new credentials or fake OAuth. Terms and Privacy pages are not published; no fake consent checkbox or active policy links.
- Verified onboarding offers sign-in or sign-in followed by existing protected instructor application. It does not grant a role, bypass login or modify authorization. AccountController, AccountService and Identity configuration remain unchanged.
- CheckEmail, resend, recovery sent, invalid verification link, reset confirmation, change password, lockout and denied access use shared centered cards. Lockout timing matches the current policy. Additional states are design-derived, not separately approved Figma frames.
- Dashboard illustration and learner stories are clearly disclosed as illustrative. No real account statistics or testimonial claims.
- R03 landing changes remain untouched. No migrations, seed changes, payment changes, new dependencies, deployments or push.

## Acceptance remains pending

Original assets must be retrieved and validated locally. Compare rendered screens at 1440/768/390 (also 834 and 320 for reflow); check exact icons, artwork, no overflow, no missing files, keyboard focus, controls, password visibility, strength and match hints. Build and execute the existing AuthFlowTests and new AuthRecoveryViewTests in their isolated test DB. For real email flows, use local Mailpit or the approved development email provider and a disposable development account; never share raw tokens, email bodies or credentials. Use invalid link and role authorization tests. Record actual results before marking R04 done. Full-system visual/regression acceptance remains R10. Learning Paths is reserved for R05.1; new Figma screens should be inspected at that stage.
