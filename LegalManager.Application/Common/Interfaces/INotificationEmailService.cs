namespace LegalManager.Application.Common.Interfaces
{
    public interface INotificationEmailService
    {
        Task SendAppointmentNotificationAsync(
            string to,
            string recipientName,
            string eventTitle,
            string appointmentTitle,
            DateOnly date,
            TimeOnly time,
            string? location,
            bool isVirtual,
            string? meetingUrl,
            string? extraNote = null,
            CancellationToken cancellationToken = default);

        Task SendCaseAlertEmailAsync(
            string to,
            string recipientName,
            string alertTitle,
            string caseNumber,
            string caseTitle,
            string details,
            CancellationToken cancellationToken = default);
    }
}
