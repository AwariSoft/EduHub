# ADR-0007 — Direct-to-Blob upload and a database-backed FFmpeg worker

- **Status:** Proposed (hosting detail pending AD-01)
- **Requirements:** FR-VID-01..03, FR-VID-05, FR-VID-06, FR-BLD-05, D-04, NFR-AVL-01

## Context
Videos can be large. FFmpeg compression and thumbnails were approved (D-04). The PDF names no job framework.

## Decision
- The browser uploads directly to the `uploads` container with a short-lived, write-only SAS issued after validation; a "complete" call verifies the blob.
- `VideoAsset.Status` is the job state; a hosted `VideoProcessingWorker` polls, runs one job at a time, retries up to 3 times, stores the error, and resets stuck jobs at startup.
- One 720p H.264/AAC rendition with `faststart` and a JPEG poster; the original is deleted after success.

## Alternatives
- Upload through the web app: ties up the single instance and hits size and timeout limits.
- Hangfire, Quartz, Azure Functions or Container Apps jobs: more moving parts.
- Multiple renditions or HLS: not requested; extra CPU and storage.

## Consequences
- No broker; survives restarts. Single worker only: a second app instance would need job locking (`shortcut:` add an update-with-lease claim).
- The deployment must ship FFmpeg binaries and a plan with enough CPU and temp disk.
