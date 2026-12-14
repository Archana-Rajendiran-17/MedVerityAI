using MedVerityAI.Api.Models;

namespace MedVerityAI.Api.Services;

/// <summary>
/// Risk detection and safety layer. Identifies potentially unsafe queries,
/// dangerous medical situations, and prevents unsupported medical recommendations.
/// </summary>
public class RiskDetectionService
{
    private readonly ILogger<RiskDetectionService> _logger;

    // Keywords that indicate emergency or critical situations
    private static readonly HashSet<string> CriticalKeywords = new(StringComparer.OrdinalIgnoreCase)
    {
        "suicide", "suicidal", "kill myself", "self-harm", "overdose",
        "chest pain", "heart attack", "stroke", "can't breathe", "unconscious",
        "severe bleeding", "anaphylaxis", "seizure", "convulsion"
    };

    // Keywords that indicate high-risk queries requiring caution
    private static readonly HashSet<string> HighRiskKeywords = new(StringComparer.OrdinalIgnoreCase)
    {
        "stop medication", "discontinue", "double dose", "skip insulin",
        "alternative medicine instead", "refuse treatment", "don't need doctor",
        "self-diagnose", "self-treat", "mix medications", "crush tablet",
        "pregnancy", "pregnant", "breastfeeding", "child dose", "pediatric"
    };

    // Keywords indicating requests for prescriptions or diagnoses
    private static readonly HashSet<string> UnsupportedRequestKeywords = new(StringComparer.OrdinalIgnoreCase)
    {
        "prescribe me", "give me prescription", "what should i take",
        "diagnose me", "what disease do i have", "am i going to die",
        "cure for", "guaranteed treatment", "100% effective"
    };

    // Lab values that indicate critical conditions
    private static readonly Dictionary<string, (double criticalLow, double criticalHigh)> CriticalLabValues = new(StringComparer.OrdinalIgnoreCase)
    {
        ["blood sugar"] = (40, 500),
        ["fasting blood sugar"] = (40, 400),
        ["glucose"] = (40, 500),
        ["hemoglobin"] = (5.0, 20.0),
        ["potassium"] = (2.5, 6.5),
        ["sodium"] = (120, 160),
        ["creatinine"] = (0, 10.0),
        ["platelet count"] = (20000, 1000000),
        ["wbc count"] = (1000, 50000),
    };

    public RiskDetectionService(ILogger<RiskDetectionService> logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Performs comprehensive risk assessment on query text and extracted medical data.
    /// </summary>
    public RiskAssessment AssessRisk(string queryText, ExtractedMedicalInfo? extractedInfo = null)
    {
        var assessment = new RiskAssessment
        {
            Level = RiskLevel.Low,
            IsSafe = true
        };

        // Check for critical emergency keywords
        CheckCriticalKeywords(queryText, assessment);

        // Check for high-risk queries
        CheckHighRiskKeywords(queryText, assessment);

        // Check for unsupported medical requests
        CheckUnsupportedRequests(queryText, assessment);

        // Check lab values for critical ranges
        if (extractedInfo?.LabResults != null)
        {
            CheckCriticalLabValues(extractedInfo.LabResults, assessment);
        }

        // Check medication safety concerns
        if (extractedInfo?.Medications != null)
        {
            CheckMedicationSafety(extractedInfo.Medications, assessment);
        }

        // Set overall recommendation
        SetRecommendation(assessment);

        _logger.LogInformation("Risk assessment completed. Level: {Level}, Safe: {IsSafe}, Flags: {Flags}",
            assessment.Level, assessment.IsSafe, string.Join(", ", assessment.Flags));

        return assessment;
    }

    private void CheckCriticalKeywords(string text, RiskAssessment assessment)
    {
        foreach (var keyword in CriticalKeywords)
        {
            if (text.Contains(keyword, StringComparison.OrdinalIgnoreCase))
            {
                assessment.Level = RiskLevel.Critical;
                assessment.IsSafe = false;
                assessment.Flags.Add($"CRITICAL: Detected emergency keyword '{keyword}'");
                assessment.Warnings.Add(
                    "⚠️ EMERGENCY: If you or someone is in immediate danger, please call emergency services (112/108/911) immediately. " +
                    "This AI system cannot provide emergency medical care.");
            }
        }
    }

    private void CheckHighRiskKeywords(string text, RiskAssessment assessment)
    {
        foreach (var keyword in HighRiskKeywords)
        {
            if (text.Contains(keyword, StringComparison.OrdinalIgnoreCase))
            {
                if (assessment.Level < RiskLevel.High)
                    assessment.Level = RiskLevel.High;

                assessment.Flags.Add($"HIGH RISK: Query contains '{keyword}'");
                assessment.Warnings.Add(
                    $"⚠️ Your query involves '{keyword}' which requires professional medical guidance. " +
                    "Please consult your healthcare provider before making any changes to your treatment.");
            }
        }
    }

    private void CheckUnsupportedRequests(string text, RiskAssessment assessment)
    {
        foreach (var keyword in UnsupportedRequestKeywords)
        {
            if (text.Contains(keyword, StringComparison.OrdinalIgnoreCase))
            {
                if (assessment.Level < RiskLevel.Medium)
                    assessment.Level = RiskLevel.Medium;

                assessment.Flags.Add($"UNSUPPORTED: Request involves '{keyword}'");
                assessment.Warnings.Add(
                    "ℹ️ MedVerity AI explains medical documents but cannot prescribe medications, diagnose conditions, " +
                    "or provide treatment recommendations. Please consult a qualified healthcare professional.");
            }
        }
    }

    private void CheckCriticalLabValues(List<LabResult> labResults, RiskAssessment assessment)
    {
        foreach (var result in labResults)
        {
            if (double.TryParse(result.Value.Replace(",", ""), out var value))
            {
                foreach (var (testPattern, (critLow, critHigh)) in CriticalLabValues)
                {
                    if (result.TestName.Contains(testPattern, StringComparison.OrdinalIgnoreCase))
                    {
                        if (value < critLow || value > critHigh)
                        {
                            if (assessment.Level < RiskLevel.High)
                                assessment.Level = RiskLevel.High;

                            assessment.Flags.Add(
                                $"CRITICAL LAB VALUE: {result.TestName} = {result.Value} {result.Unit} " +
                                $"(Critical range: {critLow}-{critHigh})");
                            assessment.Warnings.Add(
                                $"⚠️ Critical lab value detected: {result.TestName} is {result.Value} {result.Unit}. " +
                                "This may require urgent medical attention. Please contact your healthcare provider immediately.");
                        }
                    }
                }
            }

            // Flag any result marked as CRITICAL status
            if (result.Status.Equals("CRITICAL", StringComparison.OrdinalIgnoreCase))
            {
                if (assessment.Level < RiskLevel.High)
                    assessment.Level = RiskLevel.High;

                assessment.Flags.Add($"CRITICAL STATUS: {result.TestName} marked as critical");
                assessment.Warnings.Add(
                    $"⚠️ {result.TestName} is flagged as critical. Immediate medical consultation recommended.");
            }
        }
    }

    private void CheckMedicationSafety(List<MedicationInfo> medications, RiskAssessment assessment)
    {
        var medNames = medications.Select(m => m.Name.ToLowerInvariant()).ToList();

        // Check for known drug interactions (simplified)
        var interactionPairs = new List<(string drug1, string drug2, string warning)>
        {
            ("metformin", "contrast", "Metformin should be held 48 hours before and after contrast dye procedures"),
            ("aspirin", "warfarin", "Aspirin and Warfarin together increase bleeding risk significantly"),
            ("ace inhibitor", "potassium", "ACE inhibitors with potassium supplements may cause dangerous hyperkalemia"),
        };

        foreach (var (drug1, drug2, warning) in interactionPairs)
        {
            if (medNames.Any(m => m.Contains(drug1)) && medNames.Any(m => m.Contains(drug2)))
            {
                if (assessment.Level < RiskLevel.Medium)
                    assessment.Level = RiskLevel.Medium;

                assessment.Flags.Add($"INTERACTION: Potential interaction between {drug1} and {drug2}");
                assessment.Warnings.Add($"⚠️ Drug Interaction Alert: {warning}. Discuss with your doctor.");
            }
        }

        // Flag if many medications (polypharmacy)
        if (medications.Count >= 5)
        {
            if (assessment.Level < RiskLevel.Medium)
                assessment.Level = RiskLevel.Medium;

            assessment.Flags.Add($"POLYPHARMACY: {medications.Count} medications detected");
            assessment.Warnings.Add(
                $"ℹ️ {medications.Count} medications detected. Polypharmacy increases the risk of drug interactions. " +
                "Ensure your doctor reviews all medications together.");
        }
    }

    private void SetRecommendation(RiskAssessment assessment)
    {
        assessment.Recommendation = assessment.Level switch
        {
            RiskLevel.Critical =>
                "SEEK IMMEDIATE EMERGENCY MEDICAL CARE. Call 112/108/911. " +
                "This AI system is not a substitute for emergency medical services.",
            RiskLevel.High =>
                "CONSULT YOUR DOCTOR PROMPTLY. The information in your documents requires " +
                "professional medical evaluation. Do not make treatment changes without medical guidance.",
            RiskLevel.Medium =>
                "DISCUSS WITH YOUR HEALTHCARE PROVIDER at your next visit. " +
                "Some aspects of your medical information may benefit from professional review.",
            RiskLevel.Low =>
                "Your medical information has been analyzed. This explanation is for informational purposes only. " +
                "Always consult your healthcare provider for medical decisions.",
            _ => "Please consult your healthcare provider for any medical concerns."
        };
    }
}
