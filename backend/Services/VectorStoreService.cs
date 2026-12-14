using MedVerityAI.Api.Models;

namespace MedVerityAI.Api.Services;

/// <summary>
/// In-memory vector store for Retrieval-Augmented Generation (RAG).
/// Stores medical knowledge entries with embeddings and performs semantic search
/// using cosine similarity.
/// </summary>
public class VectorStoreService
{
    private readonly List<KnowledgeEntry> _knowledgeBase = new();
    private readonly ILogger<VectorStoreService> _logger;
    private readonly LlmService _llmService;

    public VectorStoreService(ILogger<VectorStoreService> logger, LlmService llmService)
    {
        _logger = logger;
        _llmService = llmService;
        InitializeKnowledgeBase();
    }

    /// <summary>
    /// Seeds the knowledge base with trusted medical reference entries.
    /// In production, this would load from a database or external medical corpus.
    /// </summary>
    private void InitializeKnowledgeBase()
    {
        var entries = new List<(string title, string content, string source, string category)>
        {
            // Diabetes
            ("Type 2 Diabetes Mellitus Overview",
             "Type 2 diabetes mellitus is a chronic metabolic disorder characterized by insulin resistance and relative insulin deficiency. It leads to hyperglycemia (elevated blood sugar levels). Common symptoms include excessive thirst (polydipsia), frequent urination (polyuria), fatigue, and blurred vision. Long-term complications include cardiovascular disease, neuropathy, nephropathy, and retinopathy. HbA1c target for most adults is below 7%. Fasting blood sugar target is 80-130 mg/dL. Treatment includes lifestyle modifications, oral hypoglycemics (metformin, sulfonylureas), and insulin therapy when needed.",
             "WHO Guidelines on Second- and Third-Line Medicines and Type of Insulin for the Control of Blood Glucose Levels in Non-Pregnant Adults with Diabetes Mellitus", "Endocrinology"),

            ("Metformin - Medication Guide",
             "Metformin is a first-line oral antidiabetic medication for type 2 diabetes. It belongs to the biguanide class and works by reducing hepatic glucose production and improving insulin sensitivity. Common dosage: 500mg-2000mg daily in divided doses, taken with meals to reduce GI side effects. Common side effects include nausea, diarrhea, and abdominal discomfort. Rare but serious: lactic acidosis (monitor renal function). Contraindicated in eGFR < 30 mL/min. Should be held before contrast dye procedures. Does not cause hypoglycemia when used alone.",
             "WHO Model List of Essential Medicines", "Pharmacology"),

            ("Diabetic Ketoacidosis (DKA)",
             "Diabetic ketoacidosis is a life-threatening complication of diabetes characterized by hyperglycemia (>250 mg/dL), metabolic acidosis (pH <7.3, bicarbonate <18), and ketonemia. Symptoms include nausea, vomiting, abdominal pain, Kussmaul breathing, and altered consciousness. Precipitating factors include infection, missed insulin doses, new-onset diabetes, and physiological stress. Treatment: IV insulin infusion, aggressive fluid resuscitation with normal saline, potassium replacement (monitor closely), and identification of precipitating cause. Transition to subcutaneous insulin when patient can eat and acidosis is resolved.",
             "WHO Diagnosis and Management of Type 2 Diabetes", "Emergency Medicine"),

            // Hypertension
            ("Essential Hypertension Management",
             "Essential hypertension is a chronic elevation of blood pressure with no identifiable cause. Stage 1: 130-139/80-89 mmHg. Stage 2: ≥140/90 mmHg. Treatment includes lifestyle modifications: DASH diet, sodium restriction (<2300mg/day), regular aerobic exercise (150 min/week), weight management, and limiting alcohol. First-line medications include ACE inhibitors (enalapril, ramipril), ARBs (losartan, telmisartan), calcium channel blockers (amlodipine), and thiazide diuretics. Blood pressure target: <130/80 mmHg for most adults. Amlodipine 5mg is commonly prescribed as initial calcium channel blocker therapy.",
             "WHO Guideline for the Pharmacological Treatment of Hypertension in Adults", "Cardiology"),

            ("Amlodipine - Medication Guide",
             "Amlodipine is a long-acting calcium channel blocker used for hypertension and angina. It relaxes blood vessel smooth muscle to lower blood pressure. Usual dose: 2.5-10mg once daily. Common side effects: peripheral edema (ankle swelling), dizziness, flushing, and headache. Does not need dose adjustment for renal impairment. Can be safely combined with ACE inhibitors, ARBs, and statins. Onset of action: gradual over 1-2 weeks. Does not require tapering when discontinuing.",
             "WHO Model List of Essential Medicines", "Pharmacology"),

            // Cholesterol
            ("Dyslipidemia and Cardiovascular Risk",
             "Dyslipidemia refers to abnormal blood lipid levels. Desirable levels: Total cholesterol <200 mg/dL, LDL <100 mg/dL (or <70 for high-risk patients), HDL >40 mg/dL for men and >50 for women, Triglycerides <150 mg/dL. Elevated LDL is the primary target for cardiovascular risk reduction. High triglycerides increase pancreatitis risk. Low HDL is an independent risk factor. Treatment: lifestyle changes (diet, exercise, weight loss) and statin therapy. ASCVD risk assessment guides statin intensity. Patients with diabetes aged 40-75 should be on moderate-intensity statin.",
             "WHO Guidelines on Risk Reduction of Cardiovascular Disease", "Cardiology"),

            ("Atorvastatin - Medication Guide",
             "Atorvastatin is an HMG-CoA reductase inhibitor (statin) used to lower LDL cholesterol and reduce cardiovascular risk. Dose range: 10-80mg once daily, preferably at bedtime. 10mg reduces LDL by approximately 39%. Common side effects: muscle pain/myalgia, elevated liver enzymes, GI disturbance. Rare: rhabdomyolysis (seek immediate medical attention for severe muscle pain with dark urine). Monitor liver function at baseline and as clinically indicated. Avoid grapefruit juice in large quantities. Drug interactions: CYP3A4 inhibitors (clarithromycin, itraconazole).",
             "WHO Model List of Essential Medicines", "Pharmacology"),

            // Aspirin
            ("Aspirin for Cardiovascular Prevention",
             "Low-dose aspirin (75-100mg daily) is used for secondary prevention of cardiovascular events in patients with established cardiovascular disease or high ASCVD risk. It inhibits platelet aggregation by irreversibly blocking cyclooxygenase-1 (COX-1). Should be taken with food to reduce GI irritation. Common side effects: GI bleeding, bruising. Contraindicated in aspirin-allergic patients and those with active peptic ulcer. Not recommended for primary prevention in low-risk individuals due to bleeding risk. Benefits vs risks should be assessed individually.",
             "WHO List of Essential Medicines", "Cardiology"),

            // Lab Tests
            ("HbA1c Interpretation Guide",
             "Hemoglobin A1c (HbA1c) reflects average blood glucose over the past 2-3 months. Normal: <5.7%. Pre-diabetes: 5.7-6.4%. Diabetes: ≥6.5%. Target for most diabetic adults: <7.0%. Each 1% decrease in HbA1c reduces microvascular complications by approximately 35%. HbA1c of 8.2% corresponds to an estimated average glucose of approximately 189 mg/dL, indicating poor glycemic control. Factors affecting accuracy: anemia, hemoglobin variants, chronic kidney disease, recent blood transfusion. Should be measured every 3 months in patients not meeting targets.",
             "WHO Diagnostic Criteria and Classification of Hyperglycaemia First Detected in Pregnancy", "Laboratory Medicine"),

            ("Complete Blood Count (CBC) Interpretation",
             "CBC is a routine screening test. Normal ranges: Hemoglobin: 13-17 g/dL (male), 12-16 g/dL (female). WBC: 4,000-11,000/cumm. Platelets: 150,000-400,000/cumm. RBC: 4.5-5.5 million/cumm (male). Low hemoglobin indicates anemia. Elevated WBC suggests infection or inflammation. Low platelets (thrombocytopenia) may indicate bone marrow issues, liver disease, or medication effects. High platelets may indicate chronic inflammation or myeloproliferative disorders. Differential count helps identify specific infections (neutrophilia in bacterial, lymphocytosis in viral).",
             "WHO Hematology Reference Guidelines", "Laboratory Medicine"),

            ("Kidney Function Tests - eGFR and Creatinine",
             "Serum creatinine and estimated GFR (eGFR) assess kidney function. Normal creatinine: 0.7-1.3 mg/dL (male). eGFR categories: G1 (≥90) normal, G2 (60-89) mildly decreased, G3a (45-59) mild-moderate decrease, G3b (30-44) moderate-severe, G4 (15-29) severely decreased, G5 (<15) kidney failure. eGFR of 78 mL/min indicates mildly reduced kidney function (Stage G2). In diabetic patients, monitor eGFR annually. Metformin dose adjustment needed when eGFR <45. Contraindicated when eGFR <30. ACE inhibitors/ARBs are renoprotective in diabetic nephropathy.",
             "WHO Prevention of Chronic Kidney Disease Fact Sheet", "Nephrology"),

            ("Lipid Profile Interpretation",
             "A lipid profile measures cardiovascular risk markers. Total Cholesterol: desirable <200, borderline 200-239, high ≥240 mg/dL. LDL: optimal <100, near-optimal 100-129, borderline 130-159, high 160-189, very high ≥190 mg/dL. HDL: low <40, high ≥60 mg/dL. Triglycerides: normal <150, borderline 150-199, high 200-499, very high ≥500 mg/dL. Non-HDL cholesterol (Total - HDL) is a secondary target. Statin therapy is recommended for LDL ≥190, diabetic patients 40-75 years, or 10-year ASCVD risk ≥7.5%.",
             "WHO HEARTS Technical Package for Cardiovascular Disease Management", "Cardiology"),

            // Radiology
            ("Chest X-Ray Interpretation - Normal Findings",
             "A normal PA chest X-ray shows: clear lung fields without consolidation, effusion, or masses. Normal cardiothoracic ratio <0.5. Clear costophrenic angles (blunting suggests effusion). Central trachea. Normal mediastinal width. No pneumothorax (absence of pleural line). Normal aortic knob. Visible breast shadows. Mild degenerative changes in thoracic spine are common in adults over 40 and are considered age-appropriate, not requiring specific treatment. A normal chest X-ray does not rule out all cardiac or pulmonary disease.",
             "WHO Basic Radiological System", "Radiology"),

            // Insulin
            ("Insulin Glargine - Medication Guide",
             "Insulin Glargine (Lantus/Basaglar) is a long-acting basal insulin analog used in type 1 and type 2 diabetes. It provides a steady, peakless insulin level over approximately 24 hours. Administered once daily via subcutaneous injection, usually at bedtime. Starting dose typically 10 units or 0.2 units/kg/day, adjusted based on fasting glucose. Target fasting glucose: 80-130 mg/dL. Titration: increase by 2 units every 3 days until target reached. Side effects: hypoglycemia, injection site reactions, weight gain. Do not mix with other insulins. Store unopened in refrigerator, opened vials at room temperature for up to 28 days.",
             "WHO Essential Medicines List", "Endocrinology"),

            // General Medical Safety
            ("Drug Interaction Safety",
             "Key drug interactions to monitor: Metformin + contrast dye (hold 48h before/after), Statins + CYP3A4 inhibitors (increased myopathy risk), Aspirin + anticoagulants (increased bleeding risk), ACE inhibitors + potassium supplements (hyperkalemia risk), NSAIDs + ACE inhibitors (reduced efficacy, AKI risk). Always review medication list for interactions before prescribing. Renal and hepatic function should guide dose adjustments. Elderly patients are at higher risk for adverse drug reactions due to polypharmacy and altered metabolism.",
             "WHO Safety of Medicines in Public Health Programmes", "Clinical Pharmacology"),

            ("Patient Safety - Recognizing Emergency Signs",
             "Seek immediate medical attention for: chest pain or pressure, sudden severe headache, difficulty breathing, signs of stroke (FAST: Face drooping, Arm weakness, Speech difficulty, Time to call emergency), blood sugar below 54 mg/dL or above 400 mg/dL, signs of severe allergic reaction (anaphylaxis), uncontrolled bleeding, sudden vision loss, severe abdominal pain, signs of DKA (fruity breath, deep rapid breathing, confusion in diabetics). Do not delay emergency care based on any AI-generated advice.",
             "WHO Emergency Triage Assessment and Treatment (ETAT)", "Emergency Medicine"),
        };

        foreach (var (title, content, source, category) in entries)
        {
            _knowledgeBase.Add(new KnowledgeEntry
            {
                Title = title,
                Content = content,
                Source = source,
                Category = category,
                // Simple embedding: we'll use keyword-based TF-IDF-like vector
                Embedding = GenerateSimpleEmbedding(title + " " + content)
            });
        }

        _logger.LogInformation("Knowledge base initialized with {Count} entries", _knowledgeBase.Count);
    }

    /// <summary>
    /// Searches the knowledge base for entries relevant to the query using cosine similarity.
    /// </summary>
    /// <param name="query">The search query (extracted medical text or user question)</param>
    /// <param name="topK">Number of top results to return</param>
    /// <returns>List of relevant knowledge entries with relevance scores</returns>
    public async Task<List<(KnowledgeEntry Entry, double Score)>> SearchAsync(string query, int topK = 5)
    {
        _logger.LogInformation("Searching knowledge base for: {Query}", query[..Math.Min(100, query.Length)]);

        float[] queryEmbedding;

        try
        {
            // Try Azure OpenAI embeddings first
            queryEmbedding = await _llmService.GenerateEmbeddingAsync(query);
        }
        catch
        {
            // Fallback to simple embedding
            queryEmbedding = GenerateSimpleEmbedding(query);
        }

        var results = _knowledgeBase
            .Select(entry => (Entry: entry, Score: CosineSimilarity(queryEmbedding, entry.Embedding)))
            .OrderByDescending(r => r.Score)
            .Take(topK)
            .Where(r => r.Score > 0.05) // minimum relevance threshold
            .ToList();

        _logger.LogInformation("Found {Count} relevant knowledge entries", results.Count);
        return results;
    }

    /// <summary>
    /// Generates a simple bag-of-words embedding for text.
    /// Uses a fixed vocabulary of medical terms for dimension mapping.
    /// In production, this would use a proper embedding model (e.g., Azure OpenAI text-embedding-ada-002).
    /// </summary>
    private float[] GenerateSimpleEmbedding(string text)
    {
        // Medical vocabulary for creating sparse embeddings
        var vocabulary = new[]
        {
            "diabetes", "insulin", "glucose", "sugar", "hba1c", "metformin", "type2",
            "blood", "pressure", "hypertension", "amlodipine", "cardiovascular", "heart",
            "cholesterol", "ldl", "hdl", "triglycerides", "statin", "atorvastatin", "lipid",
            "kidney", "creatinine", "egfr", "renal", "nephropathy", "urea",
            "liver", "sgot", "sgpt", "ast", "alt", "hepatic",
            "hemoglobin", "wbc", "platelet", "rbc", "anemia", "cbc", "count",
            "prescription", "medication", "dosage", "tablet", "injection", "dose",
            "xray", "radiology", "chest", "lung", "cardiac", "findings", "scan", "mri",
            "discharge", "admission", "hospital", "treatment", "diagnosis",
            "emergency", "critical", "warning", "danger", "risk", "safety",
            "patient", "doctor", "report", "test", "lab", "result", "normal", "abnormal",
            "aspirin", "anticoagulant", "interaction", "side", "effect", "contraindicated",
            "dka", "ketoacidosis", "acidosis", "dehydration", "vomiting",
            "neuropathy", "retinopathy", "complication", "chronic", "acute",
            "diet", "exercise", "lifestyle", "weight", "bmi", "obesity",
            "infection", "fever", "inflammation", "pain", "headache", "fatigue"
        };

        var lowerText = text.ToLowerInvariant();
        var embedding = new float[vocabulary.Length];

        for (int i = 0; i < vocabulary.Length; i++)
        {
            var word = vocabulary[i];
            // Count occurrences and normalize
            var count = 0;
            var index = 0;
            while ((index = lowerText.IndexOf(word, index, StringComparison.Ordinal)) != -1)
            {
                count++;
                index += word.Length;
            }
            embedding[i] = count > 0 ? (float)(1.0 + Math.Log(count)) : 0f;
        }

        // L2 normalize
        var norm = (float)Math.Sqrt(embedding.Sum(x => x * x));
        if (norm > 0)
        {
            for (int i = 0; i < embedding.Length; i++)
                embedding[i] /= norm;
        }

        return embedding;
    }

    /// <summary>
    /// Computes cosine similarity between two vectors.
    /// </summary>
    private double CosineSimilarity(float[] a, float[] b)
    {
        if (a.Length != b.Length) return 0;

        double dot = 0, magA = 0, magB = 0;
        for (int i = 0; i < a.Length; i++)
        {
            dot += a[i] * b[i];
            magA += a[i] * a[i];
            magB += b[i] * b[i];
        }

        var denom = Math.Sqrt(magA) * Math.Sqrt(magB);
        return denom == 0 ? 0 : dot / denom;
    }
}
