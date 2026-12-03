# ADR-0010 — Certificate row as snapshot, PDF rendered on demand with iText 7+

- **Status:** Proposed
- **Requirements:** FR-CERT-01..07, BR-18, BR-19, NFR-SEC-09, NFR-LIC-01, D-02

## Context
Certificates need a unique verifiable code, fixed content, a PDF, and a public verification page. iTextSharp is replaced by iText 7+ (D-02).

## Decision
Issuance creates a `Certificate` row with the verification code and snapshot fields (student name, course title, instructor name, dates), unique per enrollment. The PDF is rendered in memory by `ICertificatePdfRenderer` when downloaded; nothing is stored in Blob. Codes are random 12-character values from an unambiguous alphabet. Verification shows name, course, date and validity only.

## Alternatives
- Generate and store the PDF in Blob via a job: extra container, worker and stale-file handling.
- Sequential or guessable codes: enumerable.

## Consequences
- No file lifecycle to manage; identical re-downloads.
- The AGPL (or commercial) licence of iText 7+ must be accepted and documented (Q-24). Replacement touches one class.
