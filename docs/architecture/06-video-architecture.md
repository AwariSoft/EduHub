# 06 — Video Storage, Processing and Streaming

Requirements: FR-VID-01..07, FR-BLD-05, NFR-SEC-01, NFR-PERF-02/05, NFR-AVL-01, D-04 (FFmpeg). ADR-0007, ADR-0008.

## 1. Storage layout (one storage account)

| Container | Access | Content | Lifetime |
|---|---|---|---|
| `uploads` | private | original uploaded files (`{lessonId}/{guid}.ext`) | deleted after successful processing |
| `videos` | private | processed MP4 and poster JPEG (`{courseId}/{lessonId}/…`) | until lesson or course is purged |
| `public-media` | anonymous blob read | course thumbnails only (not sensitive) | until course is purged |

CORS on `uploads` (PUT) and `videos` (GET, range) for the site origin. Local development uses **Azurite**, which is already installed globally on this machine.

## 2. Upload (direct to Blob, not through the web app)

The web app is not a good place to pass multi-gigabyte files through: request-size and timeout limits apply and the single instance would be tied up. The browser uploads straight to Blob using a short-lived, write-only SAS.

```mermaid
sequenceDiagram
    participant I as Instructor browser
    participant W as MediaController
    participant M as IMediaService
    participant U as IUnitOfWork
    participant B as Blob (uploads)
    participant K as VideoProcessingWorker
    participant F as ffmpeg / ffprobe
    participant V as Blob (videos)
    I->>W: POST /instructor/lessons/{id}/video/begin (file name, size, type)
    W->>M: BeginUploadAsync
    M->>M: owner check, type + size validation (FR-VID-06)
    M->>U: VideoAsset(Status=Awaiting upload), SaveChanges
    M-->>I: blob URL + write-only SAS (1h)
    I->>B: PUT blocks (progress shown with Progress.js)
    I->>W: POST .../video/complete
    W->>M: CompleteUploadAsync
    M->>B: verify blob exists, size matches
    M->>U: VideoAsset(Status=Uploaded)
    loop every 10 s
        K->>U: next asset with Status=Uploaded (or Failed with attempts<3)
    end
    K->>U: Status=Processing, Attempts+1
    K->>B: download to temp directory
    K->>F: ffprobe (duration), ffmpeg transcode, ffmpeg poster frame
    K->>V: upload processed MP4 + poster
    K->>U: Status=Ready, DurationSeconds, sizes, Lesson.DurationSeconds
    K->>B: delete original
```

## 3. Processing state machine

```mermaid
stateDiagram-v2
    [*] --> AwaitingUpload
    AwaitingUpload --> Uploaded: instructor completes upload
    AwaitingUpload --> Abandoned: no completion within 24h (cleanup)
    Uploaded --> Processing: worker picks up
    Processing --> Ready: success
    Processing --> Failed: error (message stored)
    Failed --> Uploaded: automatic retry, max 3 attempts, then stays Failed
    Failed --> Uploaded: instructor presses Retry
```

**The database is the queue.** `VideoAsset.Status` is the job state; the worker polls. No message broker, no Hangfire. This survives restarts: on startup, assets stuck in `Processing` longer than 30 minutes are reset to `Uploaded` (NFR-AVL-01). A single worker runs one job at a time, which matches the CPU of a small App Service plan.

## 4. Transcoding policy (proposed, ADR-0007)

- One rendition: H.264 video, AAC audio, maximum height 720 px, constant quality (CRF about 28, preset veryfast), `faststart` so playback begins before the whole file loads (FR-VID-02).
- Poster: one frame at 10% of the duration (or 1 s for very short videos) as JPEG (FR-VID-03).
- Duration from `ffprobe` (not from the browser), stored on `VideoAsset` and `Lesson` (FR-COURSE-09).
- Original is deleted after success to save storage cost.
- Adaptive bitrate streaming (HLS or DASH) is **out of scope**: the PDF asks for compression and signed URLs, not adaptive streaming. Upgrade path if needed: add an HLS packaging step in the same worker.

## 5. Streaming with signed URLs

```mermaid
sequenceDiagram
    participant P as Video.js in browser
    participant A as GET /api/lessons/{id}/stream
    participant M as IMediaAccessService
    participant C as CDN
    participant B as Blob (videos)
    P->>A: request stream info
    A->>M: GetStreamUrlAsync(lessonId, currentUser)
    M->>M: enrolled / owner / Admin / free preview? (BR-24)
    M-->>P: { url: CDN host + blob path + read-only SAS, poster }
    P->>C: GET video with Range headers
    C->>B: origin pull on cache miss (SAS validated by Blob)
    B-->>C: bytes
    C-->>P: bytes
    Note over P,A: on 403 or expired, player asks the endpoint for a new URL
```

- **Authorization is the point of the endpoint.** Blob containers are private; the only way to get a URL is through `IMediaAccessService` (NFR-SEC-01, FR-LRN-06).
- **SAS:** read-only, one blob, signed with a **user delegation key** (managed identity in Azure; account key under Azurite).
- **Time-bucketed expiry.** The SAS start and expiry are rounded to a 2-hour window, so every authorized viewer gets the *same* URL for a lesson within the window. That keeps CDN caching effective (a unique URL per user would never be a cache hit). Trade-off: someone who copies the URL can use it until the window ends. This is the usual meaning of "signed URL" and is accepted for an academic scope. **See open decision AD-02.**
- **CDN:** the CDN SKU is not decided. Classic Azure CDN SKUs have been retired or consolidated, and the current offering for this use must be verified in Azure documentation before deployment (CON-08, Q-10). The design only needs: a Blob origin, range-request support, and cache keyed on the full URL including the query string.

## 6. Thumbnails
Course thumbnail: uploaded through the server (size cap 2 MB, image types only, re-encoded to JPEG at one fixed size to strip metadata), stored in `public-media`, and served through the CDN. Lesson poster: produced by the worker (above).

## 7. Cleanup worker
A daily job (`MediaCleanupWorker`): deletes `Abandoned` uploads, blobs of purged courses, and expires old pending orders (see [05](05-enrollment-and-payment.md)). Idempotent, safe to rerun.

## 8. Hosting prerequisite: FFmpeg
App Service does not ship FFmpeg. The deployment package must include the `ffmpeg` and `ffprobe` binaries (or the app must download them at startup), a Windows or Linux build matching the plan's OS, with their licence noted. The path is configuration (`Media:FfmpegPath`). The App Service plan needs enough CPU and temp disk for transcoding; the free tier will not do. **See AD-01.** Whether FFmpeg is installed on the development machine has not been checked.
