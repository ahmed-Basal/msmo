using Microsoft.EntityFrameworkCore;
using Msmo.Modules.Dictionary.Domain;
using Msmo.Shared.Auth;

namespace Msmo.Modules.Dictionary.Infrastructure;

public static class DictionarySeeder
{
    public static async Task SeedAsync(DictionaryDbContext db, CancellationToken ct = default)
    {
        if (!await db.Categories.AnyAsync(ct))
        {
            var greetings = SignCategory.Create("greetings", "تحيات ومجاملات", "Greetings", 1);
            var family = SignCategory.Create("family", "العائلة والناس", "Family & People", 2);
            var verbs = SignCategory.Create("verbs", "أفعال", "Verbs", 3);
            var feelings = SignCategory.Create("feelings", "صفات ومشاعر", "Feelings & Traits", 4);
            var places = SignCategory.Create("places", "اتجاهات وأماكن", "Directions & Places", 5);
            var home = SignCategory.Create("home", "البيت", "Home", 6);
            var health = SignCategory.Create("health", "الصحة والجسم", "Health & Body", 7);
            var jobs = SignCategory.Create("jobs", "المهن", "Professions", 8);

            db.Categories.AddRange(greetings, family, verbs, feelings, places, home, health, jobs);

            const string cdn = "https://res.cloudinary.com/msmo/video/upload/dictionary";
            const string thumb = "https://res.cloudinary.com/msmo/image/upload/dictionary";

            db.Words.AddRange(
                SignWord.Create(greetings.Id, "السلام عليكم", "Peace be upon you", $"{cdn}/salam.mp4", $"{thumb}/salam.jpg", "dictionary/salam"),
                SignWord.Create(greetings.Id, "أهلا وسهلا", "Welcome", $"{cdn}/ahlan.mp4", $"{thumb}/ahlan.jpg", "dictionary/ahlan"),
                SignWord.Create(greetings.Id, "اتفضل", "Please come in", $"{cdn}/etfadal.mp4", $"{thumb}/etfadal.jpg", "dictionary/etfadal"),
                SignWord.Create(family.Id, "جار", "Neighbor", $"{cdn}/gar.mp4", $"{thumb}/gar.jpg", "dictionary/gar"),
                SignWord.Create(health.Id, "صداع", "Headache", $"{cdn}/sodaa.mp4", $"{thumb}/sodaa.jpg", "dictionary/sodaa"),
                SignWord.Create(feelings.Id, "كويس", "Good", $"{cdn}/kwayes.mp4", $"{thumb}/kwayes.jpg", "dictionary/kwayes"),
                SignWord.Create(feelings.Id, "تمام", "Fine", $"{cdn}/tamam.mp4", $"{thumb}/tamam.jpg", "dictionary/tamam"),
                SignWord.Create(jobs.Id, "دكتور", "Doctor", $"{cdn}/doctor.mp4", $"{thumb}/doctor.jpg", "dictionary/doctor")
            );
        }

        if (!await db.Faqs.AnyAsync(ct))
        {
            db.Faqs.AddRange(
                FaqItem.Create(AppRoles.Patient, "إزاي أتواصل مع اللي قدامي؟", "أشِر قدام الكاميرا والكلام يتحوّل لنص، أو اكتب في الخانة. واللي قدامك يرد بالصوت أو بالكتابة، وردّه يتحوّل لإشارة.", 1),
                FaqItem.Create(AppRoles.Patient, "إزاي أحجز عند دكتور؟", "احجز أونلاين من التطبيق، وادفع عند الحضور في العيادة.", 2),
                FaqItem.Create(AppRoles.Patient, "هل الحجز أونلاين؟", "أيوه، الحجز أونلاين، والدفع عند الحضور.", 3),
                FaqItem.Create(AppRoles.Patient, "إزاي أدخل التطبيق؟", "سجّل بإيميلك، وهيوصلك كود على الإيميل صالح لمدة 10 دقائق تدخل بيه.", 4),
                FaqItem.Create(AppRoles.Patient, "إزاي أتعلّم الإشارة؟", "افتح القاموس من الشريط اللي تحت، واختار كلمة تشوف إشارتها.", 5),

                FaqItem.Create(AppRoles.Doctor, "إزاي أقبل أو ألغي حجز؟", "من صفحة الحجوزات اضغط «قبول» عشان الحجز يتنقل للمقبولة ويتضاف للتقويم تلقائي، أو «إلغاء» والمريض يقدر يحجز معاك تاني في أقرب وقت.", 1),
                FaqItem.Create(AppRoles.Doctor, "الحجوزات المقبولة بتظهر فين؟", "أي حجز تقبله بيتضاف تلقائي لصفحة التقويم، وتلاقي مواعيدك المحجوزة هناك.", 2),
                FaqItem.Create(AppRoles.Doctor, "إزاي أرد على رسايل المرضى؟", "من تبويب المحادثات افتح المحادثة واكتب رسالتك واضغط «إرسال».", 3),
                FaqItem.Create(AppRoles.Doctor, "إزاي أعدّل بياناتي وبيانات العيادة؟", "من البروفايل اضغط «تعديل البروفايل» وعدّل الاسم والتخصص والمواعيد والعنوان، وبعدين اضغط «حفظ».", 4)
            );
        }

        await db.SaveChangesAsync(ct);
    }
}
