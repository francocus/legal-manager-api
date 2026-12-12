using LegalManager.Application.Common.Interfaces;
using LegalManager.Domain.Entities;
using LegalManager.Domain.Enums;
using LegalManager.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LegalManager.Infrastructure.Email
{
    public class ReminderBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<ReminderBackgroundService> logger) : BackgroundService
    {
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            // Small initial delay so startup migrations and seeding finish first.
            await Task.Delay(TimeSpan.FromSeconds(20), stoppingToken);

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await ProcessRemindersAsync(stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "Error al procesar recordatorios automáticos por correo.");
                }

                await Task.Delay(TimeSpan.FromHours(1), stoppingToken);
            }
        }

        private async Task ProcessRemindersAsync(CancellationToken cancellationToken)
        {
            using var scope = scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<LegalManagerDbContext>();
            var emailService = scope.ServiceProvider.GetRequiredService<INotificationEmailService>();

            var nowAr = DateTime.UtcNow.AddHours(-3);
            var today = DateOnly.FromDateTime(nowAr);
            var tomorrow = today.AddDays(1);
            var deadlineWindow = today.AddDays(2);

            var appointments = await db.Appointments
                .Where(a => a.Active
                    && a.Status == AppointmentStatus.Confirmado
                    && a.ReminderEmailSentAt == null
                    && a.Date >= today
                    && a.Date <= tomorrow)
                .ToListAsync(cancellationToken);

            if (appointments.Count > 0)
            {
                var clientIds = appointments.Select(a => a.ClientId).Distinct().ToList();
                var lawyerIds = appointments.Select(a => a.LawyerId).Distinct().ToList();
                var clients = await db.Set<Client>().Where(c => clientIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, cancellationToken);
                var lawyers = await db.Set<Lawyer>().Where(l => lawyerIds.Contains(l.Id)).ToDictionaryAsync(l => l.Id, cancellationToken);

                foreach (var app in appointments)
                {
                    if (app.Date.ToDateTime(app.Time) <= nowAr) continue;

                    clients.TryGetValue(app.ClientId, out var client);
                    lawyers.TryGetValue(app.LawyerId, out var lawyer);

                    if (client != null)
                    {
                        await emailService.SendAppointmentNotificationAsync(
                            client.Email,
                            client.FullName,
                            "Recordatorio de turno (próximas 24 hs)",
                            app.Title,
                            app.Date,
                            app.Time,
                            app.Location,
                            app.IsVirtual,
                            app.MeetingUrl,
                            $"Con Dr./Dra. {lawyer?.FullName ?? "Cantori Abogados"}.",
                            cancellationToken);
                    }

                    if (lawyer != null)
                    {
                        await emailService.SendAppointmentNotificationAsync(
                            lawyer.Email,
                            lawyer.FullName,
                            "Recordatorio de turno (próximas 24 hs)",
                            app.Title,
                            app.Date,
                            app.Time,
                            app.Location,
                            app.IsVirtual,
                            app.MeetingUrl,
                            $"Cliente: {client?.FullName ?? "Cliente"}.",
                            cancellationToken);
                    }

                    app.MarkReminderEmailSent();
                }

                await db.SaveChangesAsync(cancellationToken);
            }

            var casesWithEvents = await db.Cases
                .Where(c => c.Active
                    && c.Status != CaseStatus.Cerrado
                    && ((c.NextHearingDate != null && c.HearingReminderSentAt == null && c.NextHearingDate >= today && c.NextHearingDate <= tomorrow)
                        || (c.CriticalDeadlineDate != null && c.DeadlineReminderSentAt == null && c.CriticalDeadlineDate >= today.AddDays(-1) && c.CriticalDeadlineDate <= deadlineWindow)))
                .ToListAsync(cancellationToken);

            if (casesWithEvents.Count > 0)
            {
                var caseClientIds = casesWithEvents.Select(c => c.ClientId).Distinct().ToList();
                var caseClients = await db.Set<Client>().Where(c => caseClientIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, cancellationToken);
                var allLawyerIds = casesWithEvents.SelectMany(c => c.LawyerIds).Distinct().ToList();
                var caseLawyers = await db.Set<Lawyer>().Where(l => allLawyerIds.Contains(l.Id)).ToDictionaryAsync(l => l.Id, cancellationToken);

                foreach (var c in casesWithEvents)
                {
                    caseClients.TryGetValue(c.ClientId, out var client);

                    if (c.NextHearingDate.HasValue && c.HearingReminderSentAt == null && c.NextHearingDate.Value >= today && c.NextHearingDate.Value <= tomorrow)
                    {
                        var details =
                            $"Audiencia / Hito clave el {c.NextHearingDate.Value:dd/MM/yyyy}" +
                            (!string.IsNullOrWhiteSpace(c.NextHearingTime) ? $" a las {c.NextHearingTime} hs" : "") +
                            (!string.IsNullOrWhiteSpace(c.NextHearingLocation) ? $" en {c.NextHearingLocation}" : "") +
                            (!string.IsNullOrWhiteSpace(c.NextHearingNotes) ? $". Notas: {c.NextHearingNotes}" : ".");

                        if (client != null)
                        {
                            await emailService.SendCaseAlertEmailAsync(
                                client.Email, client.FullName, "Recordatorio de próxima audiencia", c.CaseNumber, c.Title, details, cancellationToken);
                        }

                        foreach (var lId in c.LawyerIds)
                        {
                            if (caseLawyers.TryGetValue(lId, out var lawyer))
                            {
                                await emailService.SendCaseAlertEmailAsync(
                                    lawyer.Email, lawyer.FullName, "Recordatorio de audiencia en expediente", c.CaseNumber, c.Title, details, cancellationToken);
                            }
                        }

                        c.MarkHearingReminderSent();
                    }

                    if (c.CriticalDeadlineDate.HasValue && c.DeadlineReminderSentAt == null && c.CriticalDeadlineDate.Value >= today.AddDays(-1) && c.CriticalDeadlineDate.Value <= deadlineWindow)
                    {
                        var label = string.IsNullOrWhiteSpace(c.CriticalDeadlineLabel) ? "Vencimiento procesal / plazo crítico" : c.CriticalDeadlineLabel;
                        var details = $"Plazo crítico: {label} · Vence el {c.CriticalDeadlineDate.Value:dd/MM/yyyy}.";

                        foreach (var lId in c.LawyerIds)
                        {
                            if (caseLawyers.TryGetValue(lId, out var lawyer))
                            {
                                await emailService.SendCaseAlertEmailAsync(
                                    lawyer.Email, lawyer.FullName, "Alerta de vencimiento próximo", c.CaseNumber, c.Title, details, cancellationToken);
                            }
                        }

                        c.MarkDeadlineReminderSent();
                    }
                }

                await db.SaveChangesAsync(cancellationToken);
            }
        }
    }
}
