# Masmo (مسموع) Backend

> **صوتك مسموع ومفهوم من غير ما تتكلم** — *Your voice is heard and understood, even without speaking.*

Backend for **Masmo**, an Arabic sign-language communication and speech-therapy booking app. Patients translate sign language to text/speech, find a speech therapist, book an in-clinic visit and chat with the doctor. Doctors manage their clinic, accept bookings and reply to patients.

Built with **.NET 11**, a **modular monolith** (7 modules, 7 PostgreSQL schemas) and **vertical-slice** minimal APIs.

[![CI](https://github.com/ahmed-Basal/msmo/actions/workflows/ci.yml/badge.svg)](https://github.com/ahmed-Basal/msmo/actions/workflows/ci.yml)
[![Docker Image](https://github.com/ahmed-Basal/msmo/actions/workflows/docker.yml/badge.svg)](https://github.com/ahmed-Basal/msmo/actions/workflows/docker.yml)

| | |
|---|---|
| **Live Scalar API UI** | https://msmo-api-production.up.railway.app/scalar/v1 |
| **OpenAPI spec** | https://msmo-api-production.up.railway.app/openapi/v1.json |
| **Health check** | https://msmo-api-production.up.railway.app/health |
| **Endpoint reference** | [docs/API.md](docs/API.md) |
| **Architecture analysis** | [docs/ARCHITECTURE_ANALYSIS.md](docs/ARCHITECTURE_ANALYSIS.md) |

---

## Table of Contents

1. [Features](#features)
2. [Tech Stack](#tech-stack)
3. [Architecture](#architecture)
4. [Module Reference](#module-reference)
5. [Key Technical Designs](#key-technical-designs)
6. [Data Model](#data-model)
7. [Roles and Access Control](#roles-and-access-control)
8. [Quick Start](#quick-start)
9. [Configuration](#configuration)
10. [Testing](#testing)
11. [Database Migrations](#database-migrations)
12. [Deployment](#deployment)
13. [Known Limitations](#known-limitations)
14. [Project Structure](#project-structure)

---

## Features

- **Email-only authentication** — no SMS, no phone numbers. Sign-up verification, passwordless login and password reset all use a 6-digit email OTP valid for **10 minutes**.
- **Two roles** — `Patient` and `Doctor`, enforced per endpoint.
- **Doctor directory** — search, filter by `Consultant` / `Specialist`, clinic details and weekly working hours.
- **Slot-based booking** — 30-minute slots computed from working hours; **double booking is blocked by the database**. Payment is cash at the clinic (no payment gateway).
- **Doctor calendar** — monthly view of accepted appointments.
- **Real-time chat** — SignalR hub with `Sent` → `Delivered` → `Read` receipts, plus a REST fallback.
- **Push notifications** — Firebase Cloud Messaging, sent when a booking changes or a message arrives while the recipient is offline.
- **Sign-language dictionary** — 8 seeded categories with video/GIF URLs, plus role-specific help FAQs.
- **Translation proxy** — authenticated, rate-limited gateway to an external Python AI service (sign → text, text → sign, audio → sign) with per-user history.
- **Interactive docs** — Scalar UI with JWT bearer auth built in.

## Tech Stack

| Layer | Choice |
|---|---|
| Runtime | .NET 11 (`net11.0`), ASP.NET Core minimal APIs |
| Database | PostgreSQL 17 via EF Core 11 + Npgsql |
| Real-time | SignalR |
| Auth | JWT bearer (HS256), rotating refresh tokens, ASP.NET `PasswordHasher` |
| Validation | FluentValidation (endpoint filter) |
| Email | Brevo transactional API |
| Push | Firebase Admin SDK (FCM) |
| Media | Cloudinary |
| API docs | `Microsoft.AspNetCore.OpenApi` + Scalar |
| Tests | xUnit, `WebApplicationFactory`, EF Core InMemory |
| CI/CD | GitHub Actions → GHCR image → Railway |

---

## Architecture

### System context

```mermaid
flowchart TB
    Patient["Patient app"]
    Doctor["Doctor app"]
    Api["Msmo.Api<br/>.NET 11 host"]
    PG[("PostgreSQL<br/>7 schemas")]
    Brevo["Brevo<br/>email OTP"]
    FCM["Firebase FCM<br/>push"]
    Cloud["Cloudinary<br/>media"]
    AI["Python AI service<br/>sign translation"]

    Patient -->|"REST + SignalR, JWT"| Api
    Doctor -->|"REST + SignalR, JWT"| Api
    Api -->|"EF Core / Npgsql"| PG
    Api -->|"HTTPS"| Brevo
    Api -->|"FirebaseAdmin"| FCM
    Api -->|"CloudinaryDotNet"| Cloud
    Api -->|"typed HttpClient"| AI
```

### Request pipeline

Every request passes through the same stages before reaching a feature handler.

```mermaid
flowchart LR
    R["HTTP request"] --> EX["Exception handler<br/>ProblemDetails"]
    EX --> FH["Forwarded headers<br/>X-Forwarded-Proto/For"]
    FH --> CO["CORS"]
    CO --> RL["Rate limiter<br/>otp / ai policies"]
    RL --> AU["JWT authentication"]
    AU --> AZ["Authorization<br/>role policy"]
    AZ --> VF["ValidationFilter<br/>FluentValidation"]
    VF --> H["Feature handler"]
    H --> DB[("Module DbContext")]
```

### Modules and how they talk

Modules never reference each other's projects. They communicate only through `Msmo.Shared`:

- **Synchronous reads** use small contracts (`IUserLookupContract`, `IDoctorScheduleContract`, `IBookingSlotQueryContract`).
- **Side effects** use in-process domain events (`IDomainEventDispatcher`).

```mermaid
flowchart LR
    Identity["Identity<br/>schema: identity"]
    Doctors["Doctors<br/>schema: doctors"]
    Bookings["Bookings<br/>schema: bookings"]
    Chat["Chat<br/>schema: chat"]
    Notif["Notifications<br/>schema: notifications"]
    Dict["Dictionary<br/>schema: dictionary"]
    Trans["Translation<br/>schema: translation"]

    Identity -- "DoctorRegisteredEvent" --> Doctors
    Bookings -- "IDoctorScheduleContract" --> Doctors
    Doctors -- "IBookingSlotQueryContract" --> Bookings
    Bookings -- "BookingCreated / Accepted / Cancelled" --> Notif
    Chat -- "ChatMessageSentEvent<br/>recipient offline" --> Notif
    Bookings -. "IUserLookupContract" .-> Identity
    Chat -. "IUserLookupContract" .-> Identity
    Notif -. "IUserLookupContract" .-> Identity
```

### Deployment

```mermaid
flowchart LR
    Dev["git push to main"] --> GH["GitHub Actions"]
    GH -->|"ci.yml<br/>build + test"| OK["Green build"]
    GH -->|"docker.yml<br/>build + push"| GHCR["ghcr.io/ahmed-basal/msmo-api"]
    GHCR --> RW["Railway<br/>msmo-api service"]
    RW --> RPG[("Railway PostgreSQL")]
    Users["Clients"] -->|"HTTPS"| RW
```

---

## Module Reference

| Module | Schema | Responsibility | Main endpoints |
|---|---|---|---|
| **Identity** | `identity` | Registration, login, OTP, refresh tokens, profile, preferences, avatar | `/api/auth/*`, `/api/profile/*`, `/api/media/avatar` |
| **Doctors** | `doctors` | Directory, clinic profile, working hours, slot calculation | `/api/doctors/*` |
| **Bookings** | `bookings` | Create / accept / cancel bookings, doctor calendar | `/api/bookings/*` |
| **Chat** | `chat` | Conversations, messages, delivery receipts, SignalR hub | `/api/chats/*`, `/hubs/chat` |
| **Dictionary** | `dictionary` | Sign categories and words, FAQs, about info | `/api/dictionary/*`, `/api/help/*` |
| **Translation** | `translation` | Proxy to Python AI service, history | `/api/translations/*` |
| **Notifications** | `notifications` | FCM device tokens, in-app notification feed | `/api/notifications/*` |

The OpenAPI document exposes **39 paths**. See [docs/API.md](docs/API.md) for request/response details and the SignalR contract.

---

## Key Technical Designs

### 1. Email OTP (10-minute, single-use)

Implemented in `OtpService`.

| Property | Value |
|---|---|
| Code | 6 digits from `RandomNumberGenerator` (cryptographically secure) |
| Storage | `HMAC-SHA256(code)` keyed with a **per-code random 16-byte salt**; the plain code is never stored |
| Comparison | `CryptographicOperations.FixedTimeEquals` (constant time) |
| Lifetime | **10 minutes** (`ExpiresAt = CreatedAt + 10 min`) |
| Single use | Marked used on success; issuing a new code invalidates earlier unused codes for the same email + purpose |
| Brute force | **5 failed attempts** lock the code |
| Resend | **60 second** cooldown per email + purpose |
| Enumeration | `/api/auth/otp/request` returns the same `202` whether or not the email exists |
| Purposes | `EmailVerification`, `Login`, `PasswordReset` |

```mermaid
sequenceDiagram
    actor U as User
    participant API as Identity endpoints
    participant OTP as OtpService
    participant DB as PostgreSQL identity
    participant B as Brevo

    U->>API: POST /api/auth/register/patient
    API->>DB: insert AppUser, IsEmailVerified=false
    API->>OTP: IssueAndSendAsync(EmailVerification)
    OTP->>DB: insert code hash + salt, ExpiresAt = now + 10 min
    OTP->>B: send email with 6-digit code
    API-->>U: 202 expiresInSeconds=600, resendAfterSeconds=60
    U->>API: POST /api/auth/otp/verify
    API->>OTP: VerifyAsync(code)
    alt code valid and not expired
        OTP->>DB: mark used
        API->>DB: IsEmailVerified=true, store hashed refresh token
        API-->>U: 200 accessToken + refreshToken
    else wrong code
        OTP->>DB: failedAttempts + 1
        API-->>U: 400 OTP_INVALID
    else older than 10 minutes
        API-->>U: 400 OTP_EXPIRED
    end
```

### 2. Tokens and sessions

- **Access token**: JWT HS256, 15 minutes, claims `sub`, `email`, `name`, `role`.
- **Refresh token**: 64 random bytes, stored only as a **SHA-256 hash**, 30 days.
- **Rotation**: every `/api/auth/refresh` revokes the old token and issues a new one. Presenting an already-revoked token revokes **all** of that user's tokens (reuse detection).
- **Password reset** revokes all refresh tokens.
- **Fail-fast config**: outside `Development` the app refuses to start if `Jwt:SigningKey` is missing, shorter than 32 characters or still starts with `CHANGE_ME`.
- **SignalR auth**: the token may be passed as `?access_token=` on `/hubs/chat`.

### 3. Booking without double booking

Three layers protect a slot:

1. **Validation** — doctor exists and accepts bookings, slot is in the future and inside working hours.
2. **Application check** — `AnyAsync` for an active booking on the same doctor and time.
3. **Database constraint** — a *partial unique index* that only applies to active bookings, so a cancelled slot can be booked again:

```csharp
b.HasIndex(x => new { x.DoctorId, x.ScheduledAt })
 .IsUnique()
 .HasDatabaseName("ix_bookings_doctor_slot_active")
 .HasFilter("\"Status\" IN ('Pending', 'Accepted')");
```

If two requests race past step 2, PostgreSQL rejects the second one with `23505` and the API maps it to `409 SLOT_ALREADY_BOOKED`.

```mermaid
stateDiagram-v2
    [*] --> Pending: patient books slot
    Pending --> Accepted: doctor accepts
    Pending --> Cancelled: patient or doctor cancels
    Accepted --> Cancelled: patient or doctor cancels
    Cancelled --> [*]
    note right of Cancelled
        Slot is released.
        The partial index no longer covers it.
    end note
```

The fee is copied into `FeeSnapshot` at booking time, and `PaymentMethod` is always `CashAtClinic`.

### 4. Slot calculation

`DoctorSlotCalculator` is a pure function: given a date, the doctor's `ClinicWorkingHour` rows and the already-taken times (fetched through `IBookingSlotQueryContract`), it produces `{ time, scheduledAt, isAvailable }` entries. The default schedule created for a new doctor is Saturday–Thursday, 16:00–21:00, 30-minute slots.

### 5. Chat delivery and offline push

```mermaid
sequenceDiagram
    actor P as Patient
    participant H as ChatHub / REST
    participant DB as PostgreSQL chat
    participant Pr as Presence tracker
    participant E as Domain events
    participant N as Notifications + FCM
    actor D as Doctor

    P->>H: SendMessage(conversationId, text)
    H->>DB: insert message, status Sent
    H->>Pr: is doctor connected?
    alt doctor online
        H->>DB: status Delivered
        H-->>D: MessageReceived over SignalR
    else doctor offline
        H->>E: ChatMessageSentEvent
        E->>N: save notification, send FCM push
    end
    D->>H: MarkRead(conversationId)
    H->>DB: status Read
    H-->>P: MessageStatusUpdated
```

Only a `Patient` ↔ `Doctor` pair can chat. A conversation is unique per `(PatientId, DoctorId)`.

### 6. Translation proxy

`PythonAiClient` forwards to `AiService:BaseUrl` (`/v1/sign-to-text`, `/v1/text-to-sign`, `/v1/audio-to-sign`) with an `X-Api-Key` header. When `AiService:BaseUrl` is empty it returns a clearly flagged mock (`"isMock": true`) so clients can integrate before the AI service exists. Every call is stored in `translation.translation_records`.

### 7. External services degrade safely

Each integration sits behind an interface and logs instead of failing when its key is empty, so the API always boots.

| Service | Interface | Config keys | Behaviour when unset |
|---|---|---|---|
| Brevo | `IEmailSender` | `Brevo:ApiKey`, `Brevo:SenderEmail` | OTP email is **logged**, not sent |
| Cloudinary | `IMediaStorageService` | `Cloudinary:CloudName/ApiKey/ApiSecret` | Returns a placeholder URL |
| Firebase FCM | `IPushNotificationService` | `Firebase:CredentialsPath` or `CredentialsJson` | Push payload is logged |
| Python AI | `IPythonAiClient` | `AiService:BaseUrl/ApiKey` | Returns mock result |

---

## Data Model

One PostgreSQL database, one schema per module. Each module has its own `DbContext` and its own `__EFMigrationsHistory` table inside its schema. There are **no foreign keys across schemas**; modules reference each other by id only.

```mermaid
erDiagram
    APP_USER ||--o{ EMAIL_OTP_CODE : requests
    APP_USER ||--o{ REFRESH_TOKEN : holds
    DOCTOR_PROFILE ||--o{ CLINIC_WORKING_HOUR : defines
    CONVERSATION ||--o{ CHAT_MESSAGE : contains
    SIGN_CATEGORY ||--o{ SIGN_WORD : groups

    APP_USER {
        guid id PK
        string email UK
        string password_hash
        string full_name
        string role
        bool is_email_verified
        string language
        bool notifications_enabled
        bool dark_mode
    }
    EMAIL_OTP_CODE {
        guid id PK
        string code_hash
        string salt
        string purpose
        datetime expires_at
        int failed_attempts
        bool is_used
    }
    REFRESH_TOKEN {
        guid id PK
        string token_hash UK
        datetime expires_at
        bool is_revoked
    }
    DOCTOR_PROFILE {
        guid user_id PK
        string title
        string specialty
        string clinic_address
        string clinic_phone
        decimal consultation_fee
        bool is_accepting_bookings
    }
    CLINIC_WORKING_HOUR {
        guid id PK
        int day_of_week
        time start_time
        time end_time
        int slot_duration_minutes
    }
    BOOKING {
        guid id PK
        guid patient_id
        guid doctor_id
        datetime scheduled_at
        string status
        decimal fee_snapshot
        string payment_method
    }
    CONVERSATION {
        guid id PK
        guid patient_id
        guid doctor_id
        datetime last_message_at
    }
    CHAT_MESSAGE {
        guid id PK
        guid sender_id
        string content
        string delivery_status
        datetime sent_at
    }
    SIGN_CATEGORY {
        guid id PK
        string slug UK
        string name_ar
    }
    SIGN_WORD {
        guid id PK
        string word_ar
        string media_url
        string thumbnail_url
    }
    TRANSLATION_RECORD {
        guid id PK
        guid user_id
        string direction
        int duration_ms
    }
    USER_DEVICE_TOKEN {
        guid id PK
        guid user_id
        string fcm_token UK
        string platform
    }
    NOTIFICATION_ITEM {
        guid id PK
        guid user_id
        string type
        bool is_read
    }
```

> `phone` is intentionally absent from `APP_USER`. `clinic_phone` on `DOCTOR_PROFILE` is an optional, display-only clinic contact number and is never used for authentication.

---

## Roles and Access Control

| Capability | Anonymous | Patient | Doctor |
|---|:---:|:---:|:---:|
| Register, login, email OTP, password reset | ✅ | ✅ | ✅ |
| Dictionary and help FAQs | ✅ | ✅ | ✅ |
| Profile, preferences, avatar, FCM tokens, notifications | ❌ 401 | ✅ | ✅ |
| Search doctors, view clinic and slots | ❌ 401 | ✅ | ✅ |
| Update clinic profile and working hours | ❌ 401 | ❌ 403 | ✅ |
| Create booking, list own bookings | ❌ 401 | ✅ | ❌ 403 |
| List doctor bookings, accept, calendar | ❌ 401 | ❌ 403 | ✅ (own) |
| Cancel booking | ❌ 401 | ✅ (own) | ✅ (own) |
| Chat | ❌ 401 | ✅ (with a Doctor) | ✅ (with a Patient) |
| Sign translation | ❌ 401 | ✅ | ❌ 403 |

Ownership is checked in the handler, not only by role: a doctor can accept only bookings where `DoctorId` is their own id, and a conversation is readable only by its two participants.

Errors use RFC 7807 `ProblemDetails` with an extra `code` field, for example `OTP_EXPIRED`, `OTP_COOLDOWN`, `SLOT_ALREADY_BOOKED`, `INVALID_PEER_ROLE`, `INVALID_DATE_RANGE`.

---

## Quick Start

**Prerequisites:** [.NET 11 SDK](https://dotnet.microsoft.com/) (this repo is built on `11.0.100-rc.1`). Docker is optional.

### Option A — no Docker (in-memory database)

```bash
dotnet run --project src/Msmo.Api --launch-profile InMemory
```

Open http://localhost:5080/scalar/v1. The in-memory profile seeds the dictionary and FAQs. External services are in fallback mode, so OTP codes are **printed in the console**.

### Option B — PostgreSQL

```bash
docker compose up -d
dotnet run --project src/Msmo.Api
```

In `Development`, `Database:MigrateOnStartup` is enabled, so all seven schemas are migrated and the dictionary is seeded on startup.

### Try it

1. Open Scalar and call `POST /api/auth/register/patient`.
2. Copy the 6-digit code from the API console log.
3. Call `POST /api/auth/otp/verify` with `purpose: "EmailVerification"`.
4. Paste the returned `accessToken` into Scalar's **Bearer** auth box and call any protected endpoint.

---

## Configuration

Set via `appsettings*.json` or environment variables (use `__` for nesting, e.g. `Jwt__SigningKey`). See [`.env.example`](.env.example).

| Variable | Required | Default | Description |
|---|:---:|---|---|
| `ConnectionStrings__Default` | prod | local Postgres | Npgsql connection string |
| `DATABASE_URL` | no | — | `postgres://user:pass@host:port/db` URI; used when no real connection string is set (Railway) |
| `Database__Provider` | no | `PostgreSQL` | `PostgreSQL` or `InMemory` |
| `Database__MigrateOnStartup` | no | `true` in Development | Apply migrations and seed on boot |
| `Jwt__SigningKey` | **prod** | dev fallback | 32+ chars; startup fails outside Development if weak |
| `Jwt__AccessTokenMinutes` | no | `15` | Access token lifetime |
| `Jwt__RefreshTokenDays` | no | `30` | Refresh token lifetime |
| `Brevo__ApiKey` / `Brevo__SenderEmail` | no | empty | Real OTP emails |
| `Cloudinary__CloudName` / `ApiKey` / `ApiSecret` | no | empty | Real media uploads |
| `Firebase__CredentialsPath` / `CredentialsJson` | no | empty | Real push notifications |
| `AiService__BaseUrl` / `ApiKey` | no | empty | Real translation backend |
| `RateLimiting__OtpPermitLimit` | no | `10` per 15 min | OTP endpoints (one shared window, see limitations) |
| `RateLimiting__AiPermitLimit` | no | `30` per min | Translation endpoints (one shared window) |
| `OpenApi__Enabled` | no | `true` | Expose `/openapi` and `/scalar` outside Development |
| `PORT` | no | — | Bound automatically when set (Railway) |

---

## Testing

```bash
dotnet test Msmo.slnx
```

**12 tests, all passing** (9 unit, 3 end-to-end).

| Suite | What it covers |
|---|---|
| `OtpServiceTests` | 10-minute expiry, 5-attempt lock, 60 s cooldown, valid code within the window |
| `DoctorSlotCalculatorTests` | Slot generation, taken slots, off days |
| `BookingDomainTests` | State transitions, `CashAtClinic`, fee snapshot |
| `ConnectionStringTests` | `postgres://` URI → Npgsql connection string |
| `EndToEndFlowTests` | Full API flow over `WebApplicationFactory`: email auth, passwordless login, password reset, booking, `409` on double booking, cancel and rebook, calendar, notifications, chat, dictionary, translation, avatar upload, logout |
| `EndToEndFlowTests` (RBAC) | `401` / `403` boundaries, same-role chat blocked, invalid calendar range |
| `EndToEndFlowTests` (docs) | `/openapi/v1.json` contains the expected paths and the `Bearer` scheme, `/scalar/v1` renders |

The integration tests use the EF Core **InMemory** provider and a capturing `IEmailSender` that reads the OTP from the outgoing email. They do **not** exercise PostgreSQL-specific behaviour: the partial unique index is created by the migration but its race-condition path (`23505` → `409`) is not covered by an automated test.

---

## Database Migrations

The repo pins `dotnet-ef` as a local tool (`dotnet-tools.json`). Each module has its own context, so always pass `--context`.

```bash
dotnet tool restore

# example: add a migration to Bookings
dotnet tool run dotnet-ef migrations add <Name> \
  --project src/Modules/Msmo.Modules.Bookings/Msmo.Modules.Bookings.csproj \
  --startup-project src/Msmo.Api/Msmo.Api.csproj \
  --context BookingsDbContext \
  --output-dir Infrastructure/Migrations
```

Contexts: `IdentityDbContext`, `DoctorsDbContext`, `BookingsDbContext`, `ChatDbContext`, `DictionaryDbContext`, `TranslationDbContext`, `NotificationsDbContext`.

---

## Deployment

The production setup runs on **Railway**:

1. `docker.yml` builds the multi-stage [`Dockerfile`](Dockerfile) (`dotnet/sdk:11.0` → `dotnet/aspnet:11.0`) and pushes `ghcr.io/ahmed-basal/msmo-api:latest`.
2. The Railway `msmo-api` service runs that image and is wired to a Railway PostgreSQL service through `DATABASE_URL`.
3. Behind Railway's proxy the app honours `X-Forwarded-*` headers (so Scalar sees `https`), binds the injected `PORT`, and allows CORS.
4. On boot with `Database__MigrateOnStartup=true` it migrates all seven schemas and seeds the dictionary.

**Current live status** (honest snapshot):

| Item | State |
|---|---|
| API, Scalar UI, PostgreSQL | ✅ running |
| Dictionary seed (8 categories) | ✅ verified against live DB |
| Brevo | ⚠️ `SenderEmail` set, **`ApiKey` not set** — OTP emails are logged, not delivered |
| Cloudinary | ⚠️ not configured — uploads return placeholder URLs |
| Firebase FCM | ⚠️ not configured — pushes are logged |
| Python AI service | ⚠️ not configured — translation returns mocks |

Until the Brevo key is set, a real user cannot receive an OTP on the live deployment.

---

## Known Limitations

Stated plainly so nobody is surprised later:

- **Chat presence is in-memory.** `InMemoryChatPresenceTracker` and SignalR groups work on a single instance. Scaling to multiple replicas needs a SignalR backplane (e.g. Redis) and a shared presence store.
- **Domain events are in-process and synchronous.** There is no outbox, so if a handler (for example FCM) throws after the booking is saved, the request fails even though the data was committed. Notification failures should eventually be isolated.
- **Time zones.** Working hours and slot times are evaluated in **UTC**. A clinic in Egypt (UTC+2) must enter hours accordingly until local-time support is added.
- **Seed data is placeholder.** Dictionary media URLs point at a placeholder Cloudinary path, not real sign videos.
- **No admin role.** The dictionary and FAQs are managed through code seeding only.
- **Rate limits are global, not per client.** The `otp` and `ai` policies use a single fixed window shared by all callers and all instances separately, so heavy traffic from one client can exhaust the quota for everyone. Partitioning by IP or user id is the next fix.
- **One transitive vulnerability warning** (`NU1903` on `Microsoft.Bcl.Cryptography 10.0.2`) appears during restore; there are no direct vulnerable packages.
- **.NET 11 is pre-release** (`rc.1`); expect package and SDK churn.

---

## Project Structure

```text
msmo/
├── Msmo.slnx
├── Dockerfile                      # multi-stage .NET 11 image
├── docker-compose.yml              # local PostgreSQL 17
├── Directory.Packages.props        # central package versions
├── dotnet-tools.json               # pinned dotnet-ef
├── .github/workflows/
│   ├── ci.yml                      # restore, build, test
│   └── docker.yml                  # build and push GHCR image
├── docs/
│   ├── API.md                      # endpoint + SignalR reference
│   └── ARCHITECTURE_ANALYSIS.md    # three-layer repo analysis
├── src/
│   ├── Msmo.Api/                   # host: pipeline, auth, OpenAPI, Scalar
│   ├── BuildingBlocks/
│   │   └── Msmo.Shared/            # Result<T>, events, contracts, Brevo/Cloudinary/FCM
│   └── Modules/
│       ├── Msmo.Modules.Identity/
│       ├── Msmo.Modules.Doctors/
│       ├── Msmo.Modules.Bookings/
│       ├── Msmo.Modules.Chat/
│       ├── Msmo.Modules.Dictionary/
│       ├── Msmo.Modules.Translation/
│       └── Msmo.Modules.Notifications/
└── tests/
    ├── Msmo.UnitTests/
    └── Msmo.IntegrationTests/
```

Inside a module, code is grouped by feature (a *vertical slice*) rather than by technical layer:

```text
Msmo.Modules.Identity/
├── Domain/                         # entities
├── Features/
│   ├── RegisterPatient/            # request + validator + endpoint + handler
│   ├── VerifyEmailOtp/
│   └── ...
├── Infrastructure/                 # DbContext, OtpService, JwtTokenService, Migrations/
└── IdentityModule.cs               # AddIdentityModule() / MapIdentityEndpoints()
```
