using System.Collections.Concurrent;
using MedVerityAI.Api.Models;

namespace MedVerityAI.Api.Services;

/// <summary>
/// Orchestrates the complete MedVerity analysis pipeline:
/// 1. Document Processing (OCR/Text Extraction)
/// 2. Information Extraction
/// 3. RAG - Semantic Search against knowledge base
/// 4. Risk Detection & Safety Layer
/// 5. LLM-powered Explanation Generation
/// 6. Citation Generation
/// 7. Patient Summary
/// </summary>
public class MedVerityOrchestrator
{
    private readonly DocumentProcessingService _documentService;
    private readonly VectorStoreService _vectorStore;
    private readonly RiskDetectionService _riskDetection;
    private readonly LlmService _llmService;
    private readonly ILogger<MedVerityOrchestrator> _logger;

    // In-memory document store (in production, use a database)
    private static readonly ConcurrentDictionary<string, MedicalDocument> _documentStore = new();

    public MedVerityOrchestrator(
        DocumentProcessingService documentService,
        VectorStoreService vectorStore,
        RiskDetectionService riskDetection,
        LlmService llmService,
        ILogger<MedVerityOrchestrator> logger)
    {
        _documentService = documentService;
        _vectorStore = vectorStore;
        _riskDetection = riskDetection;
        _llmService = llmService;
        _logger = logger;
    }

    /// <summary>
    /// Main analysis pipeline. Processes a document through all stages.
    /// </summary>
    public async Task<AnalyzeResponse> AnalyzeDocumentAsync(
        Stream fileStream,
        string fileName,
        string? query,
        string preferredLanguage)
    {
        _logger.LogInformation("Starting analysis pipeline for: {FileName}", fileName);

        // Stage 1: Document Processing & OCR
        _logger.LogInformation("Stage 1: Document Processing");
        var document = await _documentService.ProcessDocumentAsync(fileStream, fileName);
        _documentStore[document.Id] = document;

        // Stage 2: RAG - Semantic Search
        _logger.LogInformation("Stage 2: RAG Semantic Search");
        var searchQuery = BuildSearchQuery(document, query);
        var relevantKnowledge = await _vectorStore.SearchAsync(searchQuery);

        // Stage 3: Risk Detection
        _logger.LogInformation("Stage 3: Risk Detection");
        var combinedText = document.RawText + " " + (query ?? "");
        var riskAssessment = _riskDetection.AssessRisk(combinedText, document.ExtractedInfo);

        // Stage 4: Generate Explanation (only if safe)
        _logger.LogInformation("Stage 4: LLM Explanation Generation");
        string explanation;
        if (riskAssessment.Level == RiskLevel.Critical)
        {
            explanation = "⚠️ CRITICAL SAFETY ALERT: This query has been flagged for safety concerns. " +
                         string.Join("\n", riskAssessment.Warnings) +
                         "\n\nPlease seek immediate professional medical help. " +
                         "MedVerity AI cannot provide guidance for emergency situations.";
        }
        else
        {
            explanation = await _llmService.GenerateExplanationAsync(
                document.ExtractedInfo, relevantKnowledge, preferredLanguage);
        }

        // Stage 5: Generate Patient Summary
        _logger.LogInformation("Stage 5: Patient Summary Generation");
        var summary = await _llmService.GeneratePatientSummaryAsync(
            document.ExtractedInfo, explanation, preferredLanguage);

        // Stage 6: Build Citations
        _logger.LogInformation("Stage 6: Citation Generation");
        var citations = relevantKnowledge.Select(k => new Citation
        {
            Source = k.Entry.Source,
            Title = k.Entry.Title,
            Excerpt = k.Entry.Content.Length > 200 ? k.Entry.Content[..200] + "..." : k.Entry.Content,
            RelevanceScore = Math.Round(k.Score, 3),
            EvidenceStrength = k.Score > 0.85 ? "High" : (k.Score > 0.70 ? "Medium" : "Low")
        }).ToList();

        _logger.LogInformation("Analysis pipeline completed for: {FileName}", fileName);

        return new AnalyzeResponse
        {
            DocumentId = document.Id,
            FileName = fileName,
            DocumentType = document.Type.ToString(),
            ExtractedInfo = document.ExtractedInfo,
            Explanation = explanation,
            PatientSummary = summary,
            Citations = citations,
            RiskAssessment = riskAssessment,
            Language = preferredLanguage,
            ProcessedAt = DateTime.UtcNow
        };
    }

    /// <summary>
    /// Handles follow-up questions about a previously analyzed document.
    /// </summary>
    public async Task<QuestionResponse> AnswerQuestionAsync(QuestionRequest request)
    {
        _logger.LogInformation("Processing follow-up question for document: {DocId}", request.DocumentId);

        // Retrieve document
        if (!_documentStore.TryGetValue(request.DocumentId, out var document))
        {
            return new QuestionResponse
            {
                Answer = "Document not found. Please upload and analyze the document first.",
                RiskAssessment = new RiskAssessment { Level = RiskLevel.Low, IsSafe = true }
            };
        }

        // Risk check on question
        var riskAssessment = _riskDetection.AssessRisk(request.Question, document.ExtractedInfo);

        if (riskAssessment.Level == RiskLevel.Critical)
        {
            return new QuestionResponse
            {
                Answer = "⚠️ SAFETY ALERT: " + string.Join("\n", riskAssessment.Warnings),
                RiskAssessment = riskAssessment,
                Language = request.PreferredLanguage
            };
        }

        // RAG search for question context
        var relevantKnowledge = await _vectorStore.SearchAsync(request.Question);

        // Generate answer
        var answer = await _llmService.AnswerQuestionAsync(
            request.Question, document.ExtractedInfo, relevantKnowledge, request.PreferredLanguage);

        var citations = relevantKnowledge.Select(k => new Citation
        {
            Source = k.Entry.Source,
            Title = k.Entry.Title,
            Excerpt = k.Entry.Content.Length > 200 ? k.Entry.Content[..200] + "..." : k.Entry.Content,
            RelevanceScore = Math.Round(k.Score, 3),
            EvidenceStrength = k.Score > 0.85 ? "High" : (k.Score > 0.70 ? "Medium" : "Low")
        }).ToList();

        return new QuestionResponse
        {
            Answer = answer,
            Citations = citations,
            RiskAssessment = riskAssessment,
            Language = request.PreferredLanguage
        };
    }

    /// <summary>
    /// Gets a previously analyzed document by ID.
    /// </summary>
    public MedicalDocument? GetDocument(string documentId)
    {
        _documentStore.TryGetValue(documentId, out var document);
        return document;
    }

    /// <summary>
    /// Lists all analyzed documents.
    /// </summary>
    public IEnumerable<MedicalDocument> GetAllDocuments()
    {
        return _documentStore.Values.OrderByDescending(d => d.UploadedAt);
    }

    /// <summary>
    /// Builds an effective search query combining document content and user query.
    /// </summary>
    private string BuildSearchQuery(MedicalDocument document, string? query)
    {
        var parts = new List<string>();

        if (!string.IsNullOrEmpty(document.ExtractedInfo.Diagnosis))
            parts.Add(document.ExtractedInfo.Diagnosis);

        foreach (var med in document.ExtractedInfo.Medications.Take(3))
            parts.Add(med.Name);

        foreach (var lab in document.ExtractedInfo.LabResults
            .Where(l => !l.Status.Equals("Normal", StringComparison.OrdinalIgnoreCase))
            .Take(3))
            parts.Add(lab.TestName + " " + lab.Status);

        if (!string.IsNullOrEmpty(query))
            parts.Add(query);

        if (parts.Count == 0)
            parts.Add(document.RawText[..Math.Min(500, document.RawText.Length)]);

        return string.Join(" ", parts);
    }
}
