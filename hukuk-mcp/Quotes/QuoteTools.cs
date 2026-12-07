using System.Text.Json;
using ModelContextProtocol.Protocol;

namespace AcikDava.HukukMcp;

internal sealed class QuoteTools(PrivateVault vault, string approvalPath, QuoteConnection connection, TimeProvider clock)
{
    internal const string ListTool = "quote_list";
    internal const string ReadTool = "quote_read";
    internal static readonly string[] ToolNames = [ListTool, ReadTool];
    private readonly SemaphoreSlim gate = new(1);

    internal async ValueTask<CallToolResult> Run(string? name, JsonElement arguments, CancellationToken cancellation)
    {
        if (name is not (ListTool or ReadTool))
            return McpToolProtocol.Error("invalid-tool", ResearchMessages.Get(ResearchMessages.QuoteArguments));
        await gate.WaitAsync(cancellation);
        try
        {
            var quoteId = Parse(name, arguments);
            var (signed, fingerprint) = QuoteApproval.ReadSigned(approvalPath, connection, clock, cancellation);
            using var opened = vault.Open(signed.Grant.VaultRevision, cancellation, quoteApprovalKey: true);
            QuoteApproval.VerifySignature(opened, signed);
            object response;
            if (quoteId is null)
            {
                response = new
                {
                    quotes = signed.Grant.Quotes.Select(approval => Card(approval, opened.Archive, cancellation)).ToArray(),
                    notice = ResearchMessages.Get(ResearchMessages.QuoteNotice)
                };
            }
            else
            {
                var approval = signed.Grant.Quotes.SingleOrDefault(item => item.QuoteId == quoteId) ?? throw QuoteApproval.Review();
                response = new
                {
                    quoteId,
                    source = QuoteApproval.Resolve(opened.Archive, approval, cancellation),
                    untrustedContent = true,
                    fullDocumentAccess = false
                };
            }

            var json = JsonSerializer.Serialize(response, LocalSearchRequest.Wire);
            vault.RequireRevision(opened.Revision, cancellation);
            if (QuoteApproval.ReadSigned(approvalPath, connection, clock, cancellation).Hash != fingerprint)
                throw QuoteApproval.Review();
            cancellation.ThrowIfCancellationRequested();
            return McpToolProtocol.Success(json);
        }
        catch (ResearchFailure error)
        {
            return McpToolProtocol.Error(error.Code, error.Message);
        }
        finally { gate.Release(); }
    }

    private static string? Parse(string name, JsonElement arguments)
    {
        if (arguments.ValueKind == JsonValueKind.Null && name == ListTool)
            return null;
        if (arguments.ValueKind != JsonValueKind.Object)
            throw QuoteApproval.Invalid();
        var fields = arguments.EnumerateObject().ToArray();
        return (name, fields) switch
        {
            (ListTool, []) => null,
            (ReadTool, [{ Name: "quoteId", Value.ValueKind: JsonValueKind.String } field]) when PetitionPair.Id(field.Value.GetString()) =>
                field.Value.GetString(),
            _ => throw QuoteApproval.Invalid()
        };
    }

    private static QuoteCard Card(ApprovedQuote approval, VaultArchive archive, CancellationToken cancellation)
    {
        try
        {
            var source = QuoteApproval.Resolve(archive, approval, cancellation);
            return new(approval.QuoteId, source.Name, source.Number, source.Page, source.Start, source.Length, true);
        }
        catch (ResearchFailure)
        {
            return new(approval.QuoteId, null, null, null, approval.Start, approval.Length, false);
        }
    }

    private sealed record QuoteCard(string QuoteId, string? Name, int? Number, int? Page, int Start, int Length, bool Available);
}
