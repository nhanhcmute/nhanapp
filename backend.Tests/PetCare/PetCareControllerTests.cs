using backend.Tests.Support;
using ECommerceAI.Controllers;
using ECommerceAI.DTOs.PetCare;
using ECommerceAI.Models.PetCare;
using ECommerceAI.Repositories.Interfaces;
using ECommerceAI.Services;
using Moq;
using static backend.Tests.Support.TestHelpers;

namespace backend.Tests.PetCare
{
    public class PetCareControllerTests
    {
        private readonly Mock<IPetCareRepo> _repo = new();
        private readonly pet_care_controller _controller;

        private static string Day(int offset) => PetCareRules.Format(PetCareRules.Now().AddDays(offset));

        public PetCareControllerTests()
        {
            _repo.Setup(r => r.GetPetAsync("alice", "p1")).ReturnsAsync(new pet_profile_model { Id = "p1", OwnerId = "alice", Name = "Milo" });
            _repo.Setup(r => r.GetDoctorAsync("d1")).ReturnsAsync(new vet_doctor_model { Id = "d1", Available = true });
            _repo.Setup(r => r.GetDoctorAsync("off")).ReturnsAsync(new vet_doctor_model { Id = "off", Available = false });
            _repo.Setup(r => r.GetBookedSlotsAsync(It.IsAny<string>(), It.IsAny<string>())).ReturnsAsync(new List<string> { "10:00" });
            _repo.Setup(r => r.IsPetBusyAsync("p1", It.IsAny<string>(), "11:00")).ReturnsAsync(true);
            _controller = new pet_care_controller(_repo.Object).As(User("alice"));
        }

        private Task<ApiResult> Book(int day = 3, string time = "09:00", string doctor = "d1", string pet = "p1") =>
            _controller.create_appointment(new CreateAppointmentRequest { PetId = pet, DoctorId = doctor, Date = Day(day), Time = time, Reason = "check" }).Read();

        [Fact]
        public async Task Booking_is_saved_for_the_token_owner_and_opens_a_vet_case()
        {
            var result = await Book();

            Assert.Equal(200, result.Status);
            _repo.Verify(r => r.AddAppointmentAsync(It.Is<vet_appointment_model>(a => a.OwnerId == "alice")), Times.Once);
            _repo.Verify(r => r.AddCaseAsync(It.IsAny<vet_case_model>()), Times.Once);
        }

        [Theory]
        [InlineData(-1, "09:00", "d1", "time_passed")]
        [InlineData(91, "09:00", "d1", "invalid_date")]
        [InlineData(3, "03:17", "d1", "invalid_date")]
        [InlineData(3, "09:00", "off", "doctor_unavailable")]
        [InlineData(3, "10:00", "d1", "slot_taken")]
        [InlineData(3, "11:00", "d1", "pet_busy")]
        public async Task Invalid_booking_is_refused(int day, string time, string doctor, string code)
        {
            var result = await Book(day, time, doctor);

            Assert.Equal(code, result.Code);
            _repo.Verify(r => r.AddAppointmentAsync(It.IsAny<vet_appointment_model>()), Times.Never);
        }

        [Fact]
        public async Task Cannot_book_for_a_pet_owned_by_someone_else()
        {
            Assert.Equal(404, (await Book(pet: "bobs-pet")).Status);
        }

        [Fact]
        public async Task Cannot_cancel_someone_elses_appointment()
        {
            _repo.Setup(r => r.GetAppointmentAsync("a1")).ReturnsAsync(new vet_appointment_model { Id = "a1", OwnerId = "bob", Date = Day(3), Time = "09:00" });

            var result = await _controller.cancel_appointment(new OwnedItemRequest { Id = "a1" }).Read();

            Assert.Equal(404, result.Status);
            _repo.Verify(r => r.SetAppointmentStatusAsync(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
        }

        // Dự kiến phải từ hôm nay trở đi, đã làm không được ở tương lai
        [Theory]
        [InlineData("upcoming", 0, 200)]
        [InlineData("upcoming", 5, 200)]
        [InlineData("upcoming", -1, 400)]
        [InlineData("done", -1, 200)]
        [InlineData("done", 0, 200)]
        [InlineData("done", 5, 400)]
        public async Task Care_item_date_must_match_status(string status, int day, int expected)
        {
            var result = await _controller.add_care_item(new AddCareItemRequest { PetId = "p1", Name = "x", Date = Day(day), Status = status }).Read();

            Assert.Equal(expected, result.Status);
        }

        [Fact]
        public async Task Done_item_with_next_date_creates_a_follow_up()
        {
            await _controller.add_care_item(new AddCareItemRequest { PetId = "p1", Name = "Rabies", Date = Day(-1), Status = "done", NextDate = Day(60) }).Read();

            _repo.Verify(r => r.SaveCareItemAsync(It.Is<pet_vaccine_model>(v => v.Status == "done" && v.Date == Day(-1))), Times.Once);
            _repo.Verify(r => r.SaveCareItemAsync(It.Is<pet_vaccine_model>(v => v.Status == "upcoming" && v.Date == Day(60))), Times.Once);
        }

        [Fact]
        public async Task Blank_breed_is_stored_empty_and_weight_is_charted()
        {
            await _controller.save_pet(new SavePetRequest { Name = "New", Species = "cat", Sex = "male", Weight = 3.2 }).Read();

            _repo.Verify(r => r.SavePetAsync(It.Is<pet_profile_model>(p => p.OwnerId == "alice" && p.Breed.Vi == "")), Times.Once);
            _repo.Verify(r => r.UpsertWeightAsync(It.Is<pet_weight_model>(w => w.Kg == 3.2)), Times.Once);
        }

        private void CaseWithAppointment(int day, string appointmentStatus = "pending")
        {
            _repo.Setup(r => r.GetCaseAsync("c1")).ReturnsAsync(new vet_case_model { Id = "c1", AppointmentId = "a1" });
            _repo.Setup(r => r.GetAppointmentAsync("a1")).ReturnsAsync(
                new vet_appointment_model { Id = "a1", OwnerId = "alice", PetId = "p1", DoctorId = "d1", Date = Day(day), Time = "09:00", Status = appointmentStatus });
        }

        private Task<ApiResult> UpdateCase(string state) => _controller.update_case(new UpdateCaseRequest { Id = "c1", State = state }).Read();

        [Fact]
        public async Task Finishing_a_case_completes_the_appointment_and_records_a_visit()
        {
            CaseWithAppointment(0);

            Assert.Equal(200, (await UpdateCase("done")).Status);
            _repo.Verify(r => r.SetAppointmentStatusAsync("a1", "completed"), Times.Once);
            _repo.Verify(r => r.UpsertVisitAsync(It.Is<pet_visit_model>(v => v.Id == "visit-a1" && v.OwnerId == "alice")), Times.Once);
        }

        [Fact]
        public async Task Reopening_a_case_removes_the_visit()
        {
            CaseWithAppointment(0, "completed");

            await UpdateCase("processing");

            _repo.Verify(r => r.SetAppointmentStatusAsync("a1", "confirmed"), Times.Once);
            _repo.Verify(r => r.DeleteVisitAsync("visit-a1"), Times.Once);
        }

        [Theory]
        [InlineData(3, "pending", "not_yet")]
        [InlineData(0, "cancelled", "case_cancelled")]
        public async Task Case_cannot_be_finished_early_or_after_cancellation(int day, string status, string code)
        {
            CaseWithAppointment(day, status);

            Assert.Equal(code, (await UpdateCase("done")).Code);
            _repo.Verify(r => r.UpdateCaseStateAsync(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
        }

        [Fact]
        public async Task Guest_overview_reads_only_demo_data()
        {
            _repo.Setup(r => r.GetPetsAsync(It.IsAny<string>())).ReturnsAsync(new List<pet_profile_model>());
            _repo.Setup(r => r.GetVaccinesAsync(It.IsAny<string>())).ReturnsAsync(new List<pet_vaccine_model>());
            _repo.Setup(r => r.GetWeightsAsync(It.IsAny<string>())).ReturnsAsync(new List<pet_weight_model>());
            _repo.Setup(r => r.GetVisitsAsync(It.IsAny<string>())).ReturnsAsync(new List<pet_visit_model>());
            _repo.Setup(r => r.GetAppointmentsAsync(It.IsAny<string>())).ReturnsAsync(new List<vet_appointment_model>());

            var result = await _controller.As(Anonymous()).get_overview().Read();

            Assert.True(result.Data.GetProperty("isDemo").GetBoolean());
            _repo.Verify(r => r.GetPetsAsync(PetCareSeedService.DemoOwnerId), Times.Once);
        }
    }
}
