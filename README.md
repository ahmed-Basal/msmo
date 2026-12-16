# Masmo (مسموع) — .NET 11 Backend

Arabic Sign-Language & Speech Therapy Platform Backend built with **.NET 11 (`net11.0`)**, **Modular Monolith + Vertical Slices**, **PostgreSQL** (7 isolated schemas), **SignalR**, **Brevo Email OTP (10-min TTL)**, **Firebase FCM**, **Cloudinary**, and **Python AI Proxy**.

- **Live Public Scalar API UI**: https://msmo-api-production.up.railway.app/scalar/v1
- **OpenAPI Spec**: https://msmo-api-production.up.railway.app/openapi/v1.json

## Architecture

- **Host**: `src/Msmo.Api` (Minimal APIs, JWT Bearer + SignalR token support, Rate Limiting, Global ProblemDetails handler, Scalar OpenAPI UI)
- **Shared Building Block**: `src/BuildingBlocks/Msmo.Shared` (`Result<T>`, `ICurrentUser`, `IDomainEventDispatcher`, `BrevoEmailSender`, `CloudinaryMediaStorageService`, `FcmPushNotificationService`)
- **Modules (7 PostgreSQL Schemas)**:
  1. `Msmo.Modules.Identity` (`identity`): Email-only Auth (no SMS/phone), 6-digit 10-min Email OTP via Brevo, Passwordless OTP login, Password Reset, Rotating Refresh Tokens, Profile & Preferences (`ar`/`en`, notifications, dark mode).
  2. `Msmo.Modules.Doctors` (`doctors`): Doctor directory, search & title filtering (`Consultant`/`Specialist`), structured clinic working hours, dynamic 30-min slot calculation.
  3. `Msmo.Modules.Bookings` (`bookings`): In-clinic bookings (`CashAtClinic`, no payment gateway), PostgreSQL partial unique index preventing double-booking, Accept/Cancel lifecycle, Doctor monthly calendar (`D-Calendar`).
  4. `Msmo.Modules.Chat` (`chat`): SignalR `/hubs/chat` + REST endpoints with `Sent` / `Delivered` / `Read` delivery states and offline FCM push notifications.
  5. `Msmo.Modules.Dictionary` (`dictionary`): Seeded 8 Arabic sign-language categories + words (Cloudinary media URLs) + Email-only Patient/Doctor FAQs.
  6. `Msmo.Modules.Translation` (`translation`): Authenticated, rate-limited proxy to external Python AI Service (`/v1/sign-to-text`, `/v1/text-to-sign`, `/v1/audio-to-sign`) + translation history.
  7. `Msmo.Modules.Notifications` (`notifications`): FCM device token registration, in-app notification feed, and event-driven push dispatch.

## Quick Start

1. **Start PostgreSQL**:
   ```powershell
   docker compose up -d
   ```

2. **Configure secrets** (copy `.env.example` or update `src/Msmo.Api/appsettings.Development.json`):
   - `ConnectionStrings:Default`
   - `Jwt:SigningKey` (32+ chars)
   - `Brevo:ApiKey` (optional in Dev — logs OTP to console when empty)
   - `Firebase:CredentialsPath` or `CredentialsJson` (optional in Dev — logs push payload when empty)
   - `Cloudinary:CloudName`, `ApiKey`, `ApiSecret` (optional in Dev)
   - `AiService:BaseUrl`, `ApiKey` (optional in Dev — returns mock Arabic responses when empty)

3. **Run the API (PostgreSQL or zero-Docker InMemory)**:
   ```powershell
   # With PostgreSQL (after docker compose up -d):
   dotnet run --project src/Msmo.Api

   # Or quick preview without Docker (InMemory DB + seeded Dictionary & FAQs):
   dotnet run --project src/Msmo.Api --launch-profile InMemory
   ```
   Open **Scalar API UI** at `http://localhost:5080/scalar/v1` — or see [docs/API.md](docs/API.md) and [docs/ARCHITECTURE_ANALYSIS.md](docs/ARCHITECTURE_ANALYSIS.md).

4. **Run Unit & Integration Tests**:
   ```powershell
   dotnet test Msmo.slnx
   ```
