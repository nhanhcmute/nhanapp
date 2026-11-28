using ECommerceAI.Models.PetCare;
using ECommerceAI.Services;
using ECommerceAI.Services.Implementations;

namespace backend.Tests.PetCare
{
    public class PetCareRulesTests
    {
        private static string Day(int offset) => PetCareRules.Format(PetCareRules.Now().AddDays(offset));

        private static readonly pet_profile_model[] Pets = { new() { Id = "p1", Name = "Milo" } };

        private static pet_vaccine_model Care(int offset, string status = "upcoming") => new()
        {
            Id = $"c{offset}{status}", PetId = "p1", Date = Day(offset), Status = status,
            Name = new localized_text { Vi = "Dại", En = "Rabies" },
        };

        private static vet_appointment_model Appointment(int offset, string status = "pending") => new()
        {
            Id = $"a{offset}{status}", PetId = "p1", Date = Day(offset), Time = "09:00", Status = status,
        };

        private static string StatusFor(pet_vaccine_model[] care, bool hasRecords = true) =>
            PetCareRules.CareStatus("p1", PetCareRules.BuildReminders(Pets, care, Array.Empty<vet_appointment_model>()), hasRecords);

        [Fact]
        public void Reminders_come_from_open_care_items_and_future_active_appointments()
        {
            var reminders = PetCareRules.BuildReminders(Pets,
                new[] { Care(-3), Care(5), Care(-10, "done") },
                new[] { Appointment(2), Appointment(3, "cancelled"), Appointment(4, "completed"), Appointment(-1) });

            Assert.Equal(new[] { Day(-3), Day(2), Day(5) }, reminders.Select(r => r.Date));
            Assert.Equal(new[] { true, false, false }, reminders.Select(r => r.Overdue));
        }

        [Fact]
        public void Items_of_unknown_pets_are_ignored()
        {
            var orphan = Care(1);
            orphan.PetId = "deleted";

            Assert.Empty(PetCareRules.BuildReminders(Pets, new[] { orphan }, Array.Empty<vet_appointment_model>()));
        }

        [Fact]
        public void Care_status_reflects_the_most_urgent_item()
        {
            Assert.Equal("overdue", StatusFor(new[] { Care(-1), Care(3) }));
            Assert.Equal("due", StatusFor(new[] { Care(0) }));
            Assert.Equal("due", StatusFor(new[] { Care(PetCareRules.DueSoonDays) }));
            Assert.Equal("ontrack", StatusFor(new[] { Care(PetCareRules.DueSoonDays + 1) }));
            Assert.Equal("ontrack", StatusFor(Array.Empty<pet_vaccine_model>()));
            Assert.Equal("nodata", StatusFor(Array.Empty<pet_vaccine_model>(), hasRecords: false));
        }

        [Fact]
        public void HasPassed_compares_date_and_time()
        {
            Assert.True(PetCareRules.HasPassed(Day(-1), "23:59"));
            Assert.False(PetCareRules.HasPassed(Day(1), "00:00"));
        }

        [Theory]
        [InlineData("2026-02-28", true)]
        [InlineData("2026-02-30", false)]
        [InlineData("28/02/2026", false)]
        [InlineData(null, false)]
        public void Only_real_iso_dates_are_accepted(string? value, bool valid)
        {
            Assert.Equal(valid, PetCareRules.TryParseDate(value, out _));
        }

        [Theory]
        [InlineData("Bé bị co giật", true)]
        [InlineData("be bi kho tho", true)]
        [InlineData("my dog had a seizure", true)]
        [InlineData("mèo đực không đi tiểu được", true)]
        [InlineData("lịch tiêm phòng cho bé", false)]
        public void Emergency_detection(string text, bool expected)
        {
            Assert.Equal(expected, GroqVetAiService.IsEmergency(text));
        }
    }
}
