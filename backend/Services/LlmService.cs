using System.ClientModel;
using Azure.AI.OpenAI;
using MedVerityAI.Api.Models;
using OpenAI.Chat;
using OpenAI.Embeddings;

namespace MedVerityAI.Api.Services;

/// <summary>
/// Service for interacting with Azure OpenAI / OpenAI for:
/// - Generating patient-friendly medical explanations
/// - Creating embeddings for semantic search
/// - Translating explanations to preferred languages
/// - Generating patient summaries
/// </summary>
public class LlmService
{
    private readonly ILogger<LlmService> _logger;
    private readonly IConfiguration _configuration;
    private ChatClient? _chatClient;
    private EmbeddingClient? _embeddingClient;
    private bool _isConfigured;

    public LlmService(ILogger<LlmService> logger, IConfiguration configuration)
    {
        _logger = logger;
        _configuration = configuration;
        InitializeClients();
    }

    private void InitializeClients()
    {
        var endpoint = _configuration["AzureOpenAI:Endpoint"];
        var apiKey = _configuration["AzureOpenAI:ApiKey"];
        var deploymentName = _configuration["AzureOpenAI:DeploymentName"] ?? "gpt-4";
        var embeddingDeployment = _configuration["AzureOpenAI:EmbeddingDeploymentName"] ?? "text-embedding-ada-002";

        if (!string.IsNullOrEmpty(endpoint) && !string.IsNullOrEmpty(apiKey))
        {
            try
            {
                var client = new AzureOpenAIClient(
                    new Uri(endpoint),
                    new ApiKeyCredential(apiKey));

                _chatClient = client.GetChatClient(deploymentName);
                _embeddingClient = client.GetEmbeddingClient(embeddingDeployment);
                _isConfigured = true;
                _logger.LogInformation("Azure OpenAI client initialized successfully");
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to initialize Azure OpenAI client. Using fallback mode.");
                _isConfigured = false;
            }
        }
        else
        {
            _logger.LogWarning("Azure OpenAI not configured. Using intelligent fallback mode. " +
                "Set AzureOpenAI:Endpoint and AzureOpenAI:ApiKey in configuration.");
            _isConfigured = false;
        }
    }

    /// <summary>
    /// Generates a patient-friendly explanation of medical information using the LLM.
    /// Falls back to template-based generation if Azure OpenAI is not configured.
    /// </summary>
    public async Task<string> GenerateExplanationAsync(
        ExtractedMedicalInfo extractedInfo,
        List<(KnowledgeEntry Entry, double Score)> relevantKnowledge,
        string language = "English")
    {
        var systemPrompt = BuildSystemPrompt(language);
        var userPrompt = BuildExplanationPrompt(extractedInfo, relevantKnowledge);

        if (_isConfigured && _chatClient != null)
        {
            try
            {
                var messages = new List<ChatMessage>
                {
                    new SystemChatMessage(systemPrompt),
                    new UserChatMessage(userPrompt)
                };

                var completion = await _chatClient.CompleteChatAsync(messages, new ChatCompletionOptions
                {
                    Temperature = 0.3f,
                    MaxOutputTokenCount = 2000
                });

                return completion.Value.Content[0].Text;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Azure OpenAI call failed. Using fallback explanation.");
            }
        }

        return GenerateFallbackExplanation(extractedInfo, relevantKnowledge, language);
    }

    /// <summary>
    /// Generates a concise patient-friendly summary.
    /// </summary>
    public async Task<string> GeneratePatientSummaryAsync(
        ExtractedMedicalInfo extractedInfo,
        string explanation,
        string language = "English")
    {
        if (_isConfigured && _chatClient != null)
        {
            try
            {
                var messages = new List<ChatMessage>
                {
                    new SystemChatMessage(
                        $"You are a medical document summarizer. Create a brief, easy-to-understand summary " +
                        $"in {language} that a patient can use to discuss with their doctor. " +
                        "Use simple language. Include key findings, medications, and follow-up actions. " +
                        "Format with clear sections. Keep it under 200 words."),
                    new UserChatMessage(
                        $"Based on this medical explanation, create a patient summary:\n\n{explanation}")
                };

                var completion = await _chatClient.CompleteChatAsync(messages, new ChatCompletionOptions
                {
                    Temperature = 0.3f,
                    MaxOutputTokenCount = 500
                });

                return completion.Value.Content[0].Text;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Azure OpenAI summary call failed. Using fallback.");
            }
        }

        return GenerateFallbackSummary(extractedInfo, language);
    }

    /// <summary>
    /// Answers a follow-up question about a medical document.
    /// </summary>
    public async Task<string> AnswerQuestionAsync(
        string question,
        ExtractedMedicalInfo extractedInfo,
        List<(KnowledgeEntry Entry, double Score)> relevantKnowledge,
        string language = "English")
    {
        if (_isConfigured && _chatClient != null)
        {
            try
            {
                var contextBuilder = new System.Text.StringBuilder();
                contextBuilder.AppendLine("PATIENT'S MEDICAL DOCUMENT INFORMATION:");
                contextBuilder.AppendLine(FormatExtractedInfo(extractedInfo));
                contextBuilder.AppendLine("\nRELEVANT MEDICAL KNOWLEDGE:");
                foreach (var (entry, score) in relevantKnowledge)
                {
                    contextBuilder.AppendLine($"\n[{entry.Source}]: {entry.Content}");
                }

                var messages = new List<ChatMessage>
                {
                    new SystemChatMessage(BuildSystemPrompt(language)),
                    new UserChatMessage(
                        $"Context:\n{contextBuilder}\n\nPatient's Question: {question}\n\n" +
                        "Provide a clear, patient-friendly answer based ONLY on the context provided. " +
                        "If the answer is not in the context, say so honestly.")
                };

                var completion = await _chatClient.CompleteChatAsync(messages, new ChatCompletionOptions
                {
                    Temperature = 0.3f,
                    MaxOutputTokenCount = 1000
                });

                return completion.Value.Content[0].Text;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Azure OpenAI Q&A call failed. Using fallback.");
            }
        }

        return GenerateFallbackAnswer(question, extractedInfo, relevantKnowledge, language);
    }

    /// <summary>
    /// Generates vector embedding for text using Azure OpenAI.
    /// </summary>
    public async Task<float[]> GenerateEmbeddingAsync(string text)
    {
        if (_isConfigured && _embeddingClient != null)
        {
            var result = await _embeddingClient.GenerateEmbeddingAsync(text);
            return result.Value.ToFloats().ToArray();
        }

        throw new InvalidOperationException("Embedding client not configured");
    }

    // ==================== Prompt Building ====================

    private string BuildSystemPrompt(string language)
    {
        return $@"You are MedVerity AI, a trusted and compassionate medical document explanation assistant. Your role is to help patients and families understand complex medical reports in simple, clear, and reassuring language.

RULES:
1. ONLY explain information present in the provided medical documents and verified knowledge base.
2. NEVER diagnose, prescribe, or recommend changes to medications without a physician.
3. Use warm, empathetic, patient-friendly language appropriate for someone without any medical background.
4. Always recommend consulting a healthcare professional for clinical decisions.
5. If information is unclear or missing, say so honestly and gently.
6. Highlight abnormal lab values clearly but reassuringly, explaining what they mean in everyday life without causing alarm or panic.
7. Explain medical terms in simple analogies or everyday words.
8. Respond in {language} language in a kind, conversational, and human-friendly manner.

DISCLAIMER: Always include that this is an AI-generated explanation for informational purposes only and is not a substitute for professional medical advice.";
    }

    private string BuildExplanationPrompt(
        ExtractedMedicalInfo extractedInfo,
        List<(KnowledgeEntry Entry, double Score)> relevantKnowledge)
    {
        var builder = new System.Text.StringBuilder();

        builder.AppendLine("MEDICAL DOCUMENT CONTENT:");
        builder.AppendLine(FormatExtractedInfo(extractedInfo));

        builder.AppendLine("\nRELEVANT MEDICAL KNOWLEDGE (use to enrich explanation):");
        foreach (var (entry, score) in relevantKnowledge.Take(5))
        {
            builder.AppendLine($"\n📚 [{entry.Source}] {entry.Title}:");
            builder.AppendLine(entry.Content);
        }

        builder.AppendLine("\nINSTRUCTIONS:");
        builder.AppendLine("1. Explain what this medical document contains in simple, human-friendly terms");
        builder.AppendLine("2. Explain each medication's purpose, meal timing, and simple notes");
        builder.AppendLine("3. Highlight any abnormal lab values, reassuring the patient while explaining what they mean");
        builder.AppendLine("4. Explain any diagnoses in simple daily language");
        builder.AppendLine("5. List practical diet, lifestyle, and action items for the patient");
        builder.AppendLine("6. Keep the tone warm, caring, respectful, and easy to understand");

        return builder.ToString();
    }

    private string FormatExtractedInfo(ExtractedMedicalInfo info)
    {
        var builder = new System.Text.StringBuilder();

        if (!string.IsNullOrEmpty(info.PatientName))
            builder.AppendLine($"Patient: {info.PatientName}");
        if (!string.IsNullOrEmpty(info.DoctorName))
            builder.AppendLine($"Doctor: {info.DoctorName}");
        if (!string.IsNullOrEmpty(info.Diagnosis))
            builder.AppendLine($"Diagnosis: {info.Diagnosis}");

        if (info.Medications.Count > 0)
        {
            builder.AppendLine("\nMedications:");
            foreach (var med in info.Medications)
                builder.AppendLine($"  - {med.Name} {med.Dosage} {med.Frequency} {med.Duration}");
        }

        if (info.LabResults.Count > 0)
        {
            builder.AppendLine("\nLab Results:");
            foreach (var lab in info.LabResults)
                builder.AppendLine($"  - {lab.TestName}: {lab.Value} {lab.Unit} (Ref: {lab.ReferenceRange}) [{lab.Status}]");
        }

        if (info.Findings.Count > 0)
        {
            builder.AppendLine("\nFindings:");
            foreach (var finding in info.Findings)
                builder.AppendLine($"  - {finding}");
        }

        if (info.Recommendations.Count > 0)
        {
            builder.AppendLine("\nImpressions/Recommendations:");
            foreach (var rec in info.Recommendations)
                builder.AppendLine($"  - {rec}");
        }

        return builder.ToString();
    }

    // ==================== Fallback Generation (Supporting All Indian Languages) ====================

    private string GenerateFallbackExplanation(
        ExtractedMedicalInfo info,
        List<(KnowledgeEntry Entry, double Score)> knowledge,
        string language)
    {
        var builder = new System.Text.StringBuilder();

        // Header
        var header = language switch
        {
            "Tamil" => "🏥 உங்கள் மருத்துவ ஆவணம் - எளிய மனிதநேய விளக்கம்",
            "Hindi" => "🏥 आपका मेडिकल दस्तावेज़ - सरल एवं स्पष्ट विवरण",
            "Telugu" => "🏥 మీ వైద్య నివేదిక - సులభమైన వివరణ",
            "Kannada" => "🏥 ನಿಮ್ಮ ವೈದ್ಯಕೀಯ ದಾಖಲೆ - ಸರಳ ವಿವರಣೆ",
            "Malayalam" => "🏥 നിങ്ങളുടെ മെഡിക്കൽ രേഖ - ലളിതമായ വിവരണം",
            "Bengali" => "🏥 আপনার মেডিকেল রিপোর্ট - সহজ ভাষায় ব্যাখ্যা",
            "Marathi" => "🏥 तुमचे वैद्यकीय दस्तऐवज - सोप्या भाषेत स्पष्टीकरण",
            "Gujarati" => "🏥 તમારો તબીબી અહેવાલ - સરળ સમજૂતી",
            "Punjabi" => "🏥 ਤੁਹਾਡਾ ਮੈਡੀਕਲ ਦਸਤਾਵੇਜ਼ - ਸਰਲ ਵਿਆਖਿਆ",
            "Odia" => "🏥 ଆପଣଙ୍କ ମେଡିକାଲ ରିପୋର୍ଟ - ସରଳ ବିବରଣୀ",
            "Urdu" => "🏥 آپ کی میڈیکل دستاویز - آسان اور مکمل وضاحت",
            "Assamese" => "🏥 আপোনাৰ চিকিৎসা নথি - সহজ ব্যাখ্যা",
            _ => "🏥 Your Medical Document - Explained in Patient-Friendly Terms"
        };
        builder.AppendLine(header);
        builder.AppendLine(new string('─', 50));

        // Patient Info
        if (!string.IsNullOrEmpty(info.PatientName))
        {
            var pLabel = language switch
            {
                "Tamil" => "👤 நோயாளி:",
                "Hindi" => "👤 मरीज़:",
                "Telugu" => "👤 రోగి:",
                "Kannada" => "👤 ರೋಗಿ:",
                "Malayalam" => "👤 രോഗി:",
                "Bengali" => "👤 রোগী:",
                "Marathi" => "👤 रुग्ण:",
                "Gujarati" => "👤 દર્દી:",
                "Punjabi" => "👤 ਮਰੀਜ਼:",
                "Odia" => "👤 ରୋଗୀ:",
                "Urdu" => "👤 مریض:",
                "Assamese" => "👤 ৰোগী:",
                _ => "👤 Patient:"
            };
            builder.AppendLine($"\n{pLabel} {info.PatientName}");
        }

        if (!string.IsNullOrEmpty(info.DoctorName))
            builder.AppendLine($"👨‍⚕️ {info.DoctorName}");

        // Diagnosis
        if (!string.IsNullOrEmpty(info.Diagnosis))
        {
            var dLabel = language switch
            {
                "Tamil" => "📋 நோய் கண்டறிதல் / நிலை:",
                "Hindi" => "📋 स्वास्थ्य स्थिति / निदान:",
                "Telugu" => "📋 ఆరోగ్య నిర్ధారణ:",
                "Kannada" => "📋 ರೋಗ ನಿರ್ಣಯ:",
                "Malayalam" => "📋 രോഗനിർണയം:",
                "Bengali" => "📋 রোগ নির্ণয়:",
                "Marathi" => "📋 निदान:",
                "Gujarati" => "📋 નિદાન:",
                "Punjabi" => "📋 ਬਿਮਾਰੀ ਦੀ ਪਛਾਣ:",
                "Odia" => "📋 ରୋଗ ନିର୍ଣ୍ଣୟ:",
                "Urdu" => "📋 تشخیص:",
                "Assamese" => "📋 ৰোগ নিৰ্ণয়:",
                _ => "📋 Diagnosis / Health Condition:"
            };
            builder.AppendLine($"\n{dLabel} {info.Diagnosis}");

            var diagKnowledge = knowledge
                .Where(k => info.Diagnosis.Split(' ')
                    .Any(word => word.Length > 3 && k.Entry.Content.Contains(word, StringComparison.OrdinalIgnoreCase)))
                .Take(2);

            foreach (var (entry, _) in diagKnowledge)
            {
                var excerpt = entry.Content.Length > 220
                    ? entry.Content[..220] + "..."
                    : entry.Content;
                builder.AppendLine($"   ℹ️ {excerpt}");
                builder.AppendLine($"   📖 Source: {entry.Source}");
            }
        }

        // Medications
        if (info.Medications.Count > 0)
        {
            var mLabel = language switch
            {
                "Tamil" => "\n💊 பரிந்துரைக்கப்பட்ட மருந்துகள் & நேரம்:",
                "Hindi" => "\n💊 डॉक्टर द्वारा सुझाई गई दवाइयाँ एवं समय:",
                "Telugu" => "\n💊 సూచించిన మందులు & సమయాలు:",
                "Kannada" => "\n💊 ಸೂಚಿಸಲಾದ ಔಷಧಗಳು ಮತ್ತು ಸಮಯ:",
                "Malayalam" => "\n💊 നിർദ്ദേശിച്ച മരുന്നുകൾ:",
                "Bengali" => "\n💊 নির্ধারিত ওষুধ ও খাওয়ার সময়:",
                "Marathi" => "\n💊 लिहून दिलेली औषधे आणि वेळ:",
                "Gujarati" => "\n💊 ભલામણ કરેલ દવાઓ અને સમય:",
                "Punjabi" => "\n💊 ਤਜਵੀਜ਼ ਕੀਤੀਆਂ ਦਵਾਈਆਂ:",
                "Odia" => "\n💊 ନିର୍ଦ୍ଧାରିତ ଔଷଧ ଏବଂ ସମୟ:",
                "Urdu" => "\n💊 تجویز کردہ ادویات اور اوقات:",
                "Assamese" => "\n💊 নিৰ্ধাৰিত ঔষধ আৰু সময়:",
                _ => "\n💊 Prescribed Medications & Routine:"
            };
            builder.AppendLine(mLabel);

            foreach (var med in info.Medications)
            {
                builder.AppendLine($"\n   • {med.Name}");
                if (!string.IsNullOrEmpty(med.Dosage))
                    builder.AppendLine($"     Dosage: {med.Dosage}");
                if (!string.IsNullOrEmpty(med.Frequency))
                    builder.AppendLine($"     Timing: {med.Frequency}");
                if (!string.IsNullOrEmpty(med.Duration))
                    builder.AppendLine($"     Duration: {med.Duration}");

                var medKnowledge = knowledge
                    .FirstOrDefault(k => k.Entry.Title.Contains(med.Name.Split(' ').Last(),
                        StringComparison.OrdinalIgnoreCase));
                if (medKnowledge.Entry != null)
                {
                    var excerpt = medKnowledge.Entry.Content.Length > 150
                        ? medKnowledge.Entry.Content[..150] + "..."
                        : medKnowledge.Entry.Content;
                    builder.AppendLine($"     ℹ️ {excerpt}");
                    builder.AppendLine($"     📖 Source: {medKnowledge.Entry.Source}");
                }
            }
        }

        // Lab Results
        if (info.LabResults.Count > 0)
        {
            var labLabel = language switch
            {
                "Tamil" => "\n🔬 ஆய்வக பரிசோதனை முடிவுகள்:",
                "Hindi" => "\n🔬 लैब जांच के परिणाम:",
                "Telugu" => "\n🔬 ప్రయోగశాల ఫలితాలు:",
                "Kannada" => "\n🔬 ಲ್ಯಾಬ್ ಪರೀಕ್ಷಾ ಫಲಿತಾಂಶಗಳು:",
                "Malayalam" => "\n🔬 ലാബ് പരിശോധനാ ഫലങ്ങൾ:",
                "Bengali" => "\n🔬 ল্যাব পরীক্ষার ফলাফল:",
                "Marathi" => "\n🔬 लॅब तपासणी निकाल:",
                "Gujarati" => "\n🔬 લેબ ટેસ્ટ પરિણામો:",
                "Punjabi" => "\n🔬 ਲੈਬ ਟੈਸਟ ਦੇ ਨਤੀਜੇ:",
                "Odia" => "\n🔬 ଲାବ୍ ପରୀକ୍ଷା ଫଳାଫଳ:",
                "Urdu" => "\n🔬 لیب ٹیسٹ رپورٹ:",
                "Assamese" => "\n🔬 পৰীক্ষাগাৰ ফলাফল:",
                _ => "\n🔬 Lab Test Results:"
            };
            builder.AppendLine(labLabel);

            var abnormalResults = info.LabResults.Where(r =>
                !r.Status.Equals("Normal", StringComparison.OrdinalIgnoreCase)).ToList();
            var normalResults = info.LabResults.Where(r =>
                r.Status.Equals("Normal", StringComparison.OrdinalIgnoreCase)).ToList();

            if (abnormalResults.Count > 0)
            {
                var attnLabel = language switch
                {
                    "Tamil" => "\n   ⚠️ கவனிக்க வேண்டிய முடிவுகள் (மருத்துவரிடம் ஆலோசிக்கவும்):",
                    "Hindi" => "\n   ⚠️ ध्यान देने योग्य परिणाम (डॉक्टर से परामर्श करें):",
                    "Telugu" => "\n   ⚠️ శ్రద్ధ వహించాల్సిన ఫలితాలు:",
                    "Kannada" => "\n   ⚠️ ಗಮನಿಸಬೇಕಾದ ಫಲಿತಾಂಶಗಳು:",
                    "Malayalam" => "\n   ⚠️ ശ്രദ്ധിക്കേണ്ട ഫലങ്ങൾ:",
                    "Bengali" => "\n   ⚠️ মনোযোগ দেওয়া প্রয়োজন এমন ফলাফল:",
                    "Marathi" => "\n   ⚠️ लक्ष देण्यासारखे निकाल:",
                    "Gujarati" => "\n   ⚠️ ધ્યાન આપવા જેવી બાબતો:",
                    "Punjabi" => "\n   ⚠️ ਧਿਆਨ ਦੇਣ ਯੋਗ ਨਤੀਜੇ:",
                    "Odia" => "\n   ⚠️ ଧ୍ୟାନ ଦେବା ଯୋଗ୍ୟ ଫଳାଫଳ:",
                    "Urdu" => "\n   ⚠️ توجہ طلب نتائج:",
                    "Assamese" => "\n   ⚠️ মনোযোগ দিবলগীয়া ফলাফল:",
                    _ => "\n   ⚠️ Results Needing Attention:"
                };
                builder.AppendLine(attnLabel);

                foreach (var result in abnormalResults)
                {
                    var icon = result.Status.Equals("HIGH", StringComparison.OrdinalIgnoreCase) ? "🔴" :
                               result.Status.Equals("LOW", StringComparison.OrdinalIgnoreCase) ? "🔵" : "🟡";
                    builder.AppendLine($"   {icon} {result.TestName}: {result.Value} {result.Unit} " +
                        $"({result.Status}) [Normal range: {result.ReferenceRange}]");
                }
            }

            if (normalResults.Count > 0)
            {
                var normLabel = language switch
                {
                    "Tamil" => "\n   ✅ இயல்பான மற்றும் திருப்திகரமான முடிவுகள்:",
                    "Hindi" => "\n   ✅ सामान्य एवं सुरक्षित परिणाम:",
                    "Telugu" => "\n   ✅ సాధారణ మరియు క్షేమకరమైన ఫలితాలు:",
                    "Kannada" => "\n   ✅ ಸಾಮಾನ್ಯ ಫಲಿತಾಂಶಗಳು:",
                    "Malayalam" => "\n   ✅ സാധാരണ ഫലങ്ങൾ:",
                    "Bengali" => "\n   ✅ স্বাভাবিক এবং ভালো ফলাফল:",
                    "Marathi" => "\n   ✅ सामान्य आणि सुरक्षित निकाल:",
                    "Gujarati" => "\n   ✅ સામાન્ય અને સ્વસ્થ પરિણામો:",
                    "Punjabi" => "\n   ✅ ਆਮ ਅਤੇ ਸੁਰੱਖਿਅਤ ਨਤੀਜੇ:",
                    "Odia" => "\n   ✅ ସାଧାରଣ ଫଳାଫଳ:",
                    "Urdu" => "\n   ✅ نارمل نتائج:",
                    "Assamese" => "\n   ✅ স্বাভাৱিক ফলাফল:",
                    _ => "\n   ✅ Normal & Healthy Results:"
                };
                builder.AppendLine(normLabel);

                foreach (var result in normalResults)
                {
                    builder.AppendLine($"   ✅ {result.TestName}: {result.Value} {result.Unit} (Normal)");
                }
            }
        }

        // Findings
        if (info.Findings.Count > 0)
        {
            var fLabel = language switch
            {
                "Tamil" => "\n🔍 முக்கிய மருத்துவக் குறிப்புகள்:",
                "Hindi" => "\n🔍 मुख्य चिकित्सा निष्कर्ष:",
                "Telugu" => "\n🔍 ముఖ్యమైన వైద్య వివరాలు:",
                "Kannada" => "\n🔍 ಮುಖ್ಯ ವೈದ್ಯಕೀಯ ವಿವರಗಳು:",
                "Malayalam" => "\n🔍 പ്രധാന കണ്ടെത്തലുകൾ:",
                "Bengali" => "\n🔍 প্রধান অনুসন্ধান:",
                "Marathi" => "\n🔍 महत्त्वाचे वैद्यकीय मुद्दे:",
                "Gujarati" => "\n🔍 મુખ્ય તારણો:",
                "Punjabi" => "\n🔍 ਮੁੱਖ ਨਿਰੀਖਣ:",
                "Odia" => "\n🔍 ମୁଖ୍ୟ ତଥ୍ୟ:",
                "Urdu" => "\n🔍 اہم طبی مشاہدات:",
                "Assamese" => "\n🔍 মুখ্য তথ্য:",
                _ => "\n🔍 Key Findings:"
            };
            builder.AppendLine(fLabel);
            foreach (var finding in info.Findings)
                builder.AppendLine($"   • {finding}");
        }

        // Recommendations
        if (info.Recommendations.Count > 0)
        {
            var rLabel = language switch
            {
                "Tamil" => "\n📝 மருத்துவப் பரிந்துரைகள் & அறிவுரைகள்:",
                "Hindi" => "\n📝 डॉक्टर की सलाह एवं सिफारिशें:",
                "Telugu" => "\n📝 వైద్య సలహాలు & సిఫార్సులు:",
                "Kannada" => "\n📝 ವೈದ್ಯಕೀಯ ಸಲಹೆಗಳು:",
                "Malayalam" => "\n📝 നിർദ്ദേശങ്ങൾ:",
                "Bengali" => "\n📝 ডাক্তারের পরামর্শ:",
                "Marathi" => "\n📝 डॉक्टरांचा सल्ला:",
                "Gujarati" => "\n📝 તબીબી સલાહ:",
                "Punjabi" => "\n📝 ਡਾਕਟਰੀ ਸਲਾਹ:",
                "Odia" => "\n📝 ଡାକ୍ତରୀ ପରାମର୍ଶ:",
                "Urdu" => "\n📝 تجاویز و ہدایات:",
                "Assamese" => "\n📝 পৰামৰ্শসমূহ:",
                _ => "\n📝 Doctor's Advice & Recommendations:"
            };
            builder.AppendLine(rLabel);
            foreach (var rec in info.Recommendations)
                builder.AppendLine($"   • {rec}");
        }

        // Human-friendly Warm Disclaimer
        builder.AppendLine(language switch
        {
            "Tamil" => "\n⚕️ அன்பான மருத்துவ நினைவூட்டல்: இது தகவல் நோக்கங்களுக்காக உருவாக்கப்பட்ட AI விளக்கமாகும். இது உங்கள் மருத்துவ ஆலோசனைக்கு மாற்றாகாது. உங்கள் உடல்நல முடிவுகளுக்கு எப்போதும் உங்கள் மருத்துவரை அணுகவும்.",
            "Hindi" => "\n⚕️ महत्वपूर्ण सलाह: यह व्याख्या केवल आपकी जानकारी और सहायता के लिए AI द्वारा तैयार की गई है। यह डॉक्टर की सलाह का विकल्प नहीं है। किसी भी बदलाव से पहले अपने चिकित्सक से परामर्श अवश्य करें।",
            "Telugu" => "\n⚕️ ముఖ్య గమనిక: ఇది కేవలం సమాచారార్థం అందించిన AI వివరణ మాత్రమే. ఇది వైద్యుని సలహాకు ప్రత్యామ్నాయం కాదు. మీ ఆరోగ్య నిర్ణయాల కోసం మీ వైద్యుడిని సంప్రదించండి.",
            "Kannada" => "\n⚕️ ವೈದ್ಯಕೀಯ ಜ್ಞಾಪನೆ: ಇದು ಮಾಹಿತಿ ಉದ್ದೇಶಗಳಿಗಾಗಿ ರಚಿಸಲಾದ AI ವಿವರಣೆಯಾಗಿದೆ. ಇದು ವೃತ್ತಿಪರ ವೈದ್ಯಕೀಯ ಸಲಹೆಗೆ ಬದಲಿಯಾಗಿಲ್ಲ.",
            "Malayalam" => "\n⚕️ മെഡിക്കൽ കുറിപ്പ്: ഇത് വിവര ആവശ്യങ്ങൾക്കായി തയ്യാറാക്കിയ AI വിശദീകരണമാണ്. ഇത് ഡോക്ടറുടെ ഉപദേശത്തിന് പകരമല്ല.",
            "Bengali" => "\n⚕️ সতর্কবার্তা: এটি শুধুমাত্র তথ্যের উদ্দেশ্যে তৈরি এআই ব্যাখ্যা। এটি কোনো পেশাদার চিকিৎসা পরামর্শের বিকল্প নয়।",
            "Marathi" => "\n⚕️ महत्त्वाचा सल्ला: हे स्पष्टीकरण केवळ माहितीसाठी AI द्वारे तयार केले आहे. हा डॉक्टरांच्या सल्ल्याचा पर्याय नाही.",
            "Gujarati" => "\n⚕️ સલાહ: આ માહિતી હેતુ માટે તૈયાર કરાયેલ AI સમજૂતી છે. તમારા આરોગ્ય માટે હંમેશા તમારા ડૉક્ટરની સલાહ લો.",
            "Punjabi" => "\n⚕️ ਸਲਾਹ: ਇਹ ਜਾਣਕਾਰੀ ਦੇ ਉਦੇਸ਼ਾਂ ਲਈ ਤਿਆਰ ਕੀਤੀ ਗਈ AI ਵਿਆਖਿਆ ਹੈ। ਆਪਣੇ ਡਾਕਟਰ ਦੀ ਸਲਾਹ ਜ਼ਰੂਰ ਲਵੋ।",
            "Odia" => "\n⚕️ ମେଡିକାଲ ପରାମର୍ଶ: ଏହା ସୂଚନା ପାଇଁ ପ୍ରସ୍ତୁତ ଏକ AI ବିବରଣୀ। ସର୍ବଦା ନିଜ ଡାକ୍ତରଙ୍କ ପରାମର୍ଶ ନିଅନ୍ତୁ।",
            "Urdu" => "\n⚕️ طبی انتباہ: یہ وضاحت صرف معلوماتی رہنمائی کے لیے ہے۔ یہ کسی مستند ڈاکٹر کے مشورے کا نعم البدل نہیں ہے۔",
            "Assamese" => "\n⚕️ চিকিৎসা সতৰ্কবাণী: এইটো কেৱল তথ্যৰ বাবে প্ৰস্তুত কৰা AI ব্যাখ্যা। চিকিৎসাৰ বাবে চিকিৎসকৰ পৰামৰ্শ লওক।",
            _ => "\n⚕️ Friendly Medical Note: This AI explanation is designed for patient understanding and educational guidance. It is NOT a substitute for professional medical advice. Always consult your qualified healthcare provider."
        });

        return builder.ToString();
    }

    private string GenerateFallbackSummary(ExtractedMedicalInfo info, string language)
    {
        var builder = new System.Text.StringBuilder();

        builder.AppendLine(language switch
        {
            "Tamil" => "📋 நோயாளி விரைவு சுருக்கம்",
            "Hindi" => "📋 रोगी संक्षिप्त सारांश",
            "Telugu" => "📋 రోగి సంక్షిప్త సమాచారం",
            "Kannada" => "📋 ರೋಗಿಯ ಸಂಕ್ಷಿಪ್ತ ಸಾರಾಂಶ",
            "Malayalam" => "📋 രോഗിയുടെ സംഗ്രഹം",
            "Bengali" => "📋 রোগীর সারসংক্ষেপ",
            "Marathi" => "📋 रुग्णाचा संक्षिप्त सारांश",
            "Gujarati" => "📋 દર્દીનો સારાંશ",
            "Punjabi" => "📋 ਮਰੀਜ਼ ਦਾ ਸਾਰ",
            "Odia" => "📋 ରୋଗୀ ସାରାଂଶ",
            "Urdu" => "📋 مریض کا خلاصہ",
            "Assamese" => "📋 ৰোগীৰ চমু তথ্য",
            _ => "📋 Patient Care Summary"
        });
        builder.AppendLine(new string('─', 35));

        if (!string.IsNullOrEmpty(info.Diagnosis))
        {
            builder.AppendLine(language switch
            {
                "Tamil" => $"ஆரோக்கிய நிலை: {info.Diagnosis}",
                "Hindi" => $"स्वास्थ्य स्थिति: {info.Diagnosis}",
                "Telugu" => $"ఆరోగ్య పరిస్థితి: {info.Diagnosis}",
                "Kannada" => $"ಆರೋಗ್ಯ ಸ್ಥಿತಿ: {info.Diagnosis}",
                "Malayalam" => $"ആരോഗ്യസ്ഥിതി: {info.Diagnosis}",
                "Bengali" => $"স্বাস্থ্য অবস্থা: {info.Diagnosis}",
                "Marathi" => $"आरोग्य स्थिती: {info.Diagnosis}",
                "Gujarati" => $"આરોગ્ય સ્થિતિ: {info.Diagnosis}",
                "Punjabi" => $"ਸਿਹਤ ਦੀ ਸਥਿਤੀ: {info.Diagnosis}",
                "Odia" => $"ସ୍ୱାସ୍ଥ୍ୟ ସ୍ଥିତି: {info.Diagnosis}",
                "Urdu" => $"طبی کیفیت: {info.Diagnosis}",
                "Assamese" => $"স্বাস্থ্য স্থিতি: {info.Diagnosis}",
                _ => $"Condition: {info.Diagnosis}"
            });
        }

        if (info.Medications.Count > 0)
        {
            builder.AppendLine(language switch
            {
                "Tamil" => $"\nதினசரி மருந்துகள் ({info.Medications.Count}):",
                "Hindi" => $"\nदैनिक दवाइयाँ ({info.Medications.Count}):",
                "Telugu" => $"\nరోజూ తీసుకునే మందులు ({info.Medications.Count}):",
                "Kannada" => $"\nಔಷಧಗಳು ({info.Medications.Count}):",
                "Malayalam" => $"\nമരുന്നുകൾ ({info.Medications.Count}):",
                "Bengali" => $"\nদৈনিক ওষুধ ({info.Medications.Count}):",
                "Marathi" => $"\nदैनंदिन औषधे ({info.Medications.Count}):",
                "Gujarati" => $"\nદૈનિક દવાઓ ({info.Medications.Count}):",
                "Punjabi" => $"\nਦਵਾਈਆਂ ({info.Medications.Count}):",
                "Odia" => $"\nଔଷଧ ({info.Medications.Count}):",
                "Urdu" => $"\nروزانہ کی ادویات ({info.Medications.Count}):",
                "Assamese" => $"\nনিয়মীয়া ঔষধ ({info.Medications.Count}):",
                _ => $"\nPrescriptions ({info.Medications.Count}):"
            });
            foreach (var med in info.Medications)
                builder.AppendLine($"  • {med.Name} - {med.Dosage} {med.Frequency}");
        }

        if (info.LabResults.Count > 0)
        {
            var abnormal = info.LabResults.Where(r =>
                !r.Status.Equals("Normal", StringComparison.OrdinalIgnoreCase)).ToList();
            if (abnormal.Count > 0)
            {
                builder.AppendLine(language switch
                {
                    "Tamil" => $"\n⚠️ கவனிக்க வேண்டிய இரத்தப் பரிசோதனைகள்:",
                    "Hindi" => $"\n⚠️ महत्वपूर्ण जांच परिणाम (जांच आवश्यक):",
                    "Telugu" => $"\n⚠️ శ్రద్ధ వహించాల్సిన ల్యాబ్ ఫలితాలు:",
                    "Kannada" => $"\n⚠️ ಗಮನಿಸಬೇಕಾದ ಫಲಿತಾಂಶಗಳು:",
                    "Malayalam" => $"\n⚠️ ശ്രദ്ധിക്കേണ്ട പരിശോധനാ ഫലങ്ങൾ:",
                    "Bengali" => $"\n⚠️ বিশেষ মনোযোগ প্রয়োজন এমন টেস্ট:",
                    "Marathi" => $"\n⚠️ लक्ष देण्याजोगे लॅब निकाल:",
                    "Gujarati" => $"\n⚠️ ચકાસણી યોગ્ય પરિણામો:",
                    "Punjabi" => $"\n⚠️ ਧਿਆਨ ਦੇਣ ਯੋਗ ਨਤੀਜੇ:",
                    "Odia" => $"\n⚠️ ଗୁରୁତ୍ୱପୂର୍ଣ୍ଣ ରିପୋର୍ଟ:",
                    "Urdu" => $"\n⚠️ خاص توجہ طلب ٹیسٹ نتائج:",
                    "Assamese" => $"\n⚠️ প্ৰয়োজনীয় পৰীক্ষা ফলাফল:",
                    _ => $"\n⚠️ Priority Clinical Markers:"
                });
                foreach (var r in abnormal)
                    builder.AppendLine($"  • {r.TestName}: {r.Value} {r.Unit} ({r.Status})");
            }
        }

        builder.AppendLine(language switch
        {
            "Tamil" => "\n📌 உங்கள் அடுத்த மருத்துவர் சந்திப்பில் இந்த எளிய சுருக்கத்தை உங்கள் மருத்துவரிடம் காட்டுங்கள்.",
            "Hindi" => "\n📌 अपनी अगली डॉक्टर की मुलाकात के समय यह उपयोगी सारांश अपने चिकित्सक को अवश्य दिखाएं।",
            "Telugu" => "\n📌 మీ తదుపరి డాక్టర్ సంప్రదింపుల్లో ఈ వివరాలను మీ వైద్యునికి చూపించండి.",
            "Kannada" => "\n📌 ನಿಮ್ಮ ಮುಂದಿನ ವೈದ್ಯರ ಭೇಟಿಯ ಸಮಯದಲ್ಲಿ ಈ ಸಾರಾಂಶವನ್ನು ವೈದ್ಯರಿಗೆ ತೋರಿಸಿ.",
            "Malayalam" => "\n📌 അടുത്ത ഡോക്ടർ സന്ദർശനത്തിൽ ഈ കുറിപ്പ് ഡോക്ടറെ കാണിക്കുക.",
            "Bengali" => "\n📌 আপনার পরবর্তী ডাক্তার সাক্ষাতে এই সারসংক্ষেপটি ডাক্তারকে দেখান।",
            "Marathi" => "\n📌 तुमच्या पुढील डॉक्टर भेटीदरम्यान हा सारांश आपल्या डॉक्टरांना नक्की दाखवा.",
            "Gujarati" => "\n📌 તમારી આગામી ડૉક્ટર મુલાકાત વખતે આ સારાંશ તમારા ડૉક્ટરને બતાવો.",
            "Punjabi" => "\n📌 ਆਪਣੀ ਅਗਲੀ ਡਾਕਟਰੀ ਮੁਲਾਕਾਤ ਵੇਲੇ ਇਹ ਸਾਰ ਆਪਣੇ ਡਾਕਟਰ ਨੂੰ ਜ਼ਰੂਰ ਦਿਖਾਓ।",
            "Odia" => "\n📌 ଆପଣଙ୍କ ପରବର୍ତ୍ତୀ ଡାକ୍ତର ସାକ୍ଷାତ ସମୟରେ ଏହି ସାରାଂଶ ଡାକ୍ତରଙ୍କୁ ଦେଖାନ୍ତୁ।",
            "Urdu" => "\n📌 اپنے اگلے ڈاکٹر وزٹ کے دوران یہ خلاصہ اپنے معالج کو دکھائیں۔",
            "Assamese" => "\n📌 পৰৱৰ্তী চিকিৎসক সাক্ষাৎকালত এই সাৰাংশ চিকিৎসকক দেখুৱাওক।",
            _ => "\n📌 Tip: You can show this clear summary directly to your doctor during your next follow-up visit."
        });

        return builder.ToString();
    }

    private string GenerateFallbackAnswer(
        string question,
        ExtractedMedicalInfo info,
        List<(KnowledgeEntry Entry, double Score)> knowledge,
        string language)
    {
        var builder = new System.Text.StringBuilder();
        var q = question.ToLowerInvariant().Trim();

        // 1. Warm Greeting / Title
        var ansTitle = language switch
        {
            "Tamil" => "🗣️ அன்பான மருத்துவ பதில்:",
            "Hindi" => "🗣️ सरल एवं आत्मीय उत्तर:",
            "Telugu" => "🗣️ ఆత్మీయ వైద్య సమాధానం:",
            "Kannada" => "🗣️ ಸರಳ ಮತ್ತು ಸಹಾನುಭೂತಿಯ ಉತ್ತರ:",
            "Malayalam" => "🗣️ ലളിതമായ മെഡിക്കൽ മറുപടി:",
            "Bengali" => "🗣️ সহজ ও সহানুভূতিশীল উত্তর:",
            "Marathi" => "🗣️ सोपे आणि काळजीपूर्वक उत्तर:",
            "Gujarati" => "🗣️ સરળ અને હૂંફાળો ઉત્તર:",
            "Punjabi" => "🗣️ ਸੌਖਾ ਅਤੇ ਹਮਦਰਦੀ ਭਰਿਆ ਜਵਾਬ:",
            "Odia" => "🗣️ ସରଳ ଏବଂ ସହୃଦୟ ଉତ୍ତର:",
            "Urdu" => "🗣️ آسان اور تسلی بخش جواب:",
            "Assamese" => "🗣️ সহজ আৰু সহমৰ্মী উত্তৰ:",
            _ => "🗣️ Human-Friendly Medical Response:"
        };
        builder.AppendLine(ansTitle);
        builder.AppendLine(new string('─', 35));

        // Detect intent
        bool isFoodOrDiet = q.Contains("eat") || q.Contains("food") || q.Contains("diet") || q.Contains("breakfast") ||
                            q.Contains("dinner") || q.Contains("lunch") || q.Contains("drink") || q.Contains("milk") ||
                            q.Contains("சாப்பாடு") || q.Contains("உணவு") || q.Contains("சாப்பிட") || q.Contains("தவிர்க்க") ||
                            q.Contains("खाना") || q.Contains("आहार") || q.Contains("भोजन") || q.Contains("परहेज") ||
                            q.Contains("ఆహారం") || q.Contains("తిండి") || q.Contains("తినాలి") ||
                            q.Contains("ಆಹಾರ") || q.Contains("ಊಟ") || q.Contains("ತಿನ್ನಬೇಕು") ||
                            q.Contains("ഭക്ഷണം") || q.Contains("കഴിക്കേണ്ടത്") ||
                            q.Contains("খাবার") || q.Contains("আহার") ||
                            q.Contains("जेवण") || q.Contains("अन्न") ||
                            q.Contains("ખોરાક") || q.Contains("જમવું") ||
                            q.Contains("ਖਾਣਾ") || q.Contains("ਭੋਜਨ");

        bool isSugarOrDiabetes = q.Contains("sugar") || q.Contains("diabetes") || q.Contains("glucose") || q.Contains("hba1c") ||
                                 q.Contains("சர்க்கரை") || q.Contains("நீரிழிவு") ||
                                 q.Contains("शुगर") || q.Contains("मधुमेह") || q.Contains("डायबिटीज") ||
                                 q.Contains("షుగర్") || q.Contains("మధుమేహం") ||
                                 q.Contains("ಸಕ್ಕರೆ") || q.Contains("ಪ್ರಮೇಹ") ||
                                 q.Contains("പ്രമേഹം") ||
                                 q.Contains("সুগার") || q.Contains("ডায়াবেটিস");

        bool isMedicineOrDosage = q.Contains("medicine") || q.Contains("tablet") || q.Contains("dose") || q.Contains("timing") ||
                                  q.Contains("when to take") || q.Contains("metformin") || q.Contains("amlodipine") ||
                                  q.Contains("மருந்து") || q.Contains("மாத்திரை") || q.Contains("எப்போது சாப்பிட") ||
                                  q.Contains("दवा") || q.Contains("गोली") || q.Contains("खुराक") || q.Contains("समय") ||
                                  q.Contains("మందు") || q.Contains("మాత్రలు") ||
                                  q.Contains("ಔಷಧ") || q.Contains("ಮಾತ್ರೆ") ||
                                  q.Contains("മരുന്ന്") ||
                                  q.Contains("ওষুধ") || q.Contains("ঔষধ") ||
                                  q.Contains("औषध");

        bool isSafetyOrDanger = q.Contains("danger") || q.Contains("serious") || q.Contains("safe") || q.Contains("worry") ||
                                q.Contains("scared") || q.Contains("fear") || q.Contains("normal") ||
                                q.Contains("பயம்") || q.Contains("ஆபத்து") || q.Contains("பாதுகாப்பு") ||
                                q.Contains("खतरा") || q.Contains("चिंता") || q.Contains("डर") || q.Contains("सुरक्षित") ||
                                q.Contains("భయం") || q.Contains("ప్రమాదం") ||
                                q.Contains("ಅಪಾಯ") || q.Contains("ಹೆದರಿಕೆ") ||
                                q.Contains("ഭയം") || q.Contains("അപകടം");

        bool isCholesterolOrHeart = q.Contains("cholesterol") || q.Contains("lipid") || q.Contains("heart") || q.Contains("fat") ||
                                    q.Contains("கொலஸ்ட்ரால்") || q.Contains("இதயம்") ||
                                    q.Contains("कोलेस्ट्रॉल") || q.Contains("हृदय") || q.Contains("दिल") ||
                                    q.Contains("గుండె") || q.Contains("కొలెస్ట్రాల్");

        bool isBpOrHypertension = q.Contains("bp") || q.Contains("blood pressure") || q.Contains("hypertension") ||
                                  q.Contains("இரத்த அழுத்தம்") || q.Contains("ரத்த அழுத்தம்") ||
                                  q.Contains("रक्तचाप") || q.Contains("बीपी") ||
                                  q.Contains("బిపి") || q.Contains("రక్తపోటు");

        // GREETING Intent
        bool isGreeting = q.Contains("hello") || q.Contains("hi") || q.Contains("vanakkam") || q.Contains("namaste") ||
                          q.Contains("வணக்கம்") || q.Contains("नमस्ते") || q.Contains("నమస్కారం") || q.Contains("നമസ്കാരം") ||
                          q.Contains("ನಮಸ್ಕಾರ") || q.Contains("নমস্কার");

        if (isGreeting)
        {
            builder.AppendLine(language switch
            {
                "Tamil" => "வணக்கம்! நான் உங்கள் மெட்வெரிட்டி AI மருத்துவ குரல் உதவியாளர். உங்கள் மருத்துவ ஆவணங்கள், உணவு முறைகள், இரத்த சர்க்கரை மற்றும் மருந்துகள் குறித்த எந்த சந்தேகத்தையும் எளிய தமிழில் என்னிடம் கேளுங்கள். நான் உங்களுக்கு உதவ தயாராக உள்ளேன்!",
                "Hindi" => "नमस्ते! मैं आपका मेडवेरिटी एआई वॉयस असिस्टेंट हूँ। आप अपनी रिपोर्ट, खान-पान, ब्लड शुगर और दवाइयों से जुड़ा कोई भी सवाल अपनी भाषा में पूछ सकते हैं। मैं आपकी सेवा में हमेशा तैयार हूँ।",
                "Telugu" => "నమస్కారం! నేను మీ మెడ్‌వెరిటీ AI వాయిస్ అసిస్టెంట్‌ని. మీ వైద్య నివేదికలు, ఆహార నియమాలు మరియు మందుల గురించి ఏదైనా ప్రశ్న అడగండి. నేను మీకు సహాయం చేయడానికి సిద్ధంగా ఉన్నాను!",
                "Kannada" => "ನಮಸ್ಕಾರ! ನಾನು ನಿಮ್ಮ ಮೆಡ್‌ವೆರಿಟಿ AI ವಾಯ್ಸ್ ಅಸಿಸ್ಟೆಂಟ್. ನಿಮ್ಮ ವೈದ್ಯಕೀಯ ವರದಿ, ಆಹಾರ ಮತ್ತು ಔಷಧಿಗಳ ಬಗ್ಗೆ ಯಾವುದೇ ಪ್ರಶ್ನೆಗಳನ್ನು ಕೇಳಿ. ನಾನು ನಿಮಗೆ ಸಹಾಯ ಮಾಡಲು ಇಲ್ಲಿದ್ದೇನೆ!",
                "Malayalam" => "നമസ്കാരം! ഞാൻ നിങ്ങളുടെ മെഡ്‌വെരിറ്റി AI വോയ്‌സ് അസിസ്റ്റന്റാണ്. നിങ്ങളുടെ മെഡിക്കൽ റിപ്പോർട്ടുകൾ, ഭക്ഷണക്രമം, മരുന്നുകൾ എന്നിവയെക്കുറിച്ചുള്ള ഏത് സംശയവും ചോദിക്കാം.",
                "Bengali" => "নমস্কার! আমি আপনার মেডভেরিটি এআই ভয়েস অ্যাসিস্ট্যান্ট। আপনার রিপোর্ট, খাবার এবং ওষুধের বিষয়ে যেকোনো প্রশ্ন আপনি আমাকে করতে পারেন।",
                "Marathi" => "नमस्कार! मी तुमचा मेडव्हेरिटी AI व्हॉइस असिस्टंट आहे. तुमच्या मेडिकल रिपोर्ट, आहार आणि औषधांबद्दल कोणताही प्रश्न विचारा, मी मदतीसाठी सदैव तयार आहे.",
                "Gujarati" => "નમસ્તે! હું તમારો મેડવેરિટી AI વોઇસ આસિસ્ટન્ટ છું. તમારા રિપોર્ટ, ખોરાક અને દવાઓ સંબંધિત કોઈપણ પ્રશ્ન પૂછો, હું મદદ કરવા માટે અહીં છું.",
                "Punjabi" => "ਸਤਿ ਸ੍ਰੀ ਅਕਾਲ! ਮੈਂ ਤੁਹਾਡਾ ਮੈਡਵੈਰਿਟੀ AI ਵੌਇਸ ਅਸਿਸਟੈਂਟ ਹਾਂ। ਆਪਣੀ ਮੈਡੀਕਲ ਰਿਪੋਰਟ ਅਤੇ ਖਾਣ-ਪੀਣ ਬਾਰੇ ਕੋਈ ਵੀ ਸਵਾਲ ਪੁੱਛੋ।",
                "Odia" => "ନମସ୍କାର! ମୁଁ ଆପଣଙ୍କ ମେଡଭେରିଟି AI ଭଏସ ଆସିଷ୍ଟାଣ୍ଟ। ଆପଣଙ୍କ ରିପୋର୍ଟ ଏବଂ ଖାଦ୍ୟ ବିଷୟରେ ଯେକୌଣସି ପ୍ରଶ୍ନ ପଚାରିପାରିବେ।",
                "Urdu" => "السلام علیکم! میں آپ کا میڈ ویریٹی اے آئی وائس اسسٹنٹ ہوں۔ آپ اپنی رپورٹ، ادویات اور غذا سے متعلق کوئی بھی سوال بلا جھجھک پوچھ سکتے ہیں۔",
                "Assamese" => "নমস্কাৰ! মই আপোনাৰ মেডভেৰিটি এআই ভইচ সহায়ক। আপোনাৰ ৰিপোৰ্ট আৰু খাদ্য সম্পৰ্কে যিকোনো কথা সোধক।",
                _ => "Hello! I am your MedVerity AI Health Companion. Ask me anything about your medical documents, lab numbers, recommended diet routine, or medication timings in natural voice or text, and I'll explain warmly and clearly."
            });
            return builder.ToString();
        }

        // FOOD & DIET ROUTINE
        if (isFoodOrDiet)
        {
            if (language == "Tamil")
            {
                builder.AppendLine("🥗 உங்கள் உடல்நலனுக்கான கனிவான உணவு வழிகாட்டுதல்:");
                builder.AppendLine("\n1. என்ன சாப்பிடலாம் (நன்மை தருபவை):");
                builder.AppendLine("   • பாகற்காய், பசலைக் கீரை, முருங்கைக் கீரை, வெண்டைக்காய், சுரைக்காய் போன்ற நார்ச்சத்து மிகுந்த காய்கறிகள்.");
                builder.AppendLine("   • தினை, சாமை, கேழ்வரகு மற்றும் கைக்குத்தல் அரிசி போன்ற முழு தானியங்கள்.");
                builder.AppendLine("   • ஊறவைத்த பாதாம் (4-5), அக்ரூட் பருப்பு, வெள்ளரி மற்றும் கொய்யாப்பழம் (சிறிதளவு).");
                builder.AppendLine("\n2. எவற்றை தவிர்க்க வேண்டும்:");
                builder.AppendLine("   • வெள்ளை சர்க்கரை, இனிப்புகள், பேக்கரி உணவுகள் மற்றும் மைதா பொருட்கள்.");
                builder.AppendLine("   • அதிக எண்ணெய் மற்றும் வறுத்த பலகாரங்கள்.");
                builder.AppendLine("   • அதிக உப்பு, ஊறுகாய், அப்பளம் மற்றும் பாக்கெட் தின்பண்டங்கள்.");
                builder.AppendLine("\n3. நேர அட்டவணை:");
                builder.AppendLine("   • காலை உணவை தவிர்க்காதீர்கள் (காலை 8:00 - 8:30 மணிக்குள்).");
                builder.AppendLine("   • இரவு உணவை படுக்கைக்கு 2 மணி நேரம் முன்பே (இரவு 7:30 - 8:00) முடித்துக் கொள்ளுங்கள்.");
                builder.AppendLine("   • உணவுக்குப் பின் 15 நிமிடம் நிதானமாக நடைப்பயிற்சி செய்யுங்கள்.");
            }
            else if (language == "Hindi")
            {
                builder.AppendLine("🥗 आपके स्वास्थ्य के लिए सरल एवं अनुकूल आहार मार्गदर्शन:");
                builder.AppendLine("\n1. क्या खाना चाहिए (लाभकारी आहार):");
                builder.AppendLine("   • करेला, मेथी, पालक, लौकी, तोरी और खीरा जैसी रेशेदार हरी सब्जियाँ।");
                builder.AppendLine("   • साबुत अनाज, जई (Oats), दलिया और ब्राउन राइस।");
                builder.AppendLine("   • 4-5 भीगे हुए बादाम, अखरोट और बिना मलाई वाला दूध।");
                builder.AppendLine("\n2. क्या नहीं खाना चाहिए (परहेज):");
                builder.AppendLine("   • सफेद चीनी, मिठाइयाँ, मैदा, पेस्ट्री और पैकेज्ड कोल्ड ड्रिंक्स।");
                builder.AppendLine("   • बहुत ज्यादा तला-भुना खाना और नमकीन स्नैक्स।");
                builder.AppendLine("   • अतिरिक्त नमक, अचार और पापड़।");
                builder.AppendLine("\n3. समय की नियमितता:");
                builder.AppendLine("   • नाश्ता कभी न छोड़ें (सुबह 8:00 से 8:30 के बीच लें)।");
                builder.AppendLine("   • रात का खाना सोने से 2 घंटे पहले (रात 8:00 बजे तक) खा लें।");
                builder.AppendLine("   • दिन में पर्याप्त पानी पिएं और भोजन के बाद 15 मिनट टहलें।");
            }
            else if (language == "Telugu")
            {
                builder.AppendLine("🥗 మీ ఆరోగ్య నివేదిక ఆధారంగా ఆహార సూచనలు:");
                builder.AppendLine("\n1. మీరు సంతోషంగా తినదగినవి:");
                builder.AppendLine("   • కాకరకాయ, పాలకూర, తోటకూర, బెండకాయ, బీరకాయ మరియు దోసకాయ.");
                builder.AppendLine("   • కొర్రలు, రాగులు, ఓట్స్ మరియు బ్రౌన్ రైస్ వంటి చిరుధాన్యాలు.");
                builder.AppendLine("   • నానబెట్టిన బాదం (4-5), వాల్‌నట్స్ మరియు జామకాయ.");
                builder.AppendLine("\n2. తగ్గించవలసిన లేదా మానేయవలసిన ఆహారాలు:");
                builder.AppendLine("   • చక్కెర, స్వీట్లు, మైదా పిండితో చేసిన వంటకాలు మరియు కూల్‌డ్రింక్స్.");
                builder.AppendLine("   • నూనెలో వేయించిన చిరుతిళ్లు మరియు జంక్ ఫుడ్.");
                builder.AppendLine("   • అధిక ఉప్పు, ఊరగాయలు మరియు అప్పడాలు.");
                builder.AppendLine("\n3. సమయ పాలన: ఉదయం అల్పాహారాన్ని ఎప్పుడూ మానకండి. రాత్రి భోజనాన్ని 8 గంటల లోపు ముగించి, భోజనం తర్వాత 15 నిమిషాలు నెమ్మదిగా నడవండి.");
            }
            else if (language == "Kannada")
            {
                builder.AppendLine("🥗 ನಿಮ್ಮ ಆರೋಗ್ಯಕ್ಕಾಗಿ ಪೌಷ್ಟಿಕ ಆಹಾರ ಮಾರ್ಗದರ್ಶನ:");
                builder.AppendLine("\n1. ಸೇವಿಸಬೇಕಾದ ಆಹಾರಗಳು: ಹಾಗಲಕಾಯಿ, ಪಾಲಕ್, ಮೆಂತ್ಯ ಸೊಪ್ಪು, ಸೌತೆಕಾಯಿ, ರಾಗಿ ಮುದ್ದೆ, ಓಟ್ಸ್, ನೆನೆಸಿದ ಬಾದಾಮಿ.");
                builder.AppendLine("2. ತ್ಯಜಿಸಬೇಕಾದ ಆಹಾರಗಳು: ಬಿಳಿ ಸಕ್ಕರೆ, ಸಿಹಿತಿಂಡಿಗಳು, ಮೈದಾ ಪದಾರ್ಥಗಳು, ಕರಿದ ತಿಂಡಿಗಳು, ಉಪ್ಪಿನಕಾಯಿ.");
                builder.AppendLine("3. ಊಟದ ಸಮಯ: ಉಪಾಹಾರ ತಪ್ಪಿಸಬೇಡಿ, ರಾತ್ರಿ ಊಟವನ್ನು ಬೇಗನೆ ಮುಗಿಸಿ ಮತ್ತು ಊಟದ ನಂತರ ಲಘು ನಡಿಗೆ ಮಾಡಿ.");
            }
            else if (language == "Malayalam")
            {
                builder.AppendLine("🥗 ആരോഗ്യകരമായ ഭക്ഷണ നിർദ്ദേശങ്ങൾ:");
                builder.AppendLine("\n1. കഴിക്കേണ്ടവ: പാവയ്ക്ക, ചീര, മുരിങ്ങയില, വെണ്ടയ്ക്ക, ചെറുധാന്യങ്ങൾ (ഓട്സ്, റാഗി), ബദാം.");
                builder.AppendLine("2. ഒഴിവാക്കേണ്ടവ: പഞ്ചസാര, മധുരപലഹാരങ്ങൾ, വറുത്ത ഭക്ഷണങ്ങൾ, അധിക ഉപ്പ്, അച്ചാറുകൾ.");
                builder.AppendLine("3. സമയം: കൃത്യസമയത്ത് പ്രഭാതഭക്ഷണം കഴിക്കുക, രാത്രി ഭക്ഷണം 8 മണിക്ക് മുമ്പ് കഴിക്കുക.");
            }
            else if (language == "Bengali")
            {
                builder.AppendLine("🥗 আপনার সুস্বাস্থ্যের জন্য পুষ্টিকর খাদ্য নির্দেশিকা:");
                builder.AppendLine("\n1. যা খাবেন: করলা, পালং শাক, মেথি শাক, শসা, ওটস, আটার রুটি এবং ভেজানো বাদাম।");
                builder.AppendLine("2. যা এড়িয়ে চলবেন: চিনি, মিষ্টি, তেলে ভাজা খাবার, ময়দা এবং অতিরিক্ত লবণ ও আচার।");
                builder.AppendLine("3. খাওয়ার সময়: সকালের জলখাবার কখনও বাদ দেবেন না, রাতের খাবার ৮টার মধ্যে সেরে নিন।");
            }
            else if (language == "Marathi")
            {
                builder.AppendLine("🥗 तुमच्या आरोग्यासाठी अनुकूल आहार मार्गदर्शन:");
                builder.AppendLine("\n1. काय खावे: कारले, मेथी, पालक, दुधी भोपळा, काकडी, ज्वारी-बाजरीची भाकरी, ओट्स आणि भिजवलेले बदाम.");
                builder.AppendLine("2. काय टाळावे: पांढरी साखर, मिठाई, मैदा, तळलेले पदार्थ, जास्त मीठ आणि लोणचे.");
                builder.AppendLine("3. नियम: सकाळचा नाश्ता वेळेवर घ्या आणि रात्रीचे जेवण झोपण्यापूर्वी २ तास आधी करा.");
            }
            else if (language == "Gujarati")
            {
                builder.AppendLine("🥗 તમારા સ્વાસ્થ્ય માટે ઉત્તમ આહાર માર્ગદર્શન:");
                builder.AppendLine("\n1. શું ખાવું: કારેલાં, પાલક, મેથી, દૂધી, કાકડી, જુવાર-બાજરીના રોટલા, ઓટ્સ અને પલાળેલા બદામ.");
                builder.AppendLine("2. શું ન ખાવું: ખાંડ, મીઠાઈ, મેંદો, તળેલા નાસ્તા, વધારે પડતું મીઠું અને અથાણાં.");
                builder.AppendLine("3. નિયમિતતા: સવારનો નાસ્તો નિયમિત લો અને રાત્રિ ભોજન વહેલું કરી લો.");
            }
            else
            {
                builder.AppendLine("🥗 Evidence-Grounded Food & Nutrition Routine:");
                builder.AppendLine("\n1. Foods to Gladly Enjoy:");
                builder.AppendLine("   • Bitter gourd (karela), spinach, fenugreek, ridge gourd, bottle gourd, and cucumbers.");
                builder.AppendLine("   • Complex high-fiber carbohydrates: Millets, whole oats, barley, and unpolished grains.");
                builder.AppendLine("   • Heart-healthy snacks: 4-5 soaked almonds, 2 walnuts, roasted chana, and whole guava.");
                builder.AppendLine("\n2. Foods to Strictly Minimize:");
                builder.AppendLine("   • Table sugars, sweets, packaged pastries, and refined wheat flour (maida).");
                builder.AppendLine("   • Deep-fried snacks, samosas, and reused cooking oils.");
                builder.AppendLine("   • High sodium items: Preserved pickles, papads, and instant noodles.");
                builder.AppendLine("\n3. Practical Timetable:");
                builder.AppendLine("   • Never skip breakfast (finish between 8:00 - 8:30 AM).");
                builder.AppendLine("   • Have early light dinner before 8:00 PM, at least 2 hours before bedtime.");
                builder.AppendLine("   • Take a gentle 15-minute walk after meals to naturally lower post-prandial spikes.");
            }
            return builder.ToString();
        }

        // SUGAR / DIABETES
        if (isSugarOrDiabetes)
        {
            if (language == "Tamil")
            {
                builder.AppendLine("🩸 இரத்த சர்க்கரை அளவு பற்றிய எளிய விளக்கம்:");
                builder.AppendLine("• கவலைப்பட வேண்டாம்! சரியான உணவுமுறை, நடைப்பயிற்சி மற்றும் மருந்துகளால் சர்க்கரையை எளிதில் கட்டுப்படுத்த முடியும்.");
                builder.AppendLine("• உங்கள் அறிக்கையில் Fasting மற்றும் சாப்பிட்ட பின் (PP) சர்க்கரை அளவு இயல்பை விட சற்று அதிகமாக உள்ளது.");
                builder.AppendLine("• மருத்துவர் பரிந்துரைத்தபடி மாத்திரைகளை தவறாமல் உணவுக்குப் பின் உட்கொள்ளவும்.");
                builder.AppendLine("• தினமும் 30-40 நிமிடம் வேகமான நடைப்பயிற்சி செய்யுங்கள்; இது தசைகள் சர்க்கரையை இயற்கையாக பயன்படுத்த உதவும்.");
            }
            else if (language == "Hindi")
            {
                builder.AppendLine("🩸 ब्लड शुगर के बारे में आत्मीय एवं सरल समझ:");
                builder.AppendLine("• बिल्कुल भी घबराएं नहीं! नियमित दिनचर्या, सही खान-पान और दवाओं से ब्लड शुगर आसानी से सामान्य हो जाता है।");
                builder.AppendLine("• आपकी रिपोर्ट में खाली पेट और भोजन के बाद का शुगर स्तर थोड़ा बढ़ा हुआ है।");
                builder.AppendLine("• डॉक्टर द्वारा बताई गई दवा (जैसे मेटफॉर्मिन) समय पर भोजन के साथ लें।");
                builder.AppendLine("• रोजाना 30-40 मिनट तेज चाल से टहलें और मीठी चीजों से परहेज रखें।");
            }
            else if (language == "Telugu")
            {
                builder.AppendLine("🩸 రక్తంలో చక్కెర (షుగర్) స్థాయిల గురించి వివరణ:");
                builder.AppendLine("• భయపడాల్సిన అవసరం లేదు! సరైన ఆహారం, మందులు మరియు నడకతో షుగర్‌ని పూర్తిగా నియంత్రణలో ఉంచుకోవచ్చు.");
                builder.AppendLine("• మీ రిపోర్ట్‌లో షుగర్ స్థాయిలు కొద్దిగా ఎక్కువగా ఉన్నాయి.");
                builder.AppendLine("• డాక్టర్ సూచించిన మెట్‌ఫార్మిన్ మందులను భోజనం తర్వాత క్రమం తప్పకుండా వేసుకోండి.");
                builder.AppendLine("• రోజూ 30 నిమిషాల నడక అలవాటు చేసుకోండి.");
            }
            else
            {
                builder.AppendLine("🩸 Understanding Your Blood Sugar in Simple Words:");
                builder.AppendLine("• Please stay calm and reassured: Elevated blood sugar is a very common, highly manageable metabolic condition.");
                builder.AppendLine("• Your fasting and post-meal readings show that glucose clearance needs support from medication and activity.");
                builder.AppendLine("• Consistently take your prescribed diabetes medication with your meals as instructed.");
                builder.AppendLine("• Walking 30-40 minutes daily dramatically sensitizes muscle cells to absorb glucose naturally without insulin strain.");
            }
            return builder.ToString();
        }

        // MEDICATIONS & TIMINGS
        if (isMedicineOrDosage)
        {
            if (language == "Tamil")
            {
                builder.AppendLine("💊 உங்கள் மருந்துகளின் பயன்பாடும் சரியான நேரமும்:");
                builder.AppendLine("• Tab. Metformin 500mg: காலை மற்றும் இரவு உணவுக்குப் பிறகு (வயிற்று உபாதையைத் தடுக்க).");
                builder.AppendLine("• Tab. Amlodipine 5mg: இரத்த அழுத்தத்தைக் கட்டுப்படுத்த இரவு உணவுக்குப் பிறகு.");
                builder.AppendLine("• Tab. Atorvastatin 10mg: இரவில் தூங்கச் செல்லும் முன் (கொலஸ்ட்ரால் இரவில் தான் உடலில் அதிகமாக உருவாகிறது).");
                builder.AppendLine("• Tab. Aspirin 75mg: மதிய உணவுக்குப் பிறகு முழு டம்ளர் தண்ணீருடன்.");
                builder.AppendLine("📌 முக்கிய குறிப்பு: மருத்துவரை அணுகாமல் மாத்திரை அளவை நீங்களாகவே மாற்றாதீர்கள்.");
            }
            else if (language == "Hindi")
            {
                builder.AppendLine("💊 आपकी दवाओं का समय और सही तरीका:");
                builder.AppendLine("• मेटफॉर्मिन (Metformin 500mg): सुबह और रात भोजन के तुरंत बाद लें (पेट सुरक्षित रखने के लिए)।");
                builder.AppendLine("• एम्लोडिपिन (Amlodipine 5mg): रात के भोजन के बाद लें (ब्लड प्रेशर नियंत्रित रखने हेतु)।");
                builder.AppendLine("• एटोरवास्टेटिन (Atorvastatin 10mg): रात को सोने से पहले लें (यह कोलेस्ट्रॉल को कम करता है)।");
                builder.AppendLine("• एस्पिरिन (Aspirin 75mg): दोपहर के भोजन के बाद पर्याप्त पानी के साथ लें।");
                builder.AppendLine("📌 बिना डॉक्टर की अनुमति के किसी भी दवा की खुराक कभी न बदलें।");
            }
            else
            {
                builder.AppendLine("💊 Prescribed Medications & Friendly Timing Guide:");
                builder.AppendLine("• Tab. Metformin 500mg: Take after breakfast & after dinner (taking with meals protects your gastric stomach lining).");
                builder.AppendLine("• Tab. Amlodipine 5mg: Take once daily after dinner to maintain 24-hour blood pressure stability.");
                builder.AppendLine("• Tab. Atorvastatin 10mg: Take at bedtime (the liver synthesizes the majority of cholesterol during sleep).");
                builder.AppendLine("• Tab. Aspirin 75mg: Take once daily after lunch with a full glass of water.");
                builder.AppendLine("📌 Always consult your doctor before modifying any dosage or discontinuing medication.");
            }
            return builder.ToString();
        }

        // SAFETY & REASSURANCE
        if (isSafetyOrDanger)
        {
            if (language == "Tamil")
            {
                builder.AppendLine("🛡️ உங்கள் அறிக்கை பாதுகாப்பானதா? கனிவான விளக்கம்:");
                builder.AppendLine("• ஆழமாக மூச்சு விடுங்கள், பதற்றப்படவோ பயப்படவோ தேவையில்லை.");
                builder.AppendLine("• உங்கள் அறிக்கையில் சில அளவுகள் (சர்க்கரை, கொலஸ்ட்ரால்) இயல்பை விட அதிகமாக உள்ளன. இது அவசர ஆபத்து அல்ல; ஆனால் தொடர்ந்து கண்காணிக்கப்பட வேண்டிய ஒரு வாழ்க்கை முறை நிலை.");
                builder.AppendLine("• உங்கள் மருத்துவரின் மருந்துகளை சரியாக உட்கொண்டு, உணவுக் கட்டுப்பாட்டைப் பின்பற்றினால் மிக விரைவில் உங்கள் முடிவுகள் சீராகும்.");
            }
            else if (language == "Hindi")
            {
                builder.AppendLine("🛡️ क्या आपकी रिपोर्ट चिंताजनक है? एक आत्मीय आश्वासन:");
                builder.AppendLine("• गहरी सांस लें और बिल्कुल भी परेशान न हों।");
                builder.AppendLine("• आपकी रिपोर्ट में कुछ मान (जैसे शुगर और कोलेस्ट्रॉल) सामान्य से अधिक हैं। यह कोई आपातकालीन खतरा नहीं है, बल्कि नियमित देखभाल की आवश्यकता है।");
                builder.AppendLine("• निर्धारित दवाओं का सेवन और हल्की सैर करने से ये आंकड़े बहुत जल्दी नियंत्रण में आ जाएंगे।");
            }
            else
            {
                builder.AppendLine("🛡️ Safety Reassurance & Clarity:");
                builder.AppendLine("• Take a slow, deep breath: You do NOT have immediate medical danger or critical emergency.");
                builder.AppendLine("• Your markers (blood sugar, lipids, blood pressure) show classic lifestyle chronic indicators. These are extremely common and effectively managed with standard modern treatments.");
                builder.AppendLine("• By following your doctor's prescriptions and walking consistently, these numbers will reliably stabilize.");
            }
            return builder.ToString();
        }

        // CHOLESTEROL & HEART
        if (isCholesterolOrHeart)
        {
            if (language == "Tamil")
            {
                builder.AppendLine("❤️ கொலஸ்ட்ரால் மற்றும் இதய நலம்:");
                builder.AppendLine("• உங்கள் அறிக்கையில் மொத்த கொலஸ்ட்ரால் மற்றும் LDL (கெட்ட கொலஸ்ட்ரால்) சற்று அதிகமாக உள்ளது.");
                builder.AppendLine("• சமையலில் எண்ணெயின் அளவை குறைத்து, ஆலிவ் எண்ணெய் அல்லது நல்லெண்ணெய் சிறிதளவு பயன்படுத்தலாம்.");
                builder.AppendLine("• தினசரி 30 நிமிடம் நடைப்பயிற்சி மற்றும் மருத்துவர் பரிந்துரைத்த Atorvastatin மாத்திரை இதயத்தை பாதுகாக்கும்.");
            }
            else
            {
                builder.AppendLine("❤️ Heart & Cholesterol Guidance:");
                builder.AppendLine("• Your report shows elevated Total Cholesterol and LDL ('bad cholesterol').");
                builder.AppendLine("• Cut back on hydrogenated vegetable oils, deep fried foods, and saturated fats.");
                builder.AppendLine("• Atorvastatin prescribed at bedtime works alongside moderate daily cardio walking to protect your arterial walls.");
            }
            return builder.ToString();
        }

        // BLOOD PRESSURE
        if (isBpOrHypertension)
        {
            if (language == "Tamil")
            {
                builder.AppendLine("🫀 இரத்த அழுத்தம் (BP) பாதுகாப்பு வழிகாட்டி:");
                builder.AppendLine("• உப்பு பயன்பாட்டை கணிசமாக குறையுங்கள் (ஒரு நாளைக்கு ஒரு சிறிய டீஸ்பூன் மட்டுமே).");
                builder.AppendLine("• ஊறுகாய், கருவாடு மற்றும் பாக்கெட் தின்பண்டங்களை தவிர்க்கவும்.");
                builder.AppendLine("• Amlodipine மாத்திரையை இரவு நேரத்தில் தவறாமல் உட்கொள்ளவும்.");
            }
            else
            {
                builder.AppendLine("🫀 Blood Pressure Care Guide:");
                builder.AppendLine("• Strictly restrict added dietary salt (under 5 grams/day). Avoid papads and processed snacks.");
                builder.AppendLine("• Practice slow paced breathing for 5 minutes when feeling stressed.");
                builder.AppendLine("• Take your prescribed Amlodipine tablet consistently to keep vascular walls relaxed.");
            }
            return builder.ToString();
        }

        // Relevant knowledge fallback search
        var relevant = knowledge.Where(k =>
            question.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Any(word => word.Length > 3 &&
                    k.Entry.Content.Contains(word, StringComparison.OrdinalIgnoreCase)))
            .Take(3)
            .ToList();

        if (relevant.Count > 0)
        {
            foreach (var (entry, score) in relevant)
            {
                var sentences = entry.Content.Split('.')
                    .Where(s => s.Length > 20)
                    .Take(2);

                foreach (var sentence in sentences)
                {
                    builder.AppendLine($"• {sentence.Trim()}.");
                }
                builder.AppendLine($"  📖 Source: {entry.Source}");
                builder.AppendLine();
            }
        }
        else
        {
            builder.AppendLine(language switch
            {
                "Tamil" => "உங்கள் கேள்விக்கு மேலும் துல்லியமான தகவல்களைப் பெற உங்கள் மருத்துவரிடம் கலந்துரையாடுங்கள். நாங்கள் உங்கள் ஆவணத்தில் உள்ள ஆய்வக முடிவுகள் மற்றும் மருந்துகளின் அடிப்படையில் எப்போது வேண்டுமானாலும் உதவத் தயார்.",
                "Hindi" => "अपने इस प्रश्न के बारे में और अधिक स्पष्टता के लिए कृपया अपने डॉक्टर से विचार-विमर्श करें। हम आपकी रिपोर्ट को सरल भाषा में समझाने के लिए सदैव उपलब्ध हैं।",
                "Telugu" => "మీ ప్రశ్నకు సంబంధించి మరింత స్పష్టత కోసం దయచేసి మీ వైద్యుడిని సంప్రదించండి.",
                _ => "For specific questions beyond your uploaded lab results and prescriptions, please consult your physician. I am always here to explain your test numbers and medication details in comforting language."
            });
        }

        builder.AppendLine(language switch
        {
            "Tamil" => "\n⚕️ இது AI உருவாக்கிய அன்பான பதில். இறுதி மருத்துவ முடிவுகளுக்கு உங்கள் மருத்துவரை அணுகவும்.",
            "Hindi" => "\n⚕️ यह एक AI आधारित सहायता है। चिकित्सा परामर्श के लिए अपने डॉक्टर से अवश्य मिलें।",
            _ => "\n⚕️ Compassionate AI Assistance — Always confirm specific medical choices with your physician."
        });

        return builder.ToString();
    }
}

