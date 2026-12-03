# ADR-0008 — Progressive MP4 streaming through CDN with time-bucketed SAS

- **Status:** Proposed (security versus caching trade-off pending AD-02)
- **Requirements:** FR-VID-04, FR-VID-07, NFR-SEC-01, NFR-PERF-02

## Context
Signed URLs are required, and so is CDN delivery. A unique URL per user defeats CDN caching. Per-user edge token validation is not available on every CDN SKU, and the current SKU is unverified (CON-08).

## Decision
`GET /api/lessons/{id}/stream` authorizes the caller, then returns a CDN URL carrying a read-only, single-blob SAS (user delegation key) whose validity is rounded to 2-hour windows, so all authorized viewers share the URL within a window and the CDN caches on the full URL. MP4 progressive download with HTTP range requests; Video.js refreshes the URL on 403.

## Alternatives
- Per-user SAS straight from Blob (no CDN cache): strongest, but ignores the CDN requirement and costs egress.
- CDN edge token authentication: not verified as available.
- HLS with encrypted segments: much more work; out of scope.

## Consequences
- A leaked URL works until the window ends. Acceptable for an academic scope; shorten the window for stronger protection.
- Containers stay private; access always flows through `IMediaAccessService`.
