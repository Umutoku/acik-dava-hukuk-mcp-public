using System.Net;

namespace AcikDava.HukukMcp;

internal sealed class OfficialFormSession
{
    private const string CookieHeader = "Cookie";
    private readonly CookieContainer cookies = new();
    private readonly Uri home;
    private readonly Uri submit;
    private readonly Uri? result;
    private readonly string cookieName;
    private int followupsRemaining;
    private Uri? followup;
    private Stage stage;

    internal OfficialFormSession(Uri home, Uri submit, Uri? result, string cookieName, int followups = 0)
    {
        if (!IsSourceAddress(home) || !IsSourceOrigin(submit) || home.IdnHost != submit.IdnHost ||
            !IsResultRoute(home, submit, result, followups) ||
            cookieName.Length is < 1 or > 64 || cookieName.Any(character => !char.IsAsciiLetterOrDigit(character) && character is not ('-' or '_')) ||
            followups is < 0 or > 2)
            throw new ResearchFailure("source-changed", ResearchMessages.Get(ResearchMessages.PublicFormRoute));
        this.home = home;
        this.submit = submit;
        this.result = result;
        this.cookieName = cookieName;
        followupsRemaining = followups;
    }

    internal void AllowFollowup(Uri address)
    {
        if (stage != Stage.Complete || followupsRemaining == 0 || !IsSourceOrigin(address) ||
            address.IdnHost != home.IdnHost || address.Query.Length is 0 or > 400)
            throw new ResearchFailure("source-changed", ResearchMessages.Get(ResearchMessages.PublicFormRoute));
        followup = address;
        followupsRemaining--;
        stage = Stage.ReadFollowup;
    }

    internal void Prepare(HttpRequestMessage request)
    {
        var address = request.RequestUri;
        if (request.Headers.Contains(CookieHeader))
            throw new ResearchFailure("source-changed", ResearchMessages.Get(ResearchMessages.PublicFormSession));
        if (stage == Stage.Start && address == home && request.Method == HttpMethod.Get)
        {
            stage = Stage.AwaitingHome;
            return;
        }

        var submitting = stage == Stage.Submit && address == submit && request.Method == HttpMethod.Post;
        var reading = stage == Stage.ReadResult && address == result && request.Method == HttpMethod.Get;
        var following = stage == Stage.ReadFollowup && address?.AbsoluteUri == followup?.AbsoluteUri && request.Method == HttpMethod.Get;
        if (address is null || (!submitting && !reading && !following))
            throw new ResearchFailure("source-changed", ResearchMessages.Get(ResearchMessages.PublicFormRoute));

        var cookie = cookies.GetCookies(address)[cookieName];
        if (cookie is null || cookie.Value.Length == 0 ||
            !request.Headers.TryAddWithoutValidation(CookieHeader, cookie.Name + "=" + cookie.Value))
            throw new ResearchFailure("source-changed", ResearchMessages.Get(ResearchMessages.PublicFormSession));
        stage = submitting ? Stage.AwaitingResult : Stage.Complete;
        followup = null;
    }

    internal void Receive(HttpRequestMessage request, HttpResponseMessage response)
    {
        if (stage == Stage.AwaitingResult && result is null && request.RequestUri == submit &&
            request.Method == HttpMethod.Post && response.IsSuccessStatusCode)
        {
            stage = Stage.Complete;
            return;
        }
        if (stage != Stage.AwaitingHome || request.RequestUri != home || request.Method != HttpMethod.Get ||
            !response.IsSuccessStatusCode)
            return;
        if (!response.Headers.TryGetValues("Set-Cookie", out var values))
            throw new ResearchFailure("source-changed", ResearchMessages.Get(ResearchMessages.PublicFormSession));
        var scoped = values.Where(value => value.TrimStart().StartsWith(cookieName + "=", StringComparison.Ordinal)).Take(2).ToArray();
        if (scoped is not [var header] || header.Length > 1024 ||
            header.TakeWhile(c => c != ';').Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('=' or '-' or '_' or '.')))
            throw new ResearchFailure("source-changed", ResearchMessages.Get(ResearchMessages.PublicFormSession));
        try
        {
            cookies.SetCookies(home, header);
            stage = Stage.Submit;
        }
        catch (CookieException)
        {
            throw new ResearchFailure("source-changed", ResearchMessages.Get(ResearchMessages.PublicFormSession));
        }
    }

    internal bool ApprovesResultRedirect(HttpRequestMessage request, HttpResponseMessage response)
    {
        if (stage != Stage.AwaitingResult || result is null || request.RequestUri != submit || request.Method != HttpMethod.Post)
            return false;
        var location = response.Headers.Location;
        var approved = response.StatusCode is HttpStatusCode.Found or HttpStatusCode.SeeOther &&
            location is not null && Uri.TryCreate(submit, location, out var target) && target.AbsoluteUri == result.AbsoluteUri;
        stage = approved ? Stage.ReadResult : Stage.Complete;
        return approved;
    }

    private static bool IsSourceAddress(Uri address) =>
        IsSourceOrigin(address) && address.Query.Length == 0;

    private static bool IsResultRoute(Uri home, Uri submit, Uri? result, int followups) => result is null
        ? submit.AbsolutePath == home.AbsolutePath && submit.Query.Length is > 0 and <= 80 && followups == 0
        : submit.Query.Length == 0 && IsSourceAddress(result) && home.IdnHost == result.IdnHost;

    private static bool IsSourceOrigin(Uri address) =>
        address is { IsAbsoluteUri: true, Scheme: "https", IsDefaultPort: true, UserInfo.Length: 0, Fragment.Length: 0 };

    private enum Stage { Start, AwaitingHome, Submit, AwaitingResult, ReadResult, ReadFollowup, Complete }
}
