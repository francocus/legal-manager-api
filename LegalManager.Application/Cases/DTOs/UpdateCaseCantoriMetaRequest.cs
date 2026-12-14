namespace LegalManager.Application.Cases.DTOs
{
    public record UpdateCaseCantoriMetaRequest(
        bool? IsExtrajudicial = null,
        string? Cuij = null,
        string? Court = null,
        string? OpposingParty = null,
        string? MedicalExpert = null,
        DateOnly? NextHearingDate = null,
        bool ClearNextHearingDate = false,
        string? NextHearingTime = null,
        string? NextHearingLocation = null,
        string? NextHearingNotes = null,
        string? TimelineJson = null,
        string? ChecklistJson = null,
        DateOnly? CriticalDeadlineDate = null,
        bool ClearCriticalDeadlineDate = false,
        string? CriticalDeadlineLabel = null);
}
