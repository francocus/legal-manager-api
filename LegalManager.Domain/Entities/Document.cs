using LegalManager.Domain.Interfaces;

using System.Text;
using LegalManager.Domain.Enums;
using LegalManager.Domain.ValueObjects;

namespace LegalManager.Domain.Entities
{
    public enum DocumentType
    {
        Escrito,
        Expediente,
        Contrato,
        Prueba,
        Generado
    }

    public class Document : IEntity
    {
        public Guid Id { get; private set; }
        public Guid CaseId { get; private set; }
        public string FileName { get; private set; }
        public string FilePath { get; private set; }
        public string ContentType { get; private set; }
        public long SizeBytes { get; private set; }
        public DocumentType Type { get; private set; }
        public Guid UploadedByUserId { get; private set; }
        public DateOnly UploadDate { get; private set; }
        public bool Active { get; private set; }
        public DateTime? DeactivatedAt { get; private set; }
        public bool GeneratedByAI { get; private set; }
        public Guid? ReviewedByUserId { get; private set; }
        public DateOnly? ReviewedAt { get; private set; }
        public bool? Approved { get; private set; }
        public bool VisibleToClient { get; private set; } = true;
        public bool IsPendingReview => GeneratedByAI && ReviewedAt == null;

        private Document()
        {
            FileName = string.Empty;
            FilePath = string.Empty;
            ContentType = string.Empty;
        }

        public Document(Guid caseId, string fileName, string filePath, string contentType, long sizeBytes, DocumentType type, Guid uploadedByUserId)
        {
            if (caseId == Guid.Empty)
                throw new ArgumentException("El documento necesita un expediente asociado.", nameof(caseId));

            if (string.IsNullOrWhiteSpace(fileName))
                throw new ArgumentException("El nombre del archivo es obligatorio.", nameof(fileName));

            var normalizedContentType = contentType?.Trim().ToLowerInvariant() ?? string.Empty;
            if (normalizedContentType == "image/jpg")
                normalizedContentType = "image/jpeg";

            if (normalizedContentType is not ("application/pdf" or "image/jpeg" or "image/png"))
                throw new ArgumentException("Solo se permiten archivos PDF o imágenes JPG/PNG.", nameof(contentType));

            if (sizeBytes <= 0)
                throw new ArgumentException("El archivo está vacío.", nameof(sizeBytes));

            if (sizeBytes > 10 * 1024 * 1024)
                throw new ArgumentException("El archivo supera el tamaño máximo permitido (10 MB).", nameof(sizeBytes));

            if (uploadedByUserId == Guid.Empty)
                throw new ArgumentException("El documento necesita un usuario que lo suba.", nameof(uploadedByUserId));

            Id = Guid.NewGuid();
            CaseId = caseId;
            FileName = fileName;
            FilePath = filePath;
            ContentType = normalizedContentType;
            SizeBytes = sizeBytes;
            Type = type;
            UploadedByUserId = uploadedByUserId;
            UploadDate = ArgentinaClock.Today;
            Active = true;
            GeneratedByAI = false;
            VisibleToClient = true;
        }

        public static Document CreateAiSummary(Guid caseId, string fileName, string filePath, string content, Guid generatedByUserId)
        {
            if (caseId == Guid.Empty)
                throw new ArgumentException("El documento necesita un expediente asociado.", nameof(caseId));

            if (string.IsNullOrWhiteSpace(fileName))
                throw new ArgumentException("El nombre del archivo es obligatorio.", nameof(fileName));

            if (generatedByUserId == Guid.Empty)
                throw new ArgumentException("El documento necesita un usuario que lo genere.", nameof(generatedByUserId));

            return new Document
            {
                Id = Guid.NewGuid(),
                CaseId = caseId,
                FileName = fileName,
                FilePath = filePath,
                ContentType = "application/pdf",
                SizeBytes = Encoding.UTF8.GetByteCount(content),
                Type = DocumentType.Generado,
                UploadedByUserId = generatedByUserId,
                UploadDate = ArgentinaClock.Today,
                Active = true,
                GeneratedByAI = true,
                VisibleToClient = true
            };
        }

        public void SetVisibility(bool visibleToClient)
        {
            VisibleToClient = visibleToClient;
        }

        public void Approve(Guid reviewedByUserId)
        {
            if (reviewedByUserId == Guid.Empty)
                throw new ArgumentException("El usuario que revisa es obligatorio.", nameof(reviewedByUserId));

            if (!GeneratedByAI)
                throw new InvalidOperationException("Solo los documentos generados por IA requieren revisión.");

            if (ReviewedAt != null)
                throw new InvalidOperationException("El documento ya fue revisado.");

            ReviewedByUserId = reviewedByUserId;
            ReviewedAt = DateOnly.FromDateTime(DateTime.Now);
            Approved = true;
        }

        public void Deactivate()
        {
            if (!Active)
                throw new InvalidOperationException("El documento ya está inactivo.");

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
