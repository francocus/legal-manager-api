using LegalManager.Presentation.Auth;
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
using LegalManager.Domain.Exceptions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LegalManager.Presentation.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Policy = Policies.AllRoles)]
    public class CaseController(ICaseService caseService) : ControllerBase
    {
        [Authorize(Policy = Policies.AdminOrLawyer)]
        [HttpPost]
        public async Task<ActionResult<CaseResponse>> Create([FromBody] CreateCaseRequest request, CancellationToken cancellationToken)
        {
            try
            {
                var caseItem = await caseService.CreateAsync(request, cancellationToken);
                return CreatedAtAction(nameof(GetById), new { id = caseItem.Id }, caseItem);
            }
            catch (ArgumentException ex) { return BadRequest(ex.Message); }
            catch (InvalidOperationException ex) { return Conflict(ex.Message); }
        }

        [HttpGet]
        public async Task<IActionResult> GetAll([FromQuery] int? page, [FromQuery] int? pageSize, CancellationToken cancellationToken)
        {
            try
            {
                if (page is null && pageSize is null)
                    return Ok(await caseService.GetAllAsync(cancellationToken));

                return Ok(await caseService.GetPagedAsync(page, pageSize, cancellationToken));
            }
            catch (ArgumentException ex) { return BadRequest(ex.Message); }
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<CaseResponse>> GetById([FromRoute] Guid id, CancellationToken cancellationToken)
        {
            var caseItem = await caseService.GetByIdAsync(id, cancellationToken);
            if (caseItem == null) return NotFound($"No existe un elemento con el id {id}.");
            return Ok(caseItem);
        }

        [Authorize(Policy = Policies.AdminOrLawyer)]
        [HttpPut("{id}")]
        public async Task<ActionResult<CaseResponse>> Update([FromRoute] Guid id, [FromBody] UpdateCaseRequest request, CancellationToken cancellationToken)
        {
            try
            {
                var caseItem = await caseService.UpdateAsync(id, request, cancellationToken);
                if (caseItem == null) return NotFound($"No existe un elemento con el id {id}.");
                return Ok(caseItem);
            }
            catch (ArgumentException ex) { return BadRequest(ex.Message); }
            catch (InvalidOperationException ex) { return Conflict(ex.Message); }
        }

        [Authorize(Policy = Policies.AdminOrLawyer)]
        [HttpPatch("{id}/cantori-meta")]
        public async Task<ActionResult<CaseResponse>> UpdateCantoriMeta([FromRoute] Guid id, [FromBody] UpdateCaseCantoriMetaRequest request, CancellationToken cancellationToken)
        {
            try
            {
                var caseItem = await caseService.UpdateCantoriMetaAsync(id, request, cancellationToken);
                if (caseItem == null) return NotFound($"No existe un elemento con el id {id}.");
                return Ok(caseItem);
            }
            catch (ArgumentException ex) { return BadRequest(ex.Message); }
            catch (InvalidOperationException ex) { return Conflict(ex.Message); }
        }

        [Authorize(Policy = Policies.AdminOrLawyer)]
        [HttpPatch("{id}/status")]
        public async Task<ActionResult<CaseResponse>> ChangeStatus([FromRoute] Guid id, [FromBody] ChangeStatusRequest request, CancellationToken cancellationToken)
        {
            try
            {
                var caseItem = await caseService.ChangeStatusAsync(id, request, cancellationToken);
                if (caseItem == null) return NotFound($"No existe un elemento con el id {id}.");
                return Ok(caseItem);
            }
            catch (ArgumentException ex) { return BadRequest(ex.Message); }
            catch (InvalidOperationException ex) { return Conflict(ex.Message); }
        }

        [Authorize(Policy = Policies.AdminOrLawyer)]
        [HttpPatch("{id}/lawyers/add")]
        public async Task<ActionResult<CaseResponse>> AddLawyer([FromRoute] Guid id, [FromBody] AddLawyerRequest request, CancellationToken cancellationToken)
        {
            try
            {
                var caseItem = await caseService.AddLawyerAsync(id, request, cancellationToken);
                if (caseItem == null) return NotFound($"No existe un elemento con el id {id}.");
                return Ok(caseItem);
            }
            catch (ArgumentException ex) { return BadRequest(ex.Message); }
            catch (InvalidOperationException ex) { return Conflict(ex.Message); }
        }

        [Authorize(Policy = Policies.AdminOrLawyer)]
        [HttpPatch("{id}/lawyers/remove")]
        public async Task<ActionResult<CaseResponse>> RemoveLawyer([FromRoute] Guid id, [FromBody] RemoveLawyerRequest request, CancellationToken cancellationToken)
        {
            try
            {
                var caseItem = await caseService.RemoveLawyerAsync(id, request, cancellationToken);
                if (caseItem == null) return NotFound($"No existe un elemento con el id {id}.");
                return Ok(caseItem);
            }
            catch (ArgumentException ex) { return BadRequest(ex.Message); }
            catch (InvalidOperationException ex) { return Conflict(ex.Message); }
        }

        [Authorize(Policy = Policies.AdminOrLawyer)]
        [HttpPost("{id}/send-reminder-email")]
        public async Task<IActionResult> SendReminderEmail([FromRoute] Guid id, [FromQuery] string kind = "hearing", CancellationToken cancellationToken = default)
        {
            var sent = await caseService.SendCaseReminderEmailAsync(id, kind, cancellationToken);
            if (!sent) return NotFound($"No existe un elemento con el id {id}.");
            return Ok(new { message = "Recordatorio por correo enviado." });
        }

        [Authorize(Policy = Policies.AdminOrLawyer)]
        [HttpPost("{id}/send-checklist-email")]
        public async Task<IActionResult> SendChecklistEmail([FromRoute] Guid id, CancellationToken cancellationToken = default)
        {
            try
            {
                var sent = await caseService.SendChecklistEmailAsync(id, cancellationToken);
                if (!sent) return NotFound($"No existe un elemento con el id {id}.");
                return Ok(new { message = "Listado de documentación enviado por correo al cliente." });
            }
            catch (InvalidOperationException ex) { return Conflict(new { message = ex.Message }); }
        }

        public record TranslateMovementRequest(string Text);

        [Authorize(Policy = Policies.AdminOrLawyer)]
        [HttpPost("{id}/translate-movement")]
        public async Task<IActionResult> TranslateMovement([FromRoute] Guid id, [FromBody] TranslateMovementRequest request, CancellationToken cancellationToken = default)
        {
            try
            {
                var translated = await caseService.TranslateMovementAsync(id, request?.Text ?? string.Empty, cancellationToken);
                return Ok(new { translatedText = translated });
            }
            catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
            catch (AiSummaryUnavailableException ex) { return StatusCode(StatusCodes.Status503ServiceUnavailable, new { message = ex.Message }); }
        }

        [Authorize(Policy = Policies.AdminsOnly)]
        [HttpDelete("{id}")]
        public async Task<ActionResult> Delete([FromRoute] Guid id, CancellationToken cancellationToken)
        {
            try
            {
                if (!await caseService.DeleteAsync(id, cancellationToken))
                    return NotFound($"No existe un elemento con el id {id}.");
                return NoContent();
            }
            catch (InvalidOperationException ex) { return Conflict(ex.Message); }
        }
    }
}