using System.ComponentModel.DataAnnotations;
using LegalManager.Domain.ValueObjects;

namespace LegalManager.Application.Appointments.DTOs
{
    public record UpdateAppointmentDetailsRequest(
        [param: StringLength(FieldLengths.Title)] string Title,
        [param: StringLength(FieldLengths.Reason)] string? Reason,
        [param: StringLength(FieldLengths.Location)] string? Location,
        [param: StringLength(FieldLengths.LongText)] string? Notes,
        bool IsVirtual = false,
        [param: StringLength(500)] string? MeetingUrl = null);
}
