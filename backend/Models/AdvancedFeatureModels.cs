using System.Collections.Generic;

namespace MedVerityAI.Api.Models;

public class TrendAnalysisResponse
{
    public string PatientId { get; set; } = string.Empty;
    public List<TrendItem> Trends { get; set; } = new();
}

public class TrendItem
{
    public string TestName { get; set; } = string.Empty;
    public string TrendDirection { get; set; } = string.Empty; // Up, Down, Stable
    public string Interpretation { get; set; } = string.Empty;
}

public class MedicineInteractionResponse
{
    public List<string> PotentialInteractions { get; set; } = new();
    public List<string> Warnings { get; set; } = new();
    public string Explanation { get; set; } = string.Empty;
}

public class CompareReportsRequest
{
    public List<string> DocumentIds { get; set; } = new();
}

public class CompareReportsResponse
{
    public List<string> KeyChanges { get; set; } = new();
    public string Summary { get; set; } = string.Empty;
    public List<LabComparisonItem> LabComparisons { get; set; } = new();
}

public class LabComparisonItem
{
    public string TestName { get; set; } = string.Empty;
    public string PreviousValue { get; set; } = string.Empty;
    public string CurrentValue { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public string ReferenceRange { get; set; } = string.Empty;
    public string PreviousStatus { get; set; } = string.Empty;
    public string CurrentStatus { get; set; } = string.Empty;
    public string Change { get; set; } = string.Empty; // "Improved", "Worsened", "Stable"
    public string NumericDelta { get; set; } = string.Empty;
}

public class DoctorVisitSummaryResponse
{
    public string SummaryText { get; set; } = string.Empty;
    public List<string> QuestionsToAsk { get; set; } = new();
}

public class RedFlagResponse
{
    public bool HasRedFlags { get; set; }
    public List<string> UrgentFindings { get; set; } = new();
    public string RecommendedAction { get; set; } = string.Empty;
}

public class TermExplanationRequest
{
    public string Term { get; set; } = string.Empty;
    public string Context { get; set; } = string.Empty;
    public string Language { get; set; } = "English";
}

public class TermExplanationResponse
{
    public string Term { get; set; } = string.Empty;
    public string SimpleExplanation { get; set; } = string.Empty;
}

public class PatientTimelineResponse
{
    public List<TimelineEvent> Events { get; set; } = new();
}

public class TimelineEvent
{
    public string Date { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string DocumentId { get; set; } = string.Empty;
}

public class EvidenceSupport
{
    public string Claim { get; set; } = string.Empty;
    public List<string> Sources { get; set; } = new();
    public string ConfidenceScore { get; set; } = string.Empty;
}

public class DietPlanResponse
{
    public string DocumentId { get; set; } = string.Empty;
    public string PatientName { get; set; } = string.Empty;
    public string PrimaryCondition { get; set; } = string.Empty;
    public string Language { get; set; } = "English";
    public string Summary { get; set; } = string.Empty;
    public List<DietFoodCategory> FoodsToEat { get; set; } = new();
    public List<DietFoodCategory> FoodsToAvoid { get; set; } = new();
    public List<MealScheduleItem> DailySchedule { get; set; } = new();
    public List<LifestyleActionItem> ActionsToDo { get; set; } = new();
    public List<string> ClinicalPrecautions { get; set; } = new();
}

public class DietFoodCategory
{
    public string CategoryName { get; set; } = string.Empty;
    public string Icon { get; set; } = string.Empty;
    public List<string> Items { get; set; } = new();
    public string WhyItHelps { get; set; } = string.Empty;
}

public class MealScheduleItem
{
    public string TimeSlot { get; set; } = string.Empty;
    public string MealName { get; set; } = string.Empty;
    public string Icon { get; set; } = string.Empty;
    public List<string> RecommendedOptions { get; set; } = new();
    public string PortionGuidance { get; set; } = string.Empty;
    public string MedicationRelation { get; set; } = string.Empty;
}

public class LifestyleActionItem
{
    public string Title { get; set; } = string.Empty;
    public string Icon { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Target { get; set; } = string.Empty;
}

