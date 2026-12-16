# Masmo (مسموع) — Enterprise Repository Analysis (`analyze-repo` v3.0)

> Three-layer architecture & quality analysis (`Executive Dashboard` → `Architecture Story & C4` → `Deep Dive, RBAC & Verification`) for **`ahmed-Basal/msmo`**.

---

## 📊 LAYER 1: Executive Dashboard

### 1.1 One-Line Positioning & Summary
**Masmo (`مسموع`)** is a **.NET 11 (`net11.0`) Modular Monolith + Vertical Slices** backend for an Arabic sign-language communication & speech-therapy booking platform. It enforces **Email-only Auth + 10-minute Brevo OTP**, **double-booking prevention** at the PostgreSQL level without a payment gateway (`CashAtClinic`), **SignalR real-time chat**, **Firebase FCM push notifications**, **Cloudinary media**, and a **Python AI translation proxy** across **7 isolated PostgreSQL schemas**.

| Metric | Verified Value |
|---|---|
| **Repository** | `https://github.com/ahmed-Basal/msmo` (`PUBLIC`, branch `main`) |
| **Solution Scale** | `11` projects (`1` Host, `1` Shared, `7` Modules, `2` Test projects) |
| **Database Isolation** | `1` PostgreSQL 17 instance, `7` isolated schemas (`identity`, `doctors`, `bookings`, `chat`, `dictionary`, `translation`, `notifications`) |
| **API Documentation** | Interactive **Scalar UI** (`/scalar/v1` + `/openapi/v1.json`) with JWT Bearer auth + [docs/API.md](API.md) |
| **Tests** | `10/10` passing (`7` Unit + `3` End-to-End Integration including RBAC & Scalar UI) |
| **CI/CD** | GitHub Actions ([.github/workflows/ci.yml](../.github/workflows/ci.yml)) |

### 1.2 Health Score Overview (8 Dimensions)

```mermaid
xychart-beta
    title "Masmo Backend Quality Scorecard (0 - 100)"
    x-axis ["Maintainability", "Testability", "Scalability", "Security", "Docs", "Arch Health", "Dependencies", "DevEx"]
    y-axis "Score" 0 --> 100
    bar [90, 86, 84, 88, 90, 94, 85, 92]
```

**Overall Weighted Health Score: `89 / 100`**

---

## 🏗️ LAYER 2: Architecture Story, Roles & Cross-Module Interactions

### 2.1 How the Project Works
1. **Entry (`Msmo.Api`)**: Requests enter Minimal API endpoints (`Program.cs`) or SignalR (`/hubs/chat`) through `GlobalExceptionHandler` (`ProblemDetails`), Rate Limiting (`otp` / `ai`), JWT Bearer Authentication, Role Authorization (`Patient` / `Doctor`), and FluentValidation (`ValidationFilter<T>`).
2. **Module Isolation**: Each of the 7 modules owns its domain entities, vertical-slice endpoints, EF Core `DbContext`, and PostgreSQL schema (`__EFMigrationsHistory` per schema).
3. **Cross-Module Interaction**:
   - **Synchronous reads** go through slim interfaces in `Msmo.Shared/Contracts/CrossModuleContracts.cs` (`IUserLookupContract`, `IDoctorScheduleContract`, `IBookingSlotQueryContract`).
   - **Asynchronous side effects** go through `IDomainEventDispatcher` (`InProcessDomainEventDispatcher`) for decoupled event handling.

### 2.2 Role-Based Access Control (RBAC) Matrix

| Capability / Endpoint Group | Public (Anon) | `Patient` | `Doctor` | Enforcement Details |
|---|---|---|---|---|
| Register / Login / 10-min Email OTP / Reset Password | ✅ | ✅ | ✅ | Rate-limited (`otp` policy), Email-only, 10m TTL |
| Dictionary & Help FAQs (`/api/dictionary/*`, `/api/help/*`) | ✅ | ✅ | ✅ | Public read-only access |
| Profile, Preferences, Avatar Upload, FCM Tokens, Notifications | ❌ (`401`) | ✅ | ✅ | Scoped to `ICurrentUser.UserId` |
| Search Doctors, View Clinic Details & Slots (`/api/doctors/*`) | ❌ (`401`) | ✅ | ✅ | Read-only directory for authenticated users |
| Update Clinic Profile & Working Hours (`PUT /api/doctors/me`) | ❌ (`401`) | ❌ (`403`) | ✅ | `RequireRole(AppRoles.Doctor)` |
| Create Booking (`POST /api/bookings`), My Bookings (`GET /my`) | ❌ (`401`) | ✅ | ❌ (`403`) | `RequireRole(AppRoles.Patient)` |
| Doctor Bookings (`GET /doctor`), Accept, Calendar (`GET /doctor/calendar`) | ❌ (`401`) | ❌ (`403`) | ✅ | `RequireRole(AppRoles.Doctor)` + ownership check |
| Cancel Booking (`POST /api/bookings/{id}/cancel`) | ❌ (`401`) | ✅ (own) | ✅ (own) | Verified `PatientId == uid \|\| DoctorId == uid` |
| Chat (`REST` + `SignalR /hubs/chat`) | ❌ (`401`) | ✅ (with Doctor) | ✅ (with Patient) | Same-role chat blocked (`INVALID_PEER_ROLE`) |
| Sign Translation AI Proxy (`/api/translations/*`) | ❌ (`401`) | ✅ | ❌ (`403`) | `RequireRole(AppRoles.Patient)` + `ai` rate limit |

### 2.3 C4 System Context & Cross-Module Interaction Diagrams

```mermaid
flowchart TB
    Patient["Patient (Sign-Language User)"]
    Doctor["Doctor (Speech Therapist)"]
    Api["Msmo.Api (.NET 11 Host + Scalar UI)"]
    PG[("PostgreSQL 17 (7 Schemas)")]
    Brevo["Brevo Email API (10-min OTP)"]
    FCM["Firebase Cloud Messaging"]
    Cloudinary["Cloudinary Media CDN"]
    PyAI["Python AI Service"]

    Patient -->|"REST + SignalR (JWT)"| Api
    Doctor -->|"REST + SignalR (JWT)"| Api
    Api -->|"EF Core / Npgsql"| PG
    Api -->|"HTTPS"| Brevo
    Api -->|"FirebaseAdmin"| FCM
    Api -->|"CloudinaryDotNet"| Cloudinary
    Api -->|"Typed HttpClient"| PyAI
```

```mermaid
flowchart LR
    Identity["Identity (identity)"] -->|"DoctorRegisteredEvent"| Doctors["Doctors (doctors)"]
    Doctors <-->|"IDoctorScheduleContract / IBookingSlotQueryContract"| Bookings["Bookings (bookings)"]
    Bookings -->|"BookingCreated / Accepted / Cancelled"| Notifications["Notifications (notifications)"]
    Chat["Chat (chat)"] -->|"ChatMessageSentEvent (if offline)"| Notifications
    Bookings -->|"IUserLookupContract"| Identity
    Chat -->|"IUserLookupContract"| Identity
    Notifications -->|"IUserLookupContract"| Identity
    Dictionary["Dictionary (dictionary)"] -.->|"Seeded Cloudinary URLs & FAQs"| Api["Msmo.Api"]
    Translation["Translation (translation)"] -.->|"PythonAiClient + History"| Api
```

---

## 🔬 LAYER 3: Deep Dive, Bugs Found & Fixed, Security

### 3.1 Bugs Caught & Fixed During Verification
1. **Same-Role Chat Prevention (`ChatEndpoints.cs`)**: Added `INVALID_PEER_ROLE` check so a `Patient` cannot open a conversation with another `Patient` (enforces `Patient ↔ Doctor` pairing).
2. **Empty-Body `400` on Optional Endpoints (`BookingsEndpoints.cs`, `LogoutEndpoint.cs`)**: Allowed empty request bodies on `POST /api/bookings/{id}/cancel` and `POST /api/auth/logout` via `[FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)]`.
3. **Calendar Date Range Guard (`BookingsEndpoints.cs`)**: Validated `year` (`2000–2100`) and `month` (`1–12`) in `GET /api/bookings/doctor/calendar` to return `400 INVALID_DATE_RANGE` instead of `ArgumentOutOfRangeException`.
4. **Production JWT Fail-Fast & Dev Auto-Migrate (`Program.cs`)**: Enforced 32+ char non-default `Jwt:SigningKey` outside `Development`, and added `Database:MigrateOnStartup` in `appsettings.Development.json`.
5. **Scalar UI & OpenAPI (`Program.cs`, `launchSettings.json`)**: Added JWT `Bearer` security scheme transformer, `JsonStringEnumConverter(allowIntegerValues: true)`, DeepSpace Scalar theme, and `/` → `/scalar/v1` redirect.

### 3.2 Key Entry Points
- `src/Msmo.Api/Program.cs`: Host, OpenAPI/Scalar, JWT + SignalR query auth, Rate Limiter, startup migration.
- `src/Modules/Msmo.Modules.Identity/Infrastructure/OtpService.cs`: 6-digit CSPRNG OTP, HMAC-SHA256 + salt, 10-min TTL, 60s cooldown, 5-attempt lock.
- `src/Modules/Msmo.Modules.Doctors/Infrastructure/DoctorSlotCalculator.cs`: 30-min slot generator.
- `src/Modules/Msmo.Modules.Bookings/Infrastructure/BookingsDbContext.cs`: Partial unique index `ix_bookings_doctor_slot_active`.
- `src/Modules/Msmo.Modules.Chat/Hubs/ChatHub.cs`: Real-time SignalR hub + delivery/read status tracking.
- `src/Modules/Msmo.Modules.Translation/Infrastructure/PythonAiClient.cs`: Python AI HTTP proxy + Dev mock fallback.
