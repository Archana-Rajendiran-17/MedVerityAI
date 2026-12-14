using MedVerityAI.Api.Models;
using MedVerityAI.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace MedVerityAI.Api.Controllers;

/// <summary>
/// Controller for advanced MedVerity AI features.
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class AdvancedFeaturesController : ControllerBase
{
    private readonly IAdvancedFeaturesService _advancedFeaturesService;
    private readonly ILogger<AdvancedFeaturesController> _logger;

    public AdvancedFeaturesController(IAdvancedFeaturesService advancedFeaturesService, ILogger<AdvancedFeaturesController> logger)
    {
        _advancedFeaturesService = advancedFeaturesService;
        _logger = logger;
    }

    [HttpGet("trends/{patientId}")]
    public async Task<ActionResult<TrendAnalysisResponse>> GetTrends(string patientId)
    {
        var result = await _advancedFeaturesService.AnalyzeTrendsAsync(patientId);
        return Ok(result);
    }

    [HttpPost("interactions")]
    public async Task<ActionResult<MedicineInteractionResponse>> CheckInteractions([FromBody] List<string> medicineNames)
    {
        var result = await _advancedFeaturesService.CheckMedicineInteractionsAsync(medicineNames);
        return Ok(result);
    }

    [HttpPost("compare-reports")]
    public async Task<ActionResult<CompareReportsResponse>> CompareReports([FromBody] CompareReportsRequest request)
    {
        var result = await _advancedFeaturesService.CompareReportsAsync(request);
        return Ok(result);
    }

    [HttpGet("doctor-summary/{documentId}")]
    public async Task<ActionResult<DoctorVisitSummaryResponse>> GetDoctorSummary(string documentId)
    {
        var result = await _advancedFeaturesService.GenerateDoctorVisitSummaryAsync(documentId);
        return Ok(result);
    }

    [HttpGet("red-flags/{documentId}")]
    public async Task<ActionResult<RedFlagResponse>> GetRedFlags(string documentId)
    {
        var result = await _advancedFeaturesService.DetectRedFlagsAsync(documentId);
        return Ok(result);
    }

    [HttpPost("explain-term")]
    public async Task<ActionResult<TermExplanationResponse>> ExplainTerm([FromBody] TermExplanationRequest request)
    {
        var result = await _advancedFeaturesService.ExplainMedicalTermAsync(request);
        return Ok(result);
    }

    [HttpGet("timeline/{patientId}")]
    public async Task<ActionResult<PatientTimelineResponse>> GetTimeline(string patientId)
    {
        var result = await _advancedFeaturesService.GetPatientTimelineAsync(patientId);
        return Ok(result);
    }

    [HttpPost("voice-question")]
    public async Task<ActionResult<QuestionResponse>> ProcessVoiceQuestion(
        IFormFile audioFile, 
        [FromForm] string documentId,
        [FromForm] string language = "English")
    {
        if (audioFile == null || audioFile.Length == 0)
        {
            return BadRequest("Audio file is required.");
        }

        using var stream = audioFile.OpenReadStream();
        var result = await _advancedFeaturesService.ProcessVoiceQuestionAsync(stream, documentId, language);
        return Ok(result);
    }

    [HttpGet("diet-plan/{documentId}")]
    public async Task<ActionResult<DietPlanResponse>> GetDietPlan(string documentId, [FromQuery] string language = "English")
    {
        var result = await _advancedFeaturesService.GenerateDietPlanAsync(documentId, language);
        return Ok(result);
    }
}

