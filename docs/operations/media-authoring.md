# Course video authoring

In the graduation demo, sign in as the Instructor and open a draft course. Add a section, expand **Bulk upload videos** and select up to ten MP4, MOV or WebM files. Each file shows upload progress and moves independently through processing to ready or failed. A successful file creates one lesson in the chosen section. A failed bulk file leaves the curriculum intact. Refresh the curriculum to reorder or edit the new lessons.

For one existing lesson, use **Edit Lesson → Upload Video**. An existing ready video remains playable if a replacement fails. Retry from the editor after a processing failure or interruption. Successful processing writes a compressed H.264 MP4 and a JPEG poster to the private videos container. The saved lesson uses the measured duration. The original upload is staged in temporary disk storage and cleaned up.

Instructors can author only their own drafts. Administrators can preview a ready submission from the approval page. Student playback and posters use the existing signed-URL checks for course enrollment and lesson ownership. The application assigns blob names. Replacement and removal clean up obsolete objects after the database update and check for other references first. If a commit outcome cannot be confirmed, retain the blobs for operator reconciliation.

## Local prerequisites

- Azurite Blob on loopback and a private video container. The [demo script](../../tools/Start-EduHubDemo.ps1) creates a distinct container and database each run.
- FFmpeg and ffprobe on PATH, or set `Media__FfmpegPath` to their directory.
- The application permits one active transcode per process. Each input is limited to 100 MB, 10 minutes, and 4K resolution. The encoder has a five-minute deadline.

## Azure staging

Explicitly set `Media__AuthoringEnabled=true` only after validating FFmpeg, private Blob access, request sizes, temporary storage and representative upload/processing time on the selected host. The feature is enabled by default only in Development. Select either a Key Vault-backed `Media__ConnectionString` or an HTTPS `Media__AccountUri` with the app's system-assigned managed identity. Grant the identity blob read/write/delete access to the private videos container and the ability to request a user-delegation key at account scope. Verify no media URLs or SAS queries appear in logs. Validate host request deadlines, or reduce the accepted hosted workload before opening authoring to users.

Hosted Azure Blob and system-assigned identity require staging acceptance. This local verification used Azurite and did not provision Azure resources. See the [deployment checklist](../deployment/FINAL_READINESS_CHECKLIST.md).
