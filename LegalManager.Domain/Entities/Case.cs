using LegalManager.Domain.Enums;
using LegalManager.Domain.Interfaces;

namespace LegalManager.Domain.Entities
{
    public class Case : IEntity
    {
        public Guid Id { get; private set; }
        public string CaseNumber { get; private set; }
        public string Title { get; private set; }
        public string Area { get; private set; }
        public CaseStatus Status { get; private set; }
        public DateOnly StartDate { get; private set; }
        public DateTime LastUpdate { get; private set; }
        public DateOnly? ClosingDate { get; private set; }
        public string? Description { get; private set; }
        public string? Notes { get; private set; }
        public Guid ClientId { get; private set; }
        public Guid CreatedByUserId { get; private set; }
        private readonly List<Lawyer> lawyers = [];
        public IReadOnlyList<Guid> LawyerIds => lawyers.Select(l => l.Id).ToList().AsReadOnly();
        public bool Active { get; private set; }
        public DateTime? DeactivatedAt { get; private set; }

        public bool IsExtrajudicial { get; private set; }
        public string? Cuij { get; private set; }
        public string? Court { get; private set; }
        public string? OpposingParty { get; private set; }
        public string? MedicalExpert { get; private set; }
        public DateOnly? NextHearingDate { get; private set; }
        public string? NextHearingTime { get; private set; }
        public string? NextHearingLocation { get; private set; }
        public string? NextHearingNotes { get; private set; }
        public string? TimelineJson { get; private set; }
        public string? ChecklistJson { get; private set; }
        public DateOnly? CriticalDeadlineDate { get; private set; }
        public string? CriticalDeadlineLabel { get; private set; }
        public DateTime? HearingReminderSentAt { get; private set; }
        public DateTime? DeadlineReminderSentAt { get; private set; }

        private Case()
        {
            CaseNumber = string.Empty;
            Title = string.Empty;
            Area = string.Empty;
            Description = null;
        }

        public Case(string caseNumber, string title, string area, DateOnly startDate, string? description, string? notes, Guid clientId, Lawyer initialLawyer, Guid createdByUserId)
        {
            if (string.IsNullOrWhiteSpace(caseNumber))
                throw new ArgumentException("El número de expediente es obligatorio.", nameof(caseNumber));

            if (string.IsNullOrWhiteSpace(title))
                throw new ArgumentException("El título es obligatorio.", nameof(title));

            if (string.IsNullOrWhiteSpace(area))
                throw new ArgumentException("El área es obligatoria.", nameof(area));

            if (clientId == Guid.Empty)
                throw new ArgumentException("El expediente necesita un cliente asignado.", nameof(clientId));

            if (initialLawyer == null)
                throw new ArgumentException("El expediente necesita un abogado asignado.", nameof(initialLawyer));

            if (createdByUserId == Guid.Empty)
                throw new ArgumentException("El expediente necesita un usuario que lo cree.", nameof(createdByUserId));

            Id = Guid.NewGuid();
            CaseNumber = caseNumber;
            Title = title;
            Area = area;
            Status = CaseStatus.EnTramite;
            StartDate = startDate;
            LastUpdate = startDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            Description = description;
            Notes = notes;
            ClientId = clientId;
            CreatedByUserId = createdByUserId;
            lawyers.Add(initialLawyer);
            Active = true;
        }

        public void UpdateDetails(string title, string area, string? description, string? notes)
        {
            if (string.IsNullOrWhiteSpace(title))
                throw new ArgumentException("El título es obligatorio.", nameof(title));

            if (string.IsNullOrWhiteSpace(area))
                throw new ArgumentException("El área es obligatoria.", nameof(area));

            if (Status == CaseStatus.Cerrado)
                throw new InvalidOperationException("No se puede modificar un expediente cerrado.");

            Title = title;
            Area = area;
            Description = description;
            Notes = notes;
            LastUpdate = DateTime.UtcNow;
        }

        public void TouchLastUpdate()
        {
            LastUpdate = DateTime.UtcNow;
        }

        public void UpdateCantoriMeta(
            bool? isExtrajudicial = null,
            string? cuij = null,
            string? court = null,
            string? opposingParty = null,
            string? medicalExpert = null,
            DateOnly? nextHearingDate = null,
            bool clearNextHearingDate = false,
            string? nextHearingTime = null,
            string? nextHearingLocation = null,
            string? nextHearingNotes = null,
            string? timelineJson = null,
            string? checklistJson = null,
            DateOnly? criticalDeadlineDate = null,
            bool clearCriticalDeadlineDate = false,
            string? criticalDeadlineLabel = null)
        {
            if (isExtrajudicial.HasValue)
                IsExtrajudicial = isExtrajudicial.Value;

            if (cuij != null)
                Cuij = IsExtrajudicial ? null : (string.IsNullOrWhiteSpace(cuij) ? null : cuij.Trim());

            if (court != null)
                Court = IsExtrajudicial ? null : (string.IsNullOrWhiteSpace(court) ? null : court.Trim());

            if (opposingParty != null)
                OpposingParty = string.IsNullOrWhiteSpace(opposingParty) ? null : opposingParty.Trim();

            if (medicalExpert != null)
                MedicalExpert = string.IsNullOrWhiteSpace(medicalExpert) ? null : medicalExpert.Trim();

            if (clearNextHearingDate)
            {
                NextHearingDate = null;
                HearingReminderSentAt = null;
            }
            else if (nextHearingDate.HasValue)
            {
                if (NextHearingDate != nextHearingDate.Value)
                    HearingReminderSentAt = null;
                NextHearingDate = nextHearingDate.Value;
            }

            if (nextHearingTime != null)
                NextHearingTime = string.IsNullOrWhiteSpace(nextHearingTime) ? null : nextHearingTime.Trim();

            if (nextHearingLocation != null)
                NextHearingLocation = string.IsNullOrWhiteSpace(nextHearingLocation) ? null : nextHearingLocation.Trim();

            if (nextHearingNotes != null)
                NextHearingNotes = string.IsNullOrWhiteSpace(nextHearingNotes) ? null : nextHearingNotes.Trim();

            if (timelineJson != null)
                TimelineJson = timelineJson;

            if (checklistJson != null)
                ChecklistJson = checklistJson;

            if (clearCriticalDeadlineDate)
            {
                CriticalDeadlineDate = null;
                DeadlineReminderSentAt = null;
            }
            else if (criticalDeadlineDate.HasValue)
            {
                if (CriticalDeadlineDate != criticalDeadlineDate.Value)
                    DeadlineReminderSentAt = null;
                CriticalDeadlineDate = criticalDeadlineDate.Value;
            }

            if (criticalDeadlineLabel != null)
                CriticalDeadlineLabel = string.IsNullOrWhiteSpace(criticalDeadlineLabel) ? null : criticalDeadlineLabel.Trim();

            LastUpdate = DateTime.UtcNow;
        }

        public void MarkHearingReminderSent() => HearingReminderSentAt = DateTime.UtcNow;

        public void MarkDeadlineReminderSent() => DeadlineReminderSentAt = DateTime.UtcNow;

        public void ChangeStatus(CaseStatus newStatus)
        {
            if (Status == CaseStatus.Cerrado)
                throw new InvalidOperationException("No se puede reabrir un expediente cerrado.");

            Status = newStatus;
            LastUpdate = DateTime.UtcNow;

            if (newStatus == CaseStatus.Cerrado)
                ClosingDate = DateOnly.FromDateTime(LastUpdate);
        }

        public void AddLawyer(Lawyer lawyer)
        {
            if (Status == CaseStatus.Cerrado)
                throw new InvalidOperationException("No se pueden modificar los abogados de un expediente cerrado.");

            if (lawyers.Any(l => l.Id == lawyer.Id))
                throw new InvalidOperationException("Este abogado ya está asignado al expediente.");

            lawyers.Add(lawyer);
        }

        public void RemoveLawyer(Guid lawyerId)
        {
            if (Status == CaseStatus.Cerrado)
                throw new InvalidOperationException("No se pueden modificar los abogados de un expediente cerrado.");

            if (lawyers.Count == 1)
                throw new InvalidOperationException("El expediente debe tener al menos un abogado asignado.");

            var lawyer = lawyers.FirstOrDefault(l => l.Id == lawyerId)
                ?? throw new InvalidOperationException("Este abogado no está asignado al expediente.");

            lawyers.Remove(lawyer);
        }

        public void Deactivate()
        {
            if (!Active)
                throw new InvalidOperationException("El expediente ya está inactivo.");

            Active = false;
            DeactivatedAt = DateTime.UtcNow;
        }

        public void Reactivate()
        {
            if (Active)
                throw new InvalidOperationException("El elemento ya está activo.");

            Active = true;
            DeactivatedAt = null;
        }
    }
}