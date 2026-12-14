using MedVerityAI.Api.Models;
using MedVerityAI.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace MedVerityAI.Api.Controllers;

/// <summary>
/// Main API controller for MedVerity AI.
/// Provides endpoints for document upload, analysis, follow-up questions, and document management.
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class MedVerityController : ControllerBase
{
    private readonly MedVerityOrchestrator _orchestrator;
    private readonly ILogger<MedVerityController> _logger;

    // Maximum file size: 10MB
    private const long MaxFileSize = 10 * 1024 * 1024;

    // Allowed file extensions
    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".bmp", ".tiff", ".tif", ".gif", ".webp",
        ".pdf", ".txt", ".doc", ".docx"
    };

    public MedVerityController(MedVerityOrchestrator orchestrator, ILogger<MedVerityController> logger)
    {
        _orchestrator = orchestrator;
        _logger = logger;
    }

    /// <summary>
    /// Uploads and analyzes a medical document.
    /// Processes through OCR, RAG, risk detection, and LLM explanation pipeline.
    /// </summary>
    /// <param name="file">The medical document file (image, PDF, or text)</param>
    /// <param name="query">Optional specific question about the document</param>
    /// <param name="language">Preferred language for explanation (English, Tamil, Hindi)</param>
    [HttpPost("analyze")]
    [RequestSizeLimit(MaxFileSize)]
    public async Task<ActionResult<AnalyzeResponse>> AnalyzeDocument(
        IFormFile file,
        [FromForm] string? query = null,
        [FromForm] string language = "English")
    {
        // Validate file
        if (file == null || file.Length == 0)
        {
            return BadRequest(new { error = "No file uploaded. Please select a medical document." });
        }

        if (file.Length > MaxFileSize)
        {
            return BadRequest(new { error = $"File size exceeds maximum limit of {MaxFileSize / (1024 * 1024)}MB." });
        }

        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!AllowedExtensions.Contains(extension))
        {
            return BadRequest(new { error = $"File type '{extension}' is not supported. Supported: {string.Join(", ", AllowedExtensions)}" });
        }

        try
        {
            _logger.LogInformation("Received document for analysis: {FileName}, Size: {Size}KB",
                file.FileName, file.Length / 1024);

            using var stream = file.OpenReadStream();
            var result = await _orchestrator.AnalyzeDocumentAsync(
                stream, file.FileName, query, language);

            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error analyzing document: {FileName}", file.FileName);
            return StatusCode(500, new { error = "An error occurred while analyzing the document. Please try again." });
        }
    }

    /// <summary>
    /// Uploads and analyzes multiple medical documents together.
    /// </summary>
    [HttpPost("analyze-multiple")]
    [RequestSizeLimit(50 * 1024 * 1024)]
    public async Task<ActionResult<List<AnalyzeResponse>>> AnalyzeMultipleDocuments(
        List<IFormFile> files,
        [FromForm] string? query = null,
        [FromForm] string language = "English")
    {
        if (files == null || files.Count == 0)
        {
            return BadRequest(new { error = "No files uploaded. Please select medical documents." });
        }

        var results = new List<AnalyzeResponse>();
        foreach (var file in files)
        {
            if (file.Length == 0) continue;

            var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (!AllowedExtensions.Contains(ext)) continue;

            try
            {
                _logger.LogInformation("Processing batch document: {FileName}", file.FileName);
                using var stream = file.OpenReadStream();
                var result = await _orchestrator.AnalyzeDocumentAsync(stream, file.FileName, query, language);
                results.Add(result);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to analyze batch document {FileName}", file.FileName);
            }
        }

        if (results.Count == 0)
        {
            return BadRequest(new { error = "None of the uploaded files could be processed." });
        }

        return Ok(results);
    }

    /// <summary>
    /// Asks a follow-up question about a previously analyzed document.
    /// </summary>
    [HttpPost("question")]
    public async Task<ActionResult<QuestionResponse>> AskQuestion([FromBody] QuestionRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Question))
        {
            return BadRequest(new { error = "Please provide a question." });
        }

        if (string.IsNullOrWhiteSpace(request.DocumentId))
        {
            return BadRequest(new { error = "Document ID is required. Please analyze a document first." });
        }

        try
        {
            var result = await _orchestrator.AnswerQuestionAsync(request);
            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error answering question for document: {DocId}", request.DocumentId);
            return StatusCode(500, new { error = "An error occurred while processing your question." });
        }
    }

    /// <summary>
    /// Gets details of a previously analyzed document.
    /// </summary>
    [HttpGet("document/{documentId}")]
    public ActionResult<MedicalDocument> GetDocument(string documentId)
    {
        var document = _orchestrator.GetDocument(documentId);
        if (document == null)
        {
            return NotFound(new { error = "Document not found." });
        }
        return Ok(document);
    }

    /// <summary>
    /// Lists all analyzed documents.
    /// </summary>
    [HttpGet("documents")]
    public ActionResult<IEnumerable<object>> GetDocuments()
    {
        var documents = _orchestrator.GetAllDocuments()
            .Select(d => new
            {
                d.Id,
                d.FileName,
                Type = d.Type.ToString(),
                d.UploadedAt,
                Summary = d.ExtractedInfo.Summary
            });

        return Ok(documents);
    }

    /// <summary>
    /// Health check endpoint.
    /// </summary>
    [HttpGet("health")]
    public ActionResult Health()
    {
        return Ok(new
        {
            status = "healthy",
            service = "MedVerity AI",
            version = "1.0.0",
            timestamp = DateTime.UtcNow,
            features = new
            {
                ocr = "Tesseract (with fallback)",
                rag = "In-memory vector store",
                llm = "Azure OpenAI (with intelligent fallback)",
                riskDetection = "Active",
                languages = new[] { "English", "Tamil", "Hindi", "Telugu", "Malayalam", "Kannada" }
            }
        });
    }
}
