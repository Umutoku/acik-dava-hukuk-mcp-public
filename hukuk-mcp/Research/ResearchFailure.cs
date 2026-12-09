namespace AcikDava.HukukMcp;

internal sealed class ResearchFailure(string code, string message, DateTimeOffset? retryAt = null, bool canWaitForSpacing = false)
    : Exception(message)
{
    internal const string DnsFailure = "dns-failure";
    internal string Code { get; } = code;
    internal DateTimeOffset? RetryAt { get; } = retryAt;
    internal bool CanWaitForSpacing { get; } = canWaitForSpacing;
    internal string? FailureKind { get; init; }
}
