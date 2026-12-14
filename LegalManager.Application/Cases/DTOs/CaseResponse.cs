using LegalManager.Domain.Entities;
using LegalManager.Domain.Enums;

namespace LegalManager.Application.Cases.DTOs
{
    public record CaseResponse(
        Guid Id, string CaseNumber, string Title, string Area, CaseStatus Status,
        DateOnly StartDate, DateTime LastUpdate, DateOnly? ClosingDate,
        string? Description, string? Notes, Guid ClientId, Guid CreatedByUserId,
        IReadOnlyList<Guid> LawyerIds, bool Active,
        bool IsExtrajudicial, string? Cuij, string? Court, string? OpposingParty, string? MedicalExpert,
        DateOnly? NextHearingDate, string? NextHearingTime, string? NextHearingLocation,
        string? NextHearingNotes, string? TimelineJson, string? ChecklistJson,
        DateOnly? CriticalDeadlineDate = null, string? CriticalDeadlineLabel = null)
    {
        public static CaseResponse Desde(Case c) => new(
            c.Id, c.CaseNumber, c.Title, c.Area, c.Status,
            c.StartDate, DateTime.SpecifyKind(c.LastUpdate, DateTimeKind.Utc), c.ClosingDate,
            c.Description, c.Notes, c.ClientId, c.CreatedByUserId, c.LawyerIds, c.Active,
            c.IsExtrajudicial, c.Cuij, c.Court, c.OpposingParty, c.MedicalExpert,
            c.NextHearingDate, c.NextHearingTime, c.NextHearingLocation,
            c.NextHearingNotes, c.TimelineJson, c.ChecklistJson,
            c.CriticalDeadlineDate, c.CriticalDeadlineLabel);
    }
}