# Figma Screen Inventory — EduHub

**Source Figma File:** https://www.figma.com/design/rIcoWLJU7zcDSsrV9ME6Jf/Untitled
**Analysis Date:** 2026-11-27
**Total Screens Analyzed:** 376 frames (filtered to 62 unique screen-level frames across 3 viewports)

---

## Screen Classification Methodology

Screens are classified as **screen-level frames** if they:
- Represent a full viewport (width ≥ 1000px for desktop, ≥ 700px for tablet, ≤ 500px for mobile)
- Have names matching page/screen patterns (dashboard, portal, page, view, directory, player, etc.)
- Are top-level frames directly under the canvas or page

Nested layout containers (sidebars, cards, form sections, table rows) are classified as **shared components**, not independent screens.

---

## 1. Public Website Screens

| Screen ID | Figma Node ID | Screen Name | Dimensions | Viewport | Inspection Status |
|-----------|---------------|-------------|------------|----------|-------------------|
| PW-01 | `1:2` | EduHub · Course directory | 1440 × 1182 | Desktop | ✅ Analyzed |
| PW-02 | `1:6387` | EduHub · Landing page · Desktop | 1440 × 6311 | Desktop | ✅ Analyzed |
| PW-03 | `1:4927` | EduHub · Landing page · Tablet | 834 × 9284 | Tablet | ✅ Analyzed |
| PW-04 | `1:5656` | EduHub · Landing page · Mobile | 390 × 11595 | Mobile | ✅ Analyzed |
| PW-05 | `1:7116` | EduHub · About & contact · Desktop | 1440 × 2492 | Desktop | ✅ Analyzed |
| PW-06 | `1:7318` | EduHub · About & contact · Tablet | 768 × 3965 | Tablet | ✅ Analyzed |
| PW-07 | `1:7521` | EduHub · About & contact · Mobile | 390 × 5480 | Mobile | ✅ Analyzed |
| PW-08 | `1:2470` | Pricing and subscription | 1440 × 1317 | Desktop | ✅ Analyzed |
| PW-09 | `27:2` | Pricing and subscription · Tablet | 834 × 1594 | Tablet | ✅ Analyzed |
| PW-10 | `27:201` | Pricing and subscription · Mobile | 390 × 3114 | Mobile | ✅ Analyzed |
| PW-11 | `1:4795` | EduHub · Public credential verification | 1440 × 1296 | Desktop | ✅ Analyzed |
| PW-12 | `25:2` | Credential verification · Tablet | 834 × 1920 | Tablet | ✅ Analyzed |
| PW-13 | `25:135` | Credential verification · Mobile | 390 × 2047 | Mobile | ✅ Analyzed |

**Total:** 13 screens (5 desktop, 4 tablet, 4 mobile)

---

## 2. Authentication Screens

| Screen ID | Figma Node ID | Screen Name | Dimensions | Viewport | Inspection Status |
|-----------|---------------|-------------|------------|----------|-------------------|
| AU-01 | `1:988` | EduHub · Sign In · Desktop | 1440 × 1024 | Desktop | ✅ Analyzed |
| AU-02 | `6:512` | EduHub · Sign In · Tablet | 768 × 1740 | Tablet | ✅ Analyzed |
| AU-03 | `6:665` | EduHub · Sign In · Mobile | 390 × 1577 | Mobile | ✅ Analyzed |
| AU-04 | `6:2` | EduHub · Create Account · Desktop | 1440 × 1024 | Desktop | ✅ Analyzed |
| AU-05 | `6:171` | EduHub · Create Account · Tablet | 768 × 1877 | Tablet | ✅ Analyzed |
| AU-06 | `6:340` | EduHub · Create Account · Mobile | 390 × 1740 | Mobile | ✅ Analyzed |
| AU-07 | `1:610` | EduHub · Email Verification · Desktop | 1440 × 1024 | Desktop | ✅ Analyzed |
| AU-08 | `7:2` | EduHub · Email Verification · Tablet | 768 × 1024 | Tablet | ✅ Analyzed |
| AU-09 | `7:67` | EduHub · Email Verification · Mobile | 390 × 932 | Mobile | ✅ Analyzed |
| AU-10 | `1:546` | EduHub · Verified & onboarding · Desktop | 1440 × 1024 | Desktop | ✅ Analyzed |
| AU-11 | `8:2` | EduHub · Verified & onboarding · Tablet | 768 × 1024 | Tablet | ✅ Analyzed |
| AU-12 | `8:67` | EduHub · Verified & onboarding · Mobile | 390 × 1093 | Mobile | ✅ Analyzed |
| AU-13 | `1:767` | EduHub · Password Recovery · Desktop | 1440 × 1024 | Desktop | ✅ Analyzed |
| AU-14 | `8:132` | EduHub · Password Recovery · Tablet | 768 × 1024 | Tablet | ✅ Analyzed |
| AU-15 | `8:186` | EduHub · Password Recovery · Mobile | 390 × 932 | Mobile | ✅ Analyzed |
| AU-16 | `1:674` | EduHub · Reset Password | 1440 × 1024 | Desktop | ✅ Analyzed |
| AU-17 | `9:2` | EduHub · Reset Password · Tablet | 768 × 1024 | Tablet | ✅ Analyzed |
| AU-18 | `9:96` | EduHub · Reset Password · Mobile | 390 × 1071 | Mobile | ✅ Analyzed |

**Total:** 18 screens (6 desktop, 6 tablet, 6 mobile) — complete responsive set for each auth flow

---

## 3. Student Workspace Screens

| Screen ID | Figma Node ID | Screen Name | Dimensions | Viewport | Inspection Status |
|-----------|---------------|-------------|------------|----------|-------------------|
| SW-01 | `1:306` | EduHub · Student dashboard | 1440 × 1039 | Desktop | ✅ Analyzed |
| SW-02 | `1:1752` | Student grades and submissions | 1440 × 1290 | Desktop | ✅ Analyzed |
| SW-03 | `1:4150` | My Certificates archive | 1440 × 1118 | Desktop | ✅ Analyzed |
| SW-04 | `1:2191` | Course detail and video player | 1440 × 1114 | Desktop | ✅ Analyzed |
| SW-05 | `33:2` | EduHub · Course player · Desktop | 1440 × 1804 | Desktop | ✅ Analyzed |
| SW-06 | `33:472` | EduHub · Course player · Tablet | 834 × 2736 | Tablet | ✅ Analyzed |
| SW-07 | `33:907` | EduHub · Course player · Mobile | 390 × 3391 | Mobile | ✅ Analyzed |
| SW-08 | `1:3226` | Course discussion and Q&A | 1440 × 1196 | Desktop | ✅ Analyzed |
| SW-09 | `1:3035` | Question detail and answers | 1440 × 1616 | Desktop | ✅ Analyzed |
| SW-10 | `1:2668` | Live class hub | 1440 × 1235 | Desktop | ✅ Analyzed |
| SW-11 | `1:2858` | User profile and account settings | 1440 × 1488 | Desktop | ✅ Analyzed |
| SW-12 | `30:2` | Profile and account settings · Tablet | 834 × 1871 | Tablet | ✅ Analyzed |
| SW-13 | `30:180` | Profile and account settings · Mobile | 390 × 2936 | Mobile | ✅ Analyzed |
| SW-14 | `1:4619` | Course completion and certificate | 1440 × 1080 | Desktop | ✅ Analyzed |

**Total:** 14 screens (9 desktop, 2 tablet, 3 mobile)

**Note:** Tablet/mobile variants exist for Course player and Profile settings. Other student workspace screens (dashboard, grades, certificates, discussions, live classes, completion) only have desktop designs.

---

## 4. Instructor Workspace Screens

| Screen ID | Figma Node ID | Screen Name | Dimensions | Viewport | Inspection Status |
|-----------|---------------|-------------|------------|----------|-------------------|
| IW-01 | — | *(Not designed in Figma)* | — | — | ❌ Missing |

**Total:** 0 screens — **Critical gap**: Instructor dashboard, course builder, video upload, enrollment analytics, Q&A management, announcements are all missing from Figma.

---

## 5. Admin Workspace Screens

| Screen ID | Figma Node ID | Screen Name | Dimensions | Viewport | Inspection Status |
|-----------|---------------|-------------|------------|----------|-------------------|
| AW-01 | `1:1413` | System admin dashboard | 1440 × 1080 | Desktop | ✅ Analyzed |

**Total:** 1 screen (desktop only)

**Note:** Only one admin screen exists. Missing: user management, course approval workflow, category/tag management, sales reports, platform settings.

---

## 6. Enrollment & Payment Flow Screens

| Screen ID | Figma Node ID | Screen Name | Dimensions | Viewport | Inspection Status |
|-----------|---------------|-------------|------------|----------|-------------------|
| EP-01 | `1:3804` | Enrollment · Select courses | 1440 × 1226 | Desktop | ✅ Analyzed |
| EP-02 | `28:334` | Enrollment · Select courses · Tablet | 834 × 1594 | Tablet | ✅ Analyzed |
| EP-03 | `28:518` | Enrollment · Select courses · Mobile | 390 × 2392 | Mobile | ✅ Analyzed |
| EP-04 | `1:3987` | Enrollment · Personal info | 1440 × 1257 | Desktop | ✅ Analyzed |
| EP-05 | `28:2` | Enrollment · Personal info · Tablet | 834 × 1625 | Tablet | ✅ Analyzed |
| EP-06 | `28:166` | Enrollment · Personal info · Mobile | 390 × 2352 | Mobile | ✅ Analyzed |
| EP-07 | `1:3626` | Enrollment · Payment method | 1440 × 1292 | Desktop | ✅ Analyzed |
| EP-08 | `29:2` | Enrollment · Payment method · Tablet | 834 × 1652 | Tablet | ✅ Analyzed |
| EP-09 | `29:181` | Enrollment · Payment method · Mobile | 390 × 2266 | Mobile | ✅ Analyzed |
| EP-10 | `1:3455` | Enrollment · Confirmation | 1440 × 1292 | Desktop | ✅ Analyzed |
| EP-11 | `29:366` | Enrollment · Confirmation · Tablet | 834 × 1655 | Tablet | ✅ Analyzed |
| EP-12 | `29:538` | Enrollment · Confirmation · Mobile | 390 × 2295 | Mobile | ✅ Analyzed |

**Total:** 12 screens (4 desktop, 4 tablet, 4 mobile) — complete responsive checkout flow

---

## 7. Assignment Portal Screens (Design-Only / Proposed)

| Screen ID | Figma Node ID | Screen Name | Dimensions | Viewport | Inspection Status |
|-----------|---------------|-------------|------------|----------|-------------------|
| AP-01 | `1:1140` | Assignment portal | 1440 × 1202 | Desktop | ✅ Analyzed |

**Total:** 1 screen (desktop only)

**⚠️ Classification:** The Assignment Portal appears in Figma but **is not in the approved EduHub requirements** (which specify quiz system, not assignment portal). This is a **design-only/proposed feature requiring approval**.

---

## 8. Shared Components (Not Screens)

These frames are nested layout containers, not independent screens:

- Sidebars (Student, Instructor, Admin variants) — 47 instances
- Primary navigation bars — 12 instances
- Workspace content containers — 18 instances
- Page headings/introductions — 24 instances
- Form sections, cards, tables, footers, track overviews — 89 instances

---

## Summary Statistics

| Category | Desktop | Tablet | Mobile | Total |
|----------|---------|--------|--------|-------|
| Public Website | 5 | 4 | 4 | 13 |
| Authentication | 6 | 6 | 6 | 18 |
| Student Workspace | 9 | 2 | 3 | 14 |
| Instructor Workspace | 0 | 0 | 0 | 0 |
| Admin Workspace | 1 | 0 | 0 | 1 |
| Enrollment/Payment | 4 | 4 | 4 | 12 |
| Assignment Portal | 1 | 0 | 0 | 1 |
| **Total Unique Screens** | **26** | **16** | **17** | **59** |

---

## Viewport Coverage Gaps

| Screen | Desktop | Tablet | Mobile | Gap |
|--------|---------|--------|--------|-----|
| Student dashboard | ✅ | ❌ | ❌ | No responsive variants |
| Grades & submissions | ✅ | ❌ | ❌ | No responsive variants |
| Certificates archive | ✅ | ❌ | ❌ | No responsive variants |
| Course detail | ✅ | ❌ | ❌ | No responsive variants |
| Course discussion/Q&A | ✅ | ❌ | ❌ | No responsive variants |
| Question detail | ✅ | ❌ | ❌ | No responsive variants |
| Live class hub | ✅ | ❌ | ❌ | No responsive variants |
| Admin dashboard | ✅ | ❌ | ❌ | No responsive variants |
| Course completion | ✅ | ❌ | ❌ | No responsive variants |

**Proposed responsive behavior documented in `responsive-guidelines.md`**