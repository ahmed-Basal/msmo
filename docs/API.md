# Masmo (مسموع) — API & SignalR Reference

Interactive OpenAPI documentation is also served in Development at `/scalar/v1` (raw spec at `/openapi/v1.json`).

---

## Authentication & Authorization
- **Auth Scheme**: `Authorization: Bearer <accessToken>`
- **Email-only**: No SMS or phone-number authentication.
- **OTP Policy**: 6-digit numeric code sent via **Brevo**, valid for **10 minutes (`600` seconds)**, `60s` resend cooldown, max `5` failed attempts.
- **Error Format**: RFC 7807 `ProblemDetails` with an extra `"code"` extension field (e.g. `OTP_EXPIRED`, `OTP_COOLDOWN`, `SLOT_ALREADY_BOOKED`).

---

## 1. Identity & Profile (`/api/auth`, `/api/profile`, `/api/media`)

| Method | Path | Auth | Summary |
|---|---|---|---|
| `POST` | `/api/auth/register/patient` | Public | Register Patient (`fullName`, `email`, `password`) → `202` + 10-min Email OTP |
| `POST` | `/api/auth/register/doctor` | Public | Register Doctor + clinic info (`title`: `Consultant`\|`Specialist`, `specialty`, `consultationFee`, optional `clinicPhone`) → `202` + 10-min Email OTP |
| `POST` | `/api/auth/login` | Public | Email + Password sign in → `200` `{ accessToken, refreshToken, expiresAt, user }` |
| `POST` | `/api/auth/otp/request` | Public (`otp` rate limit) | Request 10-min Email OTP (`purpose`: `1`=EmailVerification, `2`=Login, `3`=PasswordReset) |
| `POST` | `/api/auth/otp/verify` | Public (`otp` rate limit) | Verify 6-digit OTP (`email`, `code`, `purpose`: `1`\|`2`) → `200` JWT + RefreshToken |
| `POST` | `/api/auth/password/reset` | Public (`otp` rate limit) | Reset password using 10-min OTP (`email`, `code`, `newPassword`) |
| `POST` | `/api/auth/refresh` | Public | Rotate `refreshToken` → new JWT + RefreshToken |
| `POST` | `/api/auth/logout` | Auth | Revoke `refreshToken` (or all tokens if omitted) |
| `GET` | `/api/profile/me` | Auth | Get current user profile & preferences |
| `PUT` | `/api/profile/me` | Auth | Update `fullName` and optional `avatarUrl` |
| `PATCH` | `/api/profile/preferences` | Auth | Update `language` (`ar`\|`en`), `notificationsEnabled`, `darkMode` |
| `POST` | `/api/media/avatar` | Auth (`multipart/form-data`) | Upload avatar (`file` <= 5MB) to **Cloudinary** |

---

## 2. Doctors Directory & Clinic Schedule (`/api/doctors`)

| Method | Path | Auth | Summary |
|---|---|---|---|
| `GET` | `/api/doctors` | Auth | Search & filter (`?q=&title=Consultant\|Specialist&page=1&pageSize=20`) |
| `GET` | `/api/doctors/{doctorId}` | Auth | Public doctor & clinic profile + `workingHours` + `paymentMethod: "CashAtClinic"` |
| `GET` | `/api/doctors/{doctorId}/slots` | Auth | Available 30-min slots for `?date=YYYY-MM-DD` |
| `PUT` | `/api/doctors/me` | `Doctor` | Update clinic details, optional `clinicPhone`, `consultationFee`, and `workingHours[]` |

---

## 3. Bookings & Doctor Calendar (`/api/bookings`)

| Method | Path | Auth | Summary |
|---|---|---|---|
| `POST` | `/api/bookings` | `Patient` | Create booking (`doctorId`, `scheduledAt`, `complaint`) → `201` (`CashAtClinic`, `Pending`) or `409 SLOT_ALREADY_BOOKED` |
| `GET` | `/api/bookings/my` | `Patient` | List patient's bookings (`?status=Pending\|Accepted\|Cancelled`) |
| `GET` | `/api/bookings/doctor` | `Doctor` | List doctor's bookings (`?status=Pending\|Accepted\|Cancelled`) |
| `POST` | `/api/bookings/{bookingId}/accept` | `Doctor` | Accept pending booking → moves to `Accepted` & `D-Calendar` + FCM push |
| `POST` | `/api/bookings/{bookingId}/cancel` | Auth (Participant) | Cancel booking (`{ reason? }`) + frees slot + FCM push |
| `GET` | `/api/bookings/doctor/calendar` | `Doctor` | Monthly accepted appointments (`?year=2026&month=12`) grouped by date |

---

## 4. Real-Time Chat (`/api/chats` & SignalR `/hubs/chat`)

### REST Endpoints
| Method | Path | Auth | Summary |
|---|---|---|---|
| `GET` | `/api/chats` | Auth | List user's conversations with `lastMessagePreview` & `unreadCount` |
| `POST` | `/api/chats/with/{otherUserId}` | Auth | Get or create conversation between Patient & Doctor |
| `GET` | `/api/chats/{conversationId}/messages` | Auth | Paginated message history (`?page=1&pageSize=30`) |
| `POST` | `/api/chats/{conversationId}/messages` | Auth | Send message (`{ content }`) + SignalR broadcast + FCM push if offline |
| `POST` | `/api/chats/{conversationId}/read` | Auth | Mark incoming messages `Read` + broadcast `MessageStatusUpdated` |

### SignalR Hub (`/hubs/chat`)
- **Connect**: Pass JWT in `Authorization` header or `?access_token=<jwt>`.
- **Server Methods**:
  - `JoinConversation(Guid conversationId)`
  - `SendMessage(Guid conversationId, string content)`
  - `AckDelivered(Guid messageId)`
  - `MarkRead(Guid conversationId)`
- **Client Events**:
  - `MessageReceived` → `{ id, conversationId, senderId, content, deliveryStatus, sentAt }`
  - `MessageStatusUpdated` → `{ conversationId, messageId / messageIds, deliveryStatus, deliveredAt / readAt }`

---

## 5. Sign Language Dictionary & Help (`/api/dictionary`, `/api/help`)

| Method | Path | Auth | Summary |
|---|---|---|---|
| `GET` | `/api/dictionary/categories` | Public | 8 Arabic sign-language categories |
| `GET` | `/api/dictionary/words` | Public | Search words (`?categorySlug=&q=&page=1&pageSize=20`) with Cloudinary URLs |
| `GET` | `/api/dictionary/words/{wordId}` | Public | Single word details & media URLs |
| `GET` | `/api/help/faqs` | Public | FAQs (`?role=Patient\|Doctor`) updated for Email-only + 10-min OTP |
| `GET` | `/api/help/about` | Public | App metadata (`مسموع`, version `1.0`) |

---

## 6. Sign Translation Proxy (`/api/translations`)

| Method | Path | Auth | Summary |
|---|---|---|---|
| `POST` | `/api/translations/sign-to-text` | `Patient` (`ai` rate limit) | `{ mediaBase64?, landmarksJson? }` → Arabic text + confidence |
| `POST` | `/api/translations/text-to-sign` | `Patient` (`ai` rate limit) | `{ text }` → sign token sequence (`word`, `mediaUrl`, `durationMs`) |
| `POST` | `/api/translations/audio-to-sign` | `Patient` (`ai` rate limit) | `multipart/form-data` audio `file` (<= 15MB) → `transcript` + `signs` |
| `GET` | `/api/translations/history` | `Patient` | Paginated translation history (`?page=1&pageSize=20`) |

---

## 7. Notifications (`/api/notifications`)

| Method | Path | Auth | Summary |
|---|---|---|---|
| `POST` | `/api/notifications/device-tokens` | Auth | Register/update FCM token (`{ fcmToken, platform: "Android"\|"iOS"\|"Web" }`) |
| `DELETE` | `/api/notifications/device-tokens/{token}` | Auth | Unregister FCM token |
| `GET` | `/api/notifications` | Auth | In-app notifications + `unreadCount` (`?page=1&pageSize=20`) |
| `PATCH` | `/api/notifications/{id}/read` | Auth | Mark notification read |
