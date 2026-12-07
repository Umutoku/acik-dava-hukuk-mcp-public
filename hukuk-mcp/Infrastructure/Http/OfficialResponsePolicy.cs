using System.Net;

namespace AcikDava.HukukMcp;

internal static class OfficialResponsePolicy
{
    private const string RetryAfterHeader = "Retry-After";
    internal const string RateLimitedCode = "rate-limited";
    internal const string BlockedCode = "blocked";

    internal static bool HasReadableBody(HttpRequestMessage request, HttpResponseMessage response, string mediaType,
        OfficialFormSession? formSession, RequestBudget.Permit permit, TimeProvider clock)
    {
        var status = response.StatusCode;
        if (status is HttpStatusCode.TooManyRequests or HttpStatusCode.ServiceUnavailable)
        {
            var now = clock.GetUtcNow();
            var retry = response.Headers.NonValidated.TryGetValues(RetryAfterHeader, out var values) && values.Count == 1
                ? response.Headers.RetryAfter
                : null;
            DateTimeOffset? until = retry?.Date;
            if (until is null && retry?.Delta is { } interval)
            {
                until = interval > DateTimeOffset.MaxValue - now ? DateTimeOffset.MaxValue : now + interval;
            }

            if (status == HttpStatusCode.TooManyRequests || until is not null)
            {
                until = until is null ? permit.PauseForReview() : permit.Defer(until.Value);
                throw new ResearchFailure(RateLimitedCode, ResearchMessages.Get(ResearchMessages.RetryAfter), until);
            }
        }

        if (status is HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized)
        {
            throw new ResearchFailure(BlockedCode, ResearchMessages.Get(ResearchMessages.AccessDenied), permit.PauseForReview());
        }

        if ((int)status is >= 300 and < 400)
        {
            if (formSession?.ApprovesResultRedirect(request, response) is true)
            {
                return false;
            }
            throw new ResearchFailure("redirect", ResearchMessages.Get(ResearchMessages.UnexpectedRedirect));
        }

        if (status == HttpStatusCode.NotFound)
        {
            throw new ResearchFailure("not-found", ResearchMessages.Get(ResearchMessages.DocumentNotFound));
        }

        if (!response.IsSuccessStatusCode)
        {
            throw new ResearchFailure("unavailable", string.Format(System.Globalization.CultureInfo.CurrentUICulture, ResearchMessages.Get(ResearchMessages.HttpStatus), (int)status));
        }

        var actualType = response.Content.Headers.ContentType?.MediaType;
        if (!MatchesMediaType(mediaType, actualType))
        {
            if (actualType == "text/html")
            {
                throw new ResearchFailure(BlockedCode, ResearchMessages.Get(ResearchMessages.UnexpectedHtml), permit.PauseForReview());
            }

            throw new ResearchFailure("source-changed", ResearchMessages.Get(ResearchMessages.UnexpectedMedia));
        }

        return true;
    }

    private static bool MatchesMediaType(string expected, string? actual)
    {
        actual = actual?.ToLowerInvariant();
        return expected == actual || expected switch
        {
            "application/pdf" => actual == "application/octet-stream",
            "application/xml" or "application/rss+xml" => actual is "application/xml" or "text/xml" or "application/rss+xml",
            "application/sparql-results+json" => actual == "application/json",
            "public-form-response" => actual is "text/html" or "application/json",
            RegulatorDecisionDocument.WordMediaType => actual is "application/octet-stream" or
                "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            ProcurementSources.BulletinMedia => actual is "application/zip" or "application/x-zip-compressed" or "application/octet-stream" or "text/html",
            _ => false
        };
    }
}
