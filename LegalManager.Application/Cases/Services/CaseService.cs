using LegalManager.Application.Auth.DTOs;
using LegalManager.Application.Users.DTOs;
using LegalManager.Application.Cases.DTOs;
using LegalManager.Application.Appointments.DTOs;
using LegalManager.Application.Documents.DTOs;
using LegalManager.Application.Common;
using LegalManager.Application.Auth.Interfaces;
using LegalManager.Application.Users.Interfaces;
using LegalManager.Application.Cases.Interfaces;
using LegalManager.Application.Appointments.Interfaces;
using LegalManager.Application.Documents.Interfaces;
using LegalManager.Application.Common.Interfaces;
using LegalManager.Domain.Entities;
using LegalManager.Domain.Enums;
using LegalManager.Domain.Interfaces;
using LegalManager.Application.Common.Exceptions;

namespace LegalManager.Application.Cases.Services
{
    public class CaseService(
        ICaseRepository casesRepository,
        IUserRepository usersRepository,
        IAppointmentRepository appointmentsRepository,
        ICurrentUser currentUser,
        INotificationEmailService notificationEmailService,
        IAiSummaryService aiSummaryService) : ICaseService
    {
        public async Task<CaseResponse> CreateAsync(CreateCaseRequest request, CancellationToken cancellationToken = default)
        {
            var allCases = await casesRepository.GetAllAsync(cancellationToken);
            if (allCases.Any(c => c.CaseNumber == request.CaseNumber))
                throw new InvalidOperationException("Ya existe un expediente con ese número.");

            var client = await usersRepository.GetByIdAsync(request.ClientId, cancellationToken);
            if (client is not Client)
                throw new ArgumentException("El cliente indicado no es válido.");

            var initialLawyer = await usersRepository.GetByIdAsync(request.LawyerId, cancellationToken);
            if (initialLawyer is not Lawyer)
                throw new ArgumentException("El abogado indicado no es válido.");

            if (currentUser.IsLawyer && request.LawyerId != currentUser.Id)
                throw new ForbiddenException("Un abogado solo puede crear expedientes a su propio nombre.");

            var caseItem = new Case(request.CaseNumber, request.Title, request.Area, request.StartDate, request.Description, request.Notes, request.ClientId, (Lawyer)initialLawyer, currentUser.Id);
            if (request.IsExtrajudicial || !string.IsNullOrWhiteSpace(request.Cuij) || !string.IsNullOrWhiteSpace(request.Court) || !string.IsNullOrWhiteSpace(request.OpposingParty) || !string.IsNullOrWhiteSpace(request.MedicalExpert) || !string.IsNullOrWhiteSpace(request.ChecklistJson))
            {
                caseItem.UpdateCantoriMeta(
                    isExtrajudicial: request.IsExtrajudicial,
                    cuij: request.Cuij,
                    court: request.Court,
                    opposingParty: request.OpposingParty,
                    medicalExpert: request.MedicalExpert,
                    checklistJson: request.ChecklistJson);
            }
            casesRepository.Add(caseItem);
            await casesRepository.SaveAsync(cancellationToken);
            return CaseResponse.Desde(caseItem);
        }

        public async Task<IReadOnlyList<CaseResponse>> GetAllAsync(CancellationToken cancellationToken = default)
        {
            var cases = await casesRepository.GetAllAsync(cancellationToken);

            return FilterByRole(cases).Select(CaseResponse.Desde).ToList();
        }

        public async Task<PagedResponse<CaseResponse>> GetPagedAsync(int? page, int? pageSize, CancellationToken cancellationToken = default)
        {
            var (currentPage, currentPageSize) = PagedResponse.Normalize(page, pageSize);

            if (currentUser.IsAdmin)
            {
                var (adminItems, adminTotal) = await casesRepository.GetPagedAsync(currentPage, currentPageSize, cancellationToken);
                return new PagedResponse<CaseResponse>(adminItems.Select(CaseResponse.Desde).ToList(), currentPage, currentPageSize, adminTotal);
            }

            var visible = FilterByRole(await casesRepository.GetAllAsync(cancellationToken))
                .OrderBy(c => c.Id)
                .ToList();

            var items = visible
                .Skip((currentPage - 1) * currentPageSize)
                .Take(currentPageSize)
                .Select(CaseResponse.Desde)
                .ToList();

            return new PagedResponse<CaseResponse>(items, currentPage, currentPageSize, visible.Count);
        }

        private IReadOnlyList<Case> FilterByRole(IReadOnlyList<Case> cases)
        {
            if (currentUser.IsAdmin) return cases;

            if (currentUser.IsLawyer)
                return cases.Where(c => c.LawyerIds.Contains(currentUser.Id)).ToList();

            return cases.Where(c => c.ClientId == currentUser.Id).ToList();
        }

        public async Task<CaseResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        {
            var caseItem = await casesRepository.GetByIdAsync(id, cancellationToken);
            if (caseItem == null) return null;

            EnsureCanAccess(caseItem);

            return CaseResponse.Desde(caseItem);
        }

        public async Task<CaseResponse?> UpdateAsync(Guid id, UpdateCaseRequest request, CancellationToken cancellationToken = default)
        {
            var caseItem = await casesRepository.GetByIdAsync(id, cancellationToken);
            if (caseItem == null) return null;

            EnsureCanManage(caseItem);

            caseItem.UpdateDetails(request.Title, request.Area, request.Description, request.Notes);
            if (request.IsExtrajudicial.HasValue || request.Cuij != null || request.Court != null || request.OpposingParty != null || request.MedicalExpert != null)
            {
                caseItem.UpdateCantoriMeta(
                    isExtrajudicial: request.IsExtrajudicial,
                    cuij: request.Cuij,
                    court: request.Court,
                    opposingParty: request.OpposingParty,
                    medicalExpert: request.MedicalExpert);
            }
            await casesRepository.SaveAsync(cancellationToken);
            return CaseResponse.Desde(caseItem);
        }

        public async Task<CaseResponse?> UpdateCantoriMetaAsync(Guid id, UpdateCaseCantoriMetaRequest request, CancellationToken cancellationToken = default)
        {
            var caseItem = await casesRepository.GetByIdAsync(id, cancellationToken);
            if (caseItem == null) return null;

            EnsureCanManage(caseItem);

            var hearingChanged = request.NextHearingDate.HasValue && request.NextHearingDate != caseItem.NextHearingDate;
            var deadlineChanged = request.CriticalDeadlineDate.HasValue && request.CriticalDeadlineDate != caseItem.CriticalDeadlineDate;

            caseItem.UpdateCantoriMeta(
                isExtrajudicial: request.IsExtrajudicial,
                cuij: request.Cuij,
                court: request.Court,
                opposingParty: request.OpposingParty,
                medicalExpert: request.MedicalExpert,
                nextHearingDate: request.NextHearingDate,
                clearNextHearingDate: request.ClearNextHearingDate,
                nextHearingTime: request.NextHearingTime,
                nextHearingLocation: request.NextHearingLocation,
                nextHearingNotes: request.NextHearingNotes,
                timelineJson: request.TimelineJson,
                checklistJson: request.ChecklistJson,
                criticalDeadlineDate: request.CriticalDeadlineDate,
                clearCriticalDeadlineDate: request.ClearCriticalDeadlineDate,
                criticalDeadlineLabel: request.CriticalDeadlineLabel);
            await casesRepository.SaveAsync(cancellationToken);

            if (hearingChanged)
                await NotifyCaseEventAsync(caseItem, "hearing", cancellationToken);
            if (deadlineChanged)
                await NotifyCaseEventAsync(caseItem, "deadline", cancellationToken);

            return CaseResponse.Desde(caseItem);
        }

        public async Task<bool> SendCaseReminderEmailAsync(Guid id, string kind, CancellationToken cancellationToken = default)
        {
            var caseItem = await casesRepository.GetByIdAsync(id, cancellationToken);
            if (caseItem == null) return false;

            EnsureCanManage(caseItem);
            await NotifyCaseEventAsync(caseItem, kind, cancellationToken);

            if (string.Equals(kind, "deadline", StringComparison.OrdinalIgnoreCase))
                caseItem.MarkDeadlineReminderSent();
            else
                caseItem.MarkHearingReminderSent();

            await casesRepository.SaveAsync(cancellationToken);
            return true;
        }

        public async Task<bool> SendChecklistEmailAsync(Guid id, CancellationToken cancellationToken = default)
        {
            var caseItem = await casesRepository.GetByIdAsync(id, cancellationToken);
            if (caseItem == null) return false;

            EnsureCanManage(caseItem);

            var client = await usersRepository.GetByIdAsync(caseItem.ClientId, cancellationToken);
            if (client == null || string.IsNullOrWhiteSpace(client.Email))
                throw new InvalidOperationException("El cliente no tiene un correo electrónico válido.");

            if (string.IsNullOrWhiteSpace(caseItem.ChecklistJson))
                throw new InvalidOperationException("El expediente no tiene una plantilla de documentación cargada.");

            using var doc = System.Text.Json.JsonDocument.Parse(caseItem.ChecklistJson);
            if (!doc.RootElement.TryGetProperty("items", out var itemsEl) || itemsEl.ValueKind != System.Text.Json.JsonValueKind.Array)
                throw new InvalidOperationException("No hay requisitos cargados en el checklist.");

            var pending = new List<string>();
            var completed = new List<string>();
            foreach (var item in itemsEl.EnumerateArray())
            {
                var label = item.TryGetProperty("label", out var l) ? l.GetString() : null;
                if (string.IsNullOrWhiteSpace(label)) continue;
                var isChecked = item.TryGetProperty("checked", out var ch) && ch.ValueKind == System.Text.Json.JsonValueKind.True;
                if (isChecked) completed.Add(label);
                else pending.Add(label);
            }

            var lines = new List<string>();
            if (pending.Count > 0)
            {
                lines.Add("Documentación pendiente de entrega:");
                lines.AddRange(pending.Select(p => $"• {p}"));
            }
            else
            {
                lines.Add("¡Ya recibimos toda la documentación requerida!");
            }

            if (completed.Count > 0)
            {
                lines.Add("");
                lines.Add($"Documentación ya entregada ({completed.Count}):");
                lines.AddRange(completed.Select(c => $"✓ {c}"));
            }

            await notificationEmailService.SendCaseAlertEmailAsync(
                client.Email,
                client.FullName,
                "Documentación requerida para su expediente",
                caseItem.CaseNumber,
                caseItem.Title,
                string.Join("\n", lines),
                cancellationToken);

            return true;
        }

        public async Task<string> TranslateMovementAsync(Guid id, string rawMovement, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(rawMovement))
                throw new ArgumentException("Ingresá el texto del decreto o movimiento para traducir.");

            var caseItem = await casesRepository.GetByIdAsync(id, cancellationToken);
            if (caseItem == null)
                throw new ArgumentException("El expediente indicado no existe.");

            EnsureCanManage(caseItem);

            return await aiSummaryService.TranslateMovementForClientAsync(rawMovement.Trim(), caseItem.Title, cancellationToken);
        }

        private async Task NotifyCaseEventAsync(Case caseItem, string kind, CancellationToken cancellationToken)
        {
            var isDeadline = string.Equals(kind, "deadline", StringComparison.OrdinalIgnoreCase);

            if (isDeadline)
            {
                if (!caseItem.CriticalDeadlineDate.HasValue) return;
                var label = string.IsNullOrWhiteSpace(caseItem.CriticalDeadlineLabel) ? "Plazo crítico / Vencimiento" : caseItem.CriticalDeadlineLabel;
                var details = $"{label} · Fecha límite: {caseItem.CriticalDeadlineDate.Value:dd/MM/yyyy}.";

                foreach (var lawyerId in caseItem.LawyerIds)
                {
                    var lawyer = await usersRepository.GetByIdAsync(lawyerId, cancellationToken);
                    if (lawyer != null)
                    {
                        await notificationEmailService.SendCaseAlertEmailAsync(
                            lawyer.Email, lawyer.FullName, "Recordatorio de vencimiento crítico", caseItem.CaseNumber, caseItem.Title, details, cancellationToken);
                    }
                }
                return;
            }

            if (!caseItem.NextHearingDate.HasValue) return;
            var hearingDetails =
                $"Próxima audiencia / hito el {caseItem.NextHearingDate.Value:dd/MM/yyyy}" +
                (!string.IsNullOrWhiteSpace(caseItem.NextHearingTime) ? $" a las {caseItem.NextHearingTime} hs" : "") +
                (!string.IsNullOrWhiteSpace(caseItem.NextHearingLocation) ? $" en {caseItem.NextHearingLocation}" : "") +
                (!string.IsNullOrWhiteSpace(caseItem.NextHearingNotes) ? $". Notas: {caseItem.NextHearingNotes}" : ".");

            var client = await usersRepository.GetByIdAsync(caseItem.ClientId, cancellationToken);
            if (client != null)
            {
                await notificationEmailService.SendCaseAlertEmailAsync(
                    client.Email, client.FullName, "Aviso de próxima audiencia", caseItem.CaseNumber, caseItem.Title, hearingDetails, cancellationToken);
            }

            foreach (var lawyerId in caseItem.LawyerIds)
            {
                var lawyer = await usersRepository.GetByIdAsync(lawyerId, cancellationToken);
                if (lawyer != null)
                {
                    await notificationEmailService.SendCaseAlertEmailAsync(
                        lawyer.Email, lawyer.FullName, "Recordatorio de audiencia en expediente", caseItem.CaseNumber, caseItem.Title, hearingDetails, cancellationToken);
                }
            }
        }

        public async Task<CaseResponse?> ChangeStatusAsync(Guid id, ChangeStatusRequest request, CancellationToken cancellationToken = default)
        {
            var caseItem = await casesRepository.GetByIdAsync(id, cancellationToken);
            if (caseItem == null) return null;

            EnsureCanManage(caseItem);

            caseItem.ChangeStatus(request.Status);
            await casesRepository.SaveAsync(cancellationToken);
            return CaseResponse.Desde(caseItem);
        }

        public async Task<CaseResponse?> AddLawyerAsync(Guid id, AddLawyerRequest request, CancellationToken cancellationToken = default)
        {
            var caseItem = await casesRepository.GetByIdAsync(id, cancellationToken);
            if (caseItem == null) return null;

            EnsureCanManage(caseItem);

            var lawyer = await usersRepository.GetByIdAsync(request.LawyerId, cancellationToken);
            if (lawyer is not Lawyer)
                throw new ArgumentException("El abogado indicado no es válido.");

            caseItem.AddLawyer((Lawyer)lawyer);
            await casesRepository.SaveAsync(cancellationToken);
            return CaseResponse.Desde(caseItem);
        }

        public async Task<CaseResponse?> RemoveLawyerAsync(Guid id, RemoveLawyerRequest request, CancellationToken cancellationToken = default)
        {
            var caseItem = await casesRepository.GetByIdAsync(id, cancellationToken);
            if (caseItem == null) return null;

            EnsureCanManage(caseItem);

            var lawyer = await usersRepository.GetByIdAsync(request.LawyerId, cancellationToken);
            if (lawyer is not Lawyer)
                throw new ArgumentException("El abogado indicado no es válido.");

            caseItem.RemoveLawyer(request.LawyerId);
            await casesRepository.SaveAsync(cancellationToken);
            return CaseResponse.Desde(caseItem);
        }

        public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
        {
            if (!currentUser.IsAdmin)
                throw new ForbiddenException("Solo el administrador titular puede dar de baja expedientes.");

            var caseItem = await casesRepository.GetByIdAsync(id, cancellationToken);
            if (caseItem == null) return false;

            EnsureCanManage(caseItem);

            var allAppointments = await appointmentsRepository.GetAllAsync(cancellationToken);
            var hasActiveAppointments = allAppointments
                .Any(a => a.CaseId == id
                    && a.EffectiveStatus != AppointmentStatus.Cancelado && a.EffectiveStatus != AppointmentStatus.Finalizado);

            if (hasActiveAppointments)
                throw new InvalidOperationException($"El expediente con id {id} tiene turnos activos asociados.");

            caseItem.Deactivate();
            await casesRepository.SaveAsync(cancellationToken);
            return true;
        }

        private void EnsureCanManage(Case caseItem)
        {
            if (currentUser.IsAdmin) return;

            if (currentUser.IsLawyer && caseItem.LawyerIds.Contains(currentUser.Id)) return;

            throw new ForbiddenException("Solo el administrador o un abogado que gestiona el expediente pueden modificarlo.");
        }

        private void EnsureCanAccess(Case caseItem)
        {
            if (currentUser.IsAdmin) return;

            if (currentUser.IsLawyer && caseItem.LawyerIds.Contains(currentUser.Id)) return;

            if (currentUser.IsClient && caseItem.ClientId == currentUser.Id) return;

            throw new ForbiddenException("No tiene acceso a este expediente.");
        }
    }
}