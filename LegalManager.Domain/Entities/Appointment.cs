using LegalManager.Domain.Enums;
using LegalManager.Domain.Interfaces;
using LegalManager.Domain.ValueObjects;

namespace LegalManager.Domain.Entities
{
    public class Appointment : IEntity
    {
        public static readonly IReadOnlyList<TimeOnly> ValidSlots =
            [new(9, 0), new(10, 30), new(12, 0), new(14, 0), new(15, 30), new(17, 0)];

        public static int SlotDurationMinutes => (int)(ValidSlots[1] - ValidSlots[0]).TotalMinutes;

        public Guid Id { get; private set; }
        public string Title { get; private set; }
        public DateOnly Date { get; private set; }
        public TimeOnly Time { get; private set; }
        public TimeOnly EndTime { get; private set; }
        public int DurationMinutes => (int)(EndTime - Time).TotalMinutes;
        public string? Reason { get; private set; }
        public AppointmentStatus Status { get; private set; }
        public AppointmentStatus EffectiveStatus =>
            Status == AppointmentStatus.Confirmado && Date.ToDateTime(EndTime) < ArgentinaClock.Now
                ? AppointmentStatus.Realizado
                : Status;
        public string? Area { get; private set; }
        public string? Location { get; private set; }
        public string? Notes { get; private set; }
        public bool IsVirtual { get; private set; }
        public string? MeetingUrl { get; private set; }
        public DateTime? ReminderEmailSentAt { get; private set; }
        public Guid ClientId { get; private set; }
        public Guid LawyerId { get; private set; }
        public Guid? CaseId { get; private set; }
        public bool Active { get; private set; }
        public DateTime? DeactivatedAt { get; private set; }

        private Appointment()
        {
            Title = string.Empty;
            Reason = string.Empty;
        }

        public Appointment(string title, DateOnly date, TimeOnly time, TimeOnly endTime, string? reason, string? area, string? location, string? notes, Guid clientId, Guid lawyerId, Guid? caseId, bool isVirtual = false, string? meetingUrl = null)
        {
            if (string.IsNullOrWhiteSpace(title))
                throw new ArgumentException("El título es obligatorio.", nameof(title));

            if (clientId == Guid.Empty)
                throw new ArgumentException("El turno necesita un cliente asignado.", nameof(clientId));

            if (lawyerId == Guid.Empty)
                throw new ArgumentException("El turno necesita un abogado asignado.", nameof(lawyerId));

            if (endTime <= time)
                throw new ArgumentException("La hora de fin debe ser posterior a la hora de inicio.", nameof(endTime));

            Id = Guid.NewGuid();
            Title = title;
            Date = date;
            Time = time;
            EndTime = endTime;
            Reason = reason;
            Status = AppointmentStatus.Solicitado;
            Area = area;
            Location = location;
            Notes = notes;
            IsVirtual = isVirtual;
            MeetingUrl = isVirtual ? (string.IsNullOrWhiteSpace(meetingUrl) ? null : meetingUrl.Trim()) : null;
            ClientId = clientId;
            LawyerId = lawyerId;
            CaseId = caseId;
            Active = true;
        }

        public void Confirm()
        {
            if (Status == AppointmentStatus.Cancelado)
                throw new InvalidOperationException("No se puede confirmar un turno cancelado.");

            if (Status == AppointmentStatus.Confirmado)
                throw new InvalidOperationException("El turno ya está confirmado.");

            Status = AppointmentStatus.Confirmado;
        }

        public void Cancel()
        {
            if (Status == AppointmentStatus.Cancelado)
                throw new InvalidOperationException("El turno ya está cancelado.");

            Status = AppointmentStatus.Cancelado;
        }

        public void Reschedule(DateOnly newDate, TimeOnly newTime, TimeOnly newEndTime, bool keepConfirmed = false)
        {
            if (Status == AppointmentStatus.Cancelado)
                throw new InvalidOperationException("No se puede reprogramar un turno cancelado.");

            if (newEndTime <= newTime)
                throw new ArgumentException("La hora de fin debe ser posterior a la hora de inicio.", nameof(newEndTime));

            Date = newDate;
            Time = newTime;
            EndTime = newEndTime;
            Status = keepConfirmed ? AppointmentStatus.Confirmado : AppointmentStatus.Solicitado;
            ReminderEmailSentAt = null;
        }

        public void UpdateDetails(string title, string? reason, string? location, string? notes, bool isVirtual, string? meetingUrl)
        {
            if (string.IsNullOrWhiteSpace(title))
                throw new ArgumentException("El título del turno es obligatorio.", nameof(title));

            Title = title.Trim();
            Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
            Location = string.IsNullOrWhiteSpace(location) ? null : location.Trim();
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
            IsVirtual = isVirtual;
            MeetingUrl = isVirtual ? (string.IsNullOrWhiteSpace(meetingUrl) ? null : meetingUrl.Trim()) : null;
        }

        public void UpdateNotes(string? location, string? notes, bool? isVirtual = null, string? meetingUrl = null)
        {
            Location = location;
            Notes = notes;
            if (isVirtual.HasValue)
                IsVirtual = isVirtual.Value;
            if (meetingUrl != null)
                MeetingUrl = IsVirtual ? (string.IsNullOrWhiteSpace(meetingUrl) ? null : meetingUrl.Trim()) : null;
            else if (!IsVirtual)
                MeetingUrl = null;
        }

        public void MarkReminderEmailSent()
        {
            ReminderEmailSentAt = DateTime.UtcNow;
        }

        public void Deactivate()
        {
            if (!Active)
                throw new InvalidOperationException("El turno ya está inactivo.");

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