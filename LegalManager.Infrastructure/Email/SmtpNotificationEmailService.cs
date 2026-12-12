using System.Net;
using LegalManager.Application.Common.Interfaces;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;

namespace LegalManager.Infrastructure.Email
{
    public class SmtpNotificationEmailService(
        IOptions<SmtpOptions> smtpOptions,
        ILogger<SmtpNotificationEmailService> logger) : INotificationEmailService
    {
        public async Task SendAppointmentNotificationAsync(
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
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(to)) return;

            var modality = isVirtual ? "A distancia (Videollamada)" : "Presencial";
            var placeLine = isVirtual
                ? (!string.IsNullOrWhiteSpace(meetingUrl) ? $"Enlace: {meetingUrl}" : "Modalidad virtual — el estudio enviará el enlace antes del turno.")
                : (!string.IsNullOrWhiteSpace(location) ? $"Lugar: {location}" : "Lugar: Cantori Abogados · Zona Rosario");

            var plainLines = new List<string>
            {
                $"Hola {recipientName},",
                "",
                $"{eventTitle}: {appointmentTitle}",
                $"Fecha: {date:dd/MM/yyyy}",
                $"Horario: {time:HH\\:mm} hs",
                $"Modalidad: {modality}",
                placeLine
            };
            if (!string.IsNullOrWhiteSpace(extraNote))
                plainLines.Add($"Detalle: {extraNote}");

            plainLines.Add("");
            plainLines.Add("Cantori Abogados · Matrícula LIV040 · Tel/WhatsApp 3471-594060");

            var htmlRows = new List<string>
            {
                $"<p style=\"margin:0 0 12px;\">Hola <strong>{WebUtility.HtmlEncode(recipientName)}</strong>,</p>",
                $"<p style=\"margin:0 0 16px;\">{WebUtility.HtmlEncode(eventTitle)}: <strong>{WebUtility.HtmlEncode(appointmentTitle)}</strong></p>",
                "<table style=\"width:100%;border-collapse:collapse;font-size:14px;margin-bottom:16px;\">",
                $"<tr><td style=\"padding:6px 0;color:#445068;width:110px;\">Fecha</td><td style=\"padding:6px 0;\"><strong>{date:dd/MM/yyyy}</strong></td></tr>",
                $"<tr><td style=\"padding:6px 0;color:#445068;\">Horario</td><td style=\"padding:6px 0;\"><strong>{time:HH\\:mm} hs</strong></td></tr>",
                $"<tr><td style=\"padding:6px 0;color:#445068;\">Modalidad</td><td style=\"padding:6px 0;\">{WebUtility.HtmlEncode(modality)}</td></tr>",
                $"<tr><td style=\"padding:6px 0;color:#445068;\">Ubicación</td><td style=\"padding:6px 0;\">{WebUtility.HtmlEncode(placeLine)}</td></tr>",
                "</table>"
            };
            if (!string.IsNullOrWhiteSpace(extraNote))
                htmlRows.Add($"<p style=\"margin:0 0 16px;font-size:13px;color:#445068;\">{WebUtility.HtmlEncode(extraNote)}</p>");

            await SendAsync(
                to,
                subject: $"Cantori Abogados · {eventTitle} ({date:dd/MM} {time:HH\\:mm} hs)",
                heading: eventTitle,
                plainBody: string.Join("\n", plainLines),
                htmlBody: string.Join("", htmlRows),
                cancellationToken);
        }

        public async Task SendCaseAlertEmailAsync(
            string to,
            string recipientName,
            string alertTitle,
            string caseNumber,
            string caseTitle,
            string details,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(to)) return;

            var plainBody =
                $"Hola {recipientName},\n\n" +
                $"{alertTitle}\n" +
                $"Expediente: {caseNumber} — {caseTitle}\n" +
                $"{details}\n\n" +
                "Cantori Abogados · Matrícula LIV040 · Tel/WhatsApp 3471-594060";

            var htmlBody =
                $"<p style=\"margin:0 0 12px;\">Hola <strong>{WebUtility.HtmlEncode(recipientName)}</strong>,</p>" +
                $"<p style=\"margin:0 0 12px;\"><strong>{WebUtility.HtmlEncode(alertTitle)}</strong></p>" +
                $"<p style=\"margin:0 0 8px;\">Expediente: <strong>{WebUtility.HtmlEncode(caseNumber)}</strong> — {WebUtility.HtmlEncode(caseTitle)}</p>" +
                $"<p style=\"margin:0 0 16px;font-size:14px;color:#101a2b;\">{WebUtility.HtmlEncode(details)}</p>";

            await SendAsync(
                to,
                subject: $"Cantori Abogados · {alertTitle} ({caseNumber})",
                heading: alertTitle,
                plainBody: plainBody,
                htmlBody: htmlBody,
                cancellationToken);
        }

        private async Task SendAsync(
            string to,
            string subject,
            string heading,
            string plainBody,
            string htmlBody,
            CancellationToken cancellationToken)
        {
            var options = smtpOptions.Value;
            if (string.IsNullOrWhiteSpace(options.Host))
            {
                logger.LogInformation("[DEV-MAIL] Destinatario={To} | Asunto={Subject}\n{Body}", to, subject, plainBody);
                return;
            }

            try
            {
                var message = new MimeMessage();
                message.From.Add(new MailboxAddress("Cantori Abogados", options.From ?? "no-reply@cantoriabogados.com.ar"));
                message.To.Add(new MailboxAddress(to, to));
                message.Subject = subject;
                message.Body = new MultipartAlternative
                {
                    new TextPart("plain") { Text = plainBody },
                    new TextPart("html") { Text = WrapHtml(heading, htmlBody) }
                };

                using var client = new SmtpClient();
                await client.ConnectAsync(options.Host, options.Port, options.UseSsl ? SecureSocketOptions.StartTls : SecureSocketOptions.Auto, cancellationToken);

                if (!string.IsNullOrWhiteSpace(options.User))
                    await client.AuthenticateAsync(options.User, options.Password ?? string.Empty, cancellationToken);

                await client.SendAsync(message, cancellationToken);
                await client.DisconnectAsync(true, cancellationToken);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "No se pudo enviar el correo '{Subject}' a {To}.", subject, to);
            }
        }

        private static string WrapHtml(string heading, string innerHtml) => $"""
            <html>
              <body style="margin:0;padding:24px;background:#f3f5f8;font-family:Arial,Helvetica,sans-serif;color:#101a2b;">
                <div style="max-width:520px;margin:0 auto;background:#ffffff;border-radius:8px;overflow:hidden;border:1px solid #d9dfe8;">
                  <div style="background:#15304f;color:#ffffff;padding:18px 24px;">
                    <div style="font-family:Georgia,serif;font-size:20px;font-weight:600;">Cantori Abogados</div>
                    <div style="font-size:12px;color:#c3cfe0;margin-top:2px;">Estudio jurídico integral · Zona Rosario</div>
                  </div>
                  <div style="padding:24px;">
                    <h2 style="font-size:18px;margin:0 0 16px;color:#15304f;">{WebUtility.HtmlEncode(heading)}</h2>
                    {innerHtml}
                    <hr style="border:none;border-top:1px solid #d9dfe8;margin:20px 0;" />
                    <p style="font-size:12px;color:#445068;margin:0;">Cantori Abogados · Matrícula LIV040 · WhatsApp 3471-594060</p>
                  </div>
                </div>
              </body>
            </html>
            """;
    }
}
