using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace Msmo.IntegrationTests;

public sealed class EndToEndFlowTests(MsmoWebAppFactory factory) : IClassFixture<MsmoWebAppFactory>
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task ScalarAndOpenApi_ReturnsValidSpecAndUi()
    {
        var client = factory.CreateClient();

        var specRes = await client.GetAsync("/openapi/v1.json");
        Assert.Equal(HttpStatusCode.OK, specRes.StatusCode);

        var spec = await specRes.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        Assert.Equal("Masmo (مسموع) API", spec.GetProperty("info").GetProperty("title").GetString());

        var paths = spec.GetProperty("paths");
        Assert.True(paths.TryGetProperty("/api/auth/register/patient", out _));
        Assert.True(paths.TryGetProperty("/api/auth/otp/verify", out _));
        Assert.True(paths.TryGetProperty("/api/doctors", out _));
        Assert.True(paths.TryGetProperty("/api/bookings", out _));
        Assert.True(paths.TryGetProperty("/api/chats", out _));
        Assert.True(paths.TryGetProperty("/api/dictionary/categories", out _));
        Assert.True(paths.TryGetProperty("/api/translations/text-to-sign", out _));
        Assert.True(paths.TryGetProperty("/api/notifications", out _));

        var schemes = spec.GetProperty("components").GetProperty("securitySchemes");
        Assert.True(schemes.TryGetProperty("Bearer", out _));

        var scalarRes = await client.GetAsync("/scalar/v1");
        Assert.Equal(HttpStatusCode.OK, scalarRes.StatusCode);
        var html = await scalarRes.Content.ReadAsStringAsync();
        Assert.Contains("Masmo", html, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task RoleBasedAccessControl_EnforcesPatientAndDoctorBoundaries()
    {
        var client = factory.CreateClient();

        // Unauthenticated -> 401
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/profile/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/doctors")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/bookings/my")).StatusCode);

        // Register & verify Patient 1
        var p1Email = $"rbac_p1_{Guid.NewGuid():N}@masmo.app";
        var (p1Token, _) = await RegisterAndVerifyPatientAsync(client, p1Email, "مريض ١");

        // Register & verify Patient 2
        var p2Email = $"rbac_p2_{Guid.NewGuid():N}@masmo.app";
        var (_, p2Id) = await RegisterAndVerifyPatientAsync(client, p2Email, "مريض ٢");

        // Register & verify Doctor
        var docEmail = $"rbac_doc_{Guid.NewGuid():N}@masmo.app";
        var (docToken, _) = await RegisterAndVerifyDoctorAsync(client, docEmail, "د. رانيا");

        var patientClient = factory.CreateClient();
        patientClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", p1Token);

        var doctorClient = factory.CreateClient();
        doctorClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", docToken);

        // Patient calling Doctor-only endpoints -> 403 Forbidden
        Assert.Equal(HttpStatusCode.Forbidden, (await doctorForbiddenCheck(patientClient)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await patientClient.GetAsync("/api/bookings/doctor")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await patientClient.GetAsync("/api/bookings/doctor/calendar")).StatusCode);

        // Doctor calling Patient-only endpoints -> 403 Forbidden
        Assert.Equal(HttpStatusCode.Forbidden, (await doctorClient.GetAsync("/api/bookings/my")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await doctorClient.PostAsJsonAsync("/api/bookings", new
        {
            doctorId = Guid.NewGuid(),
            scheduledAt = DateTimeOffset.UtcNow.AddDays(1),
            complaint = "اختبار"
        })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await doctorClient.PostAsJsonAsync("/api/translations/text-to-sign", new { text = "مرحبا" })).StatusCode);

        // Same-role chat (Patient -> Patient) -> 400 INVALID_PEER_ROLE
        var sameRoleChat = await patientClient.PostAsync($"/api/chats/with/{p2Id}", null);
        Assert.Equal(HttpStatusCode.BadRequest, sameRoleChat.StatusCode);

        // Invalid calendar month -> 400 INVALID_DATE_RANGE
        var badCal = await doctorClient.GetAsync("/api/bookings/doctor/calendar?year=2026&month=13");
        Assert.Equal(HttpStatusCode.BadRequest, badCal.StatusCode);

        static Task<HttpResponseMessage> doctorForbiddenCheck(HttpClient c) =>
            c.PutAsJsonAsync("/api/doctors/me", new
            {
                displayName = "غير مصرح",
                title = "Specialist",
                specialty = "تخاطب",
                consultationFee = 200m,
                isAcceptingBookings = true
            });
    }

    [Fact]
    public async Task FullMasmoBackendFlow_EmailOnlyAuth_Bookings_Chat_Dictionary_Translation_Notifications()
    {
        var client = factory.CreateClient();

        // 1. Health check
        var health = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);

        // 2. Register Patient (Email-only, no phone)
        var patientEmail = $"patient_{Guid.NewGuid():N}@masmo.app";
        var regPatientRes = await client.PostAsJsonAsync("/api/auth/register/patient", new
        {
            fullName = "محمد علي",
            email = patientEmail,
            password = "Password123!"
        });
        Assert.Equal(HttpStatusCode.Accepted, regPatientRes.StatusCode);
        var otpInfo = await regPatientRes.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        Assert.Equal(600, otpInfo.GetProperty("expiresInSeconds").GetInt32()); // 10 minutes!

        // Login before email verification -> 403 Forbidden
        var unverifiedLogin = await client.PostAsJsonAsync("/api/auth/login", new
        {
            email = patientEmail,
            password = "Password123!"
        });
        Assert.Equal(HttpStatusCode.Forbidden, unverifiedLogin.StatusCode);

        // Verify 10-min Email OTP -> 200 OK with JWT
        var patientOtp = factory.EmailCapture.GetLastOtpFor(patientEmail);
        var verifyPatientRes = await client.PostAsJsonAsync("/api/auth/otp/verify", new
        {
            email = patientEmail,
            code = patientOtp,
            purpose = 1 // EmailVerification
        });
        Assert.Equal(HttpStatusCode.OK, verifyPatientRes.StatusCode);
        var patientAuth = await verifyPatientRes.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        var patientToken = patientAuth.GetProperty("accessToken").GetString()!;
        var patientRefresh = patientAuth.GetProperty("refreshToken").GetString()!;
        var patientId = patientAuth.GetProperty("user").GetProperty("id").GetGuid();

        // Refresh token rotation
        var refreshRes = await client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = patientRefresh });
        Assert.Equal(HttpStatusCode.OK, refreshRes.StatusCode);

        // Passwordless Email OTP Login ("دخول بكود")
        var reqLoginOtp = await client.PostAsJsonAsync("/api/auth/otp/request", new { email = patientEmail, purpose = "Login" });
        Assert.Equal(HttpStatusCode.Accepted, reqLoginOtp.StatusCode);
        var loginOtp = factory.EmailCapture.GetLastOtpFor(patientEmail);
        var verifyLoginOtp = await client.PostAsJsonAsync("/api/auth/otp/verify", new { email = patientEmail, code = loginOtp, purpose = "Login" });
        Assert.Equal(HttpStatusCode.OK, verifyLoginOtp.StatusCode);

        // Password Reset via 10-min OTP
        var reqResetOtp = await client.PostAsJsonAsync("/api/auth/otp/request", new { email = patientEmail, purpose = "PasswordReset" });
        Assert.Equal(HttpStatusCode.Accepted, reqResetOtp.StatusCode);
        var resetOtp = factory.EmailCapture.GetLastOtpFor(patientEmail);
        var resetRes = await client.PostAsJsonAsync("/api/auth/password/reset", new
        {
            email = patientEmail,
            code = resetOtp,
            newPassword = "NewPassword123!"
        });
        Assert.Equal(HttpStatusCode.OK, resetRes.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/auth/login", new { email = patientEmail, password = "Password123!" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/auth/login", new { email = patientEmail, password = "NewPassword123!" })).StatusCode);

        // 3. Register Doctor + Verify Email OTP
        var doctorEmail = $"doctor_{Guid.NewGuid():N}@masmo.app";
        var (doctorToken, doctorId) = await RegisterAndVerifyDoctorAsync(client, doctorEmail, "د. آسر السيد");

        // 4. Patient searches Doctors & checks Slots
        var patientClient = factory.CreateClient();
        patientClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", patientToken);

        var doctorsRes = await patientClient.GetAsync("/api/doctors?title=Consultant");
        Assert.Equal(HttpStatusCode.OK, doctorsRes.StatusCode);
        var doctorsJson = await doctorsRes.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        Assert.True(doctorsJson.GetProperty("total").GetInt32() >= 1);

        var targetDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1));
        while (targetDate.DayOfWeek == DayOfWeek.Friday)
            targetDate = targetDate.AddDays(1);

        var slotsRes = await patientClient.GetAsync($"/api/doctors/{doctorId}/slots?date={targetDate:yyyy-MM-dd}");
        Assert.Equal(HttpStatusCode.OK, slotsRes.StatusCode);
        var slotsJson = await slotsRes.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        var firstSlot = slotsJson.GetProperty("slots")[0].GetProperty("scheduledAt").GetDateTimeOffset();

        // 5. Patient books slot (CashAtClinic) -> 201 Created
        var bookRes = await patientClient.PostAsJsonAsync("/api/bookings", new
        {
            doctorId,
            scheduledAt = firstSlot,
            complaint = "تأتأة في الكلام"
        });
        Assert.Equal(HttpStatusCode.Created, bookRes.StatusCode);
        var bookingJson = await bookRes.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        var bookingId = bookingJson.GetProperty("id").GetGuid();
        Assert.Equal("CashAtClinic", bookingJson.GetProperty("paymentMethod").GetString());
        Assert.Equal("Pending", bookingJson.GetProperty("status").GetString());

        // Double-booking same slot -> 409 Conflict
        var duplicateBook = await patientClient.PostAsJsonAsync("/api/bookings", new
        {
            doctorId,
            scheduledAt = firstSlot,
            complaint = "حجز مكرر"
        });
        Assert.Equal(HttpStatusCode.Conflict, duplicateBook.StatusCode);

        // 6. Doctor accepts booking & sees it on D-Calendar
        var doctorClient = factory.CreateClient();
        doctorClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", doctorToken);

        var acceptRes = await doctorClient.PostAsync($"/api/bookings/{bookingId}/accept", null);
        Assert.Equal(HttpStatusCode.OK, acceptRes.StatusCode);

        var calRes = await doctorClient.GetAsync($"/api/bookings/doctor/calendar?year={targetDate.Year}&month={targetDate.Month}");
        Assert.Equal(HttpStatusCode.OK, calRes.StatusCode);
        var calJson = await calRes.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        Assert.NotEmpty(calJson.GetProperty("days").EnumerateArray());

        // Cancel with empty body -> 200 OK, and slot becomes bookable again
        var cancelRes = await patientClient.PostAsync($"/api/bookings/{bookingId}/cancel", null);
        Assert.Equal(HttpStatusCode.OK, cancelRes.StatusCode);
        var rebookRes = await patientClient.PostAsJsonAsync("/api/bookings", new
        {
            doctorId,
            scheduledAt = firstSlot,
            complaint = "إعادة حجز بعد الإلغاء"
        });
        Assert.Equal(HttpStatusCode.Created, rebookRes.StatusCode);

        // Patient received in-app notification for BookingAccepted & BookingCancelled
        var notifsRes = await patientClient.GetAsync("/api/notifications");
        Assert.Equal(HttpStatusCode.OK, notifsRes.StatusCode);
        var notifsJson = await notifsRes.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        Assert.True(notifsJson.GetProperty("unreadCount").GetInt32() >= 1);

        // Register & delete FCM device token
        Assert.Equal(HttpStatusCode.NoContent, (await patientClient.PostAsJsonAsync("/api/notifications/device-tokens", new { fcmToken = "fcm_test_token_123", platform = "Android" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await patientClient.DeleteAsync("/api/notifications/device-tokens/fcm_test_token_123")).StatusCode);

        // 7. Chat between Patient and Doctor
        var convRes = await patientClient.PostAsync($"/api/chats/with/{doctorId}", null);
        Assert.Equal(HttpStatusCode.Created, convRes.StatusCode);
        var convId = (await convRes.Content.ReadFromJsonAsync<JsonElement>(JsonOpts)).GetProperty("id").GetGuid();

        var sendMsgRes = await patientClient.PostAsJsonAsync($"/api/chats/{convId}/messages", new
        {
            content = "عندي تأتأة في الكلام من شهر"
        });
        Assert.Equal(HttpStatusCode.Created, sendMsgRes.StatusCode);

        var markReadRes = await doctorClient.PostAsync($"/api/chats/{convId}/read", null);
        Assert.Equal(HttpStatusCode.OK, markReadRes.StatusCode);
        Assert.Equal(1, (await markReadRes.Content.ReadFromJsonAsync<JsonElement>(JsonOpts)).GetProperty("markedCount").GetInt32());

        // 8. Dictionary (8 categories) & Email-only Help FAQs
        var catsRes = await client.GetAsync("/api/dictionary/categories");
        Assert.Equal(HttpStatusCode.OK, catsRes.StatusCode);
        var cats = await catsRes.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        Assert.Equal(8, cats.GetArrayLength());

        var faqsRes = await client.GetAsync("/api/help/faqs?role=Patient");
        Assert.Equal(HttpStatusCode.OK, faqsRes.StatusCode);
        var faqsText = await faqsRes.Content.ReadAsStringAsync();
        Assert.Contains("إيميل", faqsText);
        Assert.Contains("10 دقائق", faqsText);

        // 9. Translation Proxy (text-to-sign + sign-to-text) & History
        var transRes = await patientClient.PostAsJsonAsync("/api/translations/text-to-sign", new { text = "السلام عليكم" });
        Assert.Equal(HttpStatusCode.OK, transRes.StatusCode);
        var signToTextRes = await patientClient.PostAsJsonAsync("/api/translations/sign-to-text", new { landmarksJson = "[[0.1,0.2]]" });
        Assert.Equal(HttpStatusCode.OK, signToTextRes.StatusCode);

        var historyRes = await patientClient.GetAsync("/api/translations/history");
        Assert.Equal(HttpStatusCode.OK, historyRes.StatusCode);
        Assert.Equal(2, (await historyRes.Content.ReadFromJsonAsync<JsonElement>(JsonOpts)).GetProperty("total").GetInt32());

        // 10. Preferences & Avatar Upload & Empty-body Logout
        var prefRes = await patientClient.PatchAsJsonAsync("/api/profile/preferences", new
        {
            language = "en",
            notificationsEnabled = false,
            darkMode = true
        });
        Assert.Equal(HttpStatusCode.OK, prefRes.StatusCode);
        var prefJson = await prefRes.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        Assert.Equal("en", prefJson.GetProperty("language").GetString());
        Assert.False(prefJson.GetProperty("notificationsEnabled").GetBoolean());
        Assert.True(prefJson.GetProperty("darkMode").GetBoolean());

        using var avatarForm = new MultipartFormDataContent();
        var fileBytes = new ByteArrayContent([1, 2, 3, 4]);
        fileBytes.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        avatarForm.Add(fileBytes, "file", "avatar.png");
        Assert.Equal(HttpStatusCode.OK, (await patientClient.PostAsync("/api/media/avatar", avatarForm)).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await patientClient.PostAsync("/api/auth/logout", null)).StatusCode);
        Assert.NotEqual(Guid.Empty, patientId);
    }

    private async Task<(string Token, Guid UserId)> RegisterAndVerifyPatientAsync(HttpClient client, string email, string name)
    {
        var reg = await client.PostAsJsonAsync("/api/auth/register/patient", new
        {
            fullName = name,
            email,
            password = "Password123!"
        });
        Assert.Equal(HttpStatusCode.Accepted, reg.StatusCode);
        var otp = factory.EmailCapture.GetLastOtpFor(email);
        var ver = await client.PostAsJsonAsync("/api/auth/otp/verify", new { email, code = otp, purpose = "EmailVerification" });
        Assert.Equal(HttpStatusCode.OK, ver.StatusCode);
        var json = await ver.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        return (json.GetProperty("accessToken").GetString()!, json.GetProperty("user").GetProperty("id").GetGuid());
    }

    private async Task<(string Token, Guid UserId)> RegisterAndVerifyDoctorAsync(HttpClient client, string email, string name)
    {
        var reg = await client.PostAsJsonAsync("/api/auth/register/doctor", new
        {
            fullName = name,
            email,
            password = "Password123!",
            specialty = "استشاري أمراض التخاطب",
            title = "Consultant",
            clinicAddress = "المنصورة، ميدان المحطة",
            clinicHoursSummary = "السبت للخميس ٤ إلى ٩ م",
            clinicPhone = "01114565288",
            consultationFee = 430m
        });
        Assert.Equal(HttpStatusCode.Accepted, reg.StatusCode);
        var otp = factory.EmailCapture.GetLastOtpFor(email);
        var ver = await client.PostAsJsonAsync("/api/auth/otp/verify", new { email, code = otp, purpose = "EmailVerification" });
        Assert.Equal(HttpStatusCode.OK, ver.StatusCode);
        var json = await ver.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        return (json.GetProperty("accessToken").GetString()!, json.GetProperty("user").GetProperty("id").GetGuid());
    }
}
