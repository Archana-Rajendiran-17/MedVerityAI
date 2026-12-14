namespace MedVerityAI.Api.Models;

/// <summary>
/// Request model for uploading and analyzing a medical document.
/// </summary>
public class AnalyzeRequest
{
    public string? Query { get; set; }
    public string PreferredLanguage { get; set; } = "English";
}

/// <summary>
/// Complete response returned after analysis.
/// </summary>
public class AnalyzeResponse
{
    public string DocumentId { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string DocumentType { get; set; } = string.Empty;
    public ExtractedMedicalInfo ExtractedInfo { get; set; } = new();
    public string Explanation { get; set; } = string.Empty;
    public string PatientSummary { get; set; } = string.Empty;
    public List<Citation> Citations { get; set; } = new();
    public RiskAssessment RiskAssessment { get; set; } = new();
    public string Language { get; set; } = "English";
    public DateTime ProcessedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Citation from the medical knowledge base.
/// </summary>
public class Citation
{
    public string Source { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Excerpt { get; set; } = string.Empty;
    public double RelevanceScore { get; set; }
    public string EvidenceStrength { get; set; } = string.Empty; // High, Medium, Low
}

/// <summary>
/// Risk assessment result from the safety layer.
/// </summary>
public class RiskAssessment
{
    public RiskLevel Level { get; set; } = RiskLevel.Low;
    public List<string> Flags { get; set; } = new();
    public List<string> Warnings { get; set; } = new();
    public string Recommendation { get; set; } = string.Empty;
    public bool IsSafe { get; set; } = true;
}

/// <summary>
/// Request model for asking a follow-up question.
/// </summary>
public class QuestionRequest
{
    public string DocumentId { get; set; } = string.Empty;
    public string Question { get; set; } = string.Empty;
    public string PreferredLanguage { get; set; } = "English";
}

/// <summary>
/// Response for a follow-up question.
/// </summary>
public class QuestionResponse
{
    public string Answer { get; set; } = string.Empty;
    public List<Citation> Citations { get; set; } = new();
    public RiskAssessment RiskAssessment { get; set; } = new();
    public string Language { get; set; } = "English";
}

/// <summary>
/// A single entry in the medical knowledge base used for RAG.
/// </summary>
public class KnowledgeEntry
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Title { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public float[] Embedding { get; set; } = Array.Empty<float>();
}

/// <summary>
/// Application configuration settings.
/// </summary>
public class AppSettings
{
    public AzureOpenAISettings AzureOpenAI { get; set; } = new();
    public OcrSettings Ocr { get; set; } = new();
}

public class AzureOpenAISettings
{
    public string Endpoint { get; set; } = string.Empty;
    public string ApiKey { get; set; } = string.Empty;
    public string DeploymentName { get; set; } = string.Empty;
    public string EmbeddingDeploymentName { get; set; } = string.Empty;
}

public class OcrSettings
{
    public string TessDataPath { get; set; } = "./tessdata";
    public string Language { get; set; } = "eng";
}
