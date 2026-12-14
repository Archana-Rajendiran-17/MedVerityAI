using MedVerityAI.Api.Models;

namespace MedVerityAI.Api.Services;

/// <summary>
/// Service responsible for processing uploaded documents and extracting text via OCR.
/// Uses Tesseract OCR for image-based documents and direct text extraction for text files.
/// </summary>
public class DocumentProcessingService
{
    private readonly ILogger<DocumentProcessingService> _logger;

    public DocumentProcessingService(ILogger<DocumentProcessingService> logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Processes an uploaded file and extracts text content.
    /// For images: uses Tesseract OCR. For text: reads directly.
    /// </summary>
    public async Task<MedicalDocument> ProcessDocumentAsync(Stream fileStream, string fileName)
    {
        _logger.LogInformation("Processing document: {FileName}", fileName);

        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        string rawText;

        if (IsImageFile(extension))
        {
            rawText = await ExtractTextFromImageAsync(fileStream, fileName);
        }
        else if (extension == ".txt")
        {
            using var reader = new StreamReader(fileStream);
            rawText = await reader.ReadToEndAsync();
        }
        else
        {
            // For PDF and other formats, use simulated OCR extraction for demonstration
            rawText = await SimulateOcrExtractionAsync(fileStream, fileName);
        }

        var docType = ClassifyDocument(rawText, fileName);
        var extractedInfo = ExtractMedicalInfo(rawText, docType);

        var document = new MedicalDocument
        {
            FileName = fileName,
            Type = docType,
            RawText = rawText,
            ExtractedInfo = extractedInfo
        };

        _logger.LogInformation("Document processed. Type: {Type}, Text Length: {Length}",
            docType, rawText.Length);

        return document;
    }

    /// <summary>
    /// Extracts text from an image file using Tesseract OCR.
    /// Falls back to simulated extraction if Tesseract is not available.
    /// </summary>
    private async Task<string> ExtractTextFromImageAsync(Stream imageStream, string fileName)
    {
        try
        {
            // Attempt Tesseract OCR
            var tessDataPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tessdata");

            if (Directory.Exists(tessDataPath))
            {
                using var memStream = new MemoryStream();
                await imageStream.CopyToAsync(memStream);
                memStream.Position = 0;

                using var engine = new Tesseract.TesseractEngine(tessDataPath, "eng", Tesseract.EngineMode.Default);
                using var img = Tesseract.Pix.LoadFromMemory(memStream.ToArray());
                using var page = engine.Process(img);

                var text = page.GetText();
                _logger.LogInformation("OCR extracted {Length} characters from {File}", text.Length, fileName);
                return text;
            }
            else
            {
                _logger.LogWarning("Tesseract tessdata not found at {Path}. Using simulated OCR.", tessDataPath);
                return await SimulateOcrExtractionAsync(imageStream, fileName);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Tesseract OCR failed for {File}. Using simulated extraction.", fileName);
            return await SimulateOcrExtractionAsync(imageStream, fileName);
        }
    }

    /// <summary>
    /// Simulates OCR extraction when Tesseract is not available.
    /// Returns a realistic sample based on detected document type from filename.
    /// </summary>
    private Task<string> SimulateOcrExtractionAsync(Stream _, string fileName)
    {
        var lowerName = fileName.ToLowerInvariant();
        string simulatedText;

        if (lowerName.Contains("prescription") || lowerName.Contains("rx"))
        {
            simulatedText = @"
CITY GENERAL HOSPITAL
Dr. Priya Sharma, MD - Internal Medicine
Registration No: MCI-45678

Date: 2024-12-15
Patient: Rajesh Kumar, Age: 52, Male

PRESCRIPTION

Diagnosis: Type 2 Diabetes Mellitus with Hypertension

Rx:
1. Tab. Metformin 500mg - 1-0-1 (after meals) x 30 days
2. Tab. Amlodipine 5mg - 0-0-1 (after dinner) x 30 days
3. Tab. Atorvastatin 10mg - 0-0-1 (at bedtime) x 30 days
4. Tab. Aspirin 75mg - 0-1-0 (after lunch) x 30 days

Advice:
- Low salt, low sugar diet
- Regular walking 30 minutes daily
- Monitor blood sugar weekly
- Follow up after 1 month

Dr. Priya Sharma
Signature & Seal";
        }
        else if (lowerName.Contains("lab") || lowerName.Contains("blood") || lowerName.Contains("test"))
        {
            simulatedText = @"
PATHOLOGY LABORATORY REPORT
Apollo Diagnostics Center
NABL Accredited

Patient: Rajesh Kumar, Age: 52/M
Ref. Dr: Dr. Priya Sharma
Date: 2024-12-10
Sample ID: LAB-2024-89234

COMPLETE BLOOD COUNT (CBC)
Hemoglobin: 13.2 g/dL (Ref: 13.0-17.0) - NORMAL
WBC Count: 8,500 /cumm (Ref: 4,000-11,000) - NORMAL
Platelet Count: 2.5 Lakhs/cumm (Ref: 1.5-4.0) - NORMAL
RBC Count: 4.8 Million/cumm (Ref: 4.5-5.5) - NORMAL

BLOOD SUGAR
Fasting Blood Sugar: 156 mg/dL (Ref: 70-100) - HIGH
Post Prandial Blood Sugar: 245 mg/dL (Ref: <140) - HIGH
HbA1c: 8.2% (Ref: <5.7) - HIGH

LIPID PROFILE
Total Cholesterol: 242 mg/dL (Ref: <200) - HIGH
LDL Cholesterol: 165 mg/dL (Ref: <100) - HIGH
HDL Cholesterol: 38 mg/dL (Ref: >40) - LOW
Triglycerides: 195 mg/dL (Ref: <150) - HIGH

KIDNEY FUNCTION TEST
Blood Urea: 32 mg/dL (Ref: 15-40) - NORMAL
Serum Creatinine: 1.1 mg/dL (Ref: 0.7-1.3) - NORMAL
eGFR: 78 mL/min (Ref: >90) - MILDLY REDUCED

LIVER FUNCTION TEST
SGOT/AST: 28 U/L (Ref: 0-40) - NORMAL
SGPT/ALT: 35 U/L (Ref: 0-41) - NORMAL

Dr. Anand Mehta, MD Pathology
Lab Director";
        }
        else if (lowerName.Contains("scan") || lowerName.Contains("xray") || lowerName.Contains("mri") || lowerName.Contains("ct"))
        {
            simulatedText = @"
RADIOLOGY REPORT
Department of Radiology, City General Hospital

Patient: Rajesh Kumar, 52/M
Ref. Physician: Dr. Priya Sharma
Date: 2024-12-12
Modality: Chest X-Ray (PA View)

FINDINGS:
- Heart size is within normal limits. Cardiothoracic ratio 0.48.
- Both lung fields are clear with no evidence of consolidation, effusion, or pneumothorax.
- Bilateral costophrenic angles are clear and sharp.
- Mediastinal silhouette is normal. No mediastinal widening.
- Trachea is central. No deviation noted.
- Bony thorax shows mild degenerative changes in thoracic spine, age-appropriate.
- No rib fractures or lytic lesions identified.

IMPRESSION:
1. Normal chest X-ray. No acute cardiopulmonary abnormality.
2. Mild degenerative changes in thoracic spine - age related.

Dr. Kavitha Sundaram, MD Radiology
Consultant Radiologist";
        }
        else if (lowerName.Contains("discharge"))
        {
            simulatedText = @"
DISCHARGE SUMMARY
City General Hospital
Ward: Medicine, Bed No: 42

Patient: Rajesh Kumar, 52/M
MRD No: MRD-2024-78901
DOA: 2024-12-08 | DOD: 2024-12-14

DIAGNOSIS: Diabetic Ketoacidosis (Resolved), Type 2 Diabetes Mellitus (Uncontrolled), Essential Hypertension

PRESENTING COMPLAINTS:
- Excessive thirst and frequent urination x 1 week
- Nausea, vomiting x 2 days
- Generalized weakness and fatigue

HISTORY OF PRESENT ILLNESS:
Patient presented to ER with signs of dehydration, Kussmaul breathing, and altered sensorium. 
Blood sugar on admission: 450 mg/dL. ABG showed metabolic acidosis. Urine ketones strongly positive.

TREATMENT GIVEN:
- IV Insulin infusion protocol for DKA management
- Aggressive IV fluid resuscitation (Normal Saline)
- Potassium replacement
- Transitioned to subcutaneous insulin regimen
- Anti-hypertensive management continued

CONDITION AT DISCHARGE: Stable, afebrile, tolerating oral diet

DISCHARGE MEDICATIONS:
1. Inj. Insulin Glargine 16 units - at bedtime
2. Tab. Metformin 500mg - 1-0-1
3. Tab. Amlodipine 5mg - 0-0-1
4. Tab. Atorvastatin 10mg - 0-0-1

FOLLOW UP:
- Review with Dr. Priya Sharma after 1 week
- Repeat FBS, PPBS, HbA1c after 3 months
- Self-monitoring of blood glucose daily

Dr. Priya Sharma (Treating Physician)
Dr. Vikram Singh (Consultant Diabetologist)";
        }
        else
        {
            simulatedText = @"
MEDICAL DOCUMENT
Patient: John Doe, Age: 45
Date: 2024-12-15

Clinical Notes:
Patient presents with complaints of persistent headache and fatigue for the past 2 weeks.
Blood pressure: 140/90 mmHg
Temperature: 98.6°F
Pulse: 82 bpm

Assessment: Essential Hypertension, needs further workup.
Plan: CBC, Lipid Profile, Thyroid Function Test ordered.
Follow up in 1 week.

Dr. Medical Practitioner";
        }

        return Task.FromResult(simulatedText.Trim());
    }

    /// <summary>
    /// Classifies the document type based on content keywords and filename.
    /// </summary>
    private DocumentType ClassifyDocument(string text, string fileName)
    {
        var combined = (text + " " + fileName).ToLowerInvariant();

        if (combined.Contains("prescription") || combined.Contains("rx") ||
            (combined.Contains("tab.") && combined.Contains("mg")))
            return DocumentType.Prescription;

        if (combined.Contains("lab") || combined.Contains("pathology") ||
            combined.Contains("blood count") || combined.Contains("hemoglobin") ||
            combined.Contains("test result"))
            return DocumentType.LabReport;

        if (combined.Contains("radiology") || combined.Contains("x-ray") ||
            combined.Contains("mri") || combined.Contains("ct scan") ||
            combined.Contains("ultrasound") || combined.Contains("findings"))
            return DocumentType.ScanReport;

        if (combined.Contains("discharge") || combined.Contains("doa") ||
            combined.Contains("dod") || combined.Contains("admitted"))
            return DocumentType.DischargeSummary;

        return DocumentType.Unknown;
    }

    /// <summary>
    /// Extracts structured medical information from raw text.
    /// Uses pattern matching to identify medications, lab results, and findings.
    /// </summary>
    private ExtractedMedicalInfo ExtractMedicalInfo(string rawText, DocumentType docType)
    {
        var info = new ExtractedMedicalInfo();

        // Extract patient name
        var patientMatch = System.Text.RegularExpressions.Regex.Match(rawText,
            @"Patient:\s*([^\n,]+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if (patientMatch.Success)
            info.PatientName = patientMatch.Groups[1].Value.Trim();

        // Extract doctor name
        var doctorMatch = System.Text.RegularExpressions.Regex.Match(rawText,
            @"Dr\.\s*([^\n,]+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if (doctorMatch.Success)
            info.DoctorName = "Dr. " + doctorMatch.Groups[1].Value.Trim();

        // Extract date
        var dateMatch = System.Text.RegularExpressions.Regex.Match(rawText,
            @"Date:\s*(\d{4}-\d{2}-\d{2}|\d{2}/\d{2}/\d{4}|\d{2}-\d{2}-\d{4})",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if (dateMatch.Success)
            info.Date = dateMatch.Groups[1].Value.Trim();

        // Extract diagnosis
        var diagnosisMatch = System.Text.RegularExpressions.Regex.Match(rawText,
            @"Diagnosis:\s*([^\n]+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if (diagnosisMatch.Success)
            info.Diagnosis = diagnosisMatch.Groups[1].Value.Trim();

        // Extract medications
        var medMatches = System.Text.RegularExpressions.Regex.Matches(rawText,
            @"(?:Tab\.|Cap\.|Inj\.|Syp\.)\s+([^\n]+)",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        foreach (System.Text.RegularExpressions.Match match in medMatches)
        {
            var medLine = match.Value.Trim();
            var parts = medLine.Split('-', StringSplitOptions.TrimEntries);
            var med = new MedicationInfo
            {
                Name = parts.Length > 0 ? parts[0].Trim() : medLine,
                Dosage = parts.Length > 1 ? parts[1].Trim() : "",
                Frequency = parts.Length > 2 ? parts[2].Trim() : "",
                Duration = ExtractDuration(medLine)
            };
            EnrichMedicationDetails(med);
            info.Medications.Add(med);
        }

        // Extract lab results
        var labMatches = System.Text.RegularExpressions.Regex.Matches(rawText,
            @"([A-Za-z\s/]+):\s*([\d.,]+)\s*([a-zA-Z/%]+)?\s*\(Ref:\s*([^)]+)\)\s*-?\s*(NORMAL|HIGH|LOW|CRITICAL|MILDLY REDUCED)?",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        foreach (System.Text.RegularExpressions.Match match in labMatches)
        {
            info.LabResults.Add(new LabResult
            {
                TestName = match.Groups[1].Value.Trim(),
                Value = match.Groups[2].Value.Trim(),
                Unit = match.Groups[3].Value.Trim(),
                ReferenceRange = match.Groups[4].Value.Trim(),
                Status = match.Groups[5].Success ? match.Groups[5].Value.Trim() : "Normal"
            });
        }

        // Extract findings from radiology reports
        if (docType == DocumentType.ScanReport)
        {
            var findingsSection = System.Text.RegularExpressions.Regex.Match(rawText,
                @"FINDINGS:\s*([\s\S]*?)(?=IMPRESSION:|$)",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (findingsSection.Success)
            {
                var findings = findingsSection.Groups[1].Value
                    .Split('\n', StringSplitOptions.RemoveEmptyEntries)
                    .Select(f => f.Trim().TrimStart('-').Trim())
                    .Where(f => !string.IsNullOrWhiteSpace(f))
                    .ToList();
                info.Findings = findings;
            }

            var impressionSection = System.Text.RegularExpressions.Regex.Match(rawText,
                @"IMPRESSION:\s*([\s\S]*?)(?=Dr\.|$)",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (impressionSection.Success)
            {
                var impressions = impressionSection.Groups[1].Value
                    .Split('\n', StringSplitOptions.RemoveEmptyEntries)
                    .Select(f => f.Trim().TrimStart('-', '1', '2', '3', '4', '5', '.').Trim())
                    .Where(f => !string.IsNullOrWhiteSpace(f))
                    .ToList();
                info.Recommendations = impressions;
            }
        }

        // Generate summary
        info.Summary = GenerateExtractedSummary(info, docType);

        return info;
    }

    private string ExtractDuration(string medLine)
    {
        var durationMatch = System.Text.RegularExpressions.Regex.Match(medLine,
            @"x\s*(\d+\s*(?:days?|weeks?|months?))",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        return durationMatch.Success ? durationMatch.Groups[1].Value.Trim() : "";
    }

    private string GenerateExtractedSummary(ExtractedMedicalInfo info, DocumentType docType)
    {
        var parts = new List<string>();

        if (!string.IsNullOrEmpty(info.PatientName))
            parts.Add($"Patient: {info.PatientName}");
        if (!string.IsNullOrEmpty(info.Diagnosis))
            parts.Add($"Diagnosis: {info.Diagnosis}");
        if (info.Medications.Count > 0)
            parts.Add($"{info.Medications.Count} medication(s) prescribed");
        if (info.LabResults.Count > 0)
        {
            var abnormal = info.LabResults.Count(r =>
                r.Status.Equals("HIGH", StringComparison.OrdinalIgnoreCase) ||
                r.Status.Equals("LOW", StringComparison.OrdinalIgnoreCase) ||
                r.Status.Equals("CRITICAL", StringComparison.OrdinalIgnoreCase));
            parts.Add($"{info.LabResults.Count} test(s) performed, {abnormal} abnormal");
        }
        if (info.Findings.Count > 0)
            parts.Add($"{info.Findings.Count} finding(s) reported");

        return string.Join(". ", parts) + ".";
    }

    private void EnrichMedicationDetails(MedicationInfo med)
    {
        var n = med.Name.ToLowerInvariant();
        if (n.Contains("metformin"))
        {
            med.GeneralUses = "Regulates blood glucose in Type 2 Diabetes by lowering liver glucose production and improving insulin sensitivity.";
            med.CommonSideEffects = "Nausea, diarrhea, stomach upset, temporary metallic taste.";
            med.Precautions = "Take with or after meals to minimize stomach irritation. Avoid binge alcohol consumption. Stay well hydrated.";
        }
        else if (n.Contains("amlodipine"))
        {
            med.GeneralUses = "Calcium channel blocker that lowers blood pressure and relieves chest pain (angina) by relaxing blood vessels.";
            med.CommonSideEffects = "Swelling in ankles/feet (peripheral edema), lightheadedness, facial flushing.";
            med.Precautions = "Rise slowly from lying or sitting positions. Do not stop abruptly without your doctor's instruction.";
        }
        else if (n.Contains("atorvastatin") || n.Contains("statin") || n.Contains("rosuvastatin"))
        {
            med.GeneralUses = "HMG-CoA reductase inhibitor that reduces LDL ('bad') cholesterol and triglycerides while raising HDL.";
            med.CommonSideEffects = "Mild muscle or joint aches, mild headache, digestive changes.";
            med.Precautions = "Take once daily, usually at night. Report unexplained persistent muscle pain or tenderness to your doctor immediately.";
        }
        else if (n.Contains("aspirin"))
        {
            med.GeneralUses = "Antiplatelet agent that prevents blood clots, heart attacks, and ischemic strokes.";
            med.CommonSideEffects = "Mild heartburn, stomach upset, increased risk of minor bruising or bleeding.";
            med.Precautions = "Take with food or a full glass of water. Avoid taking with other NSAIDs (e.g. ibuprofen) without consulting your doctor.";
        }
        else if (n.Contains("losartan") || n.Contains("telmisartan") || n.Contains("valsartan"))
        {
            med.GeneralUses = "Angiotensin receptor blocker (ARB) used to treat high blood pressure and protect kidneys in diabetic patients.";
            med.CommonSideEffects = "Dizziness, fatigue, mild congestion.";
            med.Precautions = "Monitor potassium levels; do not use potassium supplements without medical approval. Maintain steady fluid intake.";
        }
        else if (n.Contains("omeprazole") || n.Contains("pantoprazole") || n.Contains("rabeprazole"))
        {
            med.GeneralUses = "Proton pump inhibitor (PPI) that decreases stomach acid secretion to treat GERD, gastritis, and ulcers.";
            med.CommonSideEffects = "Headache, mild diarrhea, abdominal discomfort.";
            med.Precautions = "Take 30 to 60 minutes before morning breakfast with water.";
        }
        else if (n.Contains("paracetamol") || n.Contains("acetaminophen"))
        {
            med.GeneralUses = "Analgesic and antipyretic for relieving mild-to-moderate pain and reducing fever.";
            med.CommonSideEffects = "Generally very well tolerated at therapeutic doses.";
            med.Precautions = "Do not exceed 4,000mg per 24 hours. Avoid alcohol to protect liver.";
        }
        else
        {
            med.GeneralUses = "Prescribed as therapeutic medication to manage and treat your diagnosed medical condition.";
            med.CommonSideEffects = "Mild stomach upset, dizziness, or headache may occasionally occur.";
            med.Precautions = "Take exactly as directed by your physician with water. Do not alter dose or stop without consulting your doctor.";
        }
    }

    private bool IsImageFile(string extension)
    {
        return extension is ".jpg" or ".jpeg" or ".png" or ".bmp" or ".tiff" or ".tif" or ".gif" or ".webp";
    }
}
