using static AcikDava.HukukMcp.OfficialResponsePolicy;

namespace AcikDava.HukukMcp;

internal sealed class OfficialTransport(HttpClient http, RequestBudget budget, TimeProvider clock, PublicNetworkJournal? journal = null)
{
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(25);

    internal Task<byte[]> FetchFollowing(
        Uri previousAddress, HttpRequestMessage request, int maxBytes, string mediaType,
        CancellationToken cancellation, Func<byte[], bool>? requiresVerification = null, TimeSpan? requestTimeout = null)
    {
        if (OfficialBudgetHosts.Resolve(previousAddress) == OfficialBudgetHosts.Resolve(request.RequestUri))
            return RequestBudget.RunAfterSpacing(Send, clock, cancellation);
        return Send();

        Task<byte[]> Send() => Fetch(request, maxBytes, mediaType, cancellation,
            requiresVerification: requiresVerification, requestTimeout: requestTimeout);
    }

    internal async Task<byte[]> Fetch(
        HttpRequestMessage request, int maxBytes, string mediaType, CancellationToken cancellation,
        Action? authorize = null, Func<byte[], bool>? requiresVerification = null, TimeSpan? requestTimeout = null,
        OfficialFormSession? formSession = null)
    {
        cancellation.ThrowIfCancellationRequested();
        PublicNetworkJournal.Attempt? attempt = null;
        var outcome = PublicNetworkJournal.Outcome.Failed;
        int? httpStatus = null;
        try
        {
            // All callers construct fixed official URLs. The network handler disallows redirects.
            using var permit = budget.Acquire(OfficialBudgetHosts.Resolve(request.RequestUri));
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            deadline.CancelAfter(requestTimeout ?? RequestTimeout);
            var token = deadline.Token;
            token.ThrowIfCancellationRequested();
            attempt = journal?.Begin(request.RequestUri, request.Method, clock.GetUtcNow());
            authorize?.Invoke();
            formSession?.Prepare(request);
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
            var status = response.StatusCode;
            httpStatus = (int)status;
            if (!OfficialResponsePolicy.HasReadableBody(request, response, mediaType, formSession, permit, clock))
            {
                outcome = PublicNetworkJournal.Outcome.Succeeded;
                return [];
            }

            var bytes = await BoundedResponseBody.Read(response, maxBytes, token);
            if (requiresVerification?.Invoke(bytes) == true)
            {
                throw new ResearchFailure(BlockedCode, ResearchMessages.Get(ResearchMessages.VerificationRequired), permit.PauseForReview());
            }
            formSession?.Receive(request, response);
            outcome = PublicNetworkJournal.Outcome.Succeeded;
            return bytes;
        }
        catch (ResearchFailure error) when (error.Code is RateLimitedCode or BlockedCode)
        {
            outcome = error.Code == RateLimitedCode ? PublicNetworkJournal.Outcome.RateLimited : PublicNetworkJournal.Outcome.Blocked;
            throw;
        }
        catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
        {
            outcome = PublicNetworkJournal.Outcome.TimedOut;
            throw new ResearchFailure("timeout", ResearchMessages.Get(ResearchMessages.SourceTimeout));
        }
        catch (OperationCanceledException)
        {
            outcome = PublicNetworkJournal.Outcome.Cancelled;
            throw;
        }
        catch (HttpRequestException)
        {
            throw new ResearchFailure("unavailable", ResearchMessages.Get(ResearchMessages.HttpUnavailable));
        }
        catch (IOException)
        {
            throw new ResearchFailure("unavailable", ResearchMessages.Get(ResearchMessages.BodyUnreadable));
        }
        catch (UnauthorizedAccessException)
        {
            throw new ResearchFailure("budget-unavailable", ResearchMessages.Get(ResearchMessages.BudgetAccessDenied));
        }
        finally
        {
            attempt?.Complete(outcome, httpStatus);
        }
    }
}
