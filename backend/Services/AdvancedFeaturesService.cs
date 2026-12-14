using MedVerityAI.Api.Models;

namespace MedVerityAI.Api.Services;

public class AdvancedFeaturesService : IAdvancedFeaturesService
{
    private readonly ILogger<AdvancedFeaturesService> _logger;
    private readonly MedVerityOrchestrator _orchestrator;
    private readonly LlmService _llmService;
    private readonly RiskDetectionService _riskDetectionService;

    public AdvancedFeaturesService(ILogger<AdvancedFeaturesService> logger, MedVerityOrchestrator orchestrator, LlmService llmService, RiskDetectionService riskDetectionService)
    {
        _logger = logger;
        _orchestrator = orchestrator;
        _llmService = llmService;
        _riskDetectionService = riskDetectionService;
    }

    public async Task<TrendAnalysisResponse> AnalyzeTrendsAsync(string patientId)
    {
        _logger.LogInformation("Analyzing trends for patient: {PatientId}", patientId);
        
        var allDocs = _orchestrator.GetAllDocuments();
        var patientLabReports = allDocs
            .Where(d => string.Equals(d.ExtractedInfo.PatientName, patientId, StringComparison.OrdinalIgnoreCase) 
                        && d.Type == DocumentType.LabReport)
            .OrderBy(d => d.UploadedAt)
            .ToList();

        var response = new TrendAnalysisResponse { PatientId = patientId };

        if (patientLabReports.Count < 2)
        {
            _logger.LogWarning("Not enough lab reports to analyze trends for patient {PatientId}", patientId);
            return response; // Need at least two reports to show a trend
        }

        // Group all lab results by TestName across all reports for this patient
        var testHistory = new Dictionary<string, List<LabResult>>();
        
        foreach (var report in patientLabReports)
        {
            foreach (var lab in report.ExtractedInfo.LabResults)
            {
                if (!testHistory.ContainsKey(lab.TestName))
                {
                    testHistory[lab.TestName] = new List<LabResult>();
                }
                testHistory[lab.TestName].Add(lab);
            }
        }

        foreach (var test in testHistory)
        {
            var results = test.Value;
            if (results.Count >= 2)
            {
                // Compare latest to previous
                var latest = results[^1];
                var previous = results[^2];
                
                if (double.TryParse(latest.Value, out double latestVal) && 
                    double.TryParse(previous.Value, out double previousVal))
                {
                    string direction = "Stable";
                    if (latestVal > previousVal) direction = "Up";
                    else if (latestVal < previousVal) direction = "Down";

                    response.Trends.Add(new TrendItem
                    {
                        TestName = test.Key,
                        TrendDirection = direction,
                        Interpretation = $"Changed from {previous.Value} to {latest.Value} {latest.Unit}"
                    });
                }
            }
        }

        return await Task.FromResult(response);
    }

    public async Task<MedicineInteractionResponse> CheckMedicineInteractionsAsync(List<string> medicineNames)
    {
        _logger.LogInformation("Checking interactions for medicines: {Medicines}", string.Join(", ", medicineNames));
        
        var response = new MedicineInteractionResponse();
        
        if (medicineNames == null || medicineNames.Count == 0)
        {
            response.Explanation = "No medicines provided to check for interactions.";
            return await Task.FromResult(response);
        }

        var medList = medicineNames.Select(m => m.ToLowerInvariant()).ToList();

        // 1. Aspirin + Warfarin / Blood thinners
        if (medList.Any(m => m.Contains("aspirin")) && medList.Any(m => m.Contains("warfarin") || m.Contains("clopidogrel") || m.Contains("heparin")))
        {
            response.PotentialInteractions.Add("Aspirin + Anticoagulant/Antiplatelet");
            response.Warnings.Add("Significantly elevated risk of internal and gastrointestinal bleeding. Both medications inhibit clotting pathways.");
        }

        // 2. Aspirin + NSAIDs
        if (medList.Any(m => m.Contains("aspirin")) && medList.Any(m => m.Contains("ibuprofen") || m.Contains("naproxen") || m.Contains("diclofenac")))
        {
            response.PotentialInteractions.Add("Aspirin + NSAID (Ibuprofen/Naproxen/Diclofenac)");
            response.Warnings.Add("Increased risk of gastric ulcers and upper GI bleeding; may also reduce cardioprotective benefits of aspirin.");
        }

        // 3. Amlodipine + Simvastatin
        if (medList.Any(m => m.Contains("amlodipine")) && medList.Any(m => m.Contains("simvastatin")))
        {
            response.PotentialInteractions.Add("Amlodipine + Simvastatin");
            response.Warnings.Add("Amlodipine can significantly increase simvastatin blood levels, raising the risk of muscle toxicity and rhabdomyolysis. Simvastatin dose should not exceed 20mg daily with amlodipine.");
        }

        // 4. Metformin + Alcohol
        if (medList.Any(m => m.Contains("metformin")) && medList.Any(m => m.Contains("alcohol")))
        {
            response.PotentialInteractions.Add("Metformin + Alcohol");
            response.Warnings.Add("Potentiates the risk of lactic acidosis and acute hypoglycemia.");
        }

        // 5. Metformin + Contrast Media
        if (medList.Any(m => m.Contains("metformin")) && medList.Any(m => m.Contains("contrast") || m.Contains("dye")))
        {
            response.PotentialInteractions.Add("Metformin + Iodinated Contrast");
            response.Warnings.Add("Risk of contrast-induced nephropathy leading to metformin accumulation and lactic acidosis. Discontinue prior to radiological contrast procedures.");
        }

        // 6. ACE Inhibitor + Potassium/Spironolactone
        if (medList.Any(m => m.Contains("losartan") || m.Contains("telmisartan") || m.Contains("enalapril") || m.Contains("ramipril")) &&
            medList.Any(m => m.Contains("spironolactone") || m.Contains("potassium")))
        {
            response.PotentialInteractions.Add("RAAS Inhibitor + Potassium-sparing Agent");
            response.Warnings.Add("High risk of hyperkalemia (dangerously high blood potassium), which can trigger cardiac arrhythmias.");
        }

        if (response.PotentialInteractions.Count > 0)
        {
            response.Explanation = $"Potential interactions detected ({response.PotentialInteractions.Count}). Please consult your prescribing physician or pharmacist before taking these medications simultaneously.";
        }
        else
        {
            response.Explanation = "No severe drug-drug interactions detected between the analyzed medications. Always verify new prescriptions and over-the-counter supplements with your healthcare provider.";
        }
        
        return await Task.FromResult(response);
    }

    public async Task<CompareReportsResponse> CompareReportsAsync(CompareReportsRequest request)
    {
        _logger.LogInformation("Comparing reports for {Count} documents", request.DocumentIds?.Count ?? 0);
        
        var response = new CompareReportsResponse();

        if (request.DocumentIds == null || request.DocumentIds.Count < 2)
        {
            response.Summary = "Need at least two document IDs to compare.";
            return await Task.FromResult(response);
        }

        var documents = new List<MedicalDocument>();
        foreach (var id in request.DocumentIds)
        {
            var doc = _orchestrator.GetDocument(id);
            if (doc != null)
            {
                documents.Add(doc);
            }
        }

        if (documents.Count < 2)
        {
            response.Summary = "Could not find enough valid documents to compare.";
            return await Task.FromResult(response);
        }

        // Sort by upload date
        documents = documents.OrderBy(d => d.UploadedAt).ToList();
        var oldest = documents.First();
        var newest = documents.Last();

        response.Summary = $"Comparing previous report '{oldest.FileName}' ({oldest.UploadedAt:yyyy-MM-dd}) with current report '{newest.FileName}' ({newest.UploadedAt:yyyy-MM-dd})";

        // Compare Diagnoses
        if (!string.IsNullOrEmpty(oldest.ExtractedInfo.Diagnosis) || !string.IsNullOrEmpty(newest.ExtractedInfo.Diagnosis))
        {
            if (!string.Equals(oldest.ExtractedInfo.Diagnosis, newest.ExtractedInfo.Diagnosis, StringComparison.OrdinalIgnoreCase))
            {
                response.KeyChanges.Add($"Diagnosis update: '{oldest.ExtractedInfo.Diagnosis}' ➔ '{newest.ExtractedInfo.Diagnosis}'.");
            }
            else
            {
                response.KeyChanges.Add($"Diagnosis unchanged: '{newest.ExtractedInfo.Diagnosis}'.");
            }
        }

        // Compare Medications
        var oldMeds = oldest.ExtractedInfo.Medications.Select(m => m.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var newMeds = newest.ExtractedInfo.Medications.Select(m => m.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        
        var addedMeds = newMeds.Except(oldMeds).ToList();
        var removedMeds = oldMeds.Except(newMeds).ToList();

        if (addedMeds.Any()) response.KeyChanges.Add($"New medications initiated: {string.Join(", ", addedMeds)}.");
        if (removedMeds.Any()) response.KeyChanges.Add($"Medications discontinued or omitted: {string.Join(", ", removedMeds)}.");

        // Compare Lab Results
        var oldLabMap = new Dictionary<string, LabResult>(StringComparer.OrdinalIgnoreCase);
        foreach (var l in oldest.ExtractedInfo.LabResults)
        {
            var cleanName = NormalizeTestName(l.TestName);
            if (!oldLabMap.ContainsKey(cleanName))
                oldLabMap[cleanName] = l;
        }

        foreach (var newLab in newest.ExtractedInfo.LabResults)
        {
            var cleanName = NormalizeTestName(newLab.TestName);
            if (oldLabMap.TryGetValue(cleanName, out var oldLab))
            {
                string change = "Stable";
                string deltaStr = "0";

                if (double.TryParse(newLab.Value.Replace(",", ""), out double newVal) &&
                    double.TryParse(oldLab.Value.Replace(",", ""), out double oldVal))
                {
                    double diff = Math.Round(newVal - oldVal, 2);
                    deltaStr = (diff > 0 ? "+" : "") + diff + " " + newLab.Unit;

                    var isNewNormal = newLab.Status.Equals("NORMAL", StringComparison.OrdinalIgnoreCase);
                    var isOldNormal = oldLab.Status.Equals("NORMAL", StringComparison.OrdinalIgnoreCase);

                    if (isNewNormal && !isOldNormal)
                    {
                        change = "Improved";
                    }
                    else if (!isNewNormal && isOldNormal)
                    {
                        change = "Worsened";
                    }
                    else if (diff < 0 && (oldLab.Status.Equals("HIGH", StringComparison.OrdinalIgnoreCase)))
                    {
                        change = "Improved";
                    }
                    else if (diff > 0 && (oldLab.Status.Equals("HIGH", StringComparison.OrdinalIgnoreCase)))
                    {
                        change = "Worsened";
                    }
                    else if (diff > 0 && (oldLab.Status.Equals("LOW", StringComparison.OrdinalIgnoreCase)))
                    {
                        change = "Improved";
                    }
                    else if (diff < 0 && (oldLab.Status.Equals("LOW", StringComparison.OrdinalIgnoreCase)))
                    {
                        change = "Worsened";
                    }
                }

                response.LabComparisons.Add(new LabComparisonItem
                {
                    TestName = newLab.TestName,
                    PreviousValue = oldLab.Value,
                    CurrentValue = newLab.Value,
                    Unit = newLab.Unit,
                    ReferenceRange = newLab.ReferenceRange,
                    PreviousStatus = oldLab.Status,
                    CurrentStatus = newLab.Status,
                    Change = change,
                    NumericDelta = deltaStr
                });
            }
        }

        if (response.LabComparisons.Count > 0)
        {
            var improved = response.LabComparisons.Count(c => c.Change == "Improved");
            var worsened = response.LabComparisons.Count(c => c.Change == "Worsened");
            response.KeyChanges.Add($"Lab parameters compared ({response.LabComparisons.Count} tests): {improved} improved, {worsened} worsened.");
        }

        return await Task.FromResult(response);
    }

    private static string NormalizeTestName(string testName)
    {
        return testName.Replace("\n", " ").Replace("\r", " ").Trim().ToLowerInvariant();
    }

    public async Task<DoctorVisitSummaryResponse> GenerateDoctorVisitSummaryAsync(string documentId)
    {
        _logger.LogInformation("Generating doctor visit summary for document: {DocumentId}", documentId);
        var response = new DoctorVisitSummaryResponse();

        var document = _orchestrator.GetDocument(documentId);
        if (document == null)
        {
            response.SummaryText = "Document not found.";
            return await Task.FromResult(response);
        }

        // We can use the already generated summary or generate a new specialized one
        var baseSummary = document.ExtractedInfo.Summary;
        
        if (string.IsNullOrEmpty(baseSummary))
        {
            // Fallback summary generation
            baseSummary = await _llmService.GeneratePatientSummaryAsync(document.ExtractedInfo, "Doctor visit summary", "English");
        }

        response.SummaryText = $"Patient Summary for {document.ExtractedInfo.PatientName}:\n{baseSummary}";
        
        // Generate contextual questions to ask
        if (!string.IsNullOrEmpty(document.ExtractedInfo.Diagnosis))
        {
            response.QuestionsToAsk.Add($"What are the next steps for treating {document.ExtractedInfo.Diagnosis}?");
        }
        
        if (document.ExtractedInfo.Medications.Any())
        {
            response.QuestionsToAsk.Add("Are there any side effects I should watch out for with these new medications?");
        }

        var abnormalLabs = document.ExtractedInfo.LabResults.Where(r => !r.Status.Equals("Normal", StringComparison.OrdinalIgnoreCase)).ToList();
        if (abnormalLabs.Any())
        {
            response.QuestionsToAsk.Add($"Should I be concerned about my {abnormalLabs.First().TestName} levels being {abnormalLabs.First().Status}?");
        }

        if (response.QuestionsToAsk.Count == 0)
        {
            response.QuestionsToAsk.Add("When should I schedule my next follow-up?");
        }

        return await Task.FromResult(response);
    }

    public async Task<RedFlagResponse> DetectRedFlagsAsync(string documentId)
    {
        _logger.LogInformation("Detecting red flags for document: {DocumentId}", documentId);
        var response = new RedFlagResponse();

        var document = _orchestrator.GetDocument(documentId);
        if (document == null)
        {
            response.RecommendedAction = "Document not found.";
            return await Task.FromResult(response);
        }

        var riskAssessment = _riskDetectionService.AssessRisk(document.RawText, document.ExtractedInfo);

        response.HasRedFlags = !riskAssessment.IsSafe || riskAssessment.Level == RiskLevel.High || riskAssessment.Level == RiskLevel.Critical;
        
        response.UrgentFindings.AddRange(riskAssessment.Flags);
        response.UrgentFindings.AddRange(riskAssessment.Warnings);
        
        response.RecommendedAction = riskAssessment.Recommendation;

        return await Task.FromResult(response);
    }

    public async Task<TermExplanationResponse> ExplainMedicalTermAsync(TermExplanationRequest request)
    {
        _logger.LogInformation("Explaining medical term: {Term} in {Language}", request.Term, request.Language);
        var response = new TermExplanationResponse { Term = request.Term };

        var termKey = request.Term.Trim();
        var lang = string.IsNullOrWhiteSpace(request.Language) ? "English" : request.Language;

        // Check local curated dictionary first
        foreach (var kvp in TermDictionary)
        {
            if (termKey.IndexOf(kvp.Key, StringComparison.OrdinalIgnoreCase) >= 0 ||
                kvp.Key.IndexOf(termKey, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                response.SimpleExplanation = lang switch
                {
                    "Tamil" => kvp.Value.Tamil,
                    "Hindi" => kvp.Value.Hindi,
                    _ => kvp.Value.English
                };
                return await Task.FromResult(response);
            }
        }

        // Fallback to LLM service if term is not in dictionary
        var dummyInfo = new ExtractedMedicalInfo { Summary = request.Context };
        var emptyKnowledge = new List<(KnowledgeEntry, double)>();
        
        string explanation = await _llmService.AnswerQuestionAsync(
            $"What does the medical term '{request.Term}' mean in simple, patient-friendly terms? Context: {request.Context}", 
            dummyInfo, 
            emptyKnowledge, 
            lang);

        response.SimpleExplanation = explanation;
        return response;
    }

    private static readonly Dictionary<string, (string English, string Tamil, string Hindi)> TermDictionary = new(StringComparer.OrdinalIgnoreCase)
    {
        ["HbA1c"] = (
            "Hemoglobin A1c measures your average blood sugar levels over the past 2 to 3 months. Normal is <5.7%, prediabetes is 5.7%-6.4%, and diabetes is ≥6.5%.",
            "எச்பிஏ1சி (HbA1c) என்பது கடந்த 2 முதல் 3 மாதங்களில் உங்கள் சராசரி இரத்த சர்க்கரை அளவைக் காட்டும் பரிசோதனையாகும். 5.7%க்கு கீழ் இருப்பது இயல்பானது.",
            "एचबीए1सी (HbA1c) पिछले 2 से 3 महीनों में आपके औसत रक्त शर्करा (ब्लड शुगर) के स्तर को दर्शाता है। 5.7% से कम सामान्य है।"
        ),
        ["eGFR"] = (
            "Estimated Glomerular Filtration Rate (eGFR) evaluates how well your kidneys are filtering waste from your blood. A normal value is 90 mL/min or higher.",
            "ஈஜிஎஃப்ஆர் (eGFR) என்பது உங்கள் சிறுநீரகங்கள் இரத்தத்திலிருந்து கழிவுகளை எவ்வளவு திறமையாக வடிகட்டுகின்றன என்பதை மதிப்பிடும் அளவீடாகும். 90க்கு மேல் இருப்பது நலம்.",
            "ईजीएफआर (eGFR) यह जांचता है कि आपके गुर्दे खून से अपशिष्ट को कितनी अच्छी तरह छान रहे हैं। 90 या अधिक सामान्य है।"
        ),
        ["Fasting Blood Sugar"] = (
            "Blood glucose level measured after not eating for at least 8 hours. Normal fasting blood sugar is 70 to 99 mg/dL. Values above 126 mg/dL indicate diabetes.",
            "உணவு அருந்தாமல் 8 மணி நேரத்திற்குப் பிறகு எடுக்கப்படும் இரத்த சர்க்கரை அளவு. 70 முதல் 99 மி.கி/டெ.லி இயல்பானது.",
            "कम से कम 8 घंटे खाली पेट रहने के बाद मापा गया ब्लड शुगर। 70 से 99 mg/dL सामान्य स्तर है।"
        ),
        ["Post Prandial"] = (
            "Blood glucose measured 2 hours after a meal. Normal for adults without diabetes is generally below 140 mg/dL.",
            "உணவு உண்ட 2 மணி நேரத்திற்குப் பிறகு எடுக்கப்படும் சர்க்கரை அளவு. 140க்கு கீழ் இருப்பது இயல்பானது.",
            "भोजन के 2 घंटे बाद मापा गया ब्लड शुगर। सामान्य तौर पर यह 140 mg/dL से कम होना चाहिए।"
        ),
        ["Total Cholesterol"] = (
            "The overall amount of cholesterol in your bloodstream. A desirable level for adults is below 200 mg/dL.",
            "உங்கள் இரத்தத்தில் உள்ள மொத்த கொழுப்பின் அளவு. 200க்கு கீழ் இருப்பது இதயத்திற்கு நல்லது.",
            "रक्त में कुल कोलेस्ट्रॉल की मात्रा। 200 mg/dL से कम स्तर उत्तम है।"
        ),
        ["LDL"] = (
            "Low-Density Lipoprotein ('bad cholesterol'). High levels cause fatty deposits in arteries, raising heart attack risk. Optimal is below 100 mg/dL.",
            "எல்டிஎல் (LDL) என்பது கெட்ட கொழுப்பு என அழைக்கப்படுகிறது. இது இதய தமனிகளில் அடைப்பை ஏற்படுத்தலாம். 100க்கு கீழ் வைத்திருப்பது நல்லது.",
            "एलडीएल (LDL) को 'खराब कोलेस्ट्रॉल' कहा जाता है। 100 से कम होना चाहिए।"
        ),
        ["HDL"] = (
            "High-Density Lipoprotein ('good cholesterol'). It removes harmful cholesterol from your blood vessels. Higher levels (>40 mg/dL for men, >50 for women) protect your heart.",
            "ஹெச்டிஎல் (HDL) என்பது நல்ல கொழுப்பு. இது இதயத்தை பாதுகாக்கிறது. 40க்கு மேல் இருப்பது அவசியம்.",
            "एचडीएल (HDL) को 'अच्छा कोलेस्ट्रॉल' कहा जाता है। यह हृदय की रक्षा करता है। 40 से अधिक होना चाहिए।"
        ),
        ["Triglycerides"] = (
            "The most common type of fat in your body, formed from excess calories. Normal is below 150 mg/dL.",
            "இரத்தத்தில் உள்ள ஒரு வகை கொழுப்பு. 150க்கு கீழ் இருப்பது இயல்பானது.",
            "रक्त में मौजूद वसा (फैट) का एक प्रकार। 150 mg/dL से कम सामान्य स्तर माना जाता है।"
        ),
        ["Creatinine"] = (
            "A normal waste product from muscle breakdown that healthy kidneys filter out. Elevated levels indicate reduced kidney filtration.",
            "தசைகளின் செயல்பாட்டினால் உருவாகி சிறுநீரகங்களால் வெளியேற்றப்படும் கழிவுப் பொருள். 0.7 - 1.3 இயல்பானது.",
            "मांसपेशियों द्वारा उत्पन्न एक अपशिष्ट पदार्थ जिसे गुर्दे बाहर निकालते हैं।"
        ),
        ["Platelet"] = (
            "Blood cells that bind together to form clots when blood vessels are damaged. Normal range is 1.5 to 4.5 Lakhs (150,000 - 450,000) per microliter.",
            "இரத்த உறைதலுக்கு உதவும் இரத்த தட்டணுக்கள். 1.5 முதல் 4.5 லட்சம் வரை இருப்பது இயல்பானது.",
            "खून का थक्का जमाने वाली रक्त कोशिकाएं। 1.5 से 4.5 लाख सामान्य संख्या है।"
        ),
        ["Hypertension"] = (
            "Persistently high blood pressure (≥130/80 mmHg), requiring lifestyle modification and medical management to prevent stroke and heart disease.",
            "உயர் இரத்த அழுத்தம் (130/80க்கு மேல்). வழக்கமான பரிசோதனை மற்றும் வாழ்க்கை முறை மாற்றம் தேவை.",
            "उच्च रक्तचाप (हाई ब्लड प्रेशर), जो 130/80 mmHg से अधिक होने पर माना जाता है।"
        ),
        ["Diabetes"] = (
            "A chronic condition affecting how your body turns food into energy, resulting in elevated blood glucose levels.",
            "உடல் சர்க்கரையை சரியாக பயன்படுத்த முடியாததால் இரத்தத்தில் சர்க்கரை அளவு அதிகரிக்கும் நாள்பட்ட நிலை.",
            "एक दीर्घकालिक स्थिति जिसमें शरीर में ब्लड शुगर का स्तर बढ़ जाता है।"
        )
    };

    public async Task<PatientTimelineResponse> GetPatientTimelineAsync(string patientId)
    {
        _logger.LogInformation("Generating timeline for patient: {PatientId}", patientId);
        var response = new PatientTimelineResponse();

        var allDocs = _orchestrator.GetAllDocuments();
        var patientDocs = allDocs
            .Where(d => string.Equals(d.ExtractedInfo.PatientName, patientId, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(d => d.UploadedAt) // Newest first
            .ToList();

        foreach (var doc in patientDocs)
        {
            var eventDesc = doc.Type switch
            {
                DocumentType.LabReport => $"Lab Report showing {doc.ExtractedInfo.LabResults.Count} results",
                DocumentType.Prescription => $"Prescribed {doc.ExtractedInfo.Medications.Count} medications for {doc.ExtractedInfo.Diagnosis}",
                DocumentType.ScanReport => $"Scan performed. Diagnosis: {doc.ExtractedInfo.Diagnosis}",
                DocumentType.DischargeSummary => $"Discharged. Summary: {doc.ExtractedInfo.Summary}",
                _ => "Medical document recorded"
            };

            response.Events.Add(new TimelineEvent
            {
                Date = doc.UploadedAt.ToString("yyyy-MM-dd"),
                Description = eventDesc,
                DocumentId = doc.Id
            });
        }

        return await Task.FromResult(response);
    }

    public async Task<QuestionResponse> ProcessVoiceQuestionAsync(Stream audioStream, string documentId, string language)
    {
        _logger.LogInformation("Processing voice question for document {DocumentId} in {Language}", documentId, language);
        
        // 1. Convert audio stream to text (Speech-to-Text)
        // In a perfect backend, this would call Azure Cognitive Services Speech API.
        // We will simulate the transcription for the architecture.
        string transcribedText = "What does my latest lab report mean for my diet?";
        _logger.LogInformation("Simulated transcription: {Transcription}", transcribedText);

        // 2. Process text question using existing Q&A logic in the Orchestrator
        var questionRequest = new QuestionRequest
        {
            DocumentId = documentId,
            Question = transcribedText,
            PreferredLanguage = language
        };

        var response = await _orchestrator.AnswerQuestionAsync(questionRequest);
        
        // At this point in a full implementation, we could also do Text-To-Speech
        // and return the audio stream URL in the response model.
        
        return response;
    }

    public async Task<DietPlanResponse> GenerateDietPlanAsync(string documentId, string language = "English")
    {
        _logger.LogInformation("Generating personalized diet plan for document: {DocumentId} in {Language}", documentId, language);
        var response = new DietPlanResponse
        {
            DocumentId = documentId,
            Language = language
        };

        var doc = _orchestrator.GetDocument(documentId);
        if (doc == null)
        {
            response.Summary = language switch
            {
                "Tamil" => "ஆவணம் கிடைக்கவில்லை. தயவுசெய்து முதலில் அறிக்கையைப் பதிவேற்றவும்.",
                "Hindi" => "दस्तावेज़ नहीं मिला। कृपया पहले रिपोर्ट अपलोड करें।",
                _ => "Document not found. Please upload a report first."
            };
            return await Task.FromResult(response);
        }

        response.PatientName = string.IsNullOrWhiteSpace(doc.ExtractedInfo.PatientName) ? "Patient" : doc.ExtractedInfo.PatientName;

        // Condition Detection
        var diagnosis = doc.ExtractedInfo.Diagnosis?.ToLowerInvariant() ?? "";
        var meds = doc.ExtractedInfo.Medications.Select(m => m.Name.ToLowerInvariant()).ToList();
        var labs = doc.ExtractedInfo.LabResults;

        bool hasDiabetes = diagnosis.Contains("diabetes") || diagnosis.Contains("sugar") ||
                           meds.Any(m => m.Contains("metformin") || m.Contains("glimi") || m.Contains("insulin")) ||
                           labs.Any(l => (l.TestName.Contains("Sugar", StringComparison.OrdinalIgnoreCase) || l.TestName.Contains("Glucose", StringComparison.OrdinalIgnoreCase) || l.TestName.Contains("HbA1c", StringComparison.OrdinalIgnoreCase)) && l.Status.Equals("HIGH", StringComparison.OrdinalIgnoreCase));

        bool hasCholesterol = diagnosis.Contains("lipid") || diagnosis.Contains("cholesterol") ||
                              meds.Any(m => m.Contains("statin") || m.Contains("atorvastatin") || m.Contains("rosuvastatin")) ||
                              labs.Any(l => (l.TestName.Contains("Cholesterol", StringComparison.OrdinalIgnoreCase) || l.TestName.Contains("LDL", StringComparison.OrdinalIgnoreCase) || l.TestName.Contains("Triglycerides", StringComparison.OrdinalIgnoreCase)) && l.Status.Equals("HIGH", StringComparison.OrdinalIgnoreCase));

        bool hasHypertension = diagnosis.Contains("hypertension") || diagnosis.Contains("bp") ||
                               meds.Any(m => m.Contains("amlodipine") || m.Contains("telmisartan") || m.Contains("losartan") || m.Contains("atenolol"));

        bool hasKidneyAlert = labs.Any(l => (l.TestName.Contains("Creatinine", StringComparison.OrdinalIgnoreCase) || l.TestName.Contains("eGFR", StringComparison.OrdinalIgnoreCase)) && (l.Status.Equals("HIGH", StringComparison.OrdinalIgnoreCase) || l.Status.Equals("LOW", StringComparison.OrdinalIgnoreCase) || l.Status.Contains("REDUCED", StringComparison.OrdinalIgnoreCase)));

        // Primary Condition Label
        var conditionList = new List<string>();
        if (hasDiabetes) conditionList.Add(language == "Tamil" ? "நீரிழிவு (இரத்த சர்க்கரை)" : language == "Hindi" ? "डायबिटीज (उच्च रक्त शर्करा)" : "Type 2 Diabetes / High Blood Sugar");
        if (hasCholesterol) conditionList.Add(language == "Tamil" ? "கொலஸ்ட்ரால் & லிப்பிட்" : language == "Hindi" ? "उच्च कोलेस्ट्रॉल / लिपिड" : "Dyslipidemia / Elevated Cholesterol");
        if (hasHypertension) conditionList.Add(language == "Tamil" ? "உயர் இரத்த அழுத்தம்" : language == "Hindi" ? "उच्च रक्तचाप (हाई बीपी)" : "Hypertension / Elevated Blood Pressure");
        if (hasKidneyAlert) conditionList.Add(language == "Tamil" ? "சிறுநீரக பாதுகாப்பு" : language == "Hindi" ? "गुर्दे का स्वास्थ्य" : "Kidney Health Monitoring");

        response.PrimaryCondition = conditionList.Count > 0 ? string.Join(" + ", conditionList) : (language == "Tamil" ? "பொதுவான முழுமையான ஊட்டச்சத்து" : language == "Hindi" ? "सामान्य स्वास्थ्य पोषण" : "General Preventive Nutrition");

        // Summary Text
        if (language == "Tamil")
        {
            response.Summary = $"உங்கள் ஆய்வக முடிவுகள் மற்றும் மருத்துவத் தேவைகளின் அடிப்படையில் தயாரிக்கப்பட்ட உணவு மற்றும் வாழ்க்கை முறை வழிகாட்டி. இது இரத்த சர்க்கரை, கொலஸ்ட்ரால் மற்றும் இரத்த அழுத்தத்தை கட்டுக்குள் வைக்க உதவும்.";
        }
        else if (language == "Hindi")
        {
            response.Summary = $"आपकी मेडिकल जांच रिपोर्ट एवं दवाओं के आधार पर तैयार की गई व्यक्तिगत आहार एवं जीवनशैली योजना। यह ब्लड शुगर, कोलेस्ट्रॉल और रक्तचाप को नियंत्रित करने में सहायक है।";
        }
        else
        {
            response.Summary = $"Evidence-grounded personalized nutrition and routine plan tailored for your active clinical markers. Designed to stabilize blood glucose, reduce cardiovascular lipid stress, and maintain vascular balance.";
        }

        // ==================== 1. FOODS TO EAT ("What should be taken") ====================
        if (language == "Tamil")
        {
            response.FoodsToEat.Add(new DietFoodCategory
            {
                CategoryName = "காய்கறிகள் & கீரைகள் (Vegetables & Greens)",
                Icon = "🥦",
                WhyItHelps = "குறைந்த கிளைசெமிக் குறியீடு மற்றும் அதிக நார்ச்சத்து இரத்த சர்க்கரையை சீராக்கும்.",
                Items = new List<string> {
                    "பாகற்காய் (இரத்த சர்க்கரை அளவை இயற்கையாக குறைக்க உதவும்)",
                    "பசலைக் கீரை, முருங்கைக் கீரை, வெந்தயக் கீரை",
                    "சுரைக்காய், பீர்க்கங்காய், வெண்டைக்காய், வெள்ளரிக்காய்",
                    "ப்ரோக்கோலி, காலிஃபிளவர் மற்றும் முட்டைக்கோஸ்"
                }
            });

            response.FoodsToEat.Add(new DietFoodCategory
            {
                CategoryName = "முழு தானியங்கள் & நார்ச்சத்து (Whole Grains)",
                Icon = "🌾",
                WhyItHelps = "கரையும் நார்ச்சத்து எல்டிஎல் (கெட்ட கொழுப்பை) குறைக்க உதவுகிறது.",
                Items = new List<string> {
                    "ரோல்டு ஓட்ஸ் மற்றும் பார்லி (பீட்டா-குளூக்கன் நிறைந்தது)",
                    "சிறுதானியங்கள் (கேழ்வரகு, தினை, குதிரைவாலி, சாமை)",
                    "கைக்குத்தல் அரிசி (Brown Rice) அல்லது சிகப்பரிசி",
                    "கோதுமை தவிடு சப்பாத்தி"
                }
            });

            response.FoodsToEat.Add(new DietFoodCategory
            {
                CategoryName = "புரதச்சத்து உணவுகள் (Healthy Proteins)",
                Icon = "🫘",
                WhyItHelps = "தசை வலிமை அளித்து இரத்தத்தில் சர்க்கரை மெதுவாக கலக்க உதவும்.",
                Items = new List<string> {
                    "பாசிப்பயறு, கொண்டைக்கடலை மற்றும் முளைகட்டிய பயறுகள்",
                    "துவரம்பருப்பு, உளுத்தம்பருப்பு மற்றும் ராஜ்மா",
                    "முட்டையின் வெள்ளைக்கரு (மஞ்சள் கரு வாரத்திற்கு 2 மட்டும்)",
                    "பனீர் (குறைந்த கொழுப்பு) மற்றும் டோஃபு"
                }
            });

            response.FoodsToEat.Add(new DietFoodCategory
            {
                CategoryName = "ஆரோக்கியமான கொழுப்புகள் & விதைகள் (Healthy Fats)",
                Icon = "🥑",
                WhyItHelps = "இதய ஆரோக்கியத்தை மேம்படுத்தி நல்ல கொழுப்பை (HDL) அதிகரிக்கும்.",
                Items = new List<string> {
                    "ஊறவைத்த பாதாம் பருப்பு (தினமும் 5-6) & அக்ரூட் (Walnut - 2)",
                    "ஆளி விதை பொடி (Flaxseeds) & சியா விதைகள்",
                    "சமையலுக்கு குறைந்த அளவு ஆலிவ் எண்ணெய் அல்லது நல்லெண்ணெய்"
                }
            });
        }
        else if (language == "Hindi")
        {
            response.FoodsToEat.Add(new DietFoodCategory
            {
                CategoryName = "हरी सब्जियां एवं फाइबर (Vegetables)",
                Icon = "🥦",
                WhyItHelps = "फाइबर ब्लड शुगर को अचानक बढ़ने से रोकता है।",
                Items = new List<string> {
                    "करेला और मेथी (इंसुलिन संवेदनशीलता बढ़ाने में सहायक)",
                    "पालक, बथुआ, मेथी पत्ता और तोरी/लौकी",
                    "खीरा, टमाटर, ब्रोकली और फूलगोभी"
                }
            });

            response.FoodsToEat.Add(new DietFoodCategory
            {
                CategoryName = "मोटे अनाज एवं दालें (Grains & Pulses)",
                Icon = "🌾",
                WhyItHelps = "एलडीएल खराब कोलेस्ट्रॉल को घटाने में मददगार।",
                Items = new List<string> {
                    "ओट्स, जौ का दलिया और मल्टीग्रेन आटा",
                    "मूंग दाल, चना दाल, राजमा और अंकुरित अनाज",
                    "ब्राउन राइस सीमित मात्रा में"
                }
            });

            response.FoodsToEat.Add(new DietFoodCategory
            {
                CategoryName = "स्वस्थ वसा एवं मेवे (Healthy Fats & Nuts)",
                Icon = "🥑",
                WhyItHelps = "हृदय के लिए उत्तम एचडीएल अच्छा कोलेस्ट्रॉल बढ़ाता है।",
                Items = new List<string> {
                    "भीगे हुए बादाम (4-5) और अखरोट (2)",
                    "अलसी के बीज (Flaxseeds) और चिया सीड्स",
                    "सरसों का तेल या जैतून का तेल सीमित मात्रा में"
                }
            });
        }
        else
        {
            response.FoodsToEat.Add(new DietFoodCategory
            {
                CategoryName = "Low-GI Vegetables & Greens",
                Icon = "🥦",
                WhyItHelps = "Slows carbohydrate absorption, preventing glycemic spikes and providing essential micronutrients.",
                Items = new List<string> {
                    "Bitter gourd (Karela) - stimulates natural insulin action",
                    "Leafy greens (Spinach, Fenugreek/Methi leaves, Kale)",
                    "Cruciferous vegetables (Broccoli, Cauliflower, Cabbage)",
                    "Water-rich vegetables (Cucumber, Bottle gourd, Ridge gourd, Zucchini)"
                }
            });

            response.FoodsToEat.Add(new DietFoodCategory
            {
                CategoryName = "Whole Grains & Soluble Fiber",
                Icon = "🌾",
                WhyItHelps = "Contains Beta-Glucans that actively reduce LDL cholesterol and lower post-prandial blood sugar.",
                Items = new List<string> {
                    "Rolled oats and steel-cut oats",
                    "Millets (Finger millet/Ragi, Foxtail, Pearl millet)",
                    "Barley (Jau) and whole wheat multigrain phulkas",
                    "Brown rice or Red rice in controlled portion (1 small cup)"
                }
            });

            response.FoodsToEat.Add(new DietFoodCategory
            {
                CategoryName = "Lean Proteins & Pulses",
                Icon = "🫘",
                WhyItHelps = "Sustains satiety, preserves lean muscle, and stabilizes insulin response across meals.",
                Items = new List<string> {
                    "Sprouted moong beans, boiled chickpeas, and lentils (Dal)",
                    "Egg whites (boiled/poached; limit yolk to 2 per week)",
                    "Low-fat paneer, Greek yogurt, or tofu",
                    "Grilled fish rich in Omega-3 (Salmon, Mackerel, Sardines)"
                }
            });

            response.FoodsToEat.Add(new DietFoodCategory
            {
                CategoryName = "Heart-Healthy Fats & Seeds",
                Icon = "🥑",
                WhyItHelps = "Rich in Monounsaturated Fatty Acids (MUFA) and Omega-3 to raise cardioprotective HDL.",
                Items = new List<string> {
                    "Soaked almonds (5-6 daily) and walnuts (2 halves daily)",
                    "Ground flaxseed powder (1 tbsp daily) and chia seeds",
                    "Cold-pressed virgin olive oil or mustard oil (measured: 2-3 tsp/day)"
                }
            });
        }

        // ==================== 2. FOODS TO AVOID ("What should NOT eat") ====================
        if (language == "Tamil")
        {
            response.FoodsToAvoid.Add(new DietFoodCategory
            {
                CategoryName = "சர்க்கரை & சுத்திகரிக்கப்பட்ட கார்போஹைட்ரேட்",
                Icon = "🚫",
                WhyItHelps = "இரத்த சர்க்கரையை மிக வேகமாக அதிகரிக்கும்.",
                Items = new List<string> {
                    "வெள்ளை சர்க்கரை, இனிப்புகள், பாயாசம், கேக், சாக்லேட்",
                    "மைதா உணவுகள் (பரோட்டா, வெள்ளை ரொட்டி, பீட்சா)",
                    "குளிர்பானங்கள், பாக்கெட் பழச்சாறுகள் மற்றும் சோடா",
                    "அதிக இனிப்பு பழங்கள் (பழுத்த மாம்பழம், சப்போட்டா, திராட்சை - தவிர்ப்பது நலம்)"
                }
            });

            response.FoodsToAvoid.Add(new DietFoodCategory
            {
                CategoryName = "கெட்ட கொழுப்புகள் & வறுத்த உணவுகள்",
                Icon = "🍟",
                WhyItHelps = "கொலஸ்ட்ரால் மற்றும் இதய அடைப்பு அபாயத்தை அதிகரிக்கும்.",
                Items = new List<string> {
                    "எண்ணெயில் பொரித்த உணவுகள் (பஜ்ஜி, போண்டா, சமோசா, சிப்ஸ்)",
                    "வனஸ்பதி, டால்டா, மறுசுழற்சி செய்யப்பட்ட சமையல் எண்ணெய்",
                    "சிவப்பு இறைச்சி (மட்டன், மாட்டிறைச்சி) மற்றும் பதப்படுத்தப்பட்ட இறைச்சி",
                    "அதிக கொழுப்புள்ள பால் பொருட்கள் மற்றும் வெண்ணெய்"
                }
            });

            response.FoodsToAvoid.Add(new DietFoodCategory
            {
                CategoryName = "அதிக உப்பு & பதப்படுத்தப்பட்ட உணவுகள்",
                Icon = "🧂",
                WhyItHelps = "இரத்த அழுத்தத்தை (BP) உடனடியாக அதிகரிக்கச் செய்யும்.",
                Items = new List<string> {
                    "ஊறுகாய் (Pickles) மற்றும் உப்புக்கண்டம்",
                    "அப்பளம் மற்றும் வடகம்",
                    "பாக்கெட் சூப்கள், நூடுல்ஸ் மற்றும் துரித உணவுகள்",
                    "உணவில் கூடுதல் உப்பு தூவுவதைத் தவிர்க்கவும்"
                }
            });
        }
        else if (language == "Hindi")
        {
            response.FoodsToAvoid.Add(new DietFoodCategory
            {
                CategoryName = "चीनी एवं मैदे से बनी वस्तुएं",
                Icon = "🚫",
                WhyItHelps = "ब्लड शुगर को तेजी से बढ़ाता है।",
                Items = new List<string> {
                    "सफेद चीनी, मिठाइयां, हलवा, कोल्ड ड्रिंक्स",
                    "मैदा, भटूरे, समोसे, सफेद ब्रेड",
                    "अधिक मीठे फल (पके आम, चीकू, अंगूर सीमित करें)"
                }
            });

            response.FoodsToAvoid.Add(new DietFoodCategory
            {
                CategoryName = "तले-भुने एवं वसायुक्त भोजन",
                Icon = "🍟",
                WhyItHelps = "कोलेस्ट्रॉल और हृदय संबंधी जोखिम बढ़ाता है।",
                Items = new List<string> {
                    "पकोड़े, पूरी, चिप्स और नमकीन",
                    "डालडा, वनस्पति घी और बार-बार गर्म किया गया तेल",
                    "लाल मांस (मटन) और प्रोसेस्ड फूड"
                }
            });

            response.FoodsToAvoid.Add(new DietFoodCategory
            {
                CategoryName = "अधिक नमक एवं प्रिजर्वेटिव्स",
                Icon = "🧂",
                WhyItHelps = "रक्तचाप (हाई बीपी) को बढ़ाता है।",
                Items = new List<string> {
                    "अचार, पापड़ और चिप्स",
                    "ऊपर से कच्चा नमक छिड़कना पूरी तरह बंद करें"
                }
            });
        }
        else
        {
            response.FoodsToAvoid.Add(new DietFoodCategory
            {
                CategoryName = "Refined Sugars & Simple Carbohydrates",
                Icon = "🚫",
                WhyItHelps = "Causes sharp insulin spikes and accelerates visceral fat accumulation.",
                Items = new List<string> {
                    "Table sugar, sweets, desserts, pastries, and ice creams",
                    "Refined white flour (Maida, white bread, naan, parottas)",
                    "Sugar-sweetened beverages, commercial fruit juices, energy drinks",
                    "High-glycemic fruits in excess (very ripe mangoes, sapota/chiku, grapes)"
                }
            });

            response.FoodsToAvoid.Add(new DietFoodCategory
            {
                CategoryName = "Trans-Fats & Saturated Lipid Sources",
                Icon = "🍟",
                WhyItHelps = "Directly oxidizes LDL cholesterol and accelerates arterial plaque formation.",
                Items = new List<string> {
                    "Deep-fried items (Samosas, pakoras, french fries, bajjis)",
                    "Vanaspati, hydrogenated vegetable fats, repeatedly reused frying oil",
                    "Processed meats (sausages, bacon) and fatty red meats (mutton)",
                    "Bakery items made with palm oil and shortening"
                }
            });

            response.FoodsToAvoid.Add(new DietFoodCategory
            {
                CategoryName = "Excess Sodium & Processed Foods",
                Icon = "🧂",
                WhyItHelps = "Sodium causes fluid retention and direct vasoconstriction, driving hypertension.",
                Items = new List<string> {
                    "Traditional pickles (high salt and oil content)",
                    "Papads, salted crackers, potato crisps, and salted nuts",
                    "Canned broths, instant noodles, soy sauce, and processed cheeses",
                    "Adding raw table salt on top of salads or cooked meals"
                }
            });
        }

        // ==================== 3. DAILY MEAL TIMETABLE ("Which time what should eat") ====================
        string metfTiming = hasDiabetes ? (language == "Tamil" ? "💊 மெட்பார்மின் மாத்திரையை உணவுடன் அல்லது உணவுக்குப் பின் உட்கொள்ளவும்." : language == "Hindi" ? "💊 मेटफॉर्मिन दवा भोजन के तुरंत बाद लें।" : "💊 Take Tab Metformin with or immediately after food.") : "";
        string statTiming = hasCholesterol ? (language == "Tamil" ? "💊 அடோர்வாஸ்டாடின் (Atorvastatin) மாத்திரையை இரவு படுக்கைக்கு முன் தவறாமல் உட்கொள்ளவும்." : language == "Hindi" ? "💊 कोलेस्ट्रॉल की दवा (Atorvastatin) रात को सोने से पहले लें।" : "💊 Take Tab Atorvastatin consistently at bedtime as prescribed.") : "";

        if (language == "Tamil")
        {
            response.DailySchedule.Add(new MealScheduleItem
            {
                TimeSlot = "காலை 06:30 - 07:00",
                MealName = "அதிகாலை பானம் (Early Morning)",
                Icon = "🌅",
                RecommendedOptions = new List<string> {
                    "1 டம்ளர் வெதுவெதுப்பான நீர் + இரவில் ஊறவைத்த வெந்தய நீர் (Methi water)",
                    "4-5 ஊறவைத்து தோல் நீக்கிய பாதாம் பருப்பு & 1 அக்ரூட் (Walnut)"
                },
                PortionGuidance = "சர்க்கரை சேர்க்காத வெந்தய நீர் இன்சுலின் செயல்பாட்டை ஊக்குவிக்கும்.",
                MedicationRelation = "தைராய்டு மாத்திரை இருந்தால் வெறும் வயிற்றில் எடுத்து 45 நிமிடம் இடைவெளி விடவும்."
            });

            response.DailySchedule.Add(new MealScheduleItem
            {
                TimeSlot = "காலை 08:00 - 08:30",
                MealName = "காலை உணவு (Breakfast)",
                Icon = "🥣",
                RecommendedOptions = new List<string> {
                    "காய்கறி ஓட்ஸ் / உடைந்த கோதுமை (சம்பா) உப்புமா",
                    "2 இட்லி அல்லது 1 தோசை + காய்கறி சாம்பார் & புதினா சட்னி (தேங்காய் சட்னி தவிர்க்கவும்)",
                    "முட்டையின் வெள்ளைக்கரு ஆம்லெட் காய்கறிகளுடன்"
                },
                PortionGuidance = "மிதமான அளவு, நார்ச்சத்து அதிகம் கொண்ட காலை உணவு.",
                MedicationRelation = metfTiming
            });

            response.DailySchedule.Add(new MealScheduleItem
            {
                TimeSlot = "காலை 11:00 - 11:30",
                MealName = "இடைவேளை சிற்றுண்டி (Mid-Morning)",
                Icon = "🍏",
                RecommendedOptions = new List<string> {
                    "1 சிறிய கொய்யாப்பழம் (Guava) அல்லது பச்சை ஆப்பிள் அல்லது பப்பாளி",
                    "சீரகம், கொத்தமல்லி சேர்த்த நீர் மோர் (Neer Mor) உப்பு குறைவாக"
                },
                PortionGuidance = "1 சிறிய கிண்ணம் பழம் மட்டும். பழச்சாறாக குடிக்க வேண்டாம்.",
                MedicationRelation = "சர்க்கரை அளவு திடீரென குறைவதை (Hypoglycemia) தடுக்கும்."
            });

            response.DailySchedule.Add(new MealScheduleItem
            {
                TimeSlot = "மதியம் 01:00 - 01:30",
                MealName = "மதிய உணவு (Lunch - தட்டு முறை)",
                Icon = "🍛",
                RecommendedOptions = new List<string> {
                    "பாதி தட்டு: வெள்ளரி, தக்காளி சாலட் + வேகவைத்த காய்கறி பொரியல் (பீன்ஸ், கீரை, முட்டைக்கோஸ்)",
                    "கால் தட்டு: 1-2 கோதுமை ரொட்டி அல்லது 1 சிறிய கப் கைக்குத்தல் அரிசி",
                    "கால் தட்டு: 1 கப் பருப்பு சாம்பார் / முளைகட்டிய பயறு / மீன் குழம்பு",
                    "1 சிறிய கப் கெட்டித் தயிர் (கொழுப்பு நீக்கியது)"
                },
                PortionGuidance = "காய்கறிகள் 50%, தானியம் 25%, புரதம் 25% என்ற விகிதத்தில் உண்ணவும்.",
                MedicationRelation = "மதிய உணவுக்குப் பின் 15 நிமிடம் நிதானமாக நடைப்பயிற்சி செய்யவும்."
            });

            response.DailySchedule.Add(new MealScheduleItem
            {
                TimeSlot = "மாலை 04:30 - 05:00",
                MealName = "மாலை சிற்றுண்டி (Evening Snack)",
                Icon = "🍵",
                RecommendedOptions = new List<string> {
                    "1 கப் கிரீன் டீ அல்லது பால் இல்லாத லெமன் டீ (சர்க்கரை சேர்க்காமல்)",
                    "1 கைப்பிடி வறுத்த கொண்டைக்கடலை அல்லது வேகவைத்த சுண்டல்"
                },
                PortionGuidance = "எண்ணெயில் வறுத்த நொறுக்குத்தீனிகளை முற்றிலும் தவிர்க்கவும்.",
                MedicationRelation = "நீண்ட நேரம் பட்டினி கிடப்பதைத் தவிர்க்கவும்."
            });

            response.DailySchedule.Add(new MealScheduleItem
            {
                TimeSlot = "இரவு 07:30 - 08:00",
                MealName = "இரவு உணவு (Light Dinner)",
                Icon = "🍲",
                RecommendedOptions = new List<string> {
                    "சூடான காய்கறி சூப் (கார்ன்ஃப்ளவர் இல்லாமல்)",
                    "1 அல்லது 2 சப்பாத்தி + பருப்பு அல்லது பனீர்/டோஃபு கிரேவி",
                    "சிறுதானிய கஞ்சி அல்லது காய்கறி அடை"
                },
                PortionGuidance = "படுக்கைக்கு குறைந்தது 2 முதல் 3 மணி நேரத்திற்கு முன் சாப்பிட வேண்டும். கார்போஹைட்ரேட் குறைவாக இருக்க வேண்டும்.",
                MedicationRelation = "இரவு உணவிற்குப் பின் கனமான உணவுகளைத் தவிர்க்கவும்."
            });

            response.DailySchedule.Add(new MealScheduleItem
            {
                TimeSlot = "இரவு 09:30 - 10:00",
                MealName = "தூங்கும் முன் (Bedtime Routine)",
                Icon = "🌙",
                RecommendedOptions = new List<string> {
                    "1 டம்ளர் வெதுவெதுப்பான நீர் அல்லது கொழுப்பு நீக்கிய மஞ்சள் பால் (சர்க்கரை இன்றி)"
                },
                PortionGuidance = "1 சிறிய டம்ளர் (100 மி.லி) மட்டும்.",
                MedicationRelation = statTiming
            });
        }
        else if (language == "Hindi")
        {
            response.DailySchedule.Add(new MealScheduleItem
            {
                TimeSlot = "प्रातः 06:30 - 07:00",
                MealName = "सुबह की शुरुआत (Early Morning)",
                Icon = "🌅",
                RecommendedOptions = new List<string> {
                    "1 गिलास गुनगुना पानी + रात का भीगा मेथी दाना पानी",
                    "4-5 भीगे बादाम और 1 अखरोट"
                },
                PortionGuidance = "खाली पेट मेथी का पानी शुगर नियंत्रण में बहुत गुणकारी है।",
                MedicationRelation = "थायरॉइड की दवा हो तो इसी समय खाली पेट लें।"
            });

            response.DailySchedule.Add(new MealScheduleItem
            {
                TimeSlot = "सुबह 08:00 - 08:30",
                MealName = "नाश्ता (Breakfast)",
                Icon = "🥣",
                RecommendedOptions = new List<string> {
                    "वेजिटेबल ओट्स / दलिया हरी सब्जियों के साथ",
                    "मूंग दाल का चीला या 2 उबले अंडे (सफेद भाग)",
                    "बिना चीनी की ग्रीन टी"
                },
                PortionGuidance = "संतुलित और फाइबर युक्त नाश्ता।",
                MedicationRelation = metfTiming
            });

            response.DailySchedule.Add(new MealScheduleItem
            {
                TimeSlot = "दोपहर 01:00 - 01:30",
                MealName = "दोपहर का भोजन (Lunch)",
                Icon = "🍛",
                RecommendedOptions = new List<string> {
                    "आधा प्लेट: खीरा, ककड़ी, टमाटर सलाद + हरी पत्तेदार सब्जी",
                    "एक-चौथाई प्लेट: 1-2 मल्टीग्रेन रोटी या सीमित ब्राउन राइस",
                    "एक-चौथाई प्लेट: 1 कटोरी दाल या अंकुरित चना",
                    "1 कटोरी ताजा दही (कम वसा)"
                },
                PortionGuidance = "संतुलित थाली नियम अपनाएं।",
                MedicationRelation = "भोजन के 15 मिनट बाद टहलें।"
            });

            response.DailySchedule.Add(new MealScheduleItem
            {
                TimeSlot = "शाम 07:30 - 08:00",
                MealName = "हल्का रात का भोजन (Dinner)",
                Icon = "🍲",
                RecommendedOptions = new List<string> {
                    "वेजिटेबल सूप + 1-2 पतली फुलका रोटी",
                    "लौकी/तोरई/पालक की हल्की सब्जी और दाल"
                },
                PortionGuidance = "सोने से 2.5-3 घंटे पहले खाएं। रात में भारी भोजन न करें।",
                MedicationRelation = statTiming
            });
        }
        else
        {
            response.DailySchedule.Add(new MealScheduleItem
            {
                TimeSlot = "06:30 AM - 07:00 AM",
                MealName = "Early Morning Kickstart",
                Icon = "🌅",
                RecommendedOptions = new List<string> {
                    "1 glass warm water with overnight soaked Fenugreek (Methi) seeds",
                    "4-5 soaked almonds (skin removed) and 1 whole walnut"
                },
                PortionGuidance = "Fenugreek galactomannan slows glucose absorption; nuts provide healthy cardioprotective fats.",
                MedicationRelation = "If on empty-stomach thyroid meds (e.g. Levothyroxine), take 45 mins before this drink."
            });

            response.DailySchedule.Add(new MealScheduleItem
            {
                TimeSlot = "08:00 AM - 08:30 AM",
                MealName = "Nutrient-Dense Breakfast",
                Icon = "🥣",
                RecommendedOptions = new List<string> {
                    "Vegetable rolled oats or broken wheat (Dalia) upma with carrots & beans",
                    "2 steamed Idlis with vegetable sambar & mint/coriander chutney (avoid coconut chutney)",
                    "2 egg whites scrambled with spinach & tomatoes on 1 slice whole-wheat toast",
                    "1 cup unsweetened green tea"
                },
                PortionGuidance = "Target 15-20g protein and >6g dietary fiber to prevent post-breakfast spikes.",
                MedicationRelation = metfTiming
            });

            response.DailySchedule.Add(new MealScheduleItem
            {
                TimeSlot = "11:00 AM - 11:30 AM",
                MealName = "Mid-Morning Bridge",
                Icon = "🍏",
                RecommendedOptions = new List<string> {
                    "1 small low-GI fruit: fresh guava, green apple, or small bowl of papaya",
                    "Fresh buttermilk (Chaas / Neer Mor) seasoned with roasted cumin and mint (no added salt)"
                },
                PortionGuidance = "Eat whole fruit with edible peel rather than extracted juice.",
                MedicationRelation = "Prevents prolonged fasting and counteracts midday energy dips."
            });

            response.DailySchedule.Add(new MealScheduleItem
            {
                TimeSlot = "01:00 PM - 01:30 PM",
                MealName = "Balanced Plate Method Lunch",
                Icon = "🍛",
                RecommendedOptions = new List<string> {
                    "50% Plate: Large fresh cucumber-tomato salad + stir-fried green vegetables (beans, cabbage, spinach)",
                    "25% Plate: 1-2 multigrain phulkas (wheat+jowar/oats) or 1 small cup brown rice/millets",
                    "25% Plate: 1 bowl yellow dal, rajma, sprouted beans, or grilled fish/tofu",
                    "1 small cup skimmed probiotic curd"
                },
                PortionGuidance = "Strict adherence to the 50/25/25 plate distribution keeps post-prandial glycemic load low.",
                MedicationRelation = "Take a 10-15 minute casual stroll 20 mins post-lunch to assist glucose clearance."
            });

            response.DailySchedule.Add(new MealScheduleItem
            {
                TimeSlot = "04:30 PM - 05:00 PM",
                MealName = "Evening Refreshment",
                Icon = "🍵",
                RecommendedOptions = new List<string> {
                    "1 cup green tea, chamomile tea, or black coffee (zero sugar)",
                    "1 small fist of roasted chana (Bengal gram) or roasted makhana (fox nuts)"
                },
                PortionGuidance = "Avoid bakery biscuits, rusks, or deep-fried snacks.",
                MedicationRelation = "Ensures steady metabolic rate ahead of dinner."
            });

            response.DailySchedule.Add(new MealScheduleItem
            {
                TimeSlot = "07:30 PM - 08:00 PM",
                MealName = "Early & Light Dinner",
                Icon = "🍲",
                RecommendedOptions = new List<string> {
                    "Clear warm vegetable soup with pepper and garlic",
                    "1-2 whole wheat phulkas with boiled dal / grilled paneer / boiled egg whites",
                    "Steamed vegetable bowl (bottle gourd, ridge gourd, zucchini)"
                },
                PortionGuidance = "Complete dinner at least 2.5 to 3 hours before sleep. Lowest carb intake of the day.",
                MedicationRelation = "Avoid heavy fats that delay gastric emptying and disrupt restorative sleep."
            });

            response.DailySchedule.Add(new MealScheduleItem
            {
                TimeSlot = "09:30 PM - 10:00 PM",
                MealName = "Bedtime Routine",
                Icon = "🌙",
                RecommendedOptions = new List<string> {
                    "1 cup warm skimmed milk with a pinch of turmeric and cinnamon powder OR warm water"
                },
                PortionGuidance = "100-150 mL only.",
                MedicationRelation = statTiming
            });
        }

        // ==================== 4. WHAT SHOULD DO ("Lifestyle Actions") ====================
        if (language == "Tamil")
        {
            response.ActionsToDo.Add(new LifestyleActionItem
            {
                Title = "தினசரி நடைப்பயிற்சி (Brisk Walking)",
                Icon = "🚶",
                Description = "தினமும் குறைந்தது 30-40 நிமிடங்கள் சுறுசுறுப்பான நடைப்பயிற்சி மேற்கொள்ளவும். உணவுக்குப் பின் 15 நிமிடம் நடப்பது சர்க்கரை உயர்வை தடுக்கும்.",
                Target = "தினமும் 30-40 நிமிடம் (வாரத்தில் 5 நாட்கள்)"
            });

            response.ActionsToDo.Add(new LifestyleActionItem
            {
                Title = "போதுமான குடிநீர் அருந்துதல் (Hydration)",
                Icon = "💧",
                Description = "நாள் முழுவதும் சீரான இடைவெளியில் சுத்தமான நீர் அருந்தவும். இது சிறுநீரகங்கள் கழிவுகளை அகற்றவும், இரத்த அழுத்தத்தை சீராக்கவும் உதவும்.",
                Target = "தினமும் 2.5 முதல் 3 லிட்டர்"
            });

            response.ActionsToDo.Add(new LifestyleActionItem
            {
                Title = "உணவு நேர இடைவெளி விதி (No Meal Skipping)",
                Icon = "⏰",
                Description = "உணவைத் தவிர்க்காதீர்கள். ஒவ்வொரு 3 முதல் 4 மணி நேரத்திற்கும் சிறிய சத்தான உணவு உண்பது வளர்சிதை மாற்றத்தை சீராக வைத்திருக்கும்.",
                Target = "3-4 மணி நேர இடைவெளி"
            });

            response.ActionsToDo.Add(new LifestyleActionItem
            {
                Title = "தவறாமல் மாத்திரை உட்கொள்ளுதல் (Medication Adherence)",
                Icon = "💊",
                Description = "மருத்துவர் பரிந்துரைத்த மருந்துகளை குறிப்பிட்ட நேரத்தில் தவறாமல் உட்கொள்ளவும். சர்க்கரை மற்றும் கொலஸ்ட்ரால் மாத்திரைகளை நிறுத்தக்கூடாது.",
                Target = "100% நேரப்படி உட்கொள்ளல்"
            });

            response.ActionsToDo.Add(new LifestyleActionItem
            {
                Title = "முறையான கண்காணிப்பு (Self-Monitoring)",
                Icon = "🩺",
                Description = "இரத்த சர்க்கரை அளவை வாரத்திற்கு ஒரு முறை மற்றும் இரத்த அழுத்தத்தை மாதமிருமுறை சோதித்து குறித்து வைக்கவும்.",
                Target = "மாதாந்திர பதிவு"
            });
        }
        else if (language == "Hindi")
        {
            response.ActionsToDo.Add(new LifestyleActionItem
            {
                Title = "दैनिक पैदल चलना (Brisk Walking)",
                Icon = "🚶",
                Description = "प्रतिदिन 30-40 मिनट तेज चाल से टहलें। भोजन के तुरंत बाद लेटने के बजाय 15 मिनट धीरे-धीरे टहलें।",
                Target = "रोजाना 30-40 मिनट"
            });

            response.ActionsToDo.Add(new LifestyleActionItem
            {
                Title = "भरपूर पानी पिएं (Hydration)",
                Icon = "💧",
                Description = "दिनभर में पर्याप्त पानी पिएं जिससे टॉक्सिन्स बाहर निकलें और गुर्दे स्वस्थ रहें।",
                Target = "2.5 से 3 लीटर प्रतिदिन"
            });

            response.ActionsToDo.Add(new LifestyleActionItem
            {
                Title = "दवाइयों का नियमित सेवन",
                Icon = "💊",
                Description = "चिकित्सक द्वारा दी गई दवाओं को समय पर लें। बिना परामर्श के खुराक न बदलें।",
                Target = "समय पर नियमित सेवन"
            });
        }
        else
        {
            response.ActionsToDo.Add(new LifestyleActionItem
            {
                Title = "Daily Brisk Walking & Post-Meal Strolls",
                Icon = "🚶",
                Description = "Engage in 30-45 minutes of moderate aerobic walking 5 days/week. Crucially, take a light 10-15 minute walk after lunch and dinner to stimulate GLUT4 glucose transporters without insulin dependency.",
                Target = "30-45 mins daily (150 mins/week)"
            });

            response.ActionsToDo.Add(new LifestyleActionItem
            {
                Title = "Optimal Daily Hydration",
                Icon = "💧",
                Description = "Maintain steady water intake between meals to assist renal filtration and blood viscosity. Avoid large gulps of water during meals.",
                Target = "2.5 to 3.0 Liters daily"
            });

            response.ActionsToDo.Add(new LifestyleActionItem
            {
                Title = "Meal Timing Consistency (Never Skip Meals)",
                Icon = "⏰",
                Description = "Maintain consistent 3 to 4-hour eating intervals. Skipping meals triggers liver gluconeogenesis and leads to severe rebound glycemic spikes at subsequent meals.",
                Target = "Consistent 3-4 hr intervals"
            });

            response.ActionsToDo.Add(new LifestyleActionItem
            {
                Title = "Medication Synchronization",
                Icon = "💊",
                Description = "Align prescription medicines with meals as directed (e.g., Metformin with food to protect gastric lining; Statins at bedtime when hepatic cholesterol synthesis peaks).",
                Target = "100% Timely compliance"
            });

            response.ActionsToDo.Add(new LifestyleActionItem
            {
                Title = "Sleep Hygiene & Stress Control",
                Icon = "😴",
                Description = "Aim for 7-8 hours of uninterrupted nocturnal sleep. Chronic sleep deprivation and elevated cortisol directly trigger insulin resistance and hypertensive spikes.",
                Target = "7-8 hours restful sleep"
            });
        }

        // Clinical Precautions
        if (language == "Tamil")
        {
            response.ClinicalPrecautions.Add("மருத்துவ எச்சரிக்கை: இந்த உணவு முறை வழிகாட்டி தகவல் நோக்கத்திற்காக மட்டுமே. உங்கள் மருத்துவர் அல்லது அங்கீகரிக்கப்பட்ட உணவியல் நிபுணரின் ஆலோசனையின்றி மருந்துகளை மாற்றவோ நிறுத்தவோ வேண்டாம்.");
            response.ClinicalPrecautions.Add("தலைசுற்றல், அதிக வியர்வை, நடுக்கம் போன்ற குறைந்த சர்க்கரை (Hypoglycemia) அறிகுறிகள் தெரிந்தால் உடனே சிறிதளவு இனிப்பு அல்லது பழச்சாறு உட்கொண்டு மருத்துவரை அணுகவும்.");
        }
        else if (language == "Hindi")
        {
            response.ClinicalPrecautions.Add("चिकित्सीय चेतावनी: यह आहार योजना केवल सूचनात्मक मार्गदर्शन के लिए है। चिकित्सक के परामर्श के बिना अपनी दवाएं कभी बंद न करें।");
        }
        else
        {
            response.ClinicalPrecautions.Add("Clinical Advisory: This nutrition plan is for informational and educational purposes. Do not discontinue or adjust prescribed dosages without explicit consultation with your physician.");
            response.ClinicalPrecautions.Add("Hypoglycemia Caution: If you experience shakiness, cold sweating, confusion, or dizziness, immediately check blood glucose and consume 15g fast-acting carbohydrate (e.g. half glass juice), then seek medical advice.");
        }

        return await Task.FromResult(response);
    }
}

