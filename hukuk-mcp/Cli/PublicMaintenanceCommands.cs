using System.Text.Json;

namespace AcikDava.HukukMcp;

internal static class PublicMaintenanceCommands
{
    internal static async Task<int> Run(string[] args)
    {
        using var http = OfficialNetwork.CreateClient();
        var clock = TimeProvider.System;
        return args[0] switch
        {
            YokThesisPdfCommand.Command => await YokThesisPdfCommand.Run(args, http, clock, Console.Out, Console.Error),
            CompetitionOpenDataset.RefreshCommand => await RefreshCompetitionData(args, http, clock),
            StatuteHistoryCorpus.Command => await SaveStatuteHistoryCorpus(args, http, clock),
            _ => throw new ArgumentException(nameof(args))
        };
    }

    private static async Task<int> SaveStatuteHistoryCorpus(string[] args, HttpClient http, TimeProvider clock)
    {
        try
        {
            var (target, request, directory) = StatuteHistoryCorpus.Parse(args);
            var provider = new StatuteHistoryClient(OfficialNetwork.CreateTransport(http, clock, directory), clock);
            var result = await provider.Search(request, () => { }, CancellationToken.None);
            Console.WriteLine(JsonSerializer.Serialize(
                StatuteHistoryCorpus.Save(target, result.Documents.Single(), CancellationToken.None)));
            return 0;
        }
        catch (ResearchFailure error)
        {
            Console.Error.WriteLine(JsonSerializer.Serialize(new { code = error.Code, message = error.Message, retryAt = error.RetryAt }));
            return 1;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            Console.Error.WriteLine(JsonSerializer.Serialize(new
            {
                code = "save-failed", message = ResearchMessages.Get(ResearchMessages.HistoryCorpusWrite)
            }));
            return 1;
        }
    }

    private static async Task<int> RefreshCompetitionData(string[] args, HttpClient http, TimeProvider clock)
    {
        if (args is not [_, "--state-directory", var path] || !LocalEvidenceFile.IsLocalPath(path))
        {
            Console.Error.WriteLine(ResearchMessages.Get(ResearchMessages.CompetitionDatasetRefresh));
            return 2;
        }
        try
        {
            var directory = Path.GetFullPath(path);
            var count = await new CompetitionOpenDataset(directory, clock)
                .Refresh(OfficialNetwork.CreateTransport(http, clock, directory), CancellationToken.None);
            Console.WriteLine(JsonSerializer.Serialize(new { source = CompetitionOpenDataset.Source, cases = count }));
            return 0;
        }
        catch (ResearchFailure error)
        {
            Console.Error.WriteLine(JsonSerializer.Serialize(new { code = error.Code, message = error.Message, retryAt = error.RetryAt }));
            return 1;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
        {
            Console.Error.WriteLine(ResearchMessages.Get(ResearchMessages.CompetitionDatasetWrite));
            return 1;
        }
    }
}
