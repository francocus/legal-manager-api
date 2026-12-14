namespace LegalManager.Domain.ValueObjects
{
    /// <summary>
    /// Centralized Argentina time helper (UTC-3, no DST) so Azure Linux (UTC)
    /// and local Windows boxes evaluate deadlines, upload dates, and expired
    /// appointments identically.
    /// </summary>
    public static class ArgentinaClock
    {
        public static DateTime Now => DateTime.UtcNow.AddHours(-3);

        public static DateOnly Today => DateOnly.FromDateTime(Now);
    }
}
