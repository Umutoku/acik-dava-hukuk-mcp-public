using System.Text.Json;

namespace AcikDava.HukukMcp;

internal static class PrivateLocalSearchCommand
{
    private const int MaximumInputCharacters = 4096;

    internal static async Task<int> Run(string[] args, TextReader input, TextWriter output, TextWriter error)
    {
        try
        {
            if (args is not [LocalSearchRequest.PrivateCommand, var manifest] || !LocalEvidenceFile.IsLocalPath(manifest))
                throw LocalEvidenceFile.Unavailable();
            var requestText = new char[MaximumInputCharacters + 1];
            var length = await input.ReadBlockAsync(requestText, 0, requestText.Length);
            if (length > MaximumInputCharacters)
                throw LocalSearchRequest.Invalid();
            using var json = JsonDocument.Parse(requestText.AsMemory(0, length));
            var request = LocalSearchRequest.Parse(json.RootElement);
            var index = new LocalSearchIndex(Path.GetFullPath(manifest), LocalCorpus.Private);
            var result = await index.Search(request, CancellationToken.None);
            await output.WriteLineAsync(JsonSerializer.Serialize(result, LocalSearchRequest.Wire));
            return 0;
        }
        catch (Exception failure) when (failure is ResearchFailure or JsonException)
        {
            var known = failure as ResearchFailure ?? LocalSearchRequest.Invalid();
            await error.WriteLineAsync(JsonSerializer.Serialize(new { known.Code, known.Message }, LocalSearchRequest.Wire));
            return 2;
        }
    }
}
