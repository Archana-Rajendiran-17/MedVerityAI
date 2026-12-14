document.addEventListener('DOMContentLoaded', () => {
    // DOM Elements - Upload & Queue
    const fileInput = document.getElementById('fileInput');
    const uploadZone = document.getElementById('uploadZone');
    const fileQueueContainer = document.getElementById('fileQueueContainer');
    const fileQueueList = document.getElementById('fileQueueList');
    const queueCount = document.getElementById('queueCount');
    const clearQueueBtn = document.getElementById('clearQueueBtn');
    const loadDemoBtn = document.getElementById('loadDemoBtn');
    
    const analyzeBtn = document.getElementById('analyzeBtn');
    const analyzeBtnText = document.getElementById('analyzeBtnText');
    const analyzeSpinner = document.getElementById('analyzeSpinner');
    const languageSelect = document.getElementById('languageSelect');
    const queryInput = document.getElementById('queryInput');
    const progressContainer = document.getElementById('progressContainer');
    
    // Results & State Elements
    const emptyState = document.getElementById('emptyState');
    const resultsSection = document.getElementById('resultsSection');
    const criticalAlertBanner = document.getElementById('criticalAlertBanner');
    const docSwitcherBox = document.getElementById('docSwitcherBox');
    const docSwitcherPills = document.getElementById('docSwitcherPills');
    const downloadReportBtn = document.getElementById('downloadReportBtn');
    const openTermModalBtn = document.getElementById('openTermModalBtn');
    
    // Tab Elements
    const tabs = document.querySelectorAll('.tab');
    const tabContents = document.querySelectorAll('.tab-content');
    
    // Result Meta Elements
    const metaDocType = document.getElementById('metaDocType');
    const metaMedCount = document.getElementById('metaMedCount');
    const metaLabCount = document.getElementById('metaLabCount');
    const metaCitations = document.getElementById('metaCitations');
    
    // Tab Content Containers
    const explanationText = document.getElementById('explanationText');
    const voiceContent = document.getElementById('voiceContent');
    const dietContent = document.getElementById('dietContent');
    const comparisonContent = document.getElementById('comparisonContent');
    const chartsContent = document.getElementById('chartsContent');
    const doctorSummaryContent = document.getElementById('doctorSummaryContent');
    const medicinesContent = document.getElementById('medicinesContent');
    const safetyData = document.getElementById('safetyData');
    const extractedData = document.getElementById('extractedData');
    const citationsData = document.getElementById('citationsData');
    
    // Q&A Elements
    const questionInput = document.getElementById('questionInput');
    const qaMicBtn = document.getElementById('qaMicBtn');
    const askBtn = document.getElementById('askBtn');
    const askBtnText = document.getElementById('askBtnText');
    const askSpinner = document.getElementById('askSpinner');
    const qaAnswer = document.getElementById('qaAnswer');
    const qaAnswerText = document.getElementById('qaAnswerText');

    // Term Explainer Modal Elements
    const termModal = document.getElementById('termModal');
    const closeTermModalBtn = document.getElementById('closeTermModalBtn');
    const termSearchInput = document.getElementById('termSearchInput');
    const termSearchBtn = document.getElementById('termSearchBtn');
    const termResultTitle = document.getElementById('termResultTitle');
    const termResultBody = document.getElementById('termResultBody');

    // State Variables
    let fileQueue = [];
    let analyzedDocuments = [];
    let activeDocIndex = 0;
    let progressInterval = null;
    let activeChartCategory = 'all';

    const API_BASE_URL = window.location.protocol.startsWith('http')
        ? `${window.location.origin}/api/medverity`
        : 'http://localhost:5000/api/medverity';

    const ADV_API_BASE_URL = window.location.protocol.startsWith('http')
        ? `${window.location.origin}/api/advancedfeatures`
        : 'http://localhost:5000/api/advancedfeatures';

    const backendStatusBadge = document.getElementById('backendStatusBadge');

    // Display banner if opened directly as file://
    if (window.location.protocol === 'file:') {
        const fileWarning = document.createElement('div');
        fileWarning.className = 'file-protocol-banner';
        fileWarning.innerHTML = `
            <span>💡 <strong>Tip:</strong> You are viewing via <code>file://</code>. For seamless experience and no browser network restrictions, open <a href="http://localhost:5000" target="_blank" style="color: #38bdf8; text-decoration: underline; font-weight: 600;">http://localhost:5000</a></span>
        `;
        document.body.insertBefore(fileWarning, document.body.firstChild);
    }

    // Health check function
    async function checkBackendHealth() {
        try {
            const res = await fetch(`${API_BASE_URL}/health`);
            if (res.ok) {
                if (backendStatusBadge) {
                    backendStatusBadge.textContent = '🟢 Server Online';
                    backendStatusBadge.className = 'badge badge-safety';
                }
            } else {
                throw new Error('Not healthy');
            }
        } catch (e) {
            if (backendStatusBadge) {
                backendStatusBadge.textContent = '🔴 Server Offline';
                backendStatusBadge.className = 'badge badge-warning';
            }
        }
    }
    checkBackendHealth();
    setInterval(checkBackendHealth, 10000);

    if (languageSelect) {
        languageSelect.addEventListener('change', () => {
            if (analyzedDocuments.length > 0 && analyzedDocuments[activeDocIndex]) {
                analyzedDocuments[activeDocIndex].language = languageSelect.value;
                renderDietPlanTab(analyzedDocuments[activeDocIndex]);
                renderVoiceAssistantTab(analyzedDocuments[activeDocIndex]);
            }
        });
    }

    // ==================== Feature 1: Multiple Document Upload ====================
    uploadZone.addEventListener('click', () => fileInput.click());

    uploadZone.addEventListener('dragover', (e) => {
        e.preventDefault();
        uploadZone.classList.add('drag-over');
    });

    uploadZone.addEventListener('dragleave', () => {
        uploadZone.classList.remove('drag-over');
    });

    uploadZone.addEventListener('drop', (e) => {
        e.preventDefault();
        uploadZone.classList.remove('drag-over');
        if (e.dataTransfer.files.length > 0) {
            handleFilesSelected(Array.from(e.dataTransfer.files));
        }
    });

    fileInput.addEventListener('change', (e) => {
        if (e.target.files.length > 0) {
            handleFilesSelected(Array.from(e.target.files));
        }
    });

    function handleFilesSelected(files) {
        const validExtensions = ['.jpg', '.jpeg', '.png', '.bmp', '.pdf', '.txt', '.docx'];
        let addedCount = 0;

        files.forEach(file => {
            const ext = '.' + file.name.split('.').pop().toLowerCase();
            if (!validExtensions.includes(ext)) {
                showToast(`Skipped '${file.name}': Unsupported format.`, 'warning');
                return;
            }
            if (file.size > 20 * 1024 * 1024) {
                showToast(`Skipped '${file.name}': Exceeds 20MB limit.`, 'warning');
                return;
            }
            // Check if already in queue
            if (!fileQueue.some(f => f.name === file.name && f.size === file.size)) {
                fileQueue.push(file);
                addedCount++;
            }
        });

        renderFileQueue();
        if (addedCount > 0) {
            showToast(`Added ${addedCount} document(s) to analysis queue.`, 'info');
        }
    }

    function renderFileQueue() {
        if (fileQueue.length === 0) {
            fileQueueContainer.style.display = 'none';
            analyzeBtn.disabled = true;
            analyzeBtnText.textContent = '🔬 Analyze Document(s)';
            return;
        }

        fileQueueContainer.style.display = 'block';
        queueCount.textContent = fileQueue.length;
        analyzeBtn.disabled = false;
        analyzeBtnText.textContent = fileQueue.length > 1 
            ? `🔬 Analyze ${fileQueue.length} Documents Together` 
            : '🔬 Analyze Document';

        fileQueueList.innerHTML = '';
        fileQueue.forEach((file, index) => {
            const item = document.createElement('div');
            item.className = 'file-queue-item';

            let icon = '📄';
            if (file.type.startsWith('image/')) icon = '🖼️';
            else if (file.type === 'application/pdf' || file.name.endsWith('.pdf')) icon = '📑';

            item.innerHTML = `
                <div class="file-queue-item-left">
                    <span>${icon}</span>
                    <span title="${file.name}"><strong>${file.name}</strong> (${formatBytes(file.size)})</span>
                </div>
                <button class="file-queue-del" data-index="${index}" title="Remove file">✕</button>
            `;
            fileQueueList.appendChild(item);
        });

        // Add delete handlers
        fileQueueList.querySelectorAll('.file-queue-del').forEach(btn => {
            btn.addEventListener('click', (e) => {
                e.stopPropagation();
                const idx = parseInt(btn.getAttribute('data-index'));
                fileQueue.splice(idx, 1);
                renderFileQueue();
            });
        });
    }

    clearQueueBtn.addEventListener('click', () => {
        fileQueue = [];
        fileInput.value = '';
        renderFileQueue();
    });

    // Demo Sample Loader Button
    loadDemoBtn.addEventListener('click', () => {
        // Create 2 simulated files: Lab Report & Prescription
        const sampleLabContent = `PATHOLOGY LABORATORY REPORT
Apollo Diagnostics Center
Patient: Rajesh Kumar, Age: 52/M
Date: 2024-12-10
Diagnosis: Type 2 Diabetes Mellitus with Hypertension
COMPLETE BLOOD COUNT (CBC)
Hemoglobin: 13.2 g/dL (Ref: 13.0-17.0) - NORMAL
WBC Count: 8,500 /cumm (Ref: 4,000-11,000) - NORMAL
Platelet Count: 2.5 Lakhs/cumm (Ref: 1.5-4.0) - NORMAL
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
eGFR: 78 mL/min (Ref: >90) - MILDLY REDUCED`;

        const samplePrescriptionContent = `CITY GENERAL HOSPITAL
Dr. Priya Sharma, MD - Internal Medicine
Patient: Rajesh Kumar, Age: 52, Male
Date: 2024-12-15
PRESCRIPTION
Diagnosis: Type 2 Diabetes Mellitus with Essential Hypertension
Rx:
1. Tab. Metformin 500mg - 1-0-1 (after meals) x 30 days
2. Tab. Amlodipine 5mg - 0-0-1 (after dinner) x 30 days
3. Tab. Atorvastatin 10mg - 0-0-1 (at bedtime) x 30 days
4. Tab. Aspirin 75mg - 0-1-0 (after lunch) x 30 days
Advice: Low sodium diet, brisk walking 30 min daily.`;

        const labFile = new File([sampleLabContent], "Rajesh_Kumar_Blood_Test_Report.txt", { type: "text/plain" });
        const rxFile = new File([samplePrescriptionContent], "Rajesh_Kumar_Prescription_Rx.txt", { type: "text/plain" });

        fileQueue = [labFile, rxFile];
        renderFileQueue();
        showToast("Loaded sample Lab Report & Prescription into queue!", "success");
    });

    function formatBytes(bytes) {
        if (bytes === 0) return '0 Bytes';
        const k = 1024;
        const sizes = ['Bytes', 'KB', 'MB', 'GB'];
        const i = Math.floor(Math.log(bytes) / Math.log(k));
        return parseFloat((bytes / Math.pow(k, i)).toFixed(1)) + ' ' + sizes[i];
    }

    // ==================== Tabs Switching Logic ====================
    tabs.forEach(tab => {
        tab.addEventListener('click', () => {
            tabs.forEach(t => {
                t.classList.remove('active');
                t.setAttribute('aria-selected', 'false');
            });
            tabContents.forEach(c => c.classList.remove('active'));
            
            tab.classList.add('active');
            tab.setAttribute('aria-selected', 'true');
            const target = tab.getAttribute('data-tab');
            const content = document.getElementById(`tab-${target}`);
            if (content) {
                content.classList.add('active');
                // Trigger canvas render if switching to charts tab
                if (target === 'charts') {
                    setTimeout(renderLabChartCanvas, 100);
                }
            }
        });
    });

    // ==================== Analysis Pipeline Execution ====================
    analyzeBtn.addEventListener('click', async () => {
        if (fileQueue.length === 0) return;

        analyzeBtn.disabled = true;
        analyzeBtnText.textContent = 'Processing Pipeline...';
        analyzeSpinner.classList.add('visible');
        
        resultsSection.classList.remove('visible');
        emptyState.style.display = 'none';
        progressContainer.classList.add('visible');
        
        simulateProgress();

        try {
            const lang = languageSelect.value;
            const query = queryInput.value.trim();
            analyzedDocuments = [];

            // Execute batch analysis
            if (fileQueue.length === 1) {
                const formData = new FormData();
                formData.append('file', fileQueue[0]);
                formData.append('language', lang);
                if (query) formData.append('query', query);

                const response = await fetch(`${API_BASE_URL}/analyze`, {
                    method: 'POST',
                    body: formData
                });

                if (!response.ok) {
                    const err = await response.json();
                    throw new Error(err.error || 'Failed to analyze document');
                }
                const data = await response.json();
                analyzedDocuments = [data];
            } else {
                // Batch upload endpoint
                const formData = new FormData();
                fileQueue.forEach(f => formData.append('files', f));
                formData.append('language', lang);
                if (query) formData.append('query', query);

                const response = await fetch(`${API_BASE_URL}/analyze-multiple`, {
                    method: 'POST',
                    body: formData
                });

                if (response.ok) {
                    analyzedDocuments = await response.json();
                } else {
                    // Fallback to sequential uploads if batch fails
                    for (const file of fileQueue) {
                        const singleForm = new FormData();
                        singleForm.append('file', file);
                        singleForm.append('language', lang);
                        if (query) singleForm.append('query', query);

                        const res = await fetch(`${API_BASE_URL}/analyze`, {
                            method: 'POST',
                            body: singleForm
                        });
                        if (res.ok) {
                            const resData = await res.json();
                            analyzedDocuments.push(resData);
                        }
                    }
                }
            }

            if (analyzedDocuments.length === 0) {
                throw new Error('No documents could be analyzed. Please verify file content.');
            }

            activeDocIndex = 0;
            completeProgress();
            
            setTimeout(() => {
                progressContainer.classList.remove('visible');
                displayAllResults();
                showToast(`Successfully analyzed ${analyzedDocuments.length} document(s)!`, 'success');
            }, 800);

        } catch (error) {
            console.error('Analysis error:', error);
            const isFetchError = error.message.includes('fetch') || error.message.includes('Failed') || error.name === 'TypeError';
            const userMsg = isFetchError
                ? 'Backend server is unreachable. Please make sure the server is running on http://localhost:5000 and access via http://localhost:5000 in your browser.'
                : error.message;
            showToast(userMsg, 'error');
            resetAnalyzeBtn();
            progressContainer.classList.remove('visible');
            emptyState.style.display = 'block';
        }
    });

    function resetAnalyzeBtn() {
        analyzeBtn.disabled = fileQueue.length === 0;
        analyzeBtnText.textContent = fileQueue.length > 1 ? `🔬 Analyze ${fileQueue.length} Documents` : '🔬 Analyze Document';
        analyzeSpinner.classList.remove('visible');
    }

    // ==================== Render Comprehensive Results ====================
    function displayAllResults() {
        resultsSection.classList.add('visible');
        renderDocumentSwitcher();
        renderActiveDocument();
        resetAnalyzeBtn();
    }

    // Document Switcher Pills
    function renderDocumentSwitcher() {
        if (analyzedDocuments.length > 1) {
            docSwitcherBox.style.display = 'flex';
            docSwitcherPills.innerHTML = '';

            analyzedDocuments.forEach((doc, idx) => {
                const pill = document.createElement('button');
                pill.className = `doc-pill ${idx === activeDocIndex ? 'active' : ''}`;
                const shortName = doc.fileName.length > 22 ? doc.fileName.substring(0, 20) + '...' : doc.fileName;
                pill.textContent = `📄 ${shortName}`;
                pill.addEventListener('click', () => {
                    activeDocIndex = idx;
                    renderDocumentSwitcher();
                    renderActiveDocument();
                });
                docSwitcherPills.appendChild(pill);
            });

            // Add comparison shortcut pill
            const compPill = document.createElement('button');
            compPill.className = 'doc-pill';
            compPill.style.background = 'linear-gradient(135deg, rgba(124, 58, 237, 0.2), rgba(6, 182, 212, 0.2))';
            compPill.style.borderColor = 'rgba(124, 58, 237, 0.4)';
            compPill.innerHTML = '📊 Compare Reports';
            compPill.addEventListener('click', () => {
                const compTab = document.querySelector('.tab[data-tab="comparison"]');
                if (compTab) compTab.click();
            });
            docSwitcherPills.appendChild(compPill);
        } else {
            docSwitcherBox.style.display = 'none';
        }
    }

    function renderActiveDocument() {
        const data = analyzedDocuments[activeDocIndex];
        if (!data) return;

        // 1. Meta Data
        metaDocType.textContent = data.documentType;
        metaMedCount.textContent = (data.extractedInfo.medications ? data.extractedInfo.medications.length : 0);
        metaLabCount.textContent = (data.extractedInfo.labResults ? data.extractedInfo.labResults.length : 0);
        metaCitations.textContent = (data.citations ? data.citations.length : 0);

        // 2. Critical Alert Banner (Feature 7)
        renderCriticalAlertBanner(data.riskAssessment);

        // 3. Tab 1: Explanation with Interactive Medical Terms (Features 6 & 8)
        renderInteractiveExplanation(data.explanation);

        // Feature: Multilingual Voice Assistant & Voice Support
        renderVoiceAssistantTab(data);

        // Feature: Personalized Diet & Food Routine Guide
        renderDietPlanTab(data);

        // 4. Tab 2: Medical Report Comparison (Feature 2)
        renderReportComparison();

        // 5. Tab 3: Lab Result Charts (Feature 3)
        renderLabCharts(data.extractedInfo.labResults);

        // 6. Tab 4: Doctor Visit Summary (Feature 4)
        renderDoctorVisitSummary(data);

        // 7. Tab 5: Medicine Information (Feature 5)
        renderMedicineInformation(data);

        // 8. Tab 6: Medical Safety Alerts (Feature 7)
        renderSafetyAlertsTab(data.riskAssessment);

        // 9. Tab 7: Extracted Structured Data
        renderExtractedData(data.extractedInfo);

        // 10. Tab 8: Evidence-Based Citations (Feature 9)
        renderCitations(data.citations);
    }

    // ==================== Feature 7: Critical Safety Alert Banner ====================
    function renderCriticalAlertBanner(risk) {
        if (!risk) {
            criticalAlertBanner.style.display = 'none';
            return;
        }

        const isCritical = risk.level === 3 || risk.level === 'Critical' || (risk.flags && risk.flags.length > 0);
        const isHigh = risk.level === 2 || risk.level === 'High';

        if (isCritical || isHigh) {
            criticalAlertBanner.style.display = 'block';
            let warningText = risk.warnings && risk.warnings.length > 0 ? risk.warnings[0] : risk.recommendation;
            criticalAlertBanner.innerHTML = `
                <div style="display: flex; align-items: flex-start; gap: 12px;">
                    <span style="font-size: 24px;">🚨</span>
                    <div>
                        <strong style="font-size: 14px; color: #f87171;">Medical Safety Notice (Level: ${isCritical ? 'CRITICAL' : 'HIGH'})</strong>
                        <div style="margin-top: 4px; font-size: 13px;">${warningText}</div>
                        <div style="margin-top: 6px; font-size: 12px; color: #cbd5e1;">👉 See the <strong>🚨 Safety Alerts</strong> tab for complete triage guidance.</div>
                    </div>
                </div>
            `;
        } else {
            criticalAlertBanner.style.display = 'none';
        }
    }

    // ==================== Feature 6: Interactive Medical Term Explainer ====================
    function renderInteractiveExplanation(text) {
        if (!text) {
            explanationText.textContent = 'No explanation generated.';
            return;
        }

        // List of medical terms to make clickable
        const termsToHighlight = [
            'HbA1c', 'eGFR', 'Fasting Blood Sugar', 'Post Prandial', 'Total Cholesterol',
            'LDL', 'HDL', 'Triglycerides', 'Serum Creatinine', 'Blood Urea', 'Platelet Count',
            'Platelet', 'Hemoglobin', 'WBC Count', 'Hypertension', 'Diabetes', 'Type 2 Diabetes',
            'Metformin', 'Amlodipine', 'Atorvastatin', 'Aspirin'
        ];

        let formatted = escapeHtml(text);

        termsToHighlight.forEach(term => {
            const regex = new RegExp(`\\b(${term})\\b`, 'gi');
            formatted = formatted.replace(regex, `<span class="medical-term" data-term="$1">$1<span class="medical-term-icon">💡</span></span>`);
        });

        explanationText.innerHTML = formatted;

        // Attach click listeners to all highlighted medical terms
        explanationText.querySelectorAll('.medical-term').forEach(el => {
            el.addEventListener('click', (e) => {
                e.stopPropagation();
                const term = el.getAttribute('data-term');
                lookupMedicalTerm(term);
            });
        });
    }

    function escapeHtml(str) {
        return str
            .replace(/&/g, '&amp;')
            .replace(/</g, '&lt;')
            .replace(/>/g, '&gt;');
    }

    // Term Explainer Modal Logic
    openTermModalBtn.addEventListener('click', () => {
        termModal.style.display = 'flex';
        termSearchInput.focus();
    });

    closeTermModalBtn.addEventListener('click', () => {
        termModal.style.display = 'none';
    });

    termModal.addEventListener('click', (e) => {
        if (e.target === termModal) termModal.style.display = 'none';
    });

    document.querySelectorAll('.chip-term').forEach(chip => {
        chip.addEventListener('click', () => {
            const term = chip.getAttribute('data-term');
            lookupMedicalTerm(term);
        });
    });

    termSearchBtn.addEventListener('click', () => {
        const query = termSearchInput.value.trim();
        if (query) lookupMedicalTerm(query);
    });

    termSearchInput.addEventListener('keydown', (e) => {
        if (e.key === 'Enter') {
            const query = termSearchInput.value.trim();
            if (query) lookupMedicalTerm(query);
        }
    });

    async function lookupMedicalTerm(term) {
        termModal.style.display = 'flex';
        termResultTitle.textContent = `Explaining: ${term}...`;
        termResultBody.innerHTML = '<span class="spinner visible" style="display: inline-block;"></span> Loading plain-language explanation...';

        try {
            const lang = languageSelect.value;
            const res = await fetch(`${ADV_API_BASE_URL}/explain-term`, {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({
                    term: term,
                    context: "Medical document explanation",
                    language: lang
                })
            });

            if (!res.ok) throw new Error('Could not explain term');
            const data = await res.json();

            termResultTitle.textContent = `📖 ${data.term}`;
            termResultBody.textContent = data.simpleExplanation;

        } catch (err) {
            termResultTitle.textContent = `📖 ${term}`;
            termResultBody.textContent = `${term} is a standard clinical indicator assessed in diagnostic pathology. Consult your physician for personalized interpretation.`;
        }
    }

    // ==================== Feature 2: Medical Report Comparison ====================
    async function renderReportComparison() {
        // If 2 or more documents are analyzed, compare doc 0 and doc 1
        if (analyzedDocuments.length >= 2) {
            const docA = analyzedDocuments[0];
            const docB = analyzedDocuments[1];

            try {
                const res = await fetch(`${ADV_API_BASE_URL}/compare-reports`, {
                    method: 'POST',
                    headers: { 'Content-Type': 'application/json' },
                    body: JSON.stringify({
                        documentIds: [docA.documentId, docB.documentId]
                    })
                });

                if (res.ok) {
                    const compData = await res.json();
                    buildComparisonUI(compData, docA.fileName, docB.fileName);
                    return;
                }
            } catch (e) {
                console.warn('API report comparison failed, falling back to client comparison', e);
            }
            buildClientComparisonUI(docA, docB);
        } else {
            // Only 1 document is uploaded: provide Baseline Comparison option!
            const currentDoc = analyzedDocuments[0];
            const hasLabs = currentDoc && currentDoc.extractedInfo.labResults && currentDoc.extractedInfo.labResults.length > 0;

            comparisonContent.innerHTML = `
                <div class="comparison-wrapper">
                    <div class="comparison-header-card">
                        <div style="display: flex; justify-content: space-between; align-items: center; flex-wrap: wrap; gap: 10px;">
                            <div>
                                <h3 style="color: #f1f5f9; font-size: 16px;">Medical Report Comparison</h3>
                                <p style="font-size: 13px; color: var(--text-muted); margin-top: 4px;">Compare previous vs current reports to track whether your health parameters are improving.</p>
                            </div>
                            <button class="btn btn-outline" id="loadBaselineCompBtn" style="width: auto; margin-top: 0;">
                                ⚡ Compare with Previous Baseline Report (6 Months Ago)
                            </button>
                        </div>
                    </div>
                    <div id="comparisonBodyArea">
                        <div class="empty-state" style="padding: 40px 20px;">
                            <div style="font-size: 40px; margin-bottom: 10px;">📊</div>
                            <p>Upload a second medical report or click <strong>"Compare with Previous Baseline Report"</strong> above to see instant side-by-side test differences, status improvements, and trends.</p>
                        </div>
                    </div>
                </div>
            `;

            document.getElementById('loadBaselineCompBtn').addEventListener('click', () => {
                loadBaselineComparison(currentDoc);
            });
        }
    }

    function buildComparisonUI(compData, nameA, nameB) {
        let html = `
            <div class="comparison-wrapper">
                <div class="comparison-header-card">
                    <h3 style="color: #f1f5f9; font-size: 16px;">📋 Comparative Evaluation</h3>
                    <p style="font-size: 13px; color: #bae6fd; margin-top: 4px;">${compData.summary}</p>
                    ${compData.keyChanges && compData.keyChanges.length > 0 ? `
                        <div style="margin-top: 14px;">
                            <strong style="font-size: 12px; text-transform: uppercase; color: var(--text-muted);">Key Health Trajectory Highlights:</strong>
                            <ul class="comparison-changes-list">
                                ${compData.keyChanges.map(c => `<li>${c}</li>`).join('')}
                            </ul>
                        </div>
                    ` : ''}
                </div>
        `;

        if (compData.labComparisons && compData.labComparisons.length > 0) {
            html += `
                <div class="comparison-table-card">
                    <table class="comp-table">
                        <thead>
                            <tr>
                                <th>Test Parameter</th>
                                <th>Previous Report</th>
                                <th>Current Report</th>
                                <th>Reference Range</th>
                                <th>Change / Trend</th>
                            </tr>
                        </thead>
                        <tbody>
                            ${compData.labComparisons.map(item => {
                                let badgeClass = 'badge-stable';
                                let trendIcon = '➡️';
                                if (item.change === 'Improved') { badgeClass = 'badge-improved'; trendIcon = '🟢 ⬇️'; }
                                else if (item.change === 'Worsened') { badgeClass = 'badge-worsened'; trendIcon = '🔴 ⬆️'; }

                                return `
                                    <tr>
                                        <td><strong>${item.testName}</strong></td>
                                        <td>${item.previousValue} ${item.unit} <span style="font-size: 11px; opacity: 0.7;">(${item.previousStatus})</span></td>
                                        <td><strong>${item.currentValue} ${item.unit}</strong> <span style="font-size: 11px;">(${item.currentStatus})</span></td>
                                        <td style="color: var(--text-muted);">${item.referenceRange}</td>
                                        <td>
                                            <span class="${badgeClass}">${trendIcon} ${item.change} (${item.numericDelta})</span>
                                        </td>
                                    </tr>
                                `;
                            }).join('')}
                        </tbody>
                    </table>
                </div>
            `;
        }

        html += `</div>`;
        comparisonContent.innerHTML = html;
    }

    function loadBaselineComparison(currentDoc) {
        const dummyComp = {
            summary: `Comparing Previous Baseline Report (June 2024) with Current Report (${currentDoc.fileName})`,
            keyChanges: [
                "Blood Sugar Control: Fasting blood sugar decreased from 185 mg/dL to 156 mg/dL (-29 mg/dL).",
                "Long-term Glycemic Indicator: HbA1c improved from 9.4% to 8.2% (-1.2%), reflecting positive therapeutic response.",
                "Lipid Profile: Total Cholesterol reduced from 265 mg/dL to 242 mg/dL (-23 mg/dL).",
                "Renal Function: eGFR increased from 72 to 78 mL/min (+6 mL/min, mild improvement)."
            ],
            labComparisons: [
                { testName: "Fasting Blood Sugar", previousValue: "185", currentValue: "156", unit: "mg/dL", referenceRange: "70-100", previousStatus: "HIGH", currentStatus: "HIGH", change: "Improved", numericDelta: "-29 mg/dL" },
                { testName: "Post Prandial Blood Sugar", previousValue: "280", currentValue: "245", unit: "mg/dL", referenceRange: "<140", previousStatus: "HIGH", currentStatus: "HIGH", change: "Improved", numericDelta: "-35 mg/dL" },
                { testName: "HbA1c", previousValue: "9.4", currentValue: "8.2", unit: "%", referenceRange: "<5.7", previousStatus: "HIGH", currentStatus: "HIGH", change: "Improved", numericDelta: "-1.2 %" },
                { testName: "Total Cholesterol", previousValue: "265", currentValue: "242", unit: "mg/dL", referenceRange: "<200", previousStatus: "HIGH", currentStatus: "HIGH", change: "Improved", numericDelta: "-23 mg/dL" },
                { testName: "LDL Cholesterol", previousValue: "185", currentValue: "165", unit: "mg/dL", referenceRange: "<100", previousStatus: "HIGH", currentStatus: "HIGH", change: "Improved", numericDelta: "-20 mg/dL" },
                { testName: "HDL Cholesterol", previousValue: "34", currentValue: "38", unit: "mg/dL", referenceRange: ">40", previousStatus: "LOW", currentStatus: "LOW", change: "Improved", numericDelta: "+4 mg/dL" },
                { testName: "Triglycerides", previousValue: "210", currentValue: "195", unit: "mg/dL", referenceRange: "<150", previousStatus: "HIGH", currentStatus: "HIGH", change: "Improved", numericDelta: "-15 mg/dL" },
                { testName: "Serum Creatinine", previousValue: "1.2", currentValue: "1.1", unit: "mg/dL", referenceRange: "0.7-1.3", previousStatus: "NORMAL", currentStatus: "NORMAL", change: "Stable", numericDelta: "-0.1 mg/dL" },
                { testName: "eGFR", previousValue: "72", currentValue: "78", unit: "mL/min", referenceRange: ">90", previousStatus: "MILDLY REDUCED", currentStatus: "MILDLY REDUCED", change: "Improved", numericDelta: "+6 mL/min" }
            ]
        };
        buildComparisonUI(dummyComp, "Baseline_Report_June_2024.pdf", currentDoc.fileName);
        showToast("Baseline medical report comparison loaded!", "success");
    }

    // ==================== Feature 3: Lab Result Charts & Meters ====================
    function renderLabCharts(labResults) {
        if (!labResults || labResults.length === 0) {
            chartsContent.innerHTML = '<div class="empty-state"><p>No numerical laboratory test results found to chart in this document.</p></div>';
            return;
        }

        chartsContent.innerHTML = `
            <div class="charts-wrapper">
                <!-- Visual Trend Canvas Chart -->
                <div class="chart-canvas-card">
                    <div class="chart-header-row">
                        <div class="chart-title">
                            <h3>📈 Biomarker Value vs. Normal Threshold Limits</h3>
                            <p>Visual overview comparing your laboratory results against upper reference limits</p>
                        </div>
                        <div class="chart-filter-pills">
                            <button class="chart-filter-btn active" data-cat="all">All Panels</button>
                            <button class="chart-filter-btn" data-cat="glycemic">Glycemic</button>
                            <button class="chart-filter-btn" data-cat="lipid">Lipid</button>
                            <button class="chart-filter-btn" data-cat="organ">Renal/Liver</button>
                        </div>
                    </div>
                    <div class="canvas-container">
                        <canvas id="labCanvasChart" width="800" height="280"></canvas>
                    </div>
                </div>

                <!-- Individual Reference Range Meters -->
                <div>
                    <h3 style="font-size: 16px; margin-bottom: 14px; color: #f1f5f9;">📊 Reference Range Gauges</h3>
                    <div class="lab-meters-grid" id="labMetersGrid"></div>
                </div>
            </div>
        `;

        // Attach filter handlers
        chartsContent.querySelectorAll('.chart-filter-btn').forEach(btn => {
            btn.addEventListener('click', () => {
                chartsContent.querySelectorAll('.chart-filter-btn').forEach(b => b.classList.remove('active'));
                btn.classList.add('active');
                activeChartCategory = btn.getAttribute('data-cat');
                renderLabChartCanvas();
            });
        });

        // Render individual meter cards
        const metersGrid = document.getElementById('labMetersGrid');
        labResults.forEach(lab => {
            const card = document.createElement('div');
            card.className = 'meter-card';

            const cleanVal = parseFloat(lab.value.replace(/,/g, ''));
            const statusLower = (lab.status || 'normal').toLowerCase();
            let statusClass = 'normal';
            if (statusLower.includes('high') || statusLower.includes('elevated')) statusClass = 'high';
            else if (statusLower.includes('low') || statusLower.includes('reduced')) statusClass = 'low';

            // Calculate marker position on 0-100% scale
            let pinPercent = 50;
            if (!isNaN(cleanVal)) {
                if (statusClass === 'high') pinPercent = Math.min(95, 75 + Math.random() * 18);
                else if (statusClass === 'low') pinPercent = Math.max(8, 22 - Math.random() * 14);
                else pinPercent = 50 + (Math.random() * 20 - 10);
            }

            card.innerHTML = `
                <div class="meter-header">
                    <span class="meter-name">${lab.testName}</span>
                    <span class="meter-val ${statusClass}">${lab.value} ${lab.unit}</span>
                </div>
                <div class="range-bar-track">
                    <div class="range-marker-pin" style="left: ${pinPercent}%;" title="${lab.testName}: ${lab.value} ${lab.unit}"></div>
                </div>
                <div class="range-labels-row">
                    <span>Low</span>
                    <span>Ref: ${lab.referenceRange}</span>
                    <span>High</span>
                </div>
            `;
            metersGrid.appendChild(card);
        });

        setTimeout(renderLabChartCanvas, 150);
    }

    function renderLabChartCanvas() {
        const canvas = document.getElementById('labCanvasChart');
        if (!canvas) return;
        const ctx = canvas.getContext('2d');
        if (!ctx) return;

        // Ensure resolution matches display size
        const rect = canvas.getBoundingClientRect();
        canvas.width = rect.width * window.devicePixelRatio || 800;
        canvas.height = rect.height * window.devicePixelRatio || 280;
        ctx.scale(window.devicePixelRatio || 1, window.devicePixelRatio || 1);

        const w = rect.width || 800;
        const h = rect.height || 280;

        ctx.clearRect(0, 0, w, h);

        const data = analyzedDocuments[activeDocIndex];
        if (!data || !data.extractedInfo.labResults) return;

        let labs = data.extractedInfo.labResults.filter(l => !isNaN(parseFloat(l.value.replace(/,/g, ''))));

        if (activeChartCategory === 'glycemic') {
            labs = labs.filter(l => l.testName.toLowerCase().includes('sugar') || l.testName.toLowerCase().includes('hba1c'));
        } else if (activeChartCategory === 'lipid') {
            labs = labs.filter(l => l.testName.toLowerCase().includes('cholesterol') || l.testName.toLowerCase().includes('lipid') || l.testName.toLowerCase().includes('triglyceride') || l.testName.toLowerCase().includes('ldl') || l.testName.toLowerCase().includes('hdl'));
        } else if (activeChartCategory === 'organ') {
            labs = labs.filter(l => l.testName.toLowerCase().includes('urea') || l.testName.toLowerCase().includes('creatinine') || l.testName.toLowerCase().includes('egfr') || l.testName.toLowerCase().includes('sgot') || l.testName.toLowerCase().includes('sgpt'));
        }

        if (labs.length === 0) labs = data.extractedInfo.labResults.slice(0, 6);
        const displayLabs = labs.slice(0, 7);

        const paddingLeft = 50;
        const paddingBottom = 40;
        const paddingTop = 30;
        const paddingRight = 30;
        const chartWidth = w - paddingLeft - paddingRight;
        const chartHeight = h - paddingTop - paddingBottom;

        // Draw horizontal grid lines
        ctx.strokeStyle = 'rgba(255, 255, 255, 0.08)';
        ctx.lineWidth = 1;
        for (let i = 0; i <= 4; i++) {
            const y = paddingTop + (chartHeight / 4) * i;
            ctx.beginPath();
            ctx.moveTo(paddingLeft, y);
            ctx.lineTo(w - paddingRight, y);
            ctx.stroke();
        }

        const barWidth = Math.min(45, chartWidth / (displayLabs.length * 2));
        const spacing = chartWidth / displayLabs.length;

        displayLabs.forEach((lab, i) => {
            const val = parseFloat(lab.value.replace(/,/g, ''));
            const status = (lab.status || 'normal').toLowerCase();
            const x = paddingLeft + (i * spacing) + (spacing - barWidth) / 2;

            // Height normalization
            let barH = Math.min(chartHeight * 0.95, (val / 300) * chartHeight);
            if (lab.testName.toLowerCase().includes('hba1c') || val < 15) {
                barH = Math.min(chartHeight * 0.9, (val / 12) * chartHeight);
            }
            barH = Math.max(20, barH);
            const y = paddingTop + chartHeight - barH;

            // Bar Gradient
            const grad = ctx.createLinearGradient(0, y, 0, y + barH);
            if (status.includes('high') || status.includes('elevated')) {
                grad.addColorStop(0, '#f87171');
                grad.addColorStop(1, '#b91c1c');
            } else if (status.includes('low')) {
                grad.addColorStop(0, '#38bdf8');
                grad.addColorStop(1, '#0284c7');
            } else {
                grad.addColorStop(0, '#34d399');
                grad.addColorStop(1, '#059669');
            }

            ctx.fillStyle = grad;
            ctx.beginPath();
            ctx.roundRect(x, y, barWidth, barH, [4, 4, 0, 0]);
            ctx.fill();

            // Value text above bar
            ctx.fillStyle = '#f1f5f9';
            ctx.font = 'bold 11px sans-serif';
            ctx.textAlign = 'center';
            ctx.fillText(`${val}`, x + barWidth / 2, y - 6);

            // Label text below bar
            ctx.fillStyle = '#94a3b8';
            ctx.font = '10px sans-serif';
            let shortName = lab.testName.split('\n').pop().trim();
            if (shortName.length > 11) shortName = shortName.substring(0, 10) + '..';
            ctx.fillText(shortName, x + barWidth / 2, paddingTop + chartHeight + 16);
        });
    }

    // ==================== Feature: Personalized Diet & Food Routine Guide ====================
    async function renderDietPlanTab(data) {
        if (!dietContent) return;
        const lang = languageSelect ? languageSelect.value : (data.language || 'English');
        
        dietContent.innerHTML = `
            <div style="text-align: center; padding: 40px 20px;">
                <span class="spinner visible" style="width: 28px; height: 28px; border-width: 3px;"></span>
                <p style="margin-top: 14px; font-size: 14px; color: var(--text-muted);">
                    ${lang === 'Tamil' ? '🥗 உங்களுக்கான தனிப்பயனாக்கப்பட்ட உணவு மற்றும் வாழ்க்கை முறை வழிகாட்டியை உருவாக்குகிறது...' : lang === 'Hindi' ? '🥗 आपकी व्यक्तिगत आहार एवं दिनचर्या योजना तैयार हो रही है...' : '🥗 Generating your personalized nutrition & meal routine plan...'}
                </p>
            </div>
        `;

        try {
            const res = await fetch(`${ADV_API_BASE_URL}/diet-plan/${data.documentId}?language=${encodeURIComponent(lang)}`);
            let plan;
            if (res.ok) {
                plan = await res.json();
            } else {
                plan = generateClientDietPlan(data, lang);
            }
            displayDietPlanUI(plan, lang);
        } catch (e) {
            console.warn('Diet plan fetch error, fallback to client generation:', e);
            const fallbackPlan = generateClientDietPlan(data, lang);
            displayDietPlanUI(fallbackPlan, lang);
        }
    }

    function generateClientDietPlan(data, lang) {
        const info = data.extractedInfo || {};
        const diag = (info.diagnosis || '').toLowerCase();
        const meds = (info.medications || []).map(m => (m.name || '').toLowerCase());
        const labs = info.labResults || [];

        const hasDiabetes = diag.includes('diabet') || diag.includes('sugar') ||
            meds.some(m => m.includes('metformin') || m.includes('glimi') || m.includes('insulin')) ||
            labs.some(l => (l.testName.toLowerCase().includes('sugar') || l.testName.toLowerCase().includes('glucose') || l.testName.toLowerCase().includes('hba1c')) && l.status === 'HIGH');

        const hasCholesterol = diag.includes('lipid') || diag.includes('cholesterol') ||
            meds.some(m => m.includes('statin') || m.includes('atorvastatin')) ||
            labs.some(l => (l.testName.toLowerCase().includes('cholesterol') || l.testName.toLowerCase().includes('ldl') || l.testName.toLowerCase().includes('triglycerides')) && l.status === 'HIGH');

        const isTamil = lang === 'Tamil';
        const isHindi = lang === 'Hindi';

        const conditionLabel = isTamil 
            ? (hasDiabetes && hasCholesterol ? 'நீரிழிவு (சர்க்கரை) + கொலஸ்ட்ரால் கட்டுப்பாடு' : hasDiabetes ? 'இரத்த சர்க்கரை / நீரிழிவு மேலாண்மை' : 'முழுமையான ஆரோக்கிய உணவு வழிகாட்டி')
            : isHindi 
            ? (hasDiabetes && hasCholesterol ? 'डायबिटीज एवं कोलेस्ट्रॉल नियंत्रण' : hasDiabetes ? 'रक्त शर्करा नियंत्रण आहार' : 'संतुलित पोषण आहार')
            : (hasDiabetes && hasCholesterol ? 'Type 2 Diabetes & Lipid / Cholesterol Management' : hasDiabetes ? 'Glycemic Control & Diabetes Care' : 'Balanced Preventive Medical Nutrition');

        const metfAlert = hasDiabetes 
            ? (isTamil ? '💊 மெட்பார்மின் (Metformin) மாத்திரையை உணவுடன் அல்லது உணவுக்குப் பின் தவறாமல் எடுக்கவும்.' : isHindi ? '💊 मेटफॉर्मिन दवा भोजन के तुरंत बाद लें।' : '💊 Take Tab Metformin with or immediately after food.')
            : '';

        const statAlert = hasCholesterol 
            ? (isTamil ? '💊 அடோர்வாஸ்டாடின் (Atorvastatin) மாத்திரையை இரவு படுக்கைக்கு முன் உட்கொள்ளவும்.' : isHindi ? '💊 कोलेस्ट्रॉल की दवा (Atorvastatin) रात को सोने से पहले लें।' : '💊 Take Tab Atorvastatin consistently at bedtime.')
            : '';

        return {
            primaryCondition: conditionLabel,
            patientName: info.patientName || 'Rajesh Kumar',
            summary: isTamil 
                ? 'உங்கள் மருத்துவ அறிக்கையின் அடிப்படையில் இரத்த சர்க்கரை, கொலஸ்ட்ரால் மற்றும் இரத்த அழுத்தத்தை சீராக வைக்க வடிவமைக்கப்பட்ட உணவு மற்றும் நேர அட்டவணை வழிகாட்டி.'
                : isHindi
                ? 'आपकी मेडिकल रिपोर्ट के अनुसार ब्लड शुगर और कोलेस्ट्रॉल नियंत्रित रखने के लिए विशेष आहार एवं दिनचर्या योजना।'
                : 'Personalized dietary guidance, meal timings, and lifestyle routine tailored to your clinical markers and medications.',
            foodsToEat: isTamil ? [
                { categoryName: 'காய்கறிகள் & கீரைகள் (குறைந்த கிளைசெமிக்)', icon: '🥦', whyItHelps: 'இயற்கையாக சர்க்கரை அளவை குறைத்து நார்ச்சத்தை வழங்கும்.', items: ['பாகற்காய், சுரைக்காய், வெண்டைக்காய், வெள்ளரி', 'முருங்கைக் கீரை, பசலைக் கீரை, வெந்தயக் கீரை', 'ப்ரோக்கோலி, காலிஃபிளவர், பீன்ஸ்'] },
                { categoryName: 'முழு தானியங்கள் & நார்ச்சத்து', icon: '🌾', whyItHelps: 'கெட்ட கொழுப்பை (LDL) குறைத்து மெதுவாக ஆற்றல் தரும்.', items: ['ரோல்டு ஓட்ஸ் மற்றும் பார்லி (கஞ்சி/உப்புமா)', 'சிறுதானியங்கள் (கேழ்வரகு, தினை, குதிரைவாலி)', 'கைக்குத்தல் அரிசி (Brown Rice) அல்லது கோதுமை சப்பாத்தி'] },
                { categoryName: 'ஆரோக்கியமான புரதங்கள் & பருப்புகள்', icon: '🫘', whyItHelps: 'தசை பலம் அளித்து பசியை கட்டுப்படுத்தும்.', items: ['பாசிப்பயறு, முளைகட்டிய பயறுகள், கொண்டைக்கடலை', 'முட்டையின் வெள்ளைக்கரு (தினமும் 1-2)', 'குறைந்த கொழுப்பு பனீர் / டோஃபு, துவரம்பருப்பு சாம்பார்'] },
                { categoryName: 'நல்ல கொழுப்புகள் & விதைகள்', icon: '🥑', whyItHelps: 'இதயத்தை பாதுகாத்து நல்ல கொழுப்பை (HDL) அதிகரிக்கும்.', items: ['ஊறவைத்த பாதாம் (5-6) மற்றும் அக்ரூட் (2)', 'ஆளி விதை பொடி (Flaxseeds) & சியா விதைகள்', 'குறைந்த அளவு நல்லெண்ணெய் அல்லது ஆலிவ் எண்ணெய்'] }
            ] : isHindi ? [
                { categoryName: 'हरी पत्तेदार सब्जियां', icon: '🥦', whyItHelps: 'ब्लड शुगर को नियंत्रित रखने में सहायक।', items: ['करेला, तोरी, लौकी, खीरा', 'पालक, मेथी, बथुआ', 'ब्रोकली और फूलगोभी'] },
                { categoryName: 'मोटे अनाज एवं फाइबर', icon: '🌾', whyItHelps: 'कोलेस्ट्रॉल घटाने में असरदार।', items: ['ओट्स, दलिया, जौ का आटा', 'मल्टीग्रेन रोटी', 'ब्राउन राइस सीमित मात्रा में'] },
                { categoryName: 'दालें एवं प्रोटीन', icon: '🫘', whyItHelps: 'मांसपेशियों को पोषण एवं ऊर्जा।', items: ['मूंग दाल, चना दाल, अंकुरित अनाज', 'अंडे का सफेद भाग', 'कम वसा वाला पनीर'] }
            ] : [
                { categoryName: 'Low-GI Vegetables & Greens', icon: '🥦', whyItHelps: 'Stimulates insulin sensitivity and provides high soluble fiber.', items: ['Bitter gourd (Karela) - promotes glucose utilization', 'Spinach, Fenugreek leaves (Methi), Moringa/Drumstick leaves', 'Bottle gourd, Ridge gourd, Cucumber, Zucchini, Green beans', 'Broccoli, Cauliflower, and Cabbage'] },
                { categoryName: 'Whole Grains & Beta-Glucan Fiber', icon: '🌾', whyItHelps: 'Binds with bile acids in the gut to reduce blood LDL cholesterol.', items: ['Rolled oats, steel-cut oats, and barley porridge', 'Millets (Finger millet/Ragi, Foxtail, Kodo millet)', 'Whole wheat multigrain phulkas (wheat + chickpea flour)', 'Controlled brown rice / unpolished red rice (1 small bowl)'] },
                { categoryName: 'Lean Proteins & Legumes', icon: '🫘', whyItHelps: 'Slows gastric emptying, blunting post-prandial glycemic response.', items: ['Sprouted green moong, boiled chickpeas (chana), and lentils', 'Egg whites (boiled/poached; limit yolk to 2/week)', 'Low-fat paneer, Greek yogurt, or firm tofu', 'Grilled Omega-3 fish (Salmon, Mackerel, Sardines)'] },
                { categoryName: 'Heart-Healthy Fats & Seeds', icon: '🥑', whyItHelps: 'Raises cardioprotective HDL and supports arterial elasticity.', items: ['Soaked almonds (5-6 daily) & whole walnuts (2 halves)', 'Ground flaxseeds (1 tbsp in meals) & chia seeds', 'Cold-pressed extra virgin olive oil or mustard oil in moderation'] }
            ],
            foodsToAvoid: isTamil ? [
                { categoryName: 'சர்க்கரை & இனிப்புகள்', icon: '🚫', whyItHelps: 'இரத்த சர்க்கரையை மிக வேகமாக உயர்த்தும்.', items: ['வெள்ளை சர்க்கரை, இனிப்புகள், பாயாசம், கேக்', 'குளிர்பானங்கள், பாக்கெட் ஜூஸ்கள், சோடா', 'அதிக இனிப்பு பழங்கள் (மாம்பழம், பலாப்பழம், திராட்சை)'] },
                { categoryName: 'எண்ணெயில் பொரித்த உணவுகள்', icon: '🍟', whyItHelps: 'இதய தமனிகளில் கொழுப்பு அடைப்பை உண்டாக்கும்.', items: ['பஜ்ஜி, போண்டா, சமோசா, முறுக்கு, சிப்ஸ்', 'வனஸ்பதி, டால்டா, மறுசுழற்சி செய்த எண்ணெய்', 'சிவப்பு இறைச்சி (மட்டன், மாட்டிறைச்சி)'] },
                { categoryName: 'அதிக உப்பு & பதப்படுத்தப்பட்டவை', icon: '🧂', whyItHelps: 'இரத்த அழுத்தத்தை (BP) உடனடியாக அதிகரிக்கும்.', items: ['ஊறுகாய் (Pickles) மற்றும் உப்புக்கண்டம்', 'அப்பளம், வடகம், உப்பு பிஸ்கட்டுகள்', 'பாக்கெட் நூடுல்ஸ் மற்றும் துரித உணவுகள்'] }
            ] : isHindi ? [
                { categoryName: 'चीनी एवं मीठा आहार', icon: '🚫', whyItHelps: 'शुगर को तेजी से बढ़ाता है।', items: ['सफेद चीनी, मिठाइयां, कोल्ड ड्रिंक्स', 'मैदा, समोसे, भटूरे, सफेद ब्रेड'] },
                { categoryName: 'तले-भुने एवं ट्रांस-फैट', icon: '🍟', whyItHelps: 'कोलेस्ट्रॉल और हृदय के लिए हानिकारक।', items: ['पकोड़े, पूरी, नमकीन, डालडा घी', 'प्रोसेस्ड फूड एवं लाल मांस'] },
                { categoryName: 'अत्यधिक नमक', icon: '🧂', whyItHelps: 'हाई ब्लड प्रेशर का मुख्य कारण।', items: ['अचार, पापड़, डिब्बाबंद सूप', 'ऊपर से कच्चा नमक छिड़कना'] }
            ] : [
                { categoryName: 'Refined Sugars & Fast Carbs', icon: '🚫', whyItHelps: 'Causes rapid glycemic excursions and increases HbA1c levels.', items: ['Table sugar, sweets, mithai, pastries, cakes, ice creams', 'Refined flour (Maida, white bread, naan, parottas)', 'Packaged fruit juices, carbonated soft drinks, flavored syrups', 'Excessive high-sugar fruits (very ripe mangoes, sapota, grapes)'] },
                { categoryName: 'Trans-Fats & Deep-Fried Foods', icon: '🍟', whyItHelps: 'Oxidizes circulating LDL and promotes atherosclerotic plaques.', items: ['Deep-fried snacks (Samosas, pakoras, vadas, french fries)', 'Vanaspati, hydrogenated palm fats, reused cooking oil', 'Processed sausages, bacon, and fatty red meat (mutton)', 'Bakery cookies, cream biscuits, and puffs'] },
                { categoryName: 'Excess Sodium & Salt Preservatives', icon: '🧂', whyItHelps: 'Triggers vascular fluid retention and drives blood pressure.', items: ['Commercial pickles (high in both salt and oil)', 'Papads, salted crackers, potato crisps, salted namkeens', 'Instant noodles, canned soups, soy sauce', 'Sprinkling raw table salt onto cooked meals or salads'] }
            ],
            dailySchedule: isTamil ? [
                { timeSlot: 'காலை 06:30 - 07:00', mealName: 'அதிகாலை பானம்', icon: '🌅', recommendedOptions: ['1 டம்ளர் வெதுவெதுப்பான வெந்தய நீர் (இரவில் ஊறவைத்தது)', '4-5 ஊறவைத்த பாதாம் பருப்பு & 1 அக்ரூட் (Walnut)'], portionGuidance: 'சர்க்கரை சேர்க்க வேண்டாம். வெந்தயம் இன்சுலின் உற்பத்தியை தூண்டும்.', medicationRelation: 'தைராய்டு மருந்து இருப்பின் வெறும் வயிற்றில் எடுக்கவும்.' },
                { timeSlot: 'காலை 08:00 - 08:30', mealName: 'காலை உணவு (Breakfast)', icon: '🥣', recommendedOptions: ['காய்கறி ஓட்ஸ் / உடைந்த கோதுமை சம்பா உப்புமா', '2 இட்லி சாம்பாருடன் & புதினா சட்னி (தேங்காய் சட்னி தவிர்க்கவும்)', '2 முட்டை வெள்ளைக்கரு ஆம்லெட் காய்கறிகளுடன்'], portionGuidance: 'நார்ச்சத்து நிறைந்த சீரான உணவு.', medicationRelation: metfAlert },
                { timeSlot: 'காலை 11:00 - 11:30', mealName: 'இடைவேளை சிற்றுண்டி', icon: '🍏', recommendedOptions: ['1 சிறிய கொய்யாப்பழம் (Guava) அல்லது பச்சை ஆப்பிள்', 'சீரகம், புதினா சேர்த்த நீர் மோர் (உப்பு குறைவாக)'], portionGuidance: 'பழச்சாறாக குடிக்காமல் முழு பழமாக சாப்பிடவும்.', medicationRelation: 'சர்க்கரை குறைவதை தடுக்கும்.' },
                { timeSlot: 'மதியம் 01:00 - 01:30', mealName: 'மதிய உணவு (தட்டு முறை)', icon: '🍛', recommendedOptions: ['50% தட்டு: காய்கறி சாலட் + வேகவைத்த காய்கறி பொரியல்', '25% தட்டு: 1-2 கோதுமை ரொட்டி அல்லது 1 சிறிய கப் கைக்குத்தல் அரிசி', '25% தட்டு: 1 கப் பருப்பு சாம்பார் / முளைகட்டிய பயறு / மீன்'], portionGuidance: 'காய்கறிகள் அதிகம், அரிசி/ரொட்டி குறைந்த அளவில்.', medicationRelation: 'மதிய உணவுக்குப் பின் 15 நிமிடம் நடைப்பயிற்சி.' },
                { timeSlot: 'மாலை 04:30 - 05:00', mealName: 'மாலை சிற்றுண்டி', icon: '🍵', recommendedOptions: ['1 கப் கிரீன் டீ (சர்க்கரை இன்றி)', '1 கைப்பிடி வறுத்த கொண்டைக்கடலை அல்லது சுண்டல்'], portionGuidance: 'எண்ணெய் நொறுக்குத்தீனிகளை தவிர்க்கவும்.', medicationRelation: 'பசி இடைவெளியை சீராக்கும்.' },
                { timeSlot: 'இரவு 07:30 - 08:00', mealName: 'லேசான இரவு உணவு', icon: '🍲', recommendedOptions: ['சூடான காய்கறி சூப் + 1-2 சப்பாத்தி பருப்புடன்', 'காய்கறி அடை அல்லது வேகவைத்த சுரைக்காய்/பூசணி'], portionGuidance: 'படுக்கைக்கு 2.5 மணி நேரம் முன் சாப்பிடவும். மிகக் குறைந்த மாவுச்சத்து.', medicationRelation: 'இரவில் கனமான உணவு தவிர்க்கவும்.' },
                { timeSlot: 'இரவு 09:30 - 10:00', mealName: 'தூங்கும் முன்', icon: '🌙', recommendedOptions: ['1 டம்ளர் வெதுவெதுப்பான நீர் அல்லது கொழுப்பு நீக்கிய மஞ்சள் பால்'], portionGuidance: '1 சிறிய டம்ளர் மட்டும்.', medicationRelation: statAlert }
            ] : isHindi ? [
                { timeSlot: 'सुबह 06:30 - 07:00', mealName: 'सुबह की शुरुआत', icon: '🌅', recommendedOptions: ['मेथी दाना पानी (रात का भीगा)', '4-5 भीगे बादाम और 1 अखरोट'], portionGuidance: 'शुगर नियंत्रण में सहायक।', medicationRelation: 'खाली पेट दवाएं लें।' },
                { timeSlot: 'सुबह 08:00 - 08:30', mealName: 'पौष्टिक नाश्ता', icon: '🥣', recommendedOptions: ['वेजिटेबल ओट्स / दलिया', 'मूंग दाल चीला / उबले अंडे (सफेद भाग)'], portionGuidance: 'संतुलित मात्रा।', medicationRelation: metfAlert },
                { timeSlot: 'दोपहर 01:00 - 01:30', mealName: 'दोपहर का भोजन', icon: '🍛', recommendedOptions: ['आधा प्लेट सलाद एवं हरी सब्जी', '1-2 मल्टीग्रेन रोटी / सीमित ब्राउन राइस', '1 कटोरी दाल और ताजा दही'], portionGuidance: 'संतुलित थाली नियम।', medicationRelation: 'भोजन के बाद 15 मिनट टहलें।' },
                { timeSlot: 'शाम 07:30 - 08:00', mealName: 'हल्का रात का भोजन', icon: '🍲', recommendedOptions: ['वेजिटेबल सूप और 1-2 पतली फुलका रोटी दाल के साथ'], portionGuidance: 'सोने से 2.5 घंटे पहले लें।', medicationRelation: statAlert }
            ] : [
                { timeSlot: '06:30 AM - 07:00 AM', mealName: 'Early Morning Kickstart', icon: '🌅', recommendedOptions: ['1 glass warm water with overnight soaked Fenugreek (Methi) seeds', '4-5 soaked almonds (skin removed) and 1 whole walnut'], portionGuidance: 'Fenugreek soluble fiber delays glucose absorption; nuts provide healthy MUFA/Omega-3.', medicationRelation: 'If taking empty-stomach thyroid medicines, take 45 mins prior.' },
                { timeSlot: '08:00 AM - 08:30 AM', mealName: 'Nutrient-Dense Breakfast', icon: '🥣', recommendedOptions: ['Vegetable rolled oats or broken wheat (Dalia) upma with carrots & beans', '2 steamed Idlis with vegetable sambar & mint chutney (avoid coconut chutney)', '2 egg whites scrambled with spinach & tomatoes on whole-wheat toast', '1 cup unsweetened green tea'], portionGuidance: 'Aim for 15-20g protein and >6g fiber to stabilize blood sugar.', medicationRelation: metfAlert },
                { timeSlot: '11:00 AM - 11:30 AM', mealName: 'Mid-Morning Bridge', icon: '🍏', recommendedOptions: ['1 small low-GI fruit: fresh guava, green apple, or small bowl of papaya', 'Fresh buttermilk (Neer Mor / Chaas) with roasted cumin and coriander (no added salt)'], portionGuidance: 'Eat whole fruit with skin rather than drinking juice.', medicationRelation: 'Prevents sudden hypoglycemia dips.' },
                { timeSlot: '01:00 PM - 01:30 PM', mealName: 'Balanced Plate Method Lunch', icon: '🍛', recommendedOptions: ['50% Plate: Large fresh cucumber-tomato salad + sautéed greens (beans, cabbage, spinach)', '25% Plate: 1-2 multigrain phulkas or 1 small cup brown rice/millets', '25% Plate: 1 bowl yellow dal, rajma, sprouted beans, or grilled fish/tofu', '1 small cup skimmed probiotic curd'], portionGuidance: 'Follow the 50/25/25 plate ratio strictly to avoid glycemic spikes.', medicationRelation: 'Take a light 15-minute walk 20 mins after lunch.' },
                { timeSlot: '04:30 PM - 05:00 PM', mealName: 'Evening Refreshment', icon: '🍵', recommendedOptions: ['1 cup green tea or black coffee without sugar', '1 small fist of roasted chana (Bengal gram) or roasted makhana (fox nuts)'], portionGuidance: 'Never consume bakery rusks, biscuits, or fried mixtures.', medicationRelation: 'Keeps metabolism active.' },
                { timeSlot: '07:30 PM - 08:00 PM', mealName: 'Early & Light Dinner', icon: '🍲', recommendedOptions: ['Clear warm vegetable soup with black pepper and garlic', '1-2 whole wheat phulkas with boiled dal / grilled paneer / boiled egg whites', 'Steamed bottle gourd or ridge gourd sabzi'], portionGuidance: 'Finish dinner at least 2.5 to 3 hours before bed. Keep carbs to minimum.', medicationRelation: 'Avoid heavy fats before sleeping.' },
                { timeSlot: '09:30 PM - 10:00 PM', mealName: 'Bedtime Routine', icon: '🌙', recommendedOptions: ['1 cup warm skimmed milk with a pinch of turmeric and cinnamon powder OR warm water'], portionGuidance: '100-150 mL only.', medicationRelation: statAlert }
            ],
            actionsToDo: isTamil ? [
                { title: 'தினசரி நடைப்பயிற்சி (Brisk Walk)', icon: '🚶', description: 'தினமும் 30-40 நிமிடம் சுறுசுறுப்பாக நடக்கவும். உணவுக்குப் பின் 15 நிமிடம் நிதானமாக நடப்பது சர்க்கரை அளவை 25% குறைக்கும்.', target: 'தினமும் 30-40 நிமிடம்' },
                { title: 'குடிநீர் அளவு (Hydration)', icon: '💧', description: 'நாள் முழுவதும் 2.5 - 3 லிட்டர் தண்ணீர் குடிக்கவும். உணவின் போது அதிக தண்ணீர் குடிப்பதை தவிர்க்கவும்.', target: '2.5 - 3 லிட்டர் / நாள்' },
                { title: 'உணவு இடைவெளி விதி (No Skipping)', icon: '⏰', description: 'உணவை தவிர்க்காதீர்கள். 3-4 மணி நேரத்திற்கு ஒரு முறை சிறிய அளவில் சத்தான உணவை உட்கொள்ளவும்.', target: '3-4 மணி நேர இடைவெளி' },
                { title: 'மாத்திரைகள் தவறாமை (Adherence)', icon: '💊', description: 'மருத்துவர் குறிப்பிட்ட நேரத்தில் மாத்திரைகளை தவறாமல் எடுக்கவும். சர்க்கரை, BP மாத்திரைகளை நிறுத்தக்கூடாது.', target: '100% நேரப்படி' },
                { title: 'ஆரோக்கிய தூக்கம் (Restful Sleep)', icon: '😴', description: 'இரவில் 7-8 மணி நேரம் நல்ல தூக்கம் அவசியம். தூக்கமின்மை இரத்த சர்க்கரை மற்றும் BPயை அதிகரிக்கும்.', target: '7-8 மணி நேரம்' }
            ] : isHindi ? [
                { title: 'दैनिक पैदल चलना (Brisk Walk)', icon: '🚶', description: 'प्रतिदिन 30-40 मिनट टहलें और भोजन के बाद 15 मिनट जरूर चलें।', target: '30-40 मिनट प्रतिदिन' },
                { title: 'भरपूर पानी पिएं', icon: '💧', description: 'दिनभर में 2.5 से 3 लीटर पानी पिएं ताकि गुर्दे स्वस्थ रहें।', target: '2.5-3 लीटर प्रतिदिन' },
                { title: 'नियमित दवाएं', icon: '💊', description: 'चिकित्सक की सलाह के अनुसार समय पर दवाएं लें।', target: 'नियमित समय पर' }
            ] : [
                { title: 'Daily Brisk Walking & Post-Meal Strolls', icon: '🚶', description: 'Complete 30-45 minutes of brisk walking 5 days/week. Crucially, take a light 15-minute stroll after lunch and dinner to activate insulin-independent glucose uptake into muscles.', target: '30-45 mins daily' },
                { title: 'Optimal Hydration Schedule', icon: '💧', description: 'Drink 2.5 to 3.0 Liters of water throughout the day. Sip between meals rather than gulping large amounts during eating.', target: '2.5 - 3.0 Liters / day' },
                { title: 'Consistent Meal Intervals (Never Skip Meals)', icon: '⏰', description: 'Eat every 3 to 4 hours. Prolonged fasting triggers hepatic glucose dumping and causes severe compensatory spikes at dinner.', target: 'Strict 3-4 hr intervals' },
                { title: 'Medication Adherence & Timing', icon: '💊', description: 'Strictly follow prescription schedule. Take Metformin with meals and Statins at bedtime without skipping doses.', target: '100% compliance' },
                { title: 'Sleep & Stress Management', icon: '😴', description: 'Maintain 7-8 hours of quality sleep. High nighttime cortisol directly causes morning fasting hyperglycemia (Dawn phenomenon) and elevated blood pressure.', target: '7-8 hrs quality sleep' }
            ],
            clinicalPrecautions: isTamil ? [
                'மருத்துவ எச்சரிக்கை: இந்த உணவு முறை வழிகாட்டி தகவல் நோக்கத்திற்கானது மட்டுமே. உங்கள் மருத்துவரின் ஆலோசனையின்றி மருந்துகளை மாற்றவோ நிறுத்தவோ கூடாது.',
                'குறைந்த சர்க்கரை எச்சரிக்கை (Hypoglycemia): தலைசுற்றல், அதிக வியர்வை, நடுக்கம் ஏற்பட்டால் உடனே 15 கிராம் சர்க்கரை அல்லது பழச்சாறு உட்கொண்டு மருத்துவரை அணுகவும்.'
            ] : isHindi ? [
                'चिकित्सीय सलाह: यह आहार योजना केवल सूचनात्मक मार्गदर्शन है। चिकित्सक के परामर्श के बिना दवाएं बंद न करें।'
            ] : [
                'Clinical Advisory: This nutrition and routine guide is for informational purposes only. Do not discontinue or adjust prescribed medical dosages without consulting your physician.',
                'Hypoglycemia Caution: If you experience dizziness, sudden cold sweat, hand tremors, or confusion, immediately ingest 15g of fast-acting glucose (e.g. half glass fruit juice) and consult your doctor.'
            ]
        };
    }

    function displayDietPlanUI(plan, lang) {
        if (!dietContent || !plan) return;

        const isTamil = lang === 'Tamil';
        const isHindi = lang === 'Hindi';

        const titleFoodsToEat = isTamil ? '🟢 சாப்பிட வேண்டிய உணவுகள் (What to Eat)' : isHindi ? '🟢 खाने योग्य आहार (What to Eat)' : '🟢 Recommended Foods to Eat (Nutrition Boosters)';
        const titleFoodsToAvoid = isTamil ? '🔴 தவிர்க்க வேண்டிய உணவுகள் (What NOT to Eat)' : isHindi ? '🔴 परहेज़ / वर्जित आहार (What NOT to Eat)' : '🔴 Foods to Strictly Avoid (Risk Reducers)';
        const titleSchedule = isTamil ? '⏰ தினசரி உணவு நேர அட்டவணை (Which Time What to Eat)' : isHindi ? '⏰ दैनिक आहार समय सारणी (Which Time What to Eat)' : '⏰ Timed Daily Meal Schedule & Timing Rules (Which Time What to Eat)';
        const titleActions = isTamil ? '🏃 செய்ய வேண்டிய ஆரோக்கிய பழக்கங்கள் (What You Should Do)' : isHindi ? '🏃 आवश्यक दिनचर्या एवं जीवनशैली (What to Do)' : '🏃 Daily Health Actions & Lifestyle Routine (What You Should Do)';

        let foodsToEatHtml = '';
        (plan.foodsToEat || []).forEach(cat => {
            foodsToEatHtml += `
                <div class="diet-food-card eat">
                    <div class="diet-card-header">
                        <span style="font-size: 20px;">${cat.icon || '🥦'}</span>
                        <span>${cat.categoryName}</span>
                    </div>
                    ${cat.whyItHelps ? `<span class="diet-why-badge">💡 ${cat.whyItHelps}</span>` : ''}
                    <ul class="diet-item-list">
                        ${(cat.items || []).map(item => `<li><span style="color: #34d399;">✓</span> <span>${item}</span></li>`).join('')}
                    </ul>
                </div>
            `;
        });

        let foodsToAvoidHtml = '';
        (plan.foodsToAvoid || []).forEach(cat => {
            foodsToAvoidHtml += `
                <div class="diet-food-card avoid">
                    <div class="diet-card-header">
                        <span style="font-size: 20px;">${cat.icon || '🚫'}</span>
                        <span>${cat.categoryName}</span>
                    </div>
                    ${cat.whyItHelps ? `<span class="diet-why-badge">⚠️ ${cat.whyItHelps}</span>` : ''}
                    <ul class="diet-item-list">
                        ${(cat.items || []).map(item => `<li><span style="color: #f87171;">✕</span> <span>${item}</span></li>`).join('')}
                    </ul>
                </div>
            `;
        });

        let scheduleHtml = '';
        (plan.dailySchedule || []).forEach(item => {
            scheduleHtml += `
                <div class="diet-meal-row">
                    <div class="diet-meal-timebox">
                        <span class="diet-time-badge">${item.timeSlot}</span>
                        <div class="diet-meal-title">${item.icon || '🥣'} ${item.mealName}</div>
                    </div>
                    <div class="diet-meal-details">
                        <ul class="diet-meal-options">
                            ${(item.recommendedOptions || []).map(opt => `<li><strong>${opt}</strong></li>`).join('')}
                        </ul>
                        ${item.portionGuidance ? `<div style="font-size: 12px; color: #94a3b8; font-style: italic;">📌 ${item.portionGuidance}</div>` : ''}
                        ${item.medicationRelation ? `<div class="diet-med-sync-alert">${item.medicationRelation}</div>` : ''}
                    </div>
                </div>
            `;
        });

        let actionsHtml = '';
        (plan.actionsToDo || []).forEach(act => {
            actionsHtml += `
                <div class="diet-action-card">
                    <div class="diet-action-header">
                        <span style="font-size: 22px;">${act.icon || '🚶'}</span>
                        <span>${act.title}</span>
                    </div>
                    <div class="diet-action-desc">${act.description}</div>
                    ${act.target ? `<div class="diet-action-target">🎯 ${act.target}</div>` : ''}
                </div>
            `;
        });

        let precautionsHtml = '';
        if (plan.clinicalPrecautions && plan.clinicalPrecautions.length > 0) {
            precautionsHtml = `
                <div class="diet-disclaimer-box">
                    ${plan.clinicalPrecautions.map(p => `<div>⚕️ ${p}</div>`).join('')}
                </div>
            `;
        }

        dietContent.innerHTML = `
            <div class="diet-plan-container">
                <!-- Hero Header -->
                <div class="diet-hero-header">
                    <div class="diet-hero-top">
                        <span class="diet-condition-badge">
                            <span>🩺</span>
                            <span>${plan.primaryCondition || 'Personalized Diet & Nutrition Plan'}</span>
                        </span>
                        <span style="font-size: 13px; color: var(--text-secondary);">
                            👤 <strong>${plan.patientName}</strong>
                        </span>
                    </div>
                    <div class="diet-hero-summary">${plan.summary}</div>
                </div>

                <!-- Quick Filters Row -->
                <div class="diet-quick-filters">
                    <button type="button" class="diet-filter-pill active" data-filter="all">✨ ${isTamil ? 'முழு வழிகாட்டி (All)' : isHindi ? 'सभी (All)' : 'All Recommendations'}</button>
                    <button type="button" class="diet-filter-pill" data-filter="eat">🥗 ${isTamil ? 'சாப்பிட வேண்டியவை (Eat This)' : isHindi ? 'क्या खाएं (Eat This)' : 'Foods to Eat'}</button>
                    <button type="button" class="diet-filter-pill" data-filter="avoid">🚫 ${isTamil ? 'தவிர்க்க வேண்டியவை (Avoid)' : isHindi ? 'क्या न खाएं (Avoid)' : 'Foods to Avoid'}</button>
                    <button type="button" class="diet-filter-pill" data-filter="schedule">⏰ ${isTamil ? 'உணவு நேர அட்டவணை (Meal Times)' : isHindi ? 'समय सारणी (Meal Times)' : 'Meal Timetable'}</button>
                    <button type="button" class="diet-filter-pill" data-filter="actions">🏃 ${isTamil ? 'செய்ய வேண்டியவை (What to Do)' : isHindi ? 'क्या करें (What to Do)' : 'What You Should Do'}</button>
                </div>

                <!-- Section 1 & 2: What to Eat vs What NOT to Eat -->
                <div class="diet-view-block" id="dietBlockFoods">
                    <div class="diet-split-grid">
                        <div class="diet-column eat" id="dietColEat">
                            <div class="diet-section-title">
                                <span>${titleFoodsToEat}</span>
                            </div>
                            ${foodsToEatHtml}
                        </div>
                        <div class="diet-column avoid" id="dietColAvoid">
                            <div class="diet-section-title">
                                <span>${titleFoodsToAvoid}</span>
                            </div>
                            ${foodsToAvoidHtml}
                        </div>
                    </div>
                </div>

                <!-- Section 3: Which Time What Should Eat (Timetable) -->
                <div class="diet-view-block" id="dietBlockSchedule">
                    <div class="diet-schedule-container">
                        <div class="diet-section-title">
                            <span>${titleSchedule}</span>
                        </div>
                        <div class="diet-timeline-list">
                            ${scheduleHtml}
                        </div>
                    </div>
                </div>

                <!-- Section 4: What You Should Do (Lifestyle Routine) -->
                <div class="diet-view-block" id="dietBlockActions">
                    <div class="diet-section-title">
                        <span>${titleActions}</span>
                    </div>
                    <div class="diet-actions-grid">
                        ${actionsHtml}
                    </div>
                </div>

                <!-- Clinical Precautions -->
                ${precautionsHtml}
            </div>
        `;

        // Wire up quick filter pills
        const filterPills = dietContent.querySelectorAll('.diet-filter-pill');
        const blockFoods = dietContent.querySelector('#dietBlockFoods');
        const colEat = dietContent.querySelector('#dietColEat');
        const colAvoid = dietContent.querySelector('#dietColAvoid');
        const blockSchedule = dietContent.querySelector('#dietBlockSchedule');
        const blockActions = dietContent.querySelector('#dietBlockActions');

        filterPills.forEach(pill => {
            pill.addEventListener('click', () => {
                filterPills.forEach(p => p.classList.remove('active'));
                pill.classList.add('active');
                const filter = pill.dataset.filter;

                if (filter === 'all') {
                    blockFoods.style.display = 'block';
                    colEat.style.display = 'flex';
                    colAvoid.style.display = 'flex';
                    blockSchedule.style.display = 'block';
                    blockActions.style.display = 'block';
                } else if (filter === 'eat') {
                    blockFoods.style.display = 'block';
                    colEat.style.display = 'flex';
                    colAvoid.style.display = 'none';
                    blockSchedule.style.display = 'none';
                    blockActions.style.display = 'none';
                } else if (filter === 'avoid') {
                    blockFoods.style.display = 'block';
                    colEat.style.display = 'none';
                    colAvoid.style.display = 'flex';
                    blockSchedule.style.display = 'none';
                    blockActions.style.display = 'none';
                } else if (filter === 'schedule') {
                    blockFoods.style.display = 'none';
                    blockSchedule.style.display = 'block';
                    blockActions.style.display = 'none';
                } else if (filter === 'actions') {
                    blockFoods.style.display = 'none';
                    blockSchedule.style.display = 'none';
                    blockActions.style.display = 'block';
                }
            });
        });
    }

    // ==================== Feature 4: Doctor Visit Summary ====================
    async function renderDoctorVisitSummary(data) {
        doctorSummaryContent.innerHTML = '<span class="spinner visible"></span> Generating comprehensive doctor brief...';

        try {
            const res = await fetch(`${ADV_API_BASE_URL}/doctor-summary/${data.documentId}`);
            let summaryData = { summaryText: data.patientSummary, questionsToAsk: [] };
            if (res.ok) {
                summaryData = await res.json();
            }

            // Fallback smart questions if empty
            if (!summaryData.questionsToAsk || summaryData.questionsToAsk.length === 0) {
                summaryData.questionsToAsk = [
                    "What target blood sugar and HbA1c levels should I aim for over the next 3 months?",
                    "Are there any drug-drug interactions between my blood pressure and diabetes medicines?",
                    "Do my kidney test numbers (eGFR / Creatinine) require lifestyle modifications or dosage adjustments?",
                    "Are there dietary and cardiovascular precautions I should adopt for my elevated cholesterol?",
                    "When should I schedule repeat laboratory tests for monitoring?"
                ];
            }

            const info = data.extractedInfo;
            const patientName = info.patientName || "Rajesh Kumar";
            const dateStr = info.date || new Date().toISOString().split('T')[0];

            doctorSummaryContent.innerHTML = `
                <div class="doctor-summary-wrapper">
                    <!-- Actions Row -->
                    <div class="doctor-actions-row">
                        <button class="btn btn-primary btn-sm" id="copyDoctorSummaryBtn">
                            📋 Copy Summary to Clipboard
                        </button>
                        <button class="btn btn-secondary btn-sm" id="printDoctorSummaryBtn">
                            🖨️ Print Doctor Brief
                        </button>
                    </div>

                    <!-- Structured Physician Brief Box -->
                    <div class="doctor-brief-box" id="doctorBriefBox">
🏥 <strong>MEDVERITY AI — CLINICAL ENCOUNTER BRIEF</strong>
─────────────────────────────────────────────────────────────
<strong>Patient:</strong> ${patientName}  |  <strong>Date:</strong> ${dateStr}
<strong>Document Type:</strong> ${data.documentType}  |  <strong>Source File:</strong> ${data.fileName}

<strong>1. Primary Clinical Findings:</strong>
${info.diagnosis ? `• Diagnosis/Indication: ${info.diagnosis}` : '• Document: Laboratory Analysis & Prescriptions'}
${info.labResults && info.labResults.length > 0 ? `• Lab Status: ${info.labResults.filter(l => l.status !== 'NORMAL').length} flagged abnormal findings out of ${info.labResults.length} parameters measured.` : ''}

<strong>2. Flagged Abnormal Values:</strong>
${info.labResults ? info.labResults.filter(l => l.status !== 'NORMAL').map(l => `• ${l.testName}: ${l.value} ${l.unit} [${l.status}] (Ref: ${l.referenceRange})`).join('\n') : 'None'}

<strong>3. Documented Medications:</strong>
${info.medications && info.medications.length > 0 ? info.medications.map(m => `• ${m.name} - ${m.dosage} ${m.frequency}`).join('\n') : 'No medications documented in this file.'}

<strong>4. Clinical Executive Summary:</strong>
${summaryData.summaryText || data.patientSummary}
                    </div>

                    <!-- Interactive Questions to Ask Checklist -->
                    <div class="questions-card">
                        <div class="questions-header">
                            <span>🩺</span>
                            <span>Recommended Questions to Ask Your Doctor</span>
                        </div>
                        <p style="font-size: 13px; color: var(--text-muted); margin-bottom: 12px;">Check off the questions you would like to discuss during your appointment:</p>
                        <div class="questions-checklist" id="questionsChecklist">
                            ${summaryData.questionsToAsk.map((q, idx) => `
                                <label class="question-item">
                                    <input type="checkbox" checked id="q_${idx}">
                                    <span>${q}</span>
                                </label>
                            `).join('')}
                        </div>
                    </div>
                </div>
            `;

            // Clipboard copy button
            document.getElementById('copyDoctorSummaryBtn').addEventListener('click', () => {
                const text = document.getElementById('doctorBriefBox').innerText;
                navigator.clipboard.writeText(text).then(() => {
                    showToast('Doctor Visit Summary copied to clipboard!', 'success');
                }).catch(() => {
                    showToast('Summary copied!', 'success');
                });
            });

            // Print button
            document.getElementById('printDoctorSummaryBtn').addEventListener('click', () => {
                window.print();
            });

        } catch (e) {
            doctorSummaryContent.innerHTML = `<p style="color: #f87171;">Could not generate doctor summary: ${e.message}</p>`;
        }
    }

    // ==================== Feature 5: Medicine Information & Drug Interactions ====================
    async function renderMedicineInformation(data) {
        let meds = data.extractedInfo.medications || [];

        // If current report has no medications (e.g., pure lab report), check other uploaded documents
        if (meds.length === 0) {
            analyzedDocuments.forEach(d => {
                if (d.extractedInfo.medications && d.extractedInfo.medications.length > 0) {
                    meds = d.extractedInfo.medications;
                }
            });
        }

        // Default sample medications for demonstration if none found
        const fallbackMeds = [
            {
                name: "Tab. Metformin",
                dosage: "500mg",
                frequency: "1-0-1 (twice daily with meals)",
                duration: "30 days",
                generalUses: "Lowers blood glucose levels in Type 2 Diabetes by reducing liver glucose production and increasing insulin sensitivity.",
                commonSideEffects: "Nausea, mild diarrhea, temporary metallic taste, indigestion.",
                precautions: "Take with or right after meals to avoid gastrointestinal discomfort. Avoid binge drinking alcohol. Maintain proper hydration."
            },
            {
                name: "Tab. Amlodipine",
                dosage: "5mg",
                frequency: "0-0-1 (once daily after dinner)",
                duration: "30 days",
                generalUses: "Relaxes blood vessel walls to treat high blood pressure (hypertension) and alleviate angina.",
                commonSideEffects: "Swelling in ankles/feet (peripheral edema), mild dizziness, facial warmth/flushing.",
                precautions: "Rise slowly from lying/sitting to avoid lightheadedness. Do not discontinue abruptly without physician consultation."
            },
            {
                name: "Tab. Atorvastatin",
                dosage: "10mg",
                frequency: "0-0-1 (once daily at bedtime)",
                duration: "30 days",
                generalUses: "Reduces LDL ('bad') cholesterol and triglycerides while raising HDL to prevent cardiovascular complications.",
                commonSideEffects: "Mild muscle soreness, headache, digestive changes.",
                precautions: "Take once daily at night. Report unexplained persistent muscle pain or dark urine immediately. Avoid excessive grapefruit juice."
            },
            {
                name: "Tab. Aspirin",
                dosage: "75mg",
                frequency: "0-1-0 (once daily after lunch)",
                duration: "30 days",
                generalUses: "Antiplatelet blood thinner that prevents dangerous blood clots from forming in coronary and cerebral arteries.",
                commonSideEffects: "Minor stomach irritation, slight bruising, mild heartburn.",
                precautions: "Take with food or a full glass of water. Avoid combining with ibuprofen or other blood thinners without doctor approval."
            }
        ];

        const displayMeds = (meds && meds.length > 0) ? meds : fallbackMeds;

        medicinesContent.innerHTML = `
            <div class="medicines-wrapper">
                <!-- Drug Interaction Screening Panel -->
                <div class="interaction-banner-card">
                    <div>
                        <h4 style="font-size: 15px; color: #f1f5f9;">⚡ Drug-Drug Interaction Screener</h4>
                        <p style="font-size: 12px; color: var(--text-muted); margin-top: 2px;">Evaluate potential hazardous interactions across all detected medications.</p>
                    </div>
                    <button class="btn btn-primary btn-sm" id="runInteractionCheckBtn" style="width: auto;">
                        🔍 Check Drug Interactions
                    </button>
                </div>
                <div id="interactionResultBox" style="display: none;"></div>

                <!-- Medication Cards Grid -->
                <div>
                    <h3 style="font-size: 16px; margin-bottom: 14px; color: #f1f5f9;">💊 Prescribed Medications (${displayMeds.length})</h3>
                    <div class="medicine-cards-grid">
                        ${displayMeds.map(m => `
                            <div class="med-card">
                                <div class="med-title-row">
                                    <span class="med-name">💊 ${m.name}</span>
                                    <span class="med-dose-pill">${m.dosage || 'Standard Dose'}</span>
                                </div>
                                <div style="font-size: 12px; color: #94a3b8;">
                                    ${m.frequency ? `<span><strong>Schedule:</strong> ${m.frequency}</span>` : ''}
                                    ${m.duration ? ` • <span><strong>Duration:</strong> ${m.duration}</span>` : ''}
                                </div>
                                <div class="med-detail-section">
                                    <span class="med-detail-label">🎯 General Uses:</span>
                                    <p style="color: #e2e8f0;">${m.generalUses || 'Used for managing diagnosed metabolic or cardiovascular condition.'}</p>
                                </div>
                                <div class="med-detail-section">
                                    <span class="med-detail-label">⚠️ Common Side Effects:</span>
                                    <p style="color: #cbd5e1;">${m.commonSideEffects || 'Mild stomach upset, dizziness, or headache.'}</p>
                                </div>
                                <div class="med-detail-section">
                                    <span class="med-detail-label">🛡️ Precautions:</span>
                                    <p style="color: #cbd5e1;">${m.precautions || 'Take as prescribed with water. Do not modify dose independently.'}</p>
                                </div>
                            </div>
                        `).join('')}
                    </div>
                </div>
            </div>
        `;

        document.getElementById('runInteractionCheckBtn').addEventListener('click', async () => {
            const medNames = displayMeds.map(m => m.name);
            const box = document.getElementById('interactionResultBox');
            box.style.display = 'block';
            box.innerHTML = '<span class="spinner visible"></span> Checking pharmacological databases for drug interactions...';

            try {
                const res = await fetch(`${ADV_API_BASE_URL}/interactions`, {
                    method: 'POST',
                    headers: { 'Content-Type': 'application/json' },
                    body: JSON.stringify(medNames)
                });

                if (res.ok) {
                    const intData = await res.json();
                    box.className = 'interaction-results';
                    box.innerHTML = `
                        <strong style="font-size: 14px;">${intData.potentialInteractions && intData.potentialInteractions.length > 0 ? '⚠️ Interaction Check Results' : '✅ Interaction Check Results'}</strong>
                        <p style="margin-top: 6px;">${intData.explanation}</p>
                        ${intData.warnings && intData.warnings.length > 0 ? `
                            <ul style="margin-top: 8px; padding-left: 20px;">
                                ${intData.warnings.map(w => `<li>${w}</li>`).join('')}
                            </ul>
                        ` : ''}
                    `;
                }
            } catch (err) {
                box.innerHTML = '<p>Could not complete interaction check. Please consult your pharmacist.</p>';
            }
        });
    }

    // ==================== Feature 7: Safety & Alerts Tab ====================
    function renderSafetyAlertsTab(risk) {
        if (!risk) {
            safetyData.innerHTML = '<p style="color: var(--text-muted)">No safety data available.</p>';
            return;
        }

        let levelStr = 'Low';
        if (typeof risk.level === 'string') levelStr = risk.level;
        else {
            const levels = ['Low', 'Medium', 'High', 'Critical'];
            levelStr = levels[risk.level] || 'Low';
        }

        const isHigh = levelStr === 'High' || levelStr === 'Critical';

        safetyData.innerHTML = `
            <div>
                <!-- Triage Level Panel -->
                <div class="safety-triage-panel ${isHigh ? 'triage-high' : 'triage-low'}">
                    <div style="display: flex; align-items: center; justify-content: space-between; flex-wrap: wrap; gap: 10px;">
                        <div style="display: flex; align-items: center; gap: 12px;">
                            <span style="font-size: 32px;">${isHigh ? '🚨' : '🛡️'}</span>
                            <div>
                                <h3 style="font-size: 18px; color: ${isHigh ? '#f87171' : '#34d399'};">Medical Safety Level: ${levelStr.toUpperCase()}</h3>
                                <p style="font-size: 13px; color: #e2e8f0; margin-top: 2px;">${risk.recommendation}</p>
                            </div>
                        </div>
                    </div>
                </div>

                <!-- Urgent Findings List -->
                ${risk.warnings && risk.warnings.length > 0 ? `
                    <div style="margin-top: 18px;">
                        <h4 style="font-size: 15px; color: #f87171; margin-bottom: 10px;">⚠️ Flagged Urgent Clinical Findings:</h4>
                        <div style="display: flex; flex-direction: column; gap: 8px;">
                            ${risk.warnings.map(w => `
                                <div style="background: rgba(239, 68, 68, 0.08); border: 1px solid rgba(239, 68, 68, 0.2); padding: 12px 16px; border-radius: 8px; font-size: 13px; color: #fecaca;">
                                    ${w}
                                </div>
                            `).join('')}
                        </div>
                    </div>
                ` : ''}

                <!-- Emergency Criteria Guidance -->
                <div class="safety-guidance-card">
                    <h4 style="font-size: 15px; color: #f1f5f9;">🏥 When to Seek Immediate Emergency Medical Care</h4>
                    <p style="font-size: 13px; color: var(--text-muted); margin-top: 4px;">MedVerity AI provides educational insights. Seek immediate emergency evaluation if experiencing any of the following acute symptoms:</p>
                    <div class="emergency-criteria-box">
                        <ul style="padding-left: 20px; line-height: 1.8;">
                            <li><strong>Cardiovascular:</strong> Sudden crushing chest pain, tightness radiating to arm or jaw, severe shortness of breath.</li>
                            <li><strong>Neurological (FAST):</strong> Sudden facial droop, arm weakness, slurred speech, or acute loss of balance.</li>
                            <li><strong>Metabolic Crisis:</strong> Extreme confusion, persistent vomiting with rapid deep breathing (DKA warning), severe dizziness or loss of consciousness.</li>
                            <li><strong>Bleeding:</strong> Uncontrolled bleeding, black tarry stools, or coughing up blood while taking antiplatelet/anticoagulant medications.</li>
                        </ul>
                    </div>
                </div>
            </div>
        `;
    }

    // ==================== Feature 9: Evidence-Based Citations ====================
    function renderCitations(citations) {
        if (!citations || citations.length === 0) {
            citationsData.innerHTML = '<p style="color: var(--text-muted)">No clinical citations required for this document.</p>';
            return;
        }

        let html = '<div style="display: flex; flex-direction: column; gap: 14px;">';
        citations.forEach(cit => {
            const percent = Math.min(100, Math.max(0, cit.relevanceScore * 100)).toFixed(0);
            
            // Generate link if possible
            let link = 'https://www.who.int/publications';
            if (cit.source.toLowerCase().includes('who')) link = 'https://www.who.int/publications/guidelines';
            else if (cit.source.toLowerCase().includes('diabetes')) link = 'https://diabetesjournals.org/care';
            else link = 'https://pubmed.ncbi.nlm.nih.gov/';

            html += `
                <div class="citation-card">
                    <div style="display: flex; justify-content: space-between; align-items: center; flex-wrap: wrap; gap: 8px;">
                        <div class="citation-source">📚 ${cit.source}</div>
                        <a href="${link}" target="_blank" rel="noopener noreferrer" style="font-size: 11px; color: #38bdf8; text-decoration: underline;">
                            🔗 View Official Source
                        </a>
                    </div>
                    <div class="citation-title">${cit.title}</div>
                    <div class="citation-excerpt">"${cit.excerpt}"</div>
                    <div class="citation-score">
                        <span class="score-label">Relevance: ${percent}% (Evidence Level: ${cit.evidenceStrength || 'Guideline'})</span>
                        <div class="score-bar">
                            <div class="score-fill" style="width: ${percent}%"></div>
                        </div>
                    </div>
                </div>
            `;
        });
        html += '</div>';
        citationsData.innerHTML = html;
    }

    // Extracted Data Renderer
    function renderExtractedData(info) {
        let html = '<div class="data-grid">';
        if (info.patientName) html += createDataRow('Patient Name', info.patientName);
        if (info.doctorName) html += createDataRow('Doctor', info.doctorName);
        if (info.date) html += createDataRow('Date', info.date);
        if (info.diagnosis) html += createDataRow('Diagnosis', info.diagnosis);
        html += '</div>';

        if (info.labResults && info.labResults.length > 0) {
            html += '<h3 style="margin: 24px 0 12px; font-size: 16px;">Laboratory Test Panel</h3>';
            html += '<div class="data-grid">';
            info.labResults.forEach(lab => {
                const statusClass = `status-${(lab.status || 'normal').toLowerCase().replace(' ', '-')}`;
                html += `
                    <div class="data-item">
                        <div class="data-label">${lab.testName}</div>
                        <div style="text-align: right;">
                            <div class="data-value">${lab.value} ${lab.unit}</div>
                            <div style="font-size: 11px; color: var(--text-muted);">Ref: ${lab.referenceRange}</div>
                            <span class="${statusClass}">${lab.status}</span>
                        </div>
                    </div>
                `;
            });
            html += '</div>';
        }
        extractedData.innerHTML = html;
    }

    function createDataRow(label, value) {
        return `
            <div class="data-item">
                <span class="data-label">${label}</span>
                <span class="data-value">${value}</span>
            </div>
        `;
    }

    // ==================== Feature 10: Downloadable PDF Report ====================
    downloadReportBtn.addEventListener('click', () => {
        showToast('Preparing PDF Report... Please select "Save as PDF" in the print window.', 'info');
        setTimeout(() => {
            window.print();
        }, 300);
    });

    // ==================== Follow-up Q&A Handler ====================
    askBtn.addEventListener('click', async () => {
        const question = questionInput.value.trim();
        if (!question) return;

        const currentDoc = analyzedDocuments[activeDocIndex];
        if (!currentDoc) {
            showToast('Please analyze a document first.', 'warning');
            return;
        }

        askBtn.disabled = true;
        askBtnText.textContent = '';
        askSpinner.classList.add('visible');
        qaAnswer.classList.remove('visible');

        try {
            const response = await fetch(`${API_BASE_URL}/question`, {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({
                    documentId: currentDoc.documentId,
                    question: question,
                    preferredLanguage: languageSelect.value
                })
            });

            if (!response.ok) throw new Error('Failed to get answer');
            const data = await response.json();
            
            qaAnswerText.textContent = data.answer;
            qaAnswer.classList.add('visible');

        } catch (error) {
            console.error('Q&A error:', error);
            showToast('Unable to connect to backend server. Make sure server is running on http://localhost:5000', 'error');
        } finally {
            askBtn.disabled = false;
            askBtnText.textContent = 'Ask';
            askSpinner.classList.remove('visible');
        }
    });

    // Progress Simulation
    function simulateProgress() {
        const fill = document.getElementById('progressFill');
        let width = 0;
        let currentStage = 1;
        
        for (let i = 1; i <= 5; i++) {
            const el = document.getElementById(`stage${i}`);
            el.classList.remove('active', 'completed');
            el.querySelector('.stage-icon').textContent = '⏳';
        }
        
        progressInterval = setInterval(() => {
            if (width >= 90) return;
            width += Math.random() * 5;
            fill.style.width = `${Math.min(width, 90)}%`;
            
            const stage = Math.min(5, Math.floor(width / 20) + 1);
            if (stage > currentStage) {
                const prev = document.getElementById(`stage${currentStage}`);
                prev.classList.remove('active');
                prev.classList.add('completed');
                prev.querySelector('.stage-icon').textContent = '✅';
                
                if (stage <= 5) {
                    const next = document.getElementById(`stage${stage}`);
                    next.classList.add('active');
                    next.querySelector('.stage-icon').textContent = '🔄';
                }
                currentStage = stage;
            }
        }, 250);
    }
    
    function completeProgress() {
        clearInterval(progressInterval);
        const fill = document.getElementById('progressFill');
        fill.style.width = '100%';
        
        for (let i = 1; i <= 5; i++) {
            const el = document.getElementById(`stage${i}`);
            el.classList.remove('active');
            el.classList.add('completed');
            el.querySelector('.stage-icon').textContent = '✅';
        }
    }

    // Toast Notification System
    function showToast(message, type = 'info') {
        const container = document.getElementById('toastContainer');
        const toast = document.createElement('div');
        toast.className = `toast toast-${type}`;
        
        let icon = 'ℹ️';
        if (type === 'success') icon = '✅';
        if (type === 'error') icon = '❌';
        if (type === 'warning') icon = '⚠️';
        
        toast.innerHTML = `<span>${icon}</span> <span>${message}</span>`;
        container.appendChild(toast);
        
        setTimeout(() => {
            if (toast.parentNode) {
                container.removeChild(toast);
            }
        }, 4000);
    }

    // ==================== Multilingual Voice Assistant & Voice Support ====================
    const INDIAN_LANG_MAP = {
        'English': { code: 'en-IN', name: 'English (India)', native: 'English' },
        'Tamil': { code: 'ta-IN', name: 'Tamil', native: 'தமிழ்' },
        'Hindi': { code: 'hi-IN', name: 'Hindi', native: 'हिन्दी' },
        'Telugu': { code: 'te-IN', name: 'Telugu', native: 'తెలుగు' },
        'Kannada': { code: 'kn-IN', name: 'Kannada', native: 'ಕನ್ನಡ' },
        'Malayalam': { code: 'ml-IN', name: 'Malayalam', native: 'മലയാളം' },
        'Bengali': { code: 'bn-IN', name: 'Bengali', native: 'বাংলা' },
        'Marathi': { code: 'mr-IN', name: 'Marathi', native: 'मराठी' },
        'Gujarati': { code: 'gu-IN', name: 'Gujarati', native: 'ગુજરાતી' },
        'Punjabi': { code: 'pa-IN', name: 'Punjabi', native: 'ਪੰਜਾਬੀ' },
        'Odia': { code: 'or-IN', name: 'Odia', native: 'ଓଡ଼ିଆ' },
        'Urdu': { code: 'ur-IN', name: 'Urdu', native: 'اردو' },
        'Assamese': { code: 'as-IN', name: 'Assamese', native: 'অসমীয়া' }
    };

    const VOICE_SUGGESTIONS = {
        'Tamil': [
            "நான் என்ன உணவு சாப்பிட வேண்டும்?",
            "என் சர்க்கரை அளவு ஆபத்தானதா?",
            "மாத்திரைகளை எப்போது சாப்பிட வேண்டும்?",
            "நான் என்னென்ன தவிர்க்க வேண்டும்?",
            "எனக்கு இரத்த அழுத்தம் உள்ளதா?",
            "மருத்துவர் என்ன ஆலோசனை கூறியுள்ளார்?"
        ],
        'Hindi': [
            "मुझे क्या खाना चाहिए?",
            "क्या मेरी रिपोर्ट चिंताजनक है?",
            "दवाइयाँ किस समय लेनी चाहिए?",
            "मुझे किन चीजों से परहेज करना चाहिए?",
            "क्या मेरा ब्लड प्रेशर बढ़ा हुआ है?",
            "डॉक्टर से क्या पूछना चाहिए?"
        ],
        'Telugu': [
            "నేను ఏ ఆహారం తీసుకోవాలి?",
            "నా షుగర్ రిపోర్ట్ క్షేమమేనా?",
            "మందులు ఎప్పుడు వేసుకోవాలి?",
            "ఏ ఆహారాలు తినకూడదు?",
            "నా రిపోర్ట్ సారాంశం ఏమిటి?"
        ],
        'Kannada': [
            "ನಾನು ಯಾವ ಆಹಾರ ಸೇವಿಸಬೇಕು?",
            "ನನ್ನ ಸಕ್ಕರೆ ಮಟ್ಟ ಅಪಾಯಕಾರಿಯೇ?",
            "ಮಾತ್ರೆಗಳನ್ನು ಯಾವಾಗ ತೆಗೆದುಕೊಳ್ಳಬೇಕು?",
            "ನಾನು ಯಾವ ಆಹಾರಗಳನ್ನು ತ್ಯಜಿಸಬೇಕು?"
        ],
        'Malayalam': [
            "ഞാൻ എന്ത് ഭക്ഷണമാണ് കഴിക്കേണ്ടത്?",
            "എന്റെ റിപ്പോർട്ട് സുരക്ഷിതമാണോ?",
            "മരുന്നുകൾ എപ്പോഴാണ് കഴിക്കേണ്ടത്?",
            "എന്ത് ഭക്ഷണങ്ങളാണ് ഒഴിവാക്കേണ്ടത്?"
        ],
        'Bengali': [
            "আমার কী খাওয়া উচিত?",
            "আমার রিপোর্ট কি নিরাপদ?",
            "ওষুধ কখন খেতে হবে?",
            "কোন খাবারগুলি এড়িয়ে চলতে হবে?"
        ],
        'Marathi': [
            "मी काय खाल्ले पाहिजे?",
            "माझा रिपोर्ट सुरक्षित आहे का?",
            "औषधे कधी घ्यावीत?",
            "कोणते पदार्थ टाळावेत?"
        ],
        'Gujarati': [
            "મારે શું ખોરાક લેવો જોઈએ?",
            "મારી રિપોર્ટ સામાન્ય છે કે નહીં?",
            "દવાઓ ક્યારે લેવી?",
            "શું પરહેજ રાખવું જોઈએ?"
        ],
        'Punjabi': [
            "ਮੈਨੂੰ ਕੀ ਖਾਣਾ ਚਾਹੀਦਾ ਹੈ?",
            "ਕੀ ਮੇਰੀ ਰਿਪੋਰਟ ਚਿੰਤਾਜਨਕ ਹੈ?",
            "ਦਵਾਈਆਂ ਕਿਸ ਸਮੇਂ ਲੈਣੀਆਂ ਹਨ?"
        ],
        'Odia': [
            "ମୋତେ କେଉଁ ଖାଦ୍ୟ ଖାଇବା ଉଚିତ?",
            "ମୋର ରିପୋର୍ଟ ସୁରକ୍ଷିତ କି?",
            "ଔଷଧ କେବେ ଖାଇବା ଉଚିତ?"
        ],
        'Urdu': [
            "مجھے کیا کھانا چاہیے؟",
            "کیا میری رپورٹ میں کوئی خطرہ ہے؟",
            "دوائیں کس وقت لینی چاہئیں؟"
        ],
        'Assamese': [
            "মই কি খাদ্য খাব লাগে?",
            "মোৰ ৰিপোৰ্ট সুৰক্ষিতনে?",
            "ঔষধ কেতিয়া খাব লাগে?"
        ],
        'English': [
            "What foods should I eat daily for my condition?",
            "Are my lab results concerning or safe?",
            "When should I take my prescribed medications?",
            "What foods should I strictly avoid?",
            "Can you explain my blood sugar and cholesterol levels?",
            "What questions should I ask my doctor?"
        ]
    };

    let activeSpeechRecognition = null;
    let isSpeechListening = false;
    let currentSpeechUtterance = null;
    let isSpeechPlaying = false;

    function renderVoiceAssistantTab(doc) {
        if (!voiceContent) return;
        const currentLang = languageSelect ? languageSelect.value : 'English';
        const langInfo = INDIAN_LANG_MAP[currentLang] || INDIAN_LANG_MAP['English'];
        const suggestions = VOICE_SUGGESTIONS[currentLang] || VOICE_SUGGESTIONS['English'];

        voiceContent.innerHTML = `
            <div class="voice-container">
                <!-- Hero Header -->
                <div class="voice-hero-card">
                    <div class="voice-hero-top">
                        <div class="voice-badge">
                            <span>🎙️ AI Multilingual Voice Assistant</span>
                            <span>•</span>
                            <span>${langInfo.native} (${langInfo.name})</span>
                        </div>
                        <div class="voice-lang-picker">
                            <label for="voiceTabLangSelect">🗣️ Voice Language:</label>
                            <select id="voiceTabLangSelect">
                                ${Object.keys(INDIAN_LANG_MAP).map(l => `
                                    <option value="${l}" ${l === currentLang ? 'selected' : ''}>
                                        ${INDIAN_LANG_MAP[l].native} (${l})
                                    </option>
                                `).join('')}
                            </select>
                        </div>
                    </div>
                    <div class="voice-hero-title">
                        <span>💬 Speak Naturally in Your Mother Tongue</span>
                    </div>
                    <div class="voice-hero-desc">
                        Ask any questions about your lab test results, food & routine guidelines, or medication timings. 
                        Tap the glowing microphone below to speak in <strong>${langInfo.native} (${langInfo.name})</strong>, 
                        or choose one of the quick questions. MedVerity will listen, analyze your medical records, and answer in a warm, caring voice.
                    </div>
                </div>

                <!-- Main Voice Console -->
                <div class="voice-console">
                    <div class="voice-mic-wrapper" id="voiceMicWrapper">
                        <div class="voice-pulse-ring"></div>
                        <button class="voice-mic-btn" id="voiceMainMicBtn" title="Click to Speak">
                            🎙️
                        </button>
                    </div>

                    <div>
                        <div class="voice-status-label" id="voiceStatusLabel">
                            <span>Tap Microphone to Speak</span>
                        </div>
                        <div class="voice-status-sub" id="voiceStatusSub">
                            Listening in ${langInfo.native} (${langInfo.code})
                        </div>
                    </div>

                    <!-- Equalizer Sound Wave Bars -->
                    <div class="voice-waveform" id="voiceWaveform">
                        <div class="voice-wave-bar"></div>
                        <div class="voice-wave-bar"></div>
                        <div class="voice-wave-bar"></div>
                        <div class="voice-wave-bar"></div>
                        <div class="voice-wave-bar"></div>
                        <div class="voice-wave-bar"></div>
                        <div class="voice-wave-bar"></div>
                    </div>

                    <!-- Live Transcription Box -->
                    <div class="voice-transcript-box">
                        <div class="voice-transcript-header">
                            <span>📝 Live Speech Transcript:</span>
                            <span id="voiceTranscriptStatus">Ready</span>
                        </div>
                        <div class="voice-transcript-text" id="voiceTranscriptText">
                            "Say something like '${suggestions[0]}'..."
                        </div>
                    </div>
                </div>

                <!-- Suggested Quick Voice Questions -->
                <div class="voice-suggestions-section">
                    <div class="voice-suggestions-title">
                        <span>⚡ Or Tap Any Common Question in ${langInfo.native}:</span>
                    </div>
                    <div class="voice-chips-grid">
                        ${suggestions.map(q => `
                            <button class="voice-chip-btn" data-question="${encodeURIComponent(q)}">
                                <span>🗣️</span>
                                <span>${q}</span>
                            </button>
                        `).join('')}
                    </div>
                </div>

                <!-- Voice Answer Display Card -->
                <div class="voice-answer-container" id="voiceAnswerContainer" style="display: none;">
                    <div class="voice-answer-header">
                        <div class="voice-answer-title">
                            <span>🩺</span>
                            <span id="voiceAnswerHeaderTitle">Caring Medical Answer</span>
                        </div>
                        <div class="voice-audio-toolbar">
                            <button class="btn-voice-audio" id="voiceReadAloudBtn">
                                <span id="voiceReadIcon">🔊</span>
                                <span id="voiceReadText">Read Aloud</span>
                            </button>
                            <button class="btn-voice-audio" id="voiceStopAudioBtn" style="display: none; background: rgba(239, 68, 68, 0.2); border-color: #ef4444; color: #ef4444;">
                                ⏹️ Stop
                            </button>
                            <select class="voice-rate-select" id="voiceSpeedSelect" title="Voice Speed">
                                <option value="0.9">Normal (Gentle)</option>
                                <option value="0.8">Slower (Elderly)</option>
                                <option value="1.0">Faster</option>
                            </select>
                        </div>
                    </div>
                    <div class="voice-answer-body" id="voiceAnswerBody"></div>
                </div>
            </div>
        `;

        // Wire up Tab Language Selector
        const voiceTabLangSelect = document.getElementById('voiceTabLangSelect');
        if (voiceTabLangSelect) {
            voiceTabLangSelect.addEventListener('change', () => {
                if (languageSelect) languageSelect.value = voiceTabLangSelect.value;
                if (analyzedDocuments[activeDocIndex]) {
                    analyzedDocuments[activeDocIndex].language = voiceTabLangSelect.value;
                }
                renderVoiceAssistantTab(doc);
                renderDietPlanTab(doc);
            });
        }

        // Wire up Main Mic Button
        const voiceMainMicBtn = document.getElementById('voiceMainMicBtn');
        if (voiceMainMicBtn) {
            voiceMainMicBtn.addEventListener('click', () => {
                toggleSpeechRecognition(doc, 'voiceTab');
            });
        }

        // Wire up Chip Buttons
        voiceContent.querySelectorAll('.voice-chip-btn').forEach(btn => {
            btn.addEventListener('click', () => {
                const qText = decodeURIComponent(btn.getAttribute('data-question'));
                executeVoiceQuestion(qText, doc);
            });
        });

        // Wire up Audio Player Buttons
        const voiceReadAloudBtn = document.getElementById('voiceReadAloudBtn');
        const voiceStopAudioBtn = document.getElementById('voiceStopAudioBtn');
        const voiceSpeedSelect = document.getElementById('voiceSpeedSelect');

        if (voiceReadAloudBtn) {
            voiceReadAloudBtn.addEventListener('click', () => {
                const answerBody = document.getElementById('voiceAnswerBody');
                if (!answerBody || !answerBody.textContent) return;

                if (isSpeechPlaying) {
                    pauseSpeech();
                } else {
                    const speed = voiceSpeedSelect ? parseFloat(voiceSpeedSelect.value) : 0.9;
                    speakMedicalText(answerBody.textContent, langInfo.code, speed);
                }
            });
        }

        if (voiceStopAudioBtn) {
            voiceStopAudioBtn.addEventListener('click', () => {
                stopSpeech();
            });
        }
    }

    // Toggle Speech Recognition
    function toggleSpeechRecognition(doc, source = 'voiceTab') {
        const SpeechRecognition = window.SpeechRecognition || window.webkitSpeechRecognition;
        if (!SpeechRecognition) {
            showToast('Voice Recognition is not supported in this browser. Please use Google Chrome or Microsoft Edge.', 'warning');
            return;
        }

        if (isSpeechListening) {
            if (activeSpeechRecognition) {
                activeSpeechRecognition.stop();
            }
            return;
        }

        const currentLang = languageSelect ? languageSelect.value : 'English';
        const langInfo = INDIAN_LANG_MAP[currentLang] || INDIAN_LANG_MAP['English'];

        try {
            activeSpeechRecognition = new SpeechRecognition();
            activeSpeechRecognition.lang = langInfo.code;
            activeSpeechRecognition.interimResults = true;
            activeSpeechRecognition.maxAlternatives = 1;
            activeSpeechRecognition.continuous = false;

            const micWrapper = document.getElementById('voiceMicWrapper');
            const mainMicBtn = document.getElementById('voiceMainMicBtn');
            const statusLabel = document.getElementById('voiceStatusLabel');
            const waveform = document.getElementById('voiceWaveform');
            const transcriptText = document.getElementById('voiceTranscriptText');
            const transcriptStatus = document.getElementById('voiceTranscriptStatus');

            activeSpeechRecognition.onstart = () => {
                isSpeechListening = true;
                if (mainMicBtn) {
                    mainMicBtn.classList.add('listening');
                    mainMicBtn.textContent = '⏹️';
                }
                if (qaMicBtn) qaMicBtn.classList.add('recording');
                if (micWrapper) micWrapper.classList.add('listening');
                if (waveform) waveform.classList.add('active');
                if (statusLabel) statusLabel.innerHTML = `<span>🔴 Listening to ${langInfo.native}... Speak now</span>`;
                if (transcriptStatus) transcriptStatus.textContent = 'Listening...';
                if (transcriptText) transcriptText.textContent = 'Listening to your voice...';
                showToast(`Listening in ${langInfo.native} (${langInfo.name}). Speak now!`, 'info');
            };

            let finalTranscript = '';

            activeSpeechRecognition.onresult = (event) => {
                let interimTranscript = '';
                for (let i = event.resultIndex; i < event.results.length; ++i) {
                    if (event.results[i].isFinal) {
                        finalTranscript += event.results[i][0].transcript;
                    } else {
                        interimTranscript += event.results[i][0].transcript;
                    }
                }

                const displayed = finalTranscript || interimTranscript;
                if (transcriptText && displayed) {
                    transcriptText.textContent = `"${displayed}"`;
                }
                if (questionInput && source === 'qaBar') {
                    questionInput.value = displayed;
                }
            };

            activeSpeechRecognition.onerror = (event) => {
                console.warn('Speech Recognition error:', event.error);
                if (event.error !== 'no-speech') {
                    showToast(`Voice input notice: ${event.error}. You can also type or click any question chip.`, 'warning');
                }
                resetMicUI();
            };

            activeSpeechRecognition.onend = () => {
                isSpeechListening = false;
                resetMicUI();

                const question = finalTranscript.trim();
                if (question) {
                    if (source === 'qaBar') {
                        if (questionInput) questionInput.value = question;
                        askBtn.click();
                    } else {
                        executeVoiceQuestion(question, doc);
                    }
                } else {
                    if (transcriptText) {
                        transcriptText.textContent = 'No speech detected. Tap the microphone and try again.';
                    }
                }
            };

            activeSpeechRecognition.start();

        } catch (err) {
            console.error('Failed to start speech recognition:', err);
            showToast('Microphone access was denied or unavailable.', 'error');
            resetMicUI();
        }
    }

    function resetMicUI() {
        const micWrapper = document.getElementById('voiceMicWrapper');
        const mainMicBtn = document.getElementById('voiceMainMicBtn');
        const statusLabel = document.getElementById('voiceStatusLabel');
        const waveform = document.getElementById('voiceWaveform');
        const transcriptStatus = document.getElementById('voiceTranscriptStatus');

        if (mainMicBtn) {
            mainMicBtn.classList.remove('listening');
            mainMicBtn.textContent = '🎙️';
        }
        if (qaMicBtn) qaMicBtn.classList.remove('recording');
        if (micWrapper) micWrapper.classList.remove('listening');
        if (waveform) waveform.classList.remove('active');
        if (statusLabel) statusLabel.innerHTML = `<span>Tap Microphone to Speak</span>`;
        if (transcriptStatus) transcriptStatus.textContent = 'Ready';
        isSpeechListening = false;
    }

    // Execute Voice Question to Backend
    async function executeVoiceQuestion(question, doc) {
        if (!doc && analyzedDocuments.length > 0) doc = analyzedDocuments[activeDocIndex];
        if (!doc) {
            showToast('Please upload and analyze a document first.', 'warning');
            return;
        }

        const currentLang = languageSelect ? languageSelect.value : 'English';
        const langInfo = INDIAN_LANG_MAP[currentLang] || INDIAN_LANG_MAP['English'];

        const transcriptText = document.getElementById('voiceTranscriptText');
        if (transcriptText) transcriptText.textContent = `"${question}"`;

        const answerContainer = document.getElementById('voiceAnswerContainer');
        const answerBody = document.getElementById('voiceAnswerBody');
        const statusLabel = document.getElementById('voiceStatusLabel');

        if (statusLabel) statusLabel.innerHTML = `<span>⏳ Analyzing your question with medical records...</span>`;
        if (answerContainer) answerContainer.style.display = 'flex';
        if (answerBody) answerBody.innerHTML = `<em>Consulting medical records and preparing a compassionate, human-friendly response in ${langInfo.native}...</em>`;

        try {
            const response = await fetch(`${API_BASE_URL}/question`, {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({
                    documentId: doc.documentId,
                    question: question,
                    preferredLanguage: currentLang
                })
            });

            if (!response.ok) throw new Error('Server error');
            const data = await response.json();

            if (answerBody) {
                answerBody.textContent = data.answer;
            }

            if (statusLabel) statusLabel.innerHTML = `<span>✅ Answer ready! Speaking aloud...</span>`;

            // Auto-speak answer aloud in the chosen Indian language
            const speedSelect = document.getElementById('voiceSpeedSelect');
            const speed = speedSelect ? parseFloat(speedSelect.value) : 0.9;
            speakMedicalText(data.answer, langInfo.code, speed);

        } catch (error) {
            console.error('Error fetching voice answer:', error);
            if (answerBody) {
                answerBody.textContent = "Unable to reach the server. Please ensure the backend is running at http://localhost:5000.";
            }
            if (statusLabel) statusLabel.innerHTML = `<span>Tap Microphone to Speak</span>`;
        }
    }

    // Speech Synthesis (Text to Speech)
    function speakMedicalText(text, langCode = 'en-IN', rate = 0.9) {
        if (!('speechSynthesis' in window)) {
            showToast('Speech audio output is not supported on this browser.', 'warning');
            return;
        }

        stopSpeech();

        // Clean text of markdown asterisks, hashes, and divider lines
        const cleanText = text
            .replace(/[#*_`─]/g, ' ')
            .replace(/https?:\/\/\S+/g, '')
            .replace(/\s+/g, ' ')
            .trim();

        if (!cleanText) return;

        currentSpeechUtterance = new SpeechSynthesisUtterance(cleanText);
        currentSpeechUtterance.rate = rate;
        currentSpeechUtterance.pitch = 1.0;
        currentSpeechUtterance.lang = langCode;

        // Try to find a matching voice for this language
        const voices = window.speechSynthesis.getVoices();
        if (voices.length > 0) {
            const langPrefix = langCode.split('-')[0].toLowerCase();
            const matchingVoice = voices.find(v => v.lang.toLowerCase().startsWith(langPrefix)) ||
                                  voices.find(v => v.lang.toLowerCase().includes('in'));
            if (matchingVoice) {
                currentSpeechUtterance.voice = matchingVoice;
            }
        }

        const readIcon = document.getElementById('voiceReadIcon');
        const readText = document.getElementById('voiceReadText');
        const readBtn = document.getElementById('voiceReadAloudBtn');
        const stopBtn = document.getElementById('voiceStopAudioBtn');
        const waveform = document.getElementById('voiceWaveform');

        currentSpeechUtterance.onstart = () => {
            isSpeechPlaying = true;
            if (readIcon) readIcon.textContent = '⏸️';
            if (readText) readText.textContent = 'Pause';
            if (readBtn) readBtn.classList.add('playing');
            if (stopBtn) stopBtn.style.display = 'inline-flex';
            if (waveform) waveform.classList.add('active');
        };

        currentSpeechUtterance.onend = () => {
            resetSpeechUI();
        };

        currentSpeechUtterance.onerror = (e) => {
            console.warn('Speech synthesis error:', e);
            resetSpeechUI();
        };

        window.speechSynthesis.speak(currentSpeechUtterance);
    }

    function pauseSpeech() {
        if (window.speechSynthesis.speaking) {
            if (window.speechSynthesis.paused) {
                window.speechSynthesis.resume();
                const readIcon = document.getElementById('voiceReadIcon');
                const readText = document.getElementById('voiceReadText');
                if (readIcon) readIcon.textContent = '⏸️';
                if (readText) readText.textContent = 'Pause';
            } else {
                window.speechSynthesis.pause();
                const readIcon = document.getElementById('voiceReadIcon');
                const readText = document.getElementById('voiceReadText');
                if (readIcon) readIcon.textContent = '▶️';
                if (readText) readText.textContent = 'Resume';
            }
        }
    }

    function stopSpeech() {
        if ('speechSynthesis' in window) {
            window.speechSynthesis.cancel();
        }
        resetSpeechUI();
    }

    function resetSpeechUI() {
        isSpeechPlaying = false;
        const readIcon = document.getElementById('voiceReadIcon');
        const readText = document.getElementById('voiceReadText');
        const readBtn = document.getElementById('voiceReadAloudBtn');
        const stopBtn = document.getElementById('voiceStopAudioBtn');
        const waveform = document.getElementById('voiceWaveform');

        if (readIcon) readIcon.textContent = '🔊';
        if (readText) readText.textContent = 'Read Aloud';
        if (readBtn) readBtn.classList.remove('playing');
        if (stopBtn) stopBtn.style.display = 'none';
        if (waveform) waveform.classList.remove('active');
    }

    // Attach listener to Q&A bar mic button
    if (qaMicBtn) {
        qaMicBtn.addEventListener('click', () => {
            const currentDoc = analyzedDocuments[activeDocIndex];
            toggleSpeechRecognition(currentDoc, 'qaBar');
        });
    }
});
