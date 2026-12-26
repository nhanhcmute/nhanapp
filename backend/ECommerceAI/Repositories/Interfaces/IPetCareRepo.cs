using ECommerceAI.Models.PetCare;

namespace ECommerceAI.Repositories.Interfaces
{
    public interface IPetCareRepo
    {
        Task<List<vet_doctor_model>> GetDoctorsAsync();
        Task<vet_doctor_model?> GetDoctorAsync(string id);

        Task<List<health_article_model>> GetArticleSummariesAsync();
        Task<health_article_model?> GetArticleAsync(string id);

        Task<List<pet_profile_model>> GetPetsAsync(string ownerId);
        Task<pet_profile_model?> GetPetAsync(string ownerId, string petId);
        Task SavePetAsync(pet_profile_model pet);

        Task<List<pet_vaccine_model>> GetVaccinesAsync(string ownerId);
        Task<List<pet_weight_model>> GetWeightsAsync(string ownerId);
        Task UpsertWeightAsync(pet_weight_model weight);
        Task<List<pet_visit_model>> GetVisitsAsync(string ownerId);
        Task AddVisitAsync(pet_visit_model visit);
        Task UpsertVisitAsync(pet_visit_model visit);
        Task DeleteVisitAsync(string id);

        Task<pet_vaccine_model?> GetCareItemAsync(string ownerId, string id);
        Task SaveCareItemAsync(pet_vaccine_model item);

        Task<List<vet_appointment_model>> GetAppointmentsAsync(string ownerId);
        Task<vet_appointment_model?> GetAppointmentAsync(string id);
        Task<List<vet_appointment_model>> GetAppointmentsByIdsAsync(IEnumerable<string> ids);
        Task<List<string>> GetBookedSlotsAsync(string doctorId, string date);
        Task<bool> IsPetBusyAsync(string petId, string date, string time);
        Task AddAppointmentAsync(vet_appointment_model appointment);
        Task SetAppointmentStatusAsync(string id, string status);

        Task<List<vet_case_model>> GetCasesAsync();
        Task AddCaseAsync(vet_case_model vetCase);
        Task<vet_case_model?> GetCaseAsync(string id);
        Task UpdateCaseStateAsync(string id, string state);
        Task CancelCaseByAppointmentAsync(string appointmentId);
    }
}
