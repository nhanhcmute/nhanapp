using System.Globalization;
using ECommerceAI.Models.PetCare;

namespace ECommerceAI.Services
{
    /// <summary>Quy tắc nghiệp vụ của module Thú y thông minh</summary>
    public static class PetCareRules
    {
        // Phải khớp với timeSlots ở frontend (features/pet-care/data/constants.js)
        public static readonly string[] TimeSlots = { "08:00", "09:00", "10:00", "11:00", "14:00", "15:00", "16:00", "17:00" };

        /// <summary>Chỉ cho đặt lịch trong khoảng này tính từ hôm nay</summary>
        public const int MaxBookingDays = 90;

        /// <summary>Mốc trong khoảng này được coi là "cần nhắc lịch"</summary>
        public const int DueSoonDays = 14;

        // Giờ Việt Nam (UTC+7), không phụ thuộc múi giờ của máy chủ
        public static DateTime Now() => DateTime.UtcNow.AddHours(7);

        public static string Format(DateTime date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        public static string Today() => Format(Now());

        public static bool TryParseDate(string? value, out DateTime date) =>
            DateTime.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

        /// <summary>Giờ hẹn (yyyy-MM-dd + HH:mm) đã trôi qua chưa</summary>
        public static bool HasPassed(string date, string time) =>
            string.CompareOrdinal($"{date} {time}", Now().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)) <= 0;

        public static bool IsActive(vet_appointment_model a) => a.Status is "pending" or "confirmed";

        private static localized_text L(string vi, string en) => new() { Vi = vi, En = en };

        private static string ShortDate(string date) =>
            TryParseDate(date, out var d) ? d.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) : date;

        /// <summary>
        /// Nhắc lịch được suy ra từ dữ liệu thật, không lưu riêng:
        /// các mốc chăm sóc chưa làm (kể cả quá hạn) và lịch hẹn còn hiệu lực chưa tới giờ.
        /// </summary>
        public static List<pet_reminder_model> BuildReminders(
            IReadOnlyCollection<pet_profile_model> pets,
            IEnumerable<pet_vaccine_model> careItems,
            IEnumerable<vet_appointment_model> appointments)
        {
            var petNames = pets.ToDictionary(p => p.Id, p => p.Name);
            var today = Today();

            var fromCare = careItems
                .Where(c => c.Status == "upcoming" && petNames.ContainsKey(c.PetId))
                .Select(c =>
                {
                    var overdue = string.CompareOrdinal(c.Date, today) < 0;
                    return new pet_reminder_model
                    {
                        Id = c.Id,
                        PetId = c.PetId,
                        Date = c.Date,
                        Overdue = overdue,
                        Tone = overdue ? "pink" : "green",
                        Icon = "shield",
                        Title = L($"{c.Name.Vi} · {petNames[c.PetId]}", $"{c.Name.En} · {petNames[c.PetId]}"),
                        Note = overdue
                            ? L("Đã quá hạn, hãy sắp xếp sớm", "Overdue, please arrange it soon")
                            : L("Theo sổ sức khỏe", "From the health book"),
                    };
                });

            var fromAppointments = appointments
                .Where(a => IsActive(a) && petNames.ContainsKey(a.PetId) && !HasPassed(a.Date, a.Time))
                .Select(a => new pet_reminder_model
                {
                    Id = a.Id,
                    PetId = a.PetId,
                    Date = a.Date,
                    Tone = "blue",
                    Icon = "calendar",
                    Title = L($"Hẹn khám lúc {a.Time} · {petNames[a.PetId]}", $"Vet visit at {a.Time} · {petNames[a.PetId]}"),
                    Note = a.Status == "confirmed"
                        ? L("Phòng khám đã xác nhận", "Confirmed by the clinic")
                        : L("Chờ phòng khám xác nhận", "Awaiting clinic confirmation"),
                });

            return fromCare.Concat(fromAppointments).OrderBy(r => r.Date, StringComparer.Ordinal).ToList();
        }

        /// <summary>
        /// Tình trạng LỊCH CHĂM SÓC (không phải kết luận sức khỏe):
        /// overdue > due (trong 14 ngày) > ontrack (có dữ liệu) > nodata
        /// </summary>
        public static string CareStatus(string petId, IEnumerable<pet_reminder_model> reminders, bool hasRecords)
        {
            var mine = reminders.Where(r => r.PetId == petId).ToList();
            if (mine.Any(r => r.Overdue)) return "overdue";
            var limit = Format(Now().AddDays(DueSoonDays));
            if (mine.Any(r => string.CompareOrdinal(r.Date, limit) <= 0)) return "due";
            return hasRecords || mine.Count > 0 ? "ontrack" : "nodata";
        }

        public static localized_text AppointmentVisitType => L("Khám tại phòng khám", "Clinic visit");

        public static localized_text AppointmentVisitDetail(vet_appointment_model a, vet_doctor_model? doctor) => L(
            $"{doctor?.Name.Vi ?? "Bác sĩ"} · Lý do: {a.Reason}",
            $"{doctor?.Name.En ?? "Vet"} · Reason: {a.Reason}");

        public static localized_text CaseDescription(vet_appointment_model a, vet_doctor_model doctor) => L(
            $"Hẹn khám {ShortDate(a.Date)} {a.Time} với {doctor.Name.Vi}: {a.Reason}",
            $"Appointment {ShortDate(a.Date)} {a.Time} with {doctor.Name.En}: {a.Reason}");
    }
}
