using ECommerceAI.Services.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ECommerceAI.DTOs.PetCare;
using ECommerceAI.Models.PetCare;
using ECommerceAI.Repositories.Interfaces;
using ECommerceAI.Services;

namespace ECommerceAI.Controllers
{
    // Lỗi không lường trước được ASP.NET trả về 500; frontend hiện thông báo chung.
    // Chủ sở hữu luôn lấy từ token (OwnerId), client không tự khai được.
    [ApiController]
    [Route("petcare.ctr")]
    public class pet_care_controller : ControllerBase
    {
        // Kiểm tra trùng giờ và ghi lịch hẹn phải đi liền nhau, tránh 2 yêu cầu cùng lúc lấy 1 khung giờ
        // (đủ cho 1 instance backend)
        private static readonly SemaphoreSlim BookingLock = new(1, 1);

        private readonly IPetCareRepo _repo;
        private readonly ECommerceAI.Services.Interfaces.INotificationService? _notifications;
        private readonly IUserRepo? _users;

        public pet_care_controller(IPetCareRepo repo, ECommerceAI.Services.Interfaces.INotificationService? notifications = null, IUserRepo? users = null)
        {
            _repo = repo;
            _notifications = notifications;
            _users = users;
        }

        private OkObjectResult Success(object? data) => Ok(new { status = 200, message = "Success", data });

        // code: mã lỗi để frontend hiện thông báo đúng ngôn ngữ
        private ObjectResult Fail(int status, string message, string? code = null) =>
            StatusCode(status, new { status, message, code, data = (object?)null });

        private string OwnerId => User.UserId()!;

        [HttpPost("get_doctors")]
        public async Task<IActionResult> get_doctors() => Success(await _repo.GetDoctorsAsync());

        [HttpPost("get_articles")]
        public async Task<IActionResult> get_articles() => Success(await _repo.GetArticleSummariesAsync());

        [HttpPost("get_article")]
        public async Task<IActionResult> get_article([FromBody] ArticleRequest request)
        {
            var article = await _repo.GetArticleAsync(request.Id);
            return article == null ? Fail(404, "Không tìm thấy bài viết") : Success(article);
        }

        /// <summary>Toàn bộ hồ sơ của một chủ nuôi: thú cưng, tiêm phòng, cân nặng, lần khám, nhắc lịch</summary>
        [HttpPost("get_overview")]
        public async Task<IActionResult> get_overview()
        {
            // Khách chưa đăng nhập xem dữ liệu mẫu
            var ownerId = User.UserId() ?? PetCareSeedService.DemoOwnerId;

            var pets = _repo.GetPetsAsync(ownerId);
            var vaccines = _repo.GetVaccinesAsync(ownerId);
            var weights = _repo.GetWeightsAsync(ownerId);
            var visits = _repo.GetVisitsAsync(ownerId);
            var appointments = _repo.GetAppointmentsAsync(ownerId);
            await Task.WhenAll(pets, vaccines, weights, visits, appointments);

            var reminders = PetCareRules.BuildReminders(pets.Result, vaccines.Result, appointments.Result);
            foreach (var pet in pets.Result)
            {
                var hasRecords = vaccines.Result.Any(v => v.PetId == pet.Id)
                    || visits.Result.Any(v => v.PetId == pet.Id)
                    || appointments.Result.Any(a => a.PetId == pet.Id && a.Status != "cancelled");
                pet.CareStatus = PetCareRules.CareStatus(pet.Id, reminders, hasRecords);
            }

            return Success(new
            {
                isDemo = ownerId == PetCareSeedService.DemoOwnerId,
                pets = pets.Result,
                vaccines = vaccines.Result,
                weights = weights.Result,
                visits = visits.Result,
                appointments = appointments.Result,
                reminders,
            });
        }

        [Authorize]
        [HttpPost("save_pet")]
        public async Task<IActionResult> save_pet([FromBody] SavePetRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Name)) return Fail(400, "Thiếu tên thú cưng");

            if (!string.IsNullOrEmpty(request.BirthDate)
                && (!PetCareRules.TryParseDate(request.BirthDate, out var born)
                    || born > PetCareRules.Now().Date || born < PetCareRules.Now().Date.AddYears(-100)))
                return Fail(400, "Ngày sinh không hợp lệ", "invalid_date");

            pet_profile_model? pet = null;
            if (!string.IsNullOrEmpty(request.Id))
            {
                pet = await _repo.GetPetAsync(OwnerId, request.Id);
                if (pet == null) return Fail(404, "Không tìm thấy hồ sơ thú cưng");
            }

            var weightChanged = pet == null || Math.Abs(pet.Weight - request.Weight) > 0.001;
            pet ??= new pet_profile_model { Id = Guid.NewGuid().ToString("N"), OwnerId = OwnerId };
            pet.Name = request.Name.Trim();
            pet.Species = request.Species;
            // Giống để trống được lưu rỗng, frontend tự hiện "Chưa xác định"
            pet.Breed = localized_text.Same(request.Breed?.Trim() ?? string.Empty);
            pet.Sex = request.Sex;
            if (!string.IsNullOrEmpty(request.BirthDate))
            {
                pet.BirthDate = request.BirthDate;
                pet.Age = null;
            }
            pet.Weight = request.Weight;
            await _repo.SavePetAsync(pet);

            // Cân nặng mới được ghi vào biểu đồ của tháng hiện tại
            if (weightChanged && pet.Weight > 0)
            {
                var now = PetCareRules.Now();
                await _repo.UpsertWeightAsync(new pet_weight_model
                {
                    Id = Guid.NewGuid().ToString("N"),
                    OwnerId = pet.OwnerId,
                    PetId = pet.Id,
                    Year = now.Year,
                    Month = now.Month,
                    Kg = pet.Weight,
                });
            }

            return Success(pet);
        }

        [Authorize]
        [HttpPost("add_visit")]
        public async Task<IActionResult> add_visit([FromBody] AddVisitRequest request)
        {
            if (!PetCareRules.TryParseDate(request.Date, out var date) || date > PetCareRules.Now().Date)
                return Fail(400, "Ngày theo dõi không được ở tương lai", "invalid_date");
            if (string.IsNullOrWhiteSpace(request.Detail)) return Fail(400, "Thiếu nội dung ghi chú");
            if (await _repo.GetPetAsync(OwnerId, request.PetId) == null) return Fail(404, "Không tìm thấy hồ sơ thú cưng");

            var visit = new pet_visit_model
            {
                Id = Guid.NewGuid().ToString("N"),
                OwnerId = OwnerId,
                PetId = request.PetId,
                Date = request.Date,
                Type = new localized_text { Vi = "Ghi chú của chủ nuôi", En = "Owner's note" },
                Detail = localized_text.Same(request.Detail.Trim()),
            };
            await _repo.AddVisitAsync(visit);
            return Success(visit);
        }

        /// <summary>Thêm mốc tiêm phòng / chăm sóc dự phòng</summary>
        [Authorize]
        [HttpPost("add_care_item")]
        public async Task<IActionResult> add_care_item([FromBody] AddCareItemRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Name)) return Fail(400, "Thiếu tên mũi tiêm / việc chăm sóc");
            if (!PetCareRules.TryParseDate(request.Date, out var date)) return Fail(400, "Ngày không hợp lệ", "invalid_date");

            var today = PetCareRules.Now().Date;
            var done = request.Status == "done";
            if (done ? date > today : date < today) return Fail(400, "Ngày không khớp với trạng thái", "invalid_date");

            DateTime next = default;
            var hasNext = done && !string.IsNullOrEmpty(request.NextDate);
            if (hasNext && (!PetCareRules.TryParseDate(request.NextDate, out next) || next <= date || next < today))
                return Fail(400, "Ngày nhắc lại không hợp lệ", "invalid_date");

            if (await _repo.GetPetAsync(OwnerId, request.PetId) == null) return Fail(404, "Không tìm thấy hồ sơ thú cưng");

            var name = request.Name.Trim();
            pet_vaccine_model NewItem(string itemDate, string status) => new()
            {
                Id = Guid.NewGuid().ToString("N"),
                OwnerId = OwnerId,
                PetId = request.PetId,
                Name = localized_text.Same(name),
                Date = itemDate,
                Status = status,
            };

            await _repo.SaveCareItemAsync(NewItem(request.Date, request.Status));
            if (hasNext) await _repo.SaveCareItemAsync(NewItem(PetCareRules.Format(next), "upcoming"));
            return Success(null);
        }

        /// <summary>Đánh dấu một mốc dự kiến là đã thực hiện hôm nay</summary>
        [Authorize]
        [HttpPost("complete_care_item")]
        public async Task<IActionResult> complete_care_item([FromBody] OwnedItemRequest request)
        {
            var item = await _repo.GetCareItemAsync(OwnerId, request.Id);
            if (item == null) return Fail(404, "Không tìm thấy mốc chăm sóc");
            if (item.Status != "upcoming") return Fail(409, "Mốc này đã hoàn thành");

            item.Status = "done";
            item.Date = PetCareRules.Today();
            await _repo.SaveCareItemAsync(item);
            return Success(item);
        }

        [HttpPost("get_booked_slots")]
        public async Task<IActionResult> get_booked_slots([FromBody] BookedSlotsRequest request) =>
            Success(await _repo.GetBookedSlotsAsync(request.DoctorId, request.Date));

        [Authorize]
        [HttpPost("create_appointment")]
        public async Task<IActionResult> create_appointment([FromBody] CreateAppointmentRequest request)
        {
            if (!PetCareRules.TryParseDate(request.Date, out var date)
                || date > PetCareRules.Now().Date.AddDays(PetCareRules.MaxBookingDays))
                return Fail(400, "Ngày hẹn không hợp lệ", "invalid_date");
            if (!PetCareRules.TimeSlots.Contains(request.Time)) return Fail(400, "Khung giờ không hợp lệ", "invalid_date");
            if (PetCareRules.HasPassed(request.Date, request.Time)) return Fail(400, "Khung giờ này đã qua", "time_passed");
            if (string.IsNullOrWhiteSpace(request.Reason)) return Fail(400, "Thiếu lý do thăm khám");

            var pet = await _repo.GetPetAsync(OwnerId, request.PetId);
            if (pet == null) return Fail(404, "Không tìm thấy hồ sơ thú cưng");
            var doctor = await _repo.GetDoctorAsync(request.DoctorId);
            if (doctor == null) return Fail(404, "Không tìm thấy bác sĩ");
            if (!doctor.Available) return Fail(409, "Bác sĩ hiện không nhận lịch", "doctor_unavailable");

            var appointment = new vet_appointment_model
            {
                Id = Guid.NewGuid().ToString("N"),
                OwnerId = OwnerId,
                PetId = pet.Id,
                DoctorId = doctor.Id,
                Date = request.Date,
                Time = request.Time,
                Reason = request.Reason.Trim(),
            };

            await BookingLock.WaitAsync();
            try
            {
                var booked = await _repo.GetBookedSlotsAsync(doctor.Id, request.Date);
                if (booked.Contains(request.Time)) return Fail(409, "Khung giờ này đã có người đặt", "slot_taken");
                if (await _repo.IsPetBusyAsync(pet.Id, request.Date, request.Time))
                    return Fail(409, "Bé đã có lịch hẹn vào giờ này", "pet_busy");
                await _repo.AddAppointmentAsync(appointment);
            }
            finally
            {
                BookingLock.Release();
            }

            // Tạo ca chờ tiếp nhận để hiện trên bảng điều khiển bác sĩ
            await _repo.AddCaseAsync(new vet_case_model
            {
                Id = Guid.NewGuid().ToString("N"),
                PetName = pet.Name,
                Species = pet.Species,
                AppointmentId = appointment.Id,
                Description = PetCareRules.CaseDescription(appointment, doctor),
            });

            return Success(appointment);
        }

        [Authorize]
        [HttpPost("cancel_appointment")]
        public async Task<IActionResult> cancel_appointment([FromBody] OwnedItemRequest request)
        {
            var appointment = await _repo.GetAppointmentAsync(request.Id);
            if (appointment == null || appointment.OwnerId != OwnerId) return Fail(404, "Không tìm thấy lịch hẹn");
            if (!PetCareRules.IsActive(appointment) || PetCareRules.HasPassed(appointment.Date, appointment.Time))
                return Fail(409, "Lịch hẹn này không thể hủy", "cannot_cancel");

            await _repo.SetAppointmentStatusAsync(appointment.Id, "cancelled");
            await _repo.CancelCaseByAppointmentAsync(appointment.Id);
            return Success(null);
        }

        [Authorize(Roles = Roles.Admin)]
        [HttpPost("get_cases")]
        public async Task<IActionResult> get_cases()
        {
            var cases = await _repo.GetCasesAsync();

            // Ghép thông tin người đặt lịch (ca sinh từ lịch hẹn) để bác sĩ biết liên hệ ai
            var apptIds = cases.Where(c => c.AppointmentId != null).Select(c => c.AppointmentId!).ToList();
            var appts = apptIds.Count == 0 ? new() : await _repo.GetAppointmentsByIdsAsync(apptIds);
            var apptById = appts.ToDictionary(a => a.Id);
            var owners = _users == null || appts.Count == 0
                ? new Dictionary<string, ECommerceAI.Models.User.user_model>()
                : (await _users.GetByIdsAsync(appts.Select(a => a.OwnerId))).ToDictionary(u => u.Id);

            return Success(cases.Select(c =>
            {
                vet_appointment_model? a = null;
                if (c.AppointmentId != null) apptById.TryGetValue(c.AppointmentId, out a);
                ECommerceAI.Models.User.user_model? u = null;
                if (a != null) owners.TryGetValue(a.OwnerId, out u);
                return new
                {
                    id = c.Id, petName = c.PetName, species = c.Species, state = c.State,
                    description = c.Description, appointmentId = c.AppointmentId, createdAt = c.CreatedAt,
                    appointment = a == null ? null : new { date = a.Date, time = a.Time, reason = a.Reason },
                    owner = u == null ? null : new
                    {
                        name = string.IsNullOrWhiteSpace(u.Name) ? u.Username : u.Name,
                        username = u.Username, phone = u.Phone, email = u.Email,
                    },
                };
            }));
        }

        /// <summary>
        /// Bác sĩ đổi trạng thái ca. Ca sinh từ lịch hẹn sẽ cập nhật luôn lịch hẹn của chủ nuôi:
        /// chờ -> pending, đang xử lý -> confirmed, hoàn tất -> completed (kèm 1 dòng trong lịch sử khám).
        /// </summary>
        [Authorize(Roles = Roles.Admin)]
        [HttpPost("update_case")]
        public async Task<IActionResult> update_case([FromBody] UpdateCaseRequest request)
        {
            var vetCase = await _repo.GetCaseAsync(request.Id);
            if (vetCase == null) return Fail(404, "Không tìm thấy ca tư vấn");
            if (vetCase.State == "cancelled") return Fail(409, "Chủ nuôi đã hủy lịch hẹn này", "case_cancelled");

            var appointment = vetCase.AppointmentId == null ? null : await _repo.GetAppointmentAsync(vetCase.AppointmentId);
            if (appointment != null)
            {
                if (appointment.Status == "cancelled") return Fail(409, "Chủ nuôi đã hủy lịch hẹn này", "case_cancelled");
                if (request.State == "done" && string.CompareOrdinal(appointment.Date, PetCareRules.Today()) > 0)
                    return Fail(409, "Chưa đến ngày hẹn nên chưa thể hoàn tất", "not_yet");

                var status = request.State switch { "processing" => "confirmed", "done" => "completed", _ => "pending" };
                await _repo.SetAppointmentStatusAsync(appointment.Id, status);

                // Báo cho chủ nuôi khi lịch được xác nhận hoặc hoàn tất (lỗi gửi không chặn việc cập nhật)
                if (_notifications != null && status != appointment.Status && status is "confirmed" or "completed")
                {
                    var title = status == "confirmed" ? "Lịch khám đã được xác nhận" : "Buổi khám đã hoàn tất";
                    var message = status == "confirmed"
                        ? $"Lịch khám cho bé {vetCase.PetName} lúc {appointment.Time} ngày {appointment.Date} đã được xác nhận. Hẹn gặp bạn tại phòng khám!"
                        : $"Buổi khám của bé {vetCase.PetName} ngày {appointment.Date} đã hoàn tất và được lưu vào hồ sơ sức khỏe.";
                    try { await _notifications.CreateNotificationAsync(appointment.OwnerId, title, message, "PET_CARE", "/pet-care/appointments"); }
                    catch { /* bỏ qua */ }
                }

                var visitId = $"visit-{appointment.Id}";
                if (status == "completed")
                {
                    var doctor = await _repo.GetDoctorAsync(appointment.DoctorId);
                    await _repo.UpsertVisitAsync(new pet_visit_model
                    {
                        Id = visitId,
                        OwnerId = appointment.OwnerId,
                        PetId = appointment.PetId,
                        Date = appointment.Date,
                        Type = PetCareRules.AppointmentVisitType,
                        Detail = PetCareRules.AppointmentVisitDetail(appointment, doctor),
                    });
                }
                else
                {
                    await _repo.DeleteVisitAsync(visitId);
                }
            }

            await _repo.UpdateCaseStateAsync(vetCase.Id, request.State);
            return Success(null);
        }
    }
}
