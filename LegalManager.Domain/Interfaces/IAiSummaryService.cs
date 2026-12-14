namespace LegalManager.Domain.Interfaces
{
    public interface IAiSummaryService
    {
        Task<string> GenerateSummaryAsync(string caseContext, CancellationToken cancellationToken = default);
        Task<string> TranslateMovementForClientAsync(string rawMovement, string? caseTitle = null, CancellationToken cancellationToken = default);
    }
}