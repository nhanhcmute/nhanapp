using MongoDB.Driver;
using ECommerceAI.DataAccess;
using ECommerceAI.Models.PetCare;
using ECommerceAI.Repositories.Interfaces;

namespace ECommerceAI.Repositories.Implementations
{
    public class PetCareRepo : IPetCareRepo
    {
        private readonly IMongoCollection<vet_doctor_model> _doctors;
        private readonly IMongoCollection<health_article_model> _articles;
        private readonly IMongoCollection<pet_profile_model> _pets;
        private readonly IMongoCollection<pet_vaccine_model> _vaccines;
        private readonly IMongoCollection<pet_weight_model> _weights;
        private readonly IMongoCollection<pet_visit_model> _visits;
        private readonly IMongoCollection<vet_appointment_model> _appointments;
        private readonly IMongoCollection<vet_case_model> _cases;

        public PetCareRepo(MongoContext context)
        {
            var db = context.Database;
            _doctors = db.GetCollection<vet_doctor_model>("vet_doctors");
            _articles = db.GetCollection<health_article_model>("health_articles");
            _pets = db.GetCollection<pet_profile_model>("pet_profiles");
            _vaccines = db.GetCollection<pet_vaccine_model>("pet_vaccines");
            _weights = db.GetCollection<pet_weight_model>("pet_weights");
            _visits = db.GetCollection<pet_visit_model>("pet_visits");
            _appointments = db.GetCollection<vet_appointment_model>("vet_appointments");
            _cases = db.GetCollection<vet_case_model>("vet_cases");
        }

        public Task<List<vet_doctor_model>> GetDoctorsAsync() =>
            _doctors.Find(_ => true).SortBy(d => d.Order).ToListAsync();

        public async Task<vet_doctor_model?> GetDoctorAsync(string id) =>
            await _doctors.Find(d => d.Id == id).FirstOrDefaultAsync();

        // Danh sách không cần phần nội dung dài
        public Task<List<health_article_model>> GetArticleSummariesAsync() =>
            _articles.Find(_ => true)
                .SortBy(a => a.Order)
                .Project<health_article_model>(Builders<health_article_model>.Projection
                    .Exclude(a => a.Intro)
                    .Exclude(a => a.KeyPoints)
                    .Exclude(a => a.Sections)
                    .Exclude(a => a.VetSigns))
                .ToListAsync();

        public async Task<health_article_model?> GetArticleAsync(string id) =>
            await _articles.Find(a => a.Id == id).FirstOrDefaultAsync();

        public Task<List<pet_profile_model>> GetPetsAsync(string ownerId) =>
            _pets.Find(p => p.OwnerId == ownerId).SortBy(p => p.CreatedAt).ToListAsync();

        public async Task<pet_profile_model?> GetPetAsync(string ownerId, string petId) =>
            await _pets.Find(p => p.Id == petId && p.OwnerId == ownerId).FirstOrDefaultAsync();

        public Task SavePetAsync(pet_profile_model pet) =>
            _pets.ReplaceOneAsync(p => p.Id == pet.Id && p.OwnerId == pet.OwnerId, pet, new ReplaceOptions { IsUpsert = true });

        public Task<List<pet_vaccine_model>> GetVaccinesAsync(string ownerId) =>
            _vaccines.Find(v => v.OwnerId == ownerId).SortByDescending(v => v.Date).ToListAsync();

        public Task<List<pet_weight_model>> GetWeightsAsync(string ownerId) =>
            _weights.Find(w => w.OwnerId == ownerId).SortBy(w => w.Year).ThenBy(w => w.Month).ToListAsync();

        // Mỗi bé giữ 1 mốc cân nặng cho mỗi tháng
        public Task UpsertWeightAsync(pet_weight_model weight) =>
            _weights.UpdateOneAsync(
                w => w.PetId == weight.PetId && w.Year == weight.Year && w.Month == weight.Month,
                Builders<pet_weight_model>.Update
                    .Set(w => w.Kg, weight.Kg)
                    .SetOnInsert(w => w.Id, weight.Id)
                    .SetOnInsert(w => w.OwnerId, weight.OwnerId),
                new UpdateOptions { IsUpsert = true });

        public Task<List<pet_visit_model>> GetVisitsAsync(string ownerId) =>
            _visits.Find(v => v.OwnerId == ownerId).SortByDescending(v => v.Date).ToListAsync();

        public Task AddVisitAsync(pet_visit_model visit) => _visits.InsertOneAsync(visit);

        public Task UpsertVisitAsync(pet_visit_model visit) =>
            _visits.ReplaceOneAsync(v => v.Id == visit.Id, visit, new ReplaceOptions { IsUpsert = true });

        public Task DeleteVisitAsync(string id) => _visits.DeleteOneAsync(v => v.Id == id);

        public async Task<pet_vaccine_model?> GetCareItemAsync(string ownerId, string id) =>
            await _vaccines.Find(v => v.Id == id && v.OwnerId == ownerId).FirstOrDefaultAsync();

        public Task SaveCareItemAsync(pet_vaccine_model item) =>
            _vaccines.ReplaceOneAsync(v => v.Id == item.Id, item, new ReplaceOptions { IsUpsert = true });

        public Task<List<vet_appointment_model>> GetAppointmentsAsync(string ownerId) =>
            _appointments.Find(a => a.OwnerId == ownerId)
                .SortByDescending(a => a.Date).ThenByDescending(a => a.Time)
                .Limit(100)
                .ToListAsync();

        public async Task<vet_appointment_model?> GetAppointmentAsync(string id) =>
            await _appointments.Find(a => a.Id == id).FirstOrDefaultAsync();

        public async Task<List<string>> GetBookedSlotsAsync(string doctorId, string date) =>
            await _appointments
                .Find(a => a.DoctorId == doctorId && a.Date == date && a.Status != "cancelled")
                .Project(a => a.Time)
                .ToListAsync();

        public Task<bool> IsPetBusyAsync(string petId, string date, string time) =>
            _appointments
                .Find(a => a.PetId == petId && a.Date == date && a.Time == time && a.Status != "cancelled")
                .AnyAsync();

        public Task AddAppointmentAsync(vet_appointment_model appointment) => _appointments.InsertOneAsync(appointment);

        public Task SetAppointmentStatusAsync(string id, string status) =>
            _appointments.UpdateOneAsync(a => a.Id == id, Builders<vet_appointment_model>.Update.Set(a => a.Status, status));

        public Task<List<vet_appointment_model>> GetAppointmentsByIdsAsync(IEnumerable<string> ids)
        {
            var list = ids.Distinct().ToList();
            return _appointments.Find(Builders<vet_appointment_model>.Filter.In(a => a.Id, list)).ToListAsync();
        }

        public Task<List<vet_case_model>> GetCasesAsync() =>
            _cases.Find(c => c.State != "cancelled").SortByDescending(c => c.CreatedAt).Limit(200).ToListAsync();

        public Task AddCaseAsync(vet_case_model vetCase) => _cases.InsertOneAsync(vetCase);

        public async Task<vet_case_model?> GetCaseAsync(string id) =>
            await _cases.Find(c => c.Id == id).FirstOrDefaultAsync();

        public Task UpdateCaseStateAsync(string id, string state) =>
            _cases.UpdateOneAsync(c => c.Id == id, Builders<vet_case_model>.Update.Set(c => c.State, state));

        public Task CancelCaseByAppointmentAsync(string appointmentId) =>
            _cases.UpdateManyAsync(c => c.AppointmentId == appointmentId, Builders<vet_case_model>.Update.Set(c => c.State, "cancelled"));
    }
}
