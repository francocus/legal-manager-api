using System.ComponentModel.DataAnnotations;
using LegalManager.Domain;
using LegalManager.Domain.Enums;
using LegalManager.Domain.ValueObjects;
using LegalManager.Domain.Exceptions;
using LegalManager.Application.Common.Validation;

namespace LegalManager.Application.Cases.DTOs
{
    public record CreateCaseRequest(
        [param: StringLength(FieldLengths.CaseNumber)] string CaseNumber,
        [param: StringLength(FieldLengths.Title)] string Title,
        [param: StringLength(FieldLengths.Area), LegalArea] string Area,
        DateOnly StartDate,
        [param: StringLength(FieldLengths.LongText)] string? Description,
        [param: StringLength(FieldLengths.LongText)] string? Notes,
        Guid ClientId,
        Guid LawyerId,
        bool IsExtrajudicial = false,
        string? Cuij = null,
        [param: StringLength(FieldLengths.Court)] string? Court = null,
        [param: StringLength(FieldLengths.OpposingParty)] string? OpposingParty = null,
        string? MedicalExpert = null,
        string? ChecklistJson = null);
}