using System.Security.Cryptography;
using System.Text;
using LegalManager.Application.Common.Interfaces;
using LegalManager.Domain.Entities;
using LegalManager.Domain.Enums;
using LegalManager.Domain.Interfaces;
using LegalManager.Presentation.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;

namespace LegalManager.Presentation.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class CalendarController(
        ICurrentUser currentUser,
        IUserRepository usersRepository,
        ICaseRepository casesRepository,
        IAppointmentRepository appointmentsRepository,
        IConfiguration configuration) : ControllerBase
    {
        [Authorize(Policy = Policies.AllRoles)]
        [HttpGet("feed-url")]
        public IActionResult GetFeedUrl()
        {
            var token = CreateSignedToken(currentUser.Id);
            var url = $"{Request.Scheme}://{Request.Host}/api/calendar/feed/{token}.ics";
            return Ok(new { url, token });
        }

        [AllowAnonymous]
        [HttpGet("feed/{token}.ics")]
        public async Task<IActionResult> GetIcalFeed([FromRoute] string token, CancellationToken cancellationToken)
        {
            if (!TryValidateToken(token, out var userId))
                return Unauthorized("Enlace de calendario inválido.");

            var user = await usersRepository.GetByIdAsync(userId, cancellationToken);
            if (user == null || !user.Active)
                return Unauthorized("Usuario inactivo o inexistente.");

            var isAdmin = user is Admin;
            var isLawyer = user is Lawyer;
            var isClient = user is Client;

            var allAppointments = await appointmentsRepository.GetAllAsync(cancellationToken);
            var visibleAppointments = allAppointments.Where(a =>
                a.Active &&
                a.Status != AppointmentStatus.Cancelado &&
                (isAdmin || (isLawyer && a.LawyerId == userId) || (isClient && a.ClientId == userId)));

            var allCases = await casesRepository.GetAllAsync(cancellationToken);
            var visibleCases = allCases.Where(c =>
                c.Active &&
                c.Status != CaseStatus.Cerrado &&
                (isAdmin || (isLawyer && c.LawyerIds.Contains(userId)) || (isClient && c.ClientId == userId)));

            var sb = new StringBuilder();
            sb.AppendLine("BEGIN:VCALENDAR");
            sb.AppendLine("VERSION:2.0");
            sb.AppendLine("PRODID:-//Cantori Abogados//LegalManager//ES");
            sb.AppendLine("CALSCALE:GREGORIAN");
            sb.AppendLine("X-WR-CALNAME:Cantori Abogados — Agenda");
            sb.AppendLine("X-WR-TIMEZONE:America/Argentina/Buenos_Aires");

            foreach (var app in visibleAppointments)
            {
                var startUtc = app.Date.ToDateTime(app.Time).AddHours(3);
                var endUtc = app.Date.ToDateTime(app.EndTime).AddHours(3);
                var location = app.IsVirtual
                    ? (string.IsNullOrWhiteSpace(app.MeetingUrl) ? "Videollamada" : app.MeetingUrl)
                    : (app.Location ?? "Cantori Abogados");
                var desc = string.IsNullOrWhiteSpace(app.Reason) ? app.Notes ?? string.Empty : app.Reason;

                sb.AppendLine("BEGIN:VEVENT");
                sb.AppendLine($"UID:app-{app.Id}@cantoriabogados.com.ar");
                sb.AppendLine($"DTSTAMP:{DateTime.UtcNow:yyyyMMddTHHmmssZ}");
                sb.AppendLine($"DTSTART:{startUtc:yyyyMMddTHHmmssZ}");
                sb.AppendLine($"DTEND:{endUtc:yyyyMMddTHHmmssZ}");
                sb.AppendLine($"SUMMARY:{EscapeIcs($"Turno: {app.Title}")}");
                sb.AppendLine($"LOCATION:{EscapeIcs(location)}");
                if (!string.IsNullOrWhiteSpace(desc))
                    sb.AppendLine($"DESCRIPTION:{EscapeIcs(desc)}");
                sb.AppendLine("END:VEVENT");
            }

            foreach (var c in visibleCases)
            {
                if (c.NextHearingDate.HasValue)
                {
                    var time = TimeOnly.TryParse(c.NextHearingTime, out var parsed) ? parsed : new TimeOnly(9, 0);
                    var startUtc = c.NextHearingDate.Value.ToDateTime(time).AddHours(3);
                    var endUtc = startUtc.AddHours(1);
                    sb.AppendLine("BEGIN:VEVENT");
                    sb.AppendLine($"UID:hearing-{c.Id}@cantoriabogados.com.ar");
                    sb.AppendLine($"DTSTAMP:{DateTime.UtcNow:yyyyMMddTHHmmssZ}");
                    sb.AppendLine($"DTSTART:{startUtc:yyyyMMddTHHmmssZ}");
                    sb.AppendLine($"DTEND:{endUtc:yyyyMMddTHHmmssZ}");
                    sb.AppendLine($"SUMMARY:{EscapeIcs($"Audiencia: {c.CaseNumber} — {c.Title}")}");
                    if (!string.IsNullOrWhiteSpace(c.NextHearingLocation))
                        sb.AppendLine($"LOCATION:{EscapeIcs(c.NextHearingLocation)}");
                    if (!string.IsNullOrWhiteSpace(c.NextHearingNotes))
                        sb.AppendLine($"DESCRIPTION:{EscapeIcs(c.NextHearingNotes)}");
                    sb.AppendLine("END:VEVENT");
                }

                // Plazos fatales son internos del estudio (solo Admin y Abogados).
                if ((isAdmin || isLawyer) && c.CriticalDeadlineDate.HasValue)
                {
                    var day = c.CriticalDeadlineDate.Value;
                    var nextDay = day.AddDays(1);
                    var label = string.IsNullOrWhiteSpace(c.CriticalDeadlineLabel) ? "Plazo fatal" : c.CriticalDeadlineLabel;
                    sb.AppendLine("BEGIN:VEVENT");
                    sb.AppendLine($"UID:deadline-{c.Id}@cantoriabogados.com.ar");
                    sb.AppendLine($"DTSTAMP:{DateTime.UtcNow:yyyyMMddTHHmmssZ}");
                    sb.AppendLine($"DTSTART;VALUE=DATE:{day:yyyyMMdd}");
                    sb.AppendLine($"DTEND;VALUE=DATE:{nextDay:yyyyMMdd}");
                    sb.AppendLine($"SUMMARY:{EscapeIcs($"VENCIMIENTO: {label} ({c.CaseNumber})")}");
                    sb.AppendLine($"DESCRIPTION:{EscapeIcs($"Expediente: {c.Title}")}");
                    sb.AppendLine("END:VEVENT");
                }
            }

            sb.AppendLine("END:VCALENDAR");
            var bytes = Encoding.UTF8.GetBytes(sb.ToString());
            return File(bytes, "text/calendar; charset=utf-8", "cantori-abogados.ics");
        }

        private string CreateSignedToken(Guid userId)
        {
            var payload = userId.ToString("N");
            var sig = ComputeHmac(payload);
            return $"{payload}.{sig}";
        }

        private bool TryValidateToken(string token, out Guid userId)
        {
            userId = Guid.Empty;
            if (string.IsNullOrWhiteSpace(token)) return false;
            var parts = token.Split('.');
            if (parts.Length != 2) return false;
            if (!Guid.TryParseExact(parts[0], "N", out userId)) return false;

            var expected = ComputeHmac(parts[0]);
            var expectedBytes = Encoding.UTF8.GetBytes(expected);
            var actualBytes = Encoding.UTF8.GetBytes(parts[1]);
            return CryptographicOperations.FixedTimeEquals(expectedBytes, actualBytes);
        }

        private string ComputeHmac(string payload)
        {
            var key = configuration["Jwt:Key"] ?? "cantori-fallback-hmac-key";
            using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(key));
            var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(payload));
            return Convert.ToBase64String(hash).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        private static string EscapeIcs(string value) =>
            value.Replace("\\", "\\\\")
                 .Replace(";", "\\;")
                 .Replace(",", "\\,")
                 .Replace("\r\n", "\\n")
                 .Replace("\n", "\\n");
    }
}
