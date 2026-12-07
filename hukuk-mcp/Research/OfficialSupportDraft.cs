using System.Globalization;

namespace AcikDava.HukukMcp;

internal sealed record OfficialSupportDraft(
    string Version, string Source, string Tool, string Code, DateTimeOffset ObservedAt, DateTimeOffset? RetryAt, string Text)
{
    internal static OfficialSupportDraft? Create(OfficialBrowserGuidance? guidance, string tool, ResearchFailure failure,
        TimeProvider clock)
    {
        if (guidance is null)
            return null;

        var now = clock.GetUtcNow();
        var text = string.Format(CultureInfo.CurrentUICulture, ResearchMessages.Get(ResearchMessages.OfficialSupportDraft),
            AppInfo.Version, guidance.Source, tool, failure.Code, now.ToString("O", CultureInfo.InvariantCulture));
        if (failure.RetryAt is { } retry)
            text += "\n" + string.Format(CultureInfo.CurrentUICulture, ResearchMessages.Get(ResearchMessages.SupportRetryAt),
                retry.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture));
        return new(AppInfo.Version, guidance.Source, tool, failure.Code, now, failure.RetryAt, text);
    }
}
