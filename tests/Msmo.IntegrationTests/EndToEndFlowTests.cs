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

        // 3. Register Doctor + Verify Email OTP
        var doctorEmail = $"doctor_{Guid.NewGuid():N}@masmo.app";
        var regDoctorRes = await client.PostAsJsonAsync("/api/auth/register/doctor", new
        {
            fullName = "د. آسر السيد",
            email = doctorEmail,
            password = "Password123!",
            specialty = "استشاري أمراض التخاطب",
            title = "Consultant",
            clinicAddress = "المنصورة، ميدان المحطة",
            clinicHoursSummary = "السبت للخميس ٤ إلى ٩ م",
            clinicPhone = "01114565288",
            consultationFee = 430m
        });
        Assert.Equal(HttpStatusCode.Accepted, regDoctorRes.StatusCode);

        var doctorOtp = factory.EmailCapture.GetLastOtpFor(doctorEmail);
        var verifyDoctorRes = await client.PostAsJsonAsync("/api/auth/otp/verify", new
        {
            email = doctorEmail,
            code = doctorOtp,
            purpose = 1
        });
        Assert.Equal(HttpStatusCode.OK, verifyDoctorRes.StatusCode);
        var doctorAuth = await verifyDoctorRes.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        var doctorToken = doctorAuth.GetProperty("accessToken").GetString()!;
        var doctorId = doctorAuth.GetProperty("user").GetProperty("id").GetGuid();

        // 4. Patient searches Doctors & checks Slots
        var patientClient = factory.CreateClient();
        patientClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", patientToken);

        var doctorsRes = await patientClient.GetAsync("/api/doctors?title=Consultant");
        Assert.Equal(HttpStatusCode.OK, doctorsRes.StatusCode);
        var doctorsJson = await doctorsRes.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        Assert.True(doctorsJson.GetProperty("total").GetInt32() >= 1);

        // Find next Monday (default schedule is Sat-Thu 16:00-21:00)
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

        // Patient received in-app notification for BookingAccepted
        var notifsRes = await patientClient.GetAsync("/api/notifications");
        Assert.Equal(HttpStatusCode.OK, notifsRes.StatusCode);
        var notifsJson = await notifsRes.Content.ReadFromJsonAsync<JsonElement>(JsonOpts);
        Assert.True(notifsJson.GetProperty("unreadCount").GetInt32() >= 1);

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

        // 9. Translation Proxy (text-to-sign) & History
        var transRes = await patientClient.PostAsJsonAsync("/api/translations/text-to-sign", new
        {
            text = "السلام عليكم"
        });
        Assert.Equal(HttpStatusCode.OK, transRes.StatusCode);
        var historyRes = await patientClient.GetAsync("/api/translations/history");
        Assert.Equal(HttpStatusCode.OK, historyRes.StatusCode);
        Assert.Equal(1, (await historyRes.Content.ReadFromJsonAsync<JsonElement>(JsonOpts)).GetProperty("total").GetInt32());

        // 10. Preferences update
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
        Assert.NotEqual(Guid.Empty, patientId);
    }
}
