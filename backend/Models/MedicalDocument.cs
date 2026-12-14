namespace MedVerityAI.Api.Models;

/// <summary>
/// Represents the type of medical document uploaded by the user.
/// </summary>
public enum DocumentType
{
    Prescription,
    LabReport,
    ScanReport,
    DischargeSummary,
    Unknown
}

/// <summary>
/// Represents the risk level detected in a query or medical document.
/// </summary>
public enum RiskLevel
{
    Low,
    Medium,
    High,
    Critical
}

/// <summary>
/// Represents a processed medical document with extracted information.
/// </summary>
public class MedicalDocument
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string FileName { get; set; } = string.Empty;
    public DocumentType Type { get; set; } = DocumentType.Unknown;
    public string RawText { get; set; } = string.Empty;
    public ExtractedMedicalInfo ExtractedInfo { get; set; } = new();
    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Structured medical information extracted from a document.
/// </summary>
public class ExtractedMedicalInfo
{
    public string PatientName { get; set; } = string.Empty;
    public string DoctorName { get; set; } = string.Empty;
    public string Date { get; set; } = string.Empty;
    public string Diagnosis { get; set; } = string.Empty;
    public List<MedicationInfo> Medications { get; set; } = new();
    public List<LabResult> LabResults { get; set; } = new();
    public List<string> Findings { get; set; } = new();
    public List<string> Recommendations { get; set; } = new();
    public string Summary { get; set; } = string.Empty;
}

/// <summary>
/// Represents a medication prescribed in a document.
/// </summary>
public class MedicationInfo
{
    public string Name { get; set; } = string.Empty;
    public string Dosage { get; set; } = string.Empty;
    public string Frequency { get; set; } = string.Empty;
    public string Duration { get; set; } = string.Empty;
    public string Instructions { get; set; } = string.Empty;
    public string GeneralUses { get; set; } = string.Empty;
    public string CommonSideEffects { get; set; } = string.Empty;
    public string Precautions { get; set; } = string.Empty;
}

/// <summary>
/// Represents a lab test result.
/// </summary>
public class LabResult
{
    public string TestName { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public string ReferenceRange { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty; // Normal, Abnormal, Critical
}
