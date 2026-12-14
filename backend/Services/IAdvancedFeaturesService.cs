using MedVerityAI.Api.Models;

namespace MedVerityAI.Api.Services;

public interface IAdvancedFeaturesService
{
    Task<TrendAnalysisResponse> AnalyzeTrendsAsync(string patientId);
    Task<MedicineInteractionResponse> CheckMedicineInteractionsAsync(List<string> medicineNames);
    Task<CompareReportsResponse> CompareReportsAsync(CompareReportsRequest request);
    Task<DoctorVisitSummaryResponse> GenerateDoctorVisitSummaryAsync(string documentId);
    Task<RedFlagResponse> DetectRedFlagsAsync(string documentId);
    Task<TermExplanationResponse> ExplainMedicalTermAsync(TermExplanationRequest request);
    Task<PatientTimelineResponse> GetPatientTimelineAsync(string patientId);
    
    // For voice integration, it might involve transcribing audio then processing as a question
    Task<QuestionResponse> ProcessVoiceQuestionAsync(Stream audioStream, string documentId, string language);
    
    // Nutrition, Diet & Food Routine Guidance
    Task<DietPlanResponse> GenerateDietPlanAsync(string documentId, string language = "English");
}

