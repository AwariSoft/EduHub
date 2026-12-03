# 01 — System Context, Containers, Components

Requirement IDs refer to [../requirements/](../requirements/). Status of all architecture documents: **Proposed, awaiting approval**.

## 1. System context

```mermaid
flowchart LR
    Guest([Guest])
    Student([Student])
    Instructor([Instructor])
    Admin([Admin])

    subgraph EduHub["EduHub (ASP.NET Core MVC on Azure App Service)"]
        App[EduHub web application]
    end

    Stripe[(Stripe<br/>Checkout + webhooks)]
    Blob[(Azure Blob Storage<br/>videos, thumbnails)]
    CDN[(Azure CDN / Front Door)]
    SQL[(Azure SQL Database)]
    Insights[(Application Insights)]

    Guest -->|browse, verify certificate| App
    Student -->|learn, buy, quiz, review| App
    Instructor -->|build courses, upload| App
    Admin -->|approve, manage, report| App

    App -->|create session| Stripe
    Stripe -->|signed webhook| App
    App -->|SAS, upload, delete| Blob
    Student -.->|video bytes via signed URL| CDN
    Instructor -.->|direct upload via write SAS| Blob
    CDN -->|origin pull| Blob
    App --> SQL
    App --> Insights
```

External systems: Stripe (FR-PAY-01), Azure Blob Storage (FR-VID-01), Azure CDN (FR-VID-07), Azure SQL (assumption A-03), Application Insights (NFR-AVL-03).

## 2. Containers

EduHub is **one deployable** (a modular monolith). The three projects mandated by the PDF are layers inside one process, not separate services (ADR-0002).

```mermaid
flowchart TB
    subgraph Browser
        Razor[Razor pages + Bootstrap 5]
        VJS[Video.js player]
        CJS[Chart.js dashboards]
        DND[SortableJS drag-and-drop]
        PJS[Progress.js indicators]
    end

    subgraph AppService["Azure App Service (single instance)"]
        Web[EduHub.Web<br/>controllers, views, middleware]
        Svc[EduHub.Services<br/>business logic, integrations]
        Data[EduHub.Data<br/>EF Core, repositories, UoW, blob storage]
        Workers[Hosted workers<br/>VideoProcessingWorker, cleanup]
        FFmpeg[[ffmpeg / ffprobe binaries]]
        Web --> Svc --> Data
        Workers --> Svc
        Workers --> FFmpeg
    end

    SQL[(Azure SQL)]
    Blob[(Blob Storage<br/>uploads, videos, public-media)]
    CDN[(CDN)]
    Stripe[(Stripe)]

    Browser -->|HTTPS| Web
    Data --> SQL
    Data --> Blob
    Svc --> Stripe
    Stripe -->|webhook| Web
    CDN --> Blob
    VJS -.->|range requests| CDN
    DND -.-> Web
```

| Container | Technology | Responsibility |
|---|---|---|
| Browser | Razor-rendered HTML, Bootstrap 5, Video.js, Chart.js, SortableJS, Progress.js | Presentation only. Plain JavaScript, no SPA framework. |
| Web app | ASP.NET Core MVC, .NET 10 | HTTP, auth, validation, view models. |
| Workers | `BackgroundService` hosted in the same process | Video processing, scheduled cleanup (ADR-0007). |
| Azure SQL | SQL Server provider for EF Core | All relational data and the job state of video processing. |
| Blob Storage | Azure Blob Storage | Raw uploads, processed videos, public thumbnails. |
| CDN | Azure CDN or Front Door Standard (SKU to verify, Q-10) | Video and thumbnail delivery. |

## 3. Components inside the application

```mermaid
flowchart TB
    subgraph Web["EduHub.Web"]
        Ctl[Controllers<br/>Catalog, Learning, Cart, Instructor, Admin, Account, Api, Webhooks]
        VM[ViewModels + Razor views]
        MW[Middleware<br/>exception handling, security headers]
    end

    subgraph Svc["EduHub.Services"]
        Acct[Accounts]
        Cat[Catalog]
        Crs[Courses + Workflow]
        Med[Media]
        Lrn[Learning + Progress]
        Com[Commerce<br/>Cart, Pricing, Orders, Payments]
        Qz[Quizzes]
        Rv[Reviews]
        Cert[Certificates]
        Adm[Admin + Analytics]
        Nt[Notifications]
        Ev[Event publisher + observers]
        Int[Integrations<br/>Stripe, FFmpeg, iText, Clock]
    end

    subgraph Dat["EduHub.Data"]
        Ctx[AppDbContext + Identity]
        Ent[Entities + configurations]
        Rep[Repositories]
        UoW[UnitOfWork]
        Sto[BlobMediaStorage]
        Mig[Migrations + seed]
    end

    Ctl --> Acct & Cat & Crs & Med & Lrn & Com & Qz & Rv & Cert & Adm & Nt
    Lrn --> Ev
    Ev --> Nt & Cert
    Crs --> Ev
    Com --> Int
    Med --> Int
    Cert --> Int
    Acct & Cat & Crs & Med & Lrn & Com & Qz & Rv & Cert & Adm & Nt --> Rep
    Rep --> Ctx
    UoW --> Ctx
    Med --> Sto
    Sto --> Blob[(Blob)]
    Ctx --> SQL[(SQL)]
```

Service modules are folders and interfaces inside `EduHub.Services`, not separate assemblies (simplest structure that keeps the layering rule).
