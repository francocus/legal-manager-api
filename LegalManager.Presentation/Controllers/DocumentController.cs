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
using LegalManager.Domain;
using LegalManager.Domain.Enums;
using LegalManager.Domain.ValueObjects;
using LegalManager.Domain.Exceptions;
using LegalManager.Domain.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LegalManager.Presentation.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Policy = Policies.AllRoles)]
    public class DocumentController(IDocumentService documentService) : ControllerBase
    {
        [Authorize(Policy = Policies.AdminOrLawyer)]
        [HttpPost]
        [RequestSizeLimit(10 * 1024 * 1024)]
        public async Task<ActionResult<DocumentResponse>> Upload([FromForm] Guid caseId, [FromForm] DocumentType type, IFormFile file, CancellationToken cancellationToken)
        {
            try
            {
                await using var stream = file.OpenReadStream();
                var request = new UploadDocumentRequest
                {
                    CaseId = caseId,
                    Type = type,
                    FileContent = stream,
                    FileName = file.FileName,
                    ContentType = file.ContentType,
                    Length = file.Length
                };

                var document = await documentService.UploadAsync(request, cancellationToken);
                return CreatedAtAction(nameof(GetById), new { id = document.Id }, document);
            }
            catch (ArgumentException ex) { return BadRequest(ex.Message); }
            catch (InvalidOperationException ex) { return Conflict(ex.Message); }
        }

        [HttpGet("case/{caseId}")]
        public async Task<ActionResult<IReadOnlyList<DocumentResponse>>> GetByCaseId([FromRoute] Guid caseId, CancellationToken cancellationToken)
            => Ok(await documentService.GetByCaseIdAsync(caseId, cancellationToken));

        [HttpGet("{id}")]
        public async Task<ActionResult<DocumentResponse>> GetById([FromRoute] Guid id, CancellationToken cancellationToken)
        {
            var document = await documentService.GetByIdAsync(id, cancellationToken);
            if (document == null) return NotFound($"No existe un documento con el id {id}.");
            return Ok(document);
        }

        [HttpGet("{id}/download")]
        public async Task<ActionResult> Download([FromRoute] Guid id, CancellationToken cancellationToken)
        {
            try
            {
                var result = await documentService.DownloadAsync(id, cancellationToken);
                if (result == null) return NotFound($"No existe un documento con el id {id}.");
                return File(result.Value.Stream, result.Value.ContentType, result.Value.FileName);
            }
            catch (InvalidOperationException ex) { return Conflict(ex.Message); }
        }

        [Authorize(Policy = Policies.AdminOrLawyer)]
        [HttpPost("case/{caseId}/generate-summary")]
        public async Task<ActionResult<GeneratedDocumentDraftResponse>> GenerateAiSummary([FromRoute] Guid caseId, CancellationToken cancellationToken)
        {
            try
            {
                var draft = await documentService.GenerateAiSummaryAsync(caseId, cancellationToken);
                return Ok(draft);
            }
            catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
            catch (InvalidOperationException ex) { return Conflict(new { message = ex.Message }); }
            catch (AiSummaryUnavailableException ex) { return StatusCode(StatusCodes.Status503ServiceUnavailable, new { message = ex.Message }); }
            catch (Exception ex) { return StatusCode(StatusCodes.Status500InternalServerError, new { message = ex.Message }); }
        }

        [Authorize(Policy = Policies.AdminOrLawyer)]
        [HttpPost("case/{caseId}/generate-constancia")]
        public async Task<ActionResult<GeneratedDocumentDraftResponse>> GenerateConstancia([FromRoute] Guid caseId, CancellationToken cancellationToken)
        {
            try
            {
                var draft = await documentService.GenerateConstanciaAsync(caseId, cancellationToken);
                return Ok(draft);
            }
            catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
            catch (InvalidOperationException ex) { return Conflict(new { message = ex.Message }); }
            catch (Exception ex) { return StatusCode(StatusCodes.Status500InternalServerError, new { message = ex.Message }); }
        }

        [Authorize(Policy = Policies.AdminOrLawyer)]
        [HttpPost("generated")]
        public async Task<ActionResult<DocumentResponse>> SaveGenerated([FromBody] SaveGeneratedDocumentRequest request, CancellationToken cancellationToken)
        {
            try
            {
                var document = await documentService.SaveGeneratedAsync(request, cancellationToken);
                return CreatedAtAction(nameof(GetById), new { id = document.Id }, document);
            }
            catch (ArgumentException ex) { return BadRequest(ex.Message); }
            catch (InvalidOperationException ex) { return Conflict(ex.Message); }
        }

        [Authorize(Policy = Policies.AdminOrLawyer)]
        [HttpPatch("{id}/visibility")]
        public async Task<ActionResult<DocumentResponse>> UpdateVisibility([FromRoute] Guid id, [FromBody] UpdateDocumentVisibilityRequest request, CancellationToken cancellationToken)
        {
            var document = await documentService.SetVisibilityAsync(id, request.VisibleToClient, cancellationToken);
            if (document == null) return NotFound($"No existe un documento con el id {id}.");
            return Ok(document);
        }

        [Authorize(Policy = Policies.AdminOrLawyer)]
        [HttpDelete("{id}")]
        public async Task<ActionResult> Delete([FromRoute] Guid id, CancellationToken cancellationToken)
        {
            if (!await documentService.DeleteAsync(id, cancellationToken))
                return NotFound($"No existe un documento con el id {id}.");
            return NoContent();
        }
    }
}